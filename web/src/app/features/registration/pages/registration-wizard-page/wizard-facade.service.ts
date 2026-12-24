import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import {
  Category,
  Gender,
  Player,
  PublicPlayerMatch,
  PublicRegistrationCodeTarget,
  PublicRegistrationContact,
  PublicRegistrationInfo,
  PublicRegistrationParticipant,
  PublicRegistrationResult,
  PublicRegistrationSlot,
  PublicRegistrationSubmission,
  PublicRegistrationTeam,
  PublicTeamMatch,
  PublicTournament,
  ParticipantAvailability,
  SportParticipantConfig,
  isPublicTeamTournament,
  publicRegistrationClosedKey,
  sortAvailabilityWindows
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

/**
 * The team of a teams tournament as filled so far (`odd/tasks/teams.md`, S2): a circuit team from the search, or a new
 * one with its name and members. Members are drafts numbered by position (`slotNumber` 1..n): a chosen player or the
 * typed data.
 */
export type TeamDraft =
  | { kind: 'existing'; team: PublicTeamMatch }
  | { kind: 'new'; name: string; members: ParticipantDraft[] };

/** Members a team needs: the tournament's limits, at least one member; `max` null means no upper limit. */
export interface TeamSize {
  min: number;
  max: number | null;
}

/** Client pre-check of a team; the server decides (`registrations.team_size_out_of_range` and the rest). */
export interface TeamPrecheck {
  valid: boolean;
  /** Translation keys about the team as a whole. */
  errors: string[];
  /** Translation keys per member position. */
  memberErrors: Record<number, string[]>;
}

/** Limit of a team name, as the player names. */
export const TEAM_NAME_MAX = 100;

/** Values a slot form starts with; `''` leaves the field to the visitor. */
export interface SlotDefaults {
  genderId: string;
  categoryId: string;
}

/**
 * Where the code goes and whose email becomes the contact (polish S4): an address typed by the visitor, or the stored
 * email of a chosen player, known to the page only masked.
 */
export type ContactTarget =
  | { kind: 'email'; email: string }
  | { kind: 'player'; playerId: string; maskedEmail: string };

/**
 * A contact offered as a card in the verification step, with the participant's name: a typed participant email, or
 * a chosen player with a stored email. `value` identifies the card (`player:<id>` for a chosen player).
 */
export type ContactCandidate =
  | { kind: 'email'; value: string; email: string; name: string }
  | { kind: 'player'; value: string; playerId: string; maskedEmail: string; name: string };

/** Same key for the same destination: a code only works for the target it was sent to. */
export function contactTargetKey(target: ContactTarget): string {
  return target.kind === 'player' ? `player:${target.playerId}` : `email:${target.email}`;
}

/** The target a contact card stands for. */
export function candidateTarget(candidate: ContactCandidate): ContactTarget {
  return candidate.kind === 'player'
    ? { kind: 'player', playerId: candidate.playerId, maskedEmail: candidate.maskedEmail }
    : { kind: 'email', email: candidate.email };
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
  /** Target the last code went to; a code only works for that target. */
  readonly codeSentTarget = signal<ContactTarget | null>(null);
  /** Address the last code went to, as the page may show it: typed, or masked for a chosen player. */
  readonly codeSentTo = computed(() => {
    const target = this.codeSentTarget();
    return target === null ? null : target.kind === 'player' ? target.maskedEmail : target.email;
  });
  /**
   * Chosen players the API refused as contact (409 `contact_player_unavailable`, polish S4): their card is no longer
   * offered, so the visitor falls back to another email.
   */
  readonly unavailableContactPlayers = signal<readonly string[]>([]);
  /** Seconds before another code can be requested. */
  readonly resendIn = signal(0);
  readonly codeErrorKey = signal<string | null>(null);

  readonly submitting = signal(false);
  readonly submitErrorKey = signal<string | null>(null);
  readonly result = signal<PublicRegistrationResult | null>(null);

  readonly slots = computed<PublicRegistrationSlot[]>(() =>
    [...(this.info()?.slots ?? [])].sort((a, b) => a.slotNumber - b.slotNumber));

  /** A tournament of the teams modality registers a team instead of the slot players (teams S2). */
  readonly isTeamTournament = computed(() => isPublicTeamTournament(this.tournament()));
  readonly teamSize = computed<TeamSize>(() => {
    const info = this.info();
    const min = Math.max(1, info?.teamMinMembers ?? 1);
    const max = info?.teamMaxMembers ?? null;
    return { min, max: max === null ? null : Math.max(min, max) };
  });

  /** The availability step shows unless the registration info turns it off explicitly (polish S5). */
  readonly availabilityRequested = computed(() => this.info()?.availabilityRequested !== false);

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

  /** Teams of the tournament's organization and sport matching `query`, from the public search (teams S2). */
  searchTeams(query: string): Promise<PublicTeamMatch[]> {
    return this.repository.searchTeams(this.slug, query);
  }

  /**
   * Pre-check of the team (teams S2, S3, S4): a circuit team not registered yet; or a new team with a name and a
   * member count within the tournament's limits, without the same chosen player, email or document twice.
   */
  validateTeam(team: TeamDraft | null): TeamPrecheck {
    if (team === null) return { valid: false, errors: ['registration.public.team.errors.missing'], memberErrors: {} };
    if (team.kind === 'existing') {
      const errors = team.team.alreadyRegistered ? ['registration.public.team.errors.team_already_registered'] : [];
      return { valid: errors.length === 0, errors, memberErrors: {} };
    }
    const errors: string[] = [];
    const name = team.name.trim();
    if (name === '') errors.push('registration.public.team.errors.nameRequired');
    if (name.length > TEAM_NAME_MAX) errors.push('registration.public.team.errors.nameTooLong');
    const { min, max } = this.teamSize();
    const count = team.members.length;
    if (count < min || (max !== null && count > max)) errors.push('registration.public.team.errors.team_size_out_of_range');

    const memberErrors: Record<number, string[]> = {};
    const seen = new Set<string>();
    for (const member of team.members) {
      const keys = memberKeys(member);
      if (keys.some(k => seen.has(k))) memberErrors[member.slotNumber] = ['registrations.errors.duplicate_player'];
      keys.forEach(k => seen.add(k));
    }
    return { valid: errors.length === 0 && Object.keys(memberErrors).length === 0, errors, memberErrors };
  }

  /**
   * Contacts a team offers (teams S2): its chosen members with a stored email (masked) and the typed member emails. A
   * circuit team lists no members publicly, so it offers none and the visitor types an address.
   */
  teamContactCandidates(team: TeamDraft | null): ContactCandidate[] {
    return team?.kind === 'new' ? this.contactCandidates(team.members) : [];
  }

  /**
   * Contacts to offer, in slot order (S8, polish S4): a chosen player with a stored email (`maskedEmail`, the full one
   * is never public) and the distinct emails typed for the participants. A player the API refused as contact is left
   * out.
   */
  contactCandidates(drafts: ParticipantDraft[]): ContactCandidate[] {
    const candidates: ContactCandidate[] = [];
    const refused = this.unavailableContactPlayers();
    for (const draft of [...drafts].sort((a, b) => a.slotNumber - b.slotNumber)) {
      if (draft.chosen) {
        const { id, maskedEmail, displayName } = draft.chosen;
        const value = `player:${id}`;
        if (!maskedEmail || refused.includes(id) || candidates.some(c => c.value === value)) continue;
        candidates.push({ kind: 'player', value, playerId: id, maskedEmail, name: displayName });
        continue;
      }
      const email = draft.email.trim().toLowerCase();
      if (email === '' || !isFilled(draft) || candidates.some(c => c.value === email)) continue;
      candidates.push({ kind: 'email', value: email, email, name: `${draft.firstName.trim()} ${draft.lastName.trim()}`.trim() });
    }
    return candidates;
  }

  /** Sends a code unless one is on its way or the resend wait still runs. */
  async requestCode(target: ContactTarget): Promise<void> {
    if (this.codeSending() || this.resendIn() > 0) return;
    this.codeSending.set(true);
    this.codeErrorKey.set(null);
    try {
      const sent = await this.repository.requestCode(this.slug, toCodeTarget(target));
      this.codeSentTarget.set(target);
      this.startCountdown(sent.resendAfterSeconds);
    } catch (error) {
      const key = errorKey(error);
      if (!this.handleClosing(key)) {
        this.refuseContactPlayer(key, target);
        this.codeErrorKey.set(key);
        if (key === PUBLIC_REGISTRATION_ERRORS.codeCooldown || key === PUBLIC_REGISTRATION_ERRORS.tooManyRequests) {
          this.startCountdown(CODE_RESEND_FALLBACK_SECONDS);
        }
      }
    } finally {
      this.codeSending.set(false);
    }
  }

  /**
   * Submits once: a second call while one is in flight, or with a failing pre-check, sends nothing. Availability
   * without windows travels as null (polish S5).
   */
  async submit(
    contact: ContactTarget,
    code: string,
    drafts: ParticipantDraft[],
    publicNameConsent: boolean,
    availability: ParticipantAvailability | null = null
  ): Promise<void> {
    if (this.submitting() || !this.validate(drafts).valid) return;
    await this.send({
      ...toSubmissionContact(contact),
      code,
      participants: drafts.filter(isFilled).map(toParticipant),
      publicNameConsent,
      availability: toSubmissionAvailability(availability)
    }, contact);
  }

  /**
   * Submits the team of a teams tournament once (teams S2): `team: { teamId }` for a circuit team, or
   * `team: { name, members }` for a new one, whose members travel as chosen ids or typed data; `participants` is empty.
   * The contact player, when chosen, is one of the members.
   */
  async submitTeam(
    contact: ContactTarget,
    code: string,
    team: TeamDraft | null,
    publicNameConsent: boolean,
    availability: ParticipantAvailability | null = null
  ): Promise<void> {
    if (this.submitting() || team === null || !this.validateTeam(team).valid) return;
    if (contact.kind === 'player' && !this.teamContactCandidates(team).some(c => c.value === `player:${contact.playerId}`)) return;
    await this.send({
      ...toSubmissionContact(contact),
      code,
      participants: [],
      team: toSubmissionTeam(team),
      publicNameConsent,
      availability: toSubmissionAvailability(availability)
    }, contact);
  }

  private async send(submission: PublicRegistrationSubmission, contact: ContactTarget): Promise<void> {
    this.submitting.set(true);
    this.submitErrorKey.set(null);
    try {
      const result = await this.repository.submit(this.slug, submission);
      this.stopCountdown();
      this.result.set(result);
    } catch (error) {
      const key = errorKey(error);
      if (!this.handleClosing(key)) {
        this.refuseContactPlayer(key, contact);
        this.submitErrorKey.set(key);
      }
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

  /** A chosen player without a usable email: stop offering it, and forget a code sent to it. */
  private refuseContactPlayer(key: string, target: ContactTarget): void {
    if (key !== PUBLIC_REGISTRATION_ERRORS.contactPlayerUnavailable || target.kind !== 'player') return;
    this.unavailableContactPlayers.update(ids => ids.includes(target.playerId) ? ids : [...ids, target.playerId]);
    const sent = this.codeSentTarget();
    if (sent && contactTargetKey(sent) === contactTargetKey(target)) this.codeSentTarget.set(null);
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

function toCodeTarget(target: ContactTarget): PublicRegistrationCodeTarget {
  return target.kind === 'player' ? { playerId: target.playerId } : { contactEmail: target.email };
}

function toSubmissionContact(target: ContactTarget): PublicRegistrationContact {
  return target.kind === 'player' ? { contactPlayerId: target.playerId } : { contactEmail: target.email };
}

/** Availability without windows travels as null (polish S5). */
function toSubmissionAvailability(availability: ParticipantAvailability | null): ParticipantAvailability | null {
  return availability && availability.windows.length > 0
    ? { kind: availability.kind, windows: sortAvailabilityWindows(availability.windows) }
    : null;
}

/** A circuit team travels as its id; a new one with its trimmed name and its members (teams S2). */
function toSubmissionTeam(team: TeamDraft): PublicRegistrationTeam {
  if (team.kind === 'existing') return { teamId: team.team.id };
  return {
    name: team.name.trim(),
    members: team.members.map(member => member.chosen ? { playerId: member.chosen.id } : toParticipant(member))
  };
}

/** Mirror of `registrations.duplicate_player`: the same chosen player, email or document twice. */
function memberKeys(draft: ParticipantDraft): string[] {
  return draft.chosen ? [`player:${draft.chosen.id}`]
    : [draft.email, draft.documentId].map(v => v.trim().toLowerCase()).filter(v => v !== '');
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
