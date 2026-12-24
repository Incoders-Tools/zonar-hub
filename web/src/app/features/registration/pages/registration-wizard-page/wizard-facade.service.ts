import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import {
  Category,
  Gender,
  Player,
  PublicPlayerMatch,
  PublicRegistrationInfo,
  PublicRegistrationParticipant,
  PublicRegistrationResult,
  PublicRegistrationSlot,
  PublicTournament,
  SportParticipantConfig,
  publicRegistrationClosedKey
} from '../../../../core/models';
import { PublicTournamentService } from '../../../../core/services/public-tournament.service';
import {
  EligibilityValidationService,
  MIXED_GENDER_KEY,
  UNSPECIFIED_GENDER_KEY
} from '../../../../core/services/eligibility-validation.service';
import {
  ApiPublicRegistrationRepository,
  PUBLIC_REGISTRATION_ERRORS
} from '../../../../core/repositories/api/api-public-registration.repository';
import { ApiCategoryRepository } from '../../../../core/repositories/api/api-category.repository';
import { ApiGenderRepository } from '../../../../core/repositories/api/api-gender.repository';

export type WizardState = 'loading' | 'ready' | 'closed' | 'notFound' | 'error';

/**
 * One slot of the form: a player chosen from the circuit search (`chosen`, its typed fields ignored), or the data as
 * typed; empty fields are `''`.
 */
export interface ParticipantDraft {
  slotNumber: number;
  chosen: PublicPlayerMatch | null;
  firstName: string;
  lastName: string;
  email: string;
  phone: string;
  documentId: string;
  birthDate: string;
  genderId: string;
  categoryId: string;
  club: string;
}

/** Client pre-check of the typed participants; the server decides (D3). */
export interface PrecheckResult {
  valid: boolean;
  /** Translation keys per slot number. */
  slotErrors: Record<number, string[]>;
  /** Translation keys about the slots as a whole (a required slot left empty). */
  structureErrors: string[];
  /** Slots whose unspecified-gender player the organizer reviews: the API keeps the registration Pending. */
  genderReviewSlots: number[];
}

/** Values a slot form starts with; `''` leaves the field to the visitor. */
export interface SlotDefaults {
  genderId: string;
  categoryId: string;
}

/** A participant email offered as the contact email, with the participant's name. */
export interface ContactCandidate {
  email: string;
  name: string;
}

/**
 * Resend wait when the API refuses a code without telling how long to wait (429 `code_cooldown` or the rate limit):
 * the API cooldown per address and tournament (`docs/api/public-registrations.md`).
 */
export const CODE_RESEND_FALLBACK_SECONDS = 60;

/**
 * Orchestrates the anonymous public registration of one tournament by its share slug (S2, D4): form data, the circuit
 * player search, chosen and typed participants checked against the slot rules as a pre-check only (D3, L8), the
 * emailed code with its resend wait, and the single submission. It reads only the public API and the anonymous
 * catalogs.
 */
@Injectable()
export class WizardFacadeService {
  private readonly publicTournaments = inject(PublicTournamentService);
  private readonly repository = inject(ApiPublicRegistrationRepository);
  private readonly eligibility = inject(EligibilityValidationService);
  private readonly categoryRepo = inject(ApiCategoryRepository);
  private readonly genderRepo = inject(ApiGenderRepository);
  private slug = '';
  private countdown: ReturnType<typeof setInterval> | null = null;

  readonly state = signal<WizardState>('loading');
  readonly loadErrorKey = signal('common.unexpectedError');
  /** Why the registration is closed: the window state, or the API refusal that closed it meanwhile. */
  readonly closedMessageKey = signal('registration.public.closed.ended');
  readonly tournament = signal<PublicTournament | null>(null);
  readonly info = signal<PublicRegistrationInfo | null>(null);
  readonly categories = signal<Category[]>([]);
  readonly genders = signal<Gender[]>([]);

  readonly codeSending = signal(false);
  /** Address the last code went to; a code only works for that address. */
  readonly codeSentTo = signal<string | null>(null);
  /** Seconds before another code can be requested. */
  readonly resendIn = signal(0);
  readonly codeErrorKey = signal<string | null>(null);

  readonly submitting = signal(false);
  readonly submitErrorKey = signal<string | null>(null);
  readonly result = signal<PublicRegistrationResult | null>(null);

  readonly slots = computed<PublicRegistrationSlot[]>(() =>
    [...(this.info()?.slots ?? [])].sort((a, b) => a.slotNumber - b.slotNumber));

  /** Genders a player may have (API scope `appliesToPlayers`): no Mixto, with Sin definir. */
  readonly playerGenders = computed(() => this.genders().filter(g => g.appliesToPlayers !== false));

  /** Participant shape the eligibility service expects, derived from the slots. */
  private readonly config = computed<SportParticipantConfig>(() => {
    const slots = this.slots();
    return {
      sportKey: '',
      participantType: slots.length === 1 ? 'individual' : slots.length === 2 ? 'pair' : 'team',
      minPlayers: slots.filter(s => s.required).length,
      maxPlayers: slots.length,
      requiresGender: slots.some(s => !!s.genderId),
      requiresCategory: slots.some(s => !!s.categoryId),
      categoryToleranceLevels: this.info()?.categoryTolerance ?? 0,
      allowsHabitualPartner: false
    };
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stopCountdown());
  }

  async load(slug: string): Promise<void> {
    this.slug = slug;
    this.state.set('loading');
    try {
      const [tournament, info, categories, genders] = await Promise.all([
        this.publicTournaments.getBySlug(slug),
        this.repository.getInfo(slug),
        this.categoryRepo.getAll(),
        this.genderRepo.getAll()
      ]);
      this.tournament.set(tournament);
      this.info.set(info);
      this.categories.set(categories);
      this.genders.set(genders);
      if (!tournament || !info) {
        this.state.set('notFound');
      } else if (!info.isOpen) {
        this.closedMessageKey.set(publicRegistrationClosedKey(info.state));
        this.state.set('closed');
      } else {
        this.state.set('ready');
      }
    } catch (error) {
      this.loadErrorKey.set(errorKey(error));
      this.state.set('error');
    }
  }

  validate(drafts: ParticipantDraft[]): PrecheckResult {
    const slots = this.slots();
    const filled = drafts.filter(isFilled);
    const slotErrors: Record<number, string[]> = {};
    const genderReviewSlots: number[] = [];
    const seen = new Set<string>();

    for (const draft of filled) {
      const slot = slots.find(s => s.slotNumber === draft.slotNumber) ?? null;
      const player = draft.chosen ? this.chosenPlayer(draft) : toPlayer(draft);
      const check = this.eligibility.validateParticipantForSlot(
        player, draft.chosen ? checkableSlot(slot, player) : slot, this.config(), this.categories(), this.genders());
      const errors = [...check.errors];
      if (check.genderReview) genderReviewSlots.push(draft.slotNumber);
      // Mirror of `registrations.duplicate_player`: the same chosen player, email or document in two slots.
      const keys = draft.chosen ? [`player:${draft.chosen.id}`]
        : [draft.email, draft.documentId].map(v => v.trim().toLowerCase()).filter(v => v !== '');
      if (keys.some(k => seen.has(k))) errors.push('registrations.errors.duplicate_player');
      keys.forEach(k => seen.add(k));
      if (errors.length > 0) slotErrors[draft.slotNumber] = errors;
    }

    const structureErrors = this.eligibility.validateSlotStructure(filled.map(d => d.slotNumber), slots);
    return {
      valid: Object.keys(slotErrors).length === 0 && structureErrors.length === 0,
      slotErrors,
      structureErrors,
      genderReviewSlots
    };
  }

  /**
   * Starting gender and category of a slot (S7): the slot rule, else the tournament's own value. A gender players
   * cannot have (Mixto) leaves the field empty.
   */
  slotDefaults(slot: PublicRegistrationSlot): SlotDefaults {
    const tournament = this.tournament();
    const playerGenders = this.playerGenders();
    const gender = playerGenders.find(g => g.id === slot.genderId)
      ?? (slot.genderId ? undefined : playerGenders.find(g => g.key === tournament?.gender?.key));
    const category = this.categories().find(c => c.id === slot.categoryId)
      ?? (slot.categoryId ? undefined : this.categories().find(c => c.key === tournament?.category?.key));
    return { genderId: gender?.id ?? '', categoryId: category?.id ?? '' };
  }

  /** Player genders a slot admits: with a female or male rule only that gender and the unspecified one (S4). */
  genderOptions(slot: PublicRegistrationSlot): Gender[] {
    const rule = this.genders().find(g => g.id === slot.genderId);
    if (!rule || rule.key === MIXED_GENDER_KEY) return this.playerGenders();
    return this.playerGenders().filter(g => g.id === rule.id || g.key === UNSPECIFIED_GENDER_KEY);
  }

  /** Categories a slot admits: within the tournament tolerance of its category rule, else every category. */
  categoryOptions(slot: PublicRegistrationSlot): Category[] {
    const required = this.categories().find(c => c.id === slot.categoryId);
    if (!required) return this.categories();
    const tolerance = this.info()?.categoryTolerance ?? 0;
    return this.categories().filter(c => Math.abs(c.level - required.level) <= tolerance);
  }

  /** Players of the tournament's organization matching `query`, from the public search (S2). */
  searchPlayers(query: string): Promise<PublicPlayerMatch[]> {
    return this.repository.searchPlayers(this.slug, query);
  }

  /**
   * Distinct emails typed for the participants, in slot order, to offer as the contact email (S8). A player chosen
   * from the search has no public email, so it offers none.
   */
  contactCandidates(drafts: ParticipantDraft[]): ContactCandidate[] {
    const candidates: ContactCandidate[] = [];
    for (const draft of [...drafts].sort((a, b) => a.slotNumber - b.slotNumber)) {
      const email = draft.email.trim().toLowerCase();
      if (draft.chosen || email === '' || !isFilled(draft) || candidates.some(c => c.email === email)) continue;
      candidates.push({ email, name: `${draft.firstName.trim()} ${draft.lastName.trim()}`.trim() });
    }
    return candidates;
  }

  /** Sends a code unless one is on its way or the resend wait still runs. */
  async requestCode(contactEmail: string): Promise<void> {
    if (this.codeSending() || this.resendIn() > 0) return;
    this.codeSending.set(true);
    this.codeErrorKey.set(null);
    try {
      const sent = await this.repository.requestCode(this.slug, contactEmail);
      this.codeSentTo.set(contactEmail);
      this.startCountdown(sent.resendAfterSeconds);
    } catch (error) {
      const key = errorKey(error);
      if (!this.handleClosing(key)) {
        this.codeErrorKey.set(key);
        if (key === PUBLIC_REGISTRATION_ERRORS.codeCooldown || key === PUBLIC_REGISTRATION_ERRORS.tooManyRequests) {
          this.startCountdown(CODE_RESEND_FALLBACK_SECONDS);
        }
      }
    } finally {
      this.codeSending.set(false);
    }
  }

  /** Submits once: a second call while one is in flight, or with a failing pre-check, sends nothing. */
  async submit(contactEmail: string, code: string, drafts: ParticipantDraft[], publicNameConsent: boolean): Promise<void> {
    if (this.submitting() || !this.validate(drafts).valid) return;
    this.submitting.set(true);
    this.submitErrorKey.set(null);
    try {
      const result = await this.repository.submit(this.slug, {
        contactEmail,
        code,
        participants: drafts.filter(isFilled).map(toParticipant),
        publicNameConsent
      });
      this.stopCountdown();
      this.result.set(result);
    } catch (error) {
      const key = errorKey(error);
      if (!this.handleClosing(key)) this.submitErrorKey.set(key);
    } finally {
      this.submitting.set(false);
    }
  }

  /** A chosen player in the shape of the eligibility rules, from its public gender key and category name. */
  private chosenPlayer(draft: ParticipantDraft): Player {
    const match = draft.chosen!;
    return {
      ...toPlayer(draft),
      id: match.id,
      genderId: this.genders().find(g => g.key === match.genderKey)?.id ?? '',
      categoryId: this.categories().find(c => c.name === match.categoryName)?.id ?? '',
      birthDate: ''
    };
  }

  /** The window closed or the tournament stopped being public meanwhile: leave the form for that state. */
  private handleClosing(key: string): boolean {
    if (key === PUBLIC_REGISTRATION_ERRORS.closed) {
      this.closedMessageKey.set(key);
      this.state.set('closed');
      return true;
    }
    if (key === PUBLIC_REGISTRATION_ERRORS.notFound) {
      this.state.set('notFound');
      return true;
    }
    return false;
  }

  private startCountdown(seconds: number): void {
    this.stopCountdown();
    this.resendIn.set(Math.max(0, Math.ceil(seconds)));
    if (this.resendIn() === 0) return;
    this.countdown = setInterval(() => {
      this.resendIn.update(s => s - 1);
      if (this.resendIn() <= 0) this.stopCountdown();
    }, 1000);
  }

  private stopCountdown(): void {
    if (this.countdown !== null) {
      clearInterval(this.countdown);
      this.countdown = null;
    }
    this.resendIn.set(0);
  }
}

function errorKey(error: unknown): string {
  return error instanceof Error ? error.message : 'common.unexpectedError';
}

/**
 * The rules the public data of a chosen player can be checked against: the search does not return the birth date,
 * and a player without gender or category in the result is left to the server, which reads the stored record.
 */
function checkableSlot(slot: PublicRegistrationSlot | null, player: Player): PublicRegistrationSlot | null {
  if (!slot) return null;
  return {
    ...slot,
    genderId: player.genderId ? slot.genderId : null,
    categoryId: player.categoryId ? slot.categoryId : null,
    minAge: null,
    maxAge: null
  };
}

/** A slot counts as filled once a player is chosen or a name is typed; required names are enforced by the form. */
function isFilled(draft: ParticipantDraft): boolean {
  return draft.chosen !== null || draft.firstName.trim() !== '' || draft.lastName.trim() !== '';
}

/** A chosen player travels as its id only (S2); a typed one with its data, and the API may create it pending. */
function toParticipant(draft: ParticipantDraft): PublicRegistrationParticipant {
  if (draft.chosen) return { slotNumber: draft.slotNumber, playerId: draft.chosen.id };
  const optional = (value: string) => value.trim() === '' ? null : value.trim();
  return {
    slotNumber: draft.slotNumber,
    firstName: draft.firstName.trim(),
    lastName: draft.lastName.trim(),
    email: optional(draft.email),
    phone: optional(draft.phone),
    documentId: optional(draft.documentId),
    birthDate: optional(draft.birthDate),
    genderId: optional(draft.genderId),
    categoryId: optional(draft.categoryId),
    club: optional(draft.club)
  };
}

/** The typed data in the shape of the eligibility rules; empty values are missing data (L8). */
function toPlayer(draft: ParticipantDraft): Player {
  return {
    id: `slot-${draft.slotNumber}`,
    firstName: draft.firstName,
    lastName: draft.lastName,
    email: draft.email,
    birthDate: draft.birthDate,
    genderId: draft.genderId,
    genderLabel: '',
    categoryId: draft.categoryId,
    categoryName: '',
    isActive: true,
    createdAt: ''
  };
}
