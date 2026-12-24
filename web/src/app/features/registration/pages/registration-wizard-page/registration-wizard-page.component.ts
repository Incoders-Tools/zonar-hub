import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  OnInit,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  untracked
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  AbstractControl,
  FormArray,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators
} from '@angular/forms';
import { MatIcon } from '@angular/material/icon';
import { AsyncButtonComponent } from '../../../../shared/components/async-button/async-button.component';
import { OtpInputComponent } from '../../../../shared/components/otp-input/otp-input.component';
import { DateInputComponent } from '../../../../shared/components/date-input/date-input.component';
import { PhoneInputComponent } from '../../../../shared/components/phone-input/phone-input.component';
import { LoadingStateComponent } from '../../../../shared/components/loading-state/loading-state.component';
import { ErrorStateComponent } from '../../../../shared/components/error-state/error-state.component';
import { TutorialModalComponent } from '../../../../shared/components/tutorial-modal/tutorial-modal.component';
import { ZhOptionCard, ZhOptionCardsComponent, ZhOptionCardsValue } from '../../../../shared/components/zh-option-cards/zh-option-cards.component';
import { ZhSelectComponent, ZhSelectOption } from '../../../../shared/components/zh-select/zh-select.component';
import { NormalizeNameDirective } from '../../../../shared/directives/normalize-name.directive';
import { NormalizeLowercaseDirective } from '../../../../shared/directives/normalize-lowercase.directive';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { FormatDatePipe } from '../../../../shared/pipes/format-date.pipe';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PublicPlayerMatch, PublicRegistrationSlot, PublicTeamMatch, ParticipantAvailability } from '../../../../core/models';
import { publicTournamentPath } from '../../../../core/services/public-tournament-link.service';
import {
  PublicPlayerSearchComponent,
  PublicPlayerSearchFn,
  playerInitials
} from '../../components/public-player-search/public-player-search.component';
import {
  PublicTeamSearchComponent,
  PublicTeamSearchFn,
  teamMemberCountText
} from '../../components/public-team-search/public-team-search.component';
import {
  RegistrationHeroComponent,
  RegistrationLineupMember,
  RegistrationStep,
  RegistrationTeamSummary
} from '../../components/registration-hero/registration-hero.component';
import {
  RegistrationAvailabilityComponent,
  emptyAvailability
} from '../../components/registration-availability/registration-availability.component';
import { RegistrationDisputeNoticeComponent } from '../../components/registration-dispute-notice/registration-dispute-notice.component';
import {
  ContactTarget,
  ParticipantDraft,
  WizardFacadeService,
  candidateTarget,
  contactTargetKey
} from './wizard-facade.service';
import { TeamMode, TeamStepState, teamCounterText } from './team-step.state';

/** Field limits of the API player contract (`PlayerBody`) and the contact email. */
const NAME_MAX = 100;
const SHORT_FIELD_MAX = 40;
const CLUB_MAX = 120;
const EMAIL_MAX = 200;

/** Typed fields of a slot; the chosen player lives in `SlotEntry`. */
type TypedFields = Omit<ParticipantDraft, 'slotNumber' | 'chosen'>;
type SlotForm = FormGroup<{ [K in keyof TypedFields]: FormControl<string> }>;

/** The wizard steps; availability shows when the registration info asks for it (polish S5). */
export type WizardStep = 'participants' | 'availability' | 'verification' | 'result';

const STEP_LABELS: Record<WizardStep, string> = {
  participants: 'registration.step.participants',
  availability: 'registration.step.availability',
  verification: 'registration.step.verification',
  result: 'registration.step.confirmation'
};

/** A teams tournament names its first step after the team (teams S2). */
const TEAM_STEP_LABEL = 'registration.step.team';

/** Up to this many gender or category choices show as large cards; more use the shared select. */
export const CARD_CHOICE_LIMIT = 4;

/** Contact email card that reveals the email input (S8). */
export const OTHER_CONTACT_EMAIL = '__other__';

/** How a slot is being filled: searching the circuit, a chosen circuit player, or typed by hand (S2). */
export type SlotMode = 'search' | 'selected' | 'manual';

interface SlotEntry {
  mode: SlotMode;
  chosen: PublicPlayerMatch | null;
}

interface SlotChoices {
  genders: ZhOptionCard[];
  categories: ZhOptionCard[];
  /** Few choices show as cards; more as the shared select. */
  genderAsCards: boolean;
  categoryAsCards: boolean;
}

/** An optional slot is either left empty or has both names. */
const namesTogether: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const first = (group.get('firstName')?.value ?? '').trim();
  const last = (group.get('lastName')?.value ?? '').trim();
  return (first === '') === (last === '') ? null : { namesTogether: true };
};

/**
 * Public registration wizard of a tournament addressed by its share slug (`/tournaments/:slug/register`): per slot a
 * circuit player from the search or one typed by hand (registration-experience S2), the emailed code and the public
 * name consent, then the result. Anonymous; it reads only the public API.
 */
@Component({
  selector: 'app-registration-wizard-page',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatIcon,
    AsyncButtonComponent,
    OtpInputComponent,
    DateInputComponent,
    PhoneInputComponent,
    LoadingStateComponent,
    ErrorStateComponent,
    TutorialModalComponent,
    ZhOptionCardsComponent,
    ZhSelectComponent,
    RegistrationHeroComponent,
    RegistrationAvailabilityComponent,
    RegistrationDisputeNoticeComponent,
    PublicPlayerSearchComponent,
    PublicTeamSearchComponent,
    NormalizeNameDirective,
    NormalizeLowercaseDirective,
    TranslatePipe,
    FormatDatePipe
  ],
  providers: [WizardFacadeService],
  templateUrl: './registration-wizard-page.component.html',
  styleUrl: './registration-wizard-page.component.scss'
})
export class RegistrationWizardPageComponent implements OnInit {
  readonly facade = inject(WizardFacadeService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly i18n = inject(I18nService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly today = new Date().toISOString().split('T')[0];
  readonly slug = signal('');
  readonly tournamentPath = computed(() => publicTournamentPath(this.slug()));
  readonly confirmedPairsPath = computed(() => `${this.tournamentPath()}/confirmed-pairs`);
  readonly currentStep = signal<WizardStep>('participants');
  /** The steps of this tournament in order; the result counts as the last one. */
  readonly stepIds = computed<WizardStep[]>(() => this.facade.availabilityRequested()
    ? ['participants', 'availability', 'verification', 'result']
    : ['participants', 'verification', 'result']);
  /** When the pair, player or team can or cannot play; no windows sends no availability (polish S5). */
  readonly availability = signal<ParticipantAvailability>(emptyAvailability());
  readonly showTutorial = signal(false);
  /** The search the player boxes use, bound to this tournament. */
  readonly searchPlayers: PublicPlayerSearchFn = query => this.facade.searchPlayers(query);
  readonly searchTeams: PublicTeamSearchFn = query => this.facade.searchTeams(query);

  /** The "Equipo" step of a teams tournament (teams S2): a circuit team, or a new one with its members. */
  readonly team = new TeamStepState(() => this.facade.teamSize());
  readonly teamModeOptions = computed<ZhOptionCard[]>(() => [
    {
      value: 'search',
      label: this.i18n.translate('registration.public.team.modeSearch'),
      description: this.i18n.translate('registration.public.team.modeSearchHint'),
      icon: 'travel_explore',
      iconSource: 'material'
    },
    {
      value: 'create',
      label: this.i18n.translate('registration.public.team.modeCreate'),
      description: this.i18n.translate('registration.public.team.modeCreateHint'),
      icon: 'group_add',
      iconSource: 'material'
    }
  ]);
  readonly teamPrecheck = computed(() => this.facade.validateTeam(this.team.draft()));
  readonly teamCounterText = computed(() =>
    teamCounterText(this.team.members().length, this.facade.teamSize(), key => this.i18n.translate(key)));
  /** Gender and category choices of a typed member: every player gender and category. */
  readonly memberGenderOptions = computed<ZhSelectOption[]>(() =>
    this.facade.playerGenders().map(g => ({ value: g.id, label: g.name })));
  readonly memberCategoryOptions = computed<ZhSelectOption[]>(() =>
    this.facade.categories().map(c => ({ value: c.id, label: c.name })));
  /** The team summary of the hero: the chosen or typed name and its member count; null outside a teams tournament. */
  readonly teamSummary = computed<RegistrationTeamSummary | null>(() => {
    if (!this.facade.isTeamTournament()) return null;
    const draft = this.team.draft();
    if (draft?.kind === 'existing') {
      return { name: draft.team.name, memberCountText: this.memberCountText(draft.team) };
    }
    if (draft?.kind === 'new') return { name: draft.name.trim(), memberCountText: this.teamCounterText() };
    return { name: '', memberCountText: null };
  });

  readonly participants = new FormArray<SlotForm>([]);
  /** Typed values and interaction state of the slot forms, refreshed on every form event. */
  private readonly typed = signal<TypedFields[]>([]);
  private readonly changedSlots = signal<boolean[]>([]);
  private readonly typedValid = signal<boolean[]>([]);
  readonly entries = signal<Record<number, SlotEntry>>({});
  /** A "Siguiente" press with something left to fix: from then on every problem shows (S5). */
  readonly attempted = signal(false);

  /**
   * What each slot sends: the chosen player, the typed data while "Cargar manualmente" is open, or nothing while the
   * slot is still in the search (typed data stays in the form for a later return, but is not sent).
   */
  readonly drafts = computed<ParticipantDraft[]>(() => {
    const typed = this.typed();
    return this.facade.slots().map((slot, i) => {
      const mode = this.mode(slot.slotNumber);
      const chosen = mode === 'selected' ? this.chosen(slot.slotNumber) : null;
      const values = mode === 'manual' ? typed[i] ?? emptyTyped() : emptyTyped();
      return { slotNumber: slot.slotNumber, chosen, ...values };
    });
  });

  readonly contactEmail = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.email, Validators.maxLength(EMAIL_MAX)]
  });
  private readonly email = signal('');
  private readonly emailValid = signal(false);
  /**
   * Chosen contact card: a participant email, a chosen player (`player:<id>`), `OTHER_CONTACT_EMAIL`, or `''` before
   * any choice.
   */
  readonly contactChoice = signal('');
  /** Address typed under "use another email", kept while a participant card is chosen. */
  private otherEmail = '';
  readonly contactCandidates = computed(() => this.facade.isTeamTournament()
    ? this.facade.teamContactCandidates(this.team.draft())
    : this.facade.contactCandidates(this.drafts()));
  /** A chosen player's card names the player and shows the masked email only; the API resolves the address (L3). */
  readonly contactOptions = computed<ZhOptionCard[]>(() => [
    ...this.contactCandidates().map((c): ZhOptionCard => c.kind === 'player'
      ? {
        value: c.value,
        label: this.i18n.translate('registration.public.contactEmailPlayer').replace('{name}', c.name),
        description: c.maskedEmail,
        icon: 'verified_user',
        iconSource: 'material'
      }
      : { value: c.value, label: c.email, description: c.name, icon: 'person', iconSource: 'material' }),
    {
      value: OTHER_CONTACT_EMAIL,
      label: this.i18n.translate('registration.public.contactEmailOther'),
      description: this.i18n.translate('registration.public.contactEmailOtherHint'),
      icon: 'alternate_email',
      iconSource: 'material'
    }
  ]);
  /** The email input shows when no participant email exists or the visitor chose another one. */
  readonly showContactInput = computed(() =>
    this.contactCandidates().length === 0 || this.contactChoice() === OTHER_CONTACT_EMAIL);
  /** Where the code goes: the chosen player's stored email, or the typed or chosen address once it is valid. */
  readonly contactTarget = computed<ContactTarget | null>(() => {
    const candidate = this.contactCandidates().find(c => c.value === this.contactChoice());
    if (candidate?.kind === 'player') return candidateTarget(candidate);
    return this.emailValid() ? { kind: 'email', email: this.email() } : null;
  });

  /** Gender and category choices per slot number, limited to what the slot admits (S1, results polish S4/S7). */
  readonly slotChoices = computed(() => new Map<number, SlotChoices>(
    this.facade.slots().map(slot => {
      const genders = this.facade.genderOptions(slot).map(g => ({ value: g.id, label: g.name }));
      const categories = this.facade.categoryOptions(slot).map(c => ({ value: c.id, label: c.name }));
      return [slot.slotNumber, {
        genders,
        categories,
        genderAsCards: genders.length > 0 && genders.length <= CARD_CHOICE_LIMIT,
        categoryAsCards: categories.length > 0 && categories.length <= CARD_CHOICE_LIMIT
      }];
    })));
  readonly consent = new FormControl(false, { nonNullable: true });
  readonly code = signal('');

  /** The steps in order; on the result every step is done. */
  readonly steps = computed<RegistrationStep[]>(() => {
    const ids = this.stepIds();
    const current = ids.indexOf(this.currentStep());
    const done = this.currentStep() === 'result';
    const team = this.facade.isTeamTournament();
    return ids.map((id, index) => ({
      labelKey: team && id === 'participants' ? TEAM_STEP_LABEL : STEP_LABELS[id],
      state: index < current || done ? 'done' : index === current ? 'current' : 'upcoming'
    }));
  });
  readonly stepText = computed(() => this.i18n.translate('registration.public.steps.current')
    .replace('{current}', String(this.stepIds().indexOf(this.currentStep()) + 1))
    .replace('{total}', String(this.stepIds().length)));

  /** Live pre-check of the participants against the slot rules (D3, L8); the server decides. */
  readonly precheck = computed(() => this.facade.validate(this.drafts()));
  /** Every slot complete: a chosen player, valid typed data, or an optional slot left empty. */
  private readonly slotsComplete = computed(() => this.facade.slots().every((slot, i) => {
    switch (this.mode(slot.slotNumber)) {
      case 'selected': return true;
      case 'manual': return this.typedValid()[i] ?? false;
      default: return !slot.required;
    }
  }));
  readonly canContinue = computed(() => this.facade.isTeamTournament()
    ? this.teamPrecheck().valid
    : this.slotsComplete() && this.precheck().valid);
  readonly canSendCode = computed(() =>
    this.contactTarget() !== null && this.facade.resendIn() === 0 && !this.facade.codeSending() && !this.facade.submitting());
  /** The code only works for the target it was sent to. */
  readonly codeMatchesEmail = computed(() => {
    const sent = this.facade.codeSentTarget();
    const target = this.contactTarget();
    return sent !== null && target !== null && contactTargetKey(sent) === contactTargetKey(target);
  });
  readonly canSubmit = computed(() =>
    this.canContinue() && this.contactTarget() !== null && this.codeMatchesEmail() && /^\d{6}$/.test(this.code())
    && !this.facade.submitting());

  /** Who is being registered, as filled so far: the chosen or typed name of each slot. */
  readonly lineup = computed<RegistrationLineupMember[]>(() => this.facade.slots().map(slot => {
    const draft = this.drafts().find(d => d.slotNumber === slot.slotNumber);
    const name = draft?.chosen?.displayName
      ?? `${draft?.firstName.trim() ?? ''} ${draft?.lastName.trim() ?? ''}`.trim();
    return { slotNumber: slot.slotNumber, label: this.slotLabel(slot), name };
  }));

  readonly placesLeftText = computed(() => {
    const placesLeft = this.facade.info()?.capacity.placesLeft;
    return placesLeft == null ? null : this.i18n.translate('registration.public.placesLeft').replace('{count}', String(placesLeft));
  });
  readonly codeSentText = computed(() =>
    this.i18n.translate('registration.public.codeSentTo').replace('{email}', this.facade.codeSentTo() ?? ''));
  readonly resendInText = computed(() =>
    this.i18n.translate('registration.public.resendIn').replace('{seconds}', String(this.facade.resendIn())));
  readonly paymentText = computed(() => {
    const payment = this.facade.result()?.payment;
    if (!payment || payment.status === 'notRequired' || payment.amount === null) {
      return this.i18n.translate('registration.public.result.paymentNotRequired');
    }
    return this.i18n.translate('registration.public.result.paymentPending').replace('{amount}', this.formatAmount(payment.amount));
  });
  readonly feeText = computed(() => {
    const fee = this.facade.info()?.fee;
    return fee?.required && fee.amountPerPair != null ? this.formatAmount(fee.amountPerPair) : null;
  });

  constructor() {
    // Defaults need the slots, the catalogs and the tournament at once; whenever they change, fill what is untouched.
    effect(() => {
      this.slotChoices();
      untracked(() => this.applyDefaults());
    });
  }

  ngOnInit(): void {
    this.slug.set(this.route.snapshot.paramMap.get('slug') ?? '');
    this.contactEmail.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.syncEmail());
    // `events` also reports touched changes, so a blur alone counts as interaction (S5).
    this.participants.events.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.syncParticipants());
    void this.load();
  }

  async load(): Promise<void> {
    await this.facade.load(this.slug());
    if (this.facade.state() === 'ready') this.buildParticipantForms();
  }

  slotForm(index: number): SlotForm {
    return this.participants.at(index);
  }

  slotLabel(slot: PublicRegistrationSlot): string {
    return slot.label || `${this.i18n.translate('registration.public.slot')} ${slot.slotNumber}`;
  }

  mode(slotNumber: number): SlotMode {
    return this.entries()[slotNumber]?.mode ?? 'search';
  }

  chosen(slotNumber: number): PublicPlayerMatch | null {
    return this.entries()[slotNumber]?.chosen ?? null;
  }

  /** Players chosen in the other slots, which the search lists but does not let pick again. */
  excludedFor(slotNumber: number): string[] {
    return Object.entries(this.entries())
      .filter(([n, e]) => Number(n) !== slotNumber && e.mode === 'selected' && e.chosen)
      .map(([, e]) => e.chosen!.id);
  }

  initials(name: string): string {
    return playerInitials(name);
  }

  /** Problems of a slot show once the visitor changed something in it, chose a player or pressed "Siguiente" (S5). */
  showSlotProblems(index: number, slotNumber: number): boolean {
    return this.attempted() || (this.changedSlots()[index] ?? false) || this.mode(slotNumber) === 'selected';
  }

  /**
   * A field error shows once the visitor changed the field or pressed "Siguiente"; a format error also after leaving
   * the field. A required field left without typing stays quiet, since the page itself moves the focus into it (S5).
   */
  fieldError(index: number, field: keyof TypedFields, error: string): boolean {
    const control = this.slotForm(index)?.controls[field];
    if (!control?.hasError(error)) return false;
    return control.dirty || this.attempted() || (error !== 'required' && control.touched);
  }

  slotErrors(index: number, slotNumber: number): string[] {
    return this.showSlotProblems(index, slotNumber) ? this.precheck().slotErrors[slotNumber] ?? [] : [];
  }

  /** A required slot still in the search with nobody chosen, after a "Siguiente" press. */
  missingPlayer(slot: PublicRegistrationSlot): boolean {
    return this.attempted() && slot.required && this.mode(slot.slotNumber) === 'search';
  }

  /** The slot has something to fix that is shown now; the first such slot takes the focus after "Siguiente". */
  slotInvalid(index: number, slot: PublicRegistrationSlot): boolean {
    if (this.missingPlayer(slot) || this.slotErrors(index, slot.slotNumber).length > 0) return true;
    return this.attempted() && this.mode(slot.slotNumber) === 'manual' && !(this.typedValid()[index] ?? false);
  }

  /** An unspecified-gender player in a female or male slot: the organizer reviews the registration. */
  needsGenderReview(slotNumber: number): boolean {
    return this.precheck().genderReviewSlots.includes(slotNumber);
  }

  choosePlayer(slotNumber: number, player: PublicPlayerMatch): void {
    this.setEntry(slotNumber, { mode: 'selected', chosen: player });
    this.focusLater(`[data-slot="${slotNumber}"] .rw-chosen__change`);
  }

  /** Back to the search; the typed data stays for a later "Cargar manualmente". */
  changePlayer(slotNumber: number): void {
    this.setEntry(slotNumber, { mode: 'search', chosen: null });
    this.focusLater(`#slot-${slotNumber}-search`);
  }

  enterManually(slotNumber: number): void {
    this.setEntry(slotNumber, { mode: 'manual', chosen: null });
    this.focusLater(`#slot-${slotNumber}-firstName`);
  }

  backToSearch(slotNumber: number): void {
    this.setEntry(slotNumber, { mode: 'search', chosen: null });
    this.focusLater(`#slot-${slotNumber}-search`);
  }

  chooseContact(value: ZhOptionCardsValue): void {
    const choice = typeof value === 'string' ? value : '';
    if (choice === '' || choice === this.contactChoice()) return;
    this.selectContact(choice);
  }

  /** Translated requirements of a slot: gender, category with its tolerance, and age limits. */
  slotRules(slot: PublicRegistrationSlot): string[] {
    const t = (key: string) => this.i18n.translate(key);
    const rules: string[] = [];
    if (slot.genderId) {
      const name = this.facade.genders().find(g => g.id === slot.genderId)?.name ?? '';
      rules.push(t('registration.public.rules.gender').replace('{name}', name));
    }
    if (slot.categoryId) {
      const name = this.facade.categories().find(c => c.id === slot.categoryId)?.name ?? '';
      rules.push(t('registration.public.rules.category').replace('{name}', name)
        .replace('{tolerance}', String(this.facade.info()?.categoryTolerance ?? 0)));
    }
    const min = slot.minAge === null ? '' : String(slot.minAge);
    const max = slot.maxAge === null ? '' : String(slot.maxAge);
    if (min && max) rules.push(t('registration.public.rules.ageBetween').replace('{min}', min).replace('{max}', max));
    else if (min) rules.push(t('registration.public.rules.ageFrom').replace('{min}', min));
    else if (max) rules.push(t('registration.public.rules.ageTo').replace('{max}', max));
    return rules.length > 0 ? rules : [t('registration.public.rules.none')];
  }

  /**
   * From the participants: continues when everything is ready; otherwise shows every problem and moves the focus to
   * the first one (S5).
   */
  next(): void {
    if (!this.canContinue()) {
      this.attempted.set(true);
      this.participants.markAllAsTouched();
      this.team.name.markAsTouched();
      this.focusLater(this.facade.isTeamTournament() ? '.rw-team .rw-player--invalid' : '.rw-player--invalid');
      return;
    }
    this.goTo(this.facade.availabilityRequested() ? 'availability' : 'verification');
  }

  /** From the availability step, with or without windows: it is optional (polish S5). */
  continueFromAvailability(): void {
    this.goTo('verification');
  }

  /** One step back; nothing moves while the submission is in flight. */
  back(): void {
    if (this.facade.submitting()) return;
    const ids = this.stepIds();
    const previous = ids[ids.indexOf(this.currentStep()) - 1];
    if (previous) this.goTo(previous);
  }

  async sendCode(): Promise<void> {
    const target = this.contactTarget();
    if (!this.canSendCode() || !target) return;
    await this.facade.requestCode(target);
    this.fallBackFromRefusedPlayer();
  }

  async submit(): Promise<void> {
    const target = this.contactTarget();
    if (!this.canSubmit() || !target) return;
    const availability = this.facade.availabilityRequested() ? this.availability() : null;
    if (this.facade.isTeamTournament()) {
      await this.facade.submitTeam(target, this.code(), this.team.draft(), this.consent.value, availability);
    } else {
      await this.facade.submit(target, this.code(), this.drafts(), this.consent.value, availability);
    }
    if (this.facade.result()) {
      this.goTo('result');
    } else {
      this.fallBackFromRefusedPlayer();
    }
  }

  // ---- Team step (teams S2) ----

  chooseTeamMode(value: ZhOptionCardsValue): void {
    const mode = typeof value === 'string' ? value : '';
    if (mode === 'create' && this.team.mode() !== 'create') {
      this.team.createTeam();
      this.focusLater('#team-name');
    } else if (mode === 'search' && this.team.mode() === 'create') {
      this.team.searchTeam();
      this.focusLater('#team-search');
    }
  }

  /** The team mode cards: "search" covers the search and the chosen team. */
  teamModeValue(mode: TeamMode): string {
    return mode === 'create' ? 'create' : 'search';
  }

  chooseTeam(team: PublicTeamMatch): void {
    this.team.chooseTeam(team);
    this.focusLater('.rw-team .rw-chosen__change');
  }

  changeTeam(): void {
    this.team.searchTeam();
    this.focusLater('#team-search');
  }

  /** "Crear equipo nuevo" from the empty team search. */
  createTeam(): void {
    this.team.createTeam();
    this.focusLater('#team-name');
  }

  addMember(player: PublicPlayerMatch): void {
    this.team.addChosen(player);
    this.focusLater(this.team.full() ? '.rw-team__counter' : '#team-member-search');
  }

  openMemberManual(): void {
    this.team.openManual();
    this.focusLater('#team-member-firstName');
  }

  closeMemberManual(): void {
    this.team.closeManual();
    this.focusLater('#team-member-search');
  }

  addTypedMember(): void {
    if (this.team.addTyped()) {
      this.focusLater(this.team.full() ? '.rw-team__counter' : '#team-member-search');
    } else {
      this.focusLater('.rw-team__adder [aria-invalid="true"]');
    }
  }

  removeMember(slotNumber: number): void {
    this.team.removeMember(slotNumber);
    this.focusLater(this.team.adder() === 'manual' ? '#team-member-firstName' : '#team-member-search');
  }

  memberName(member: ParticipantDraft): string {
    return member.chosen?.displayName ?? `${member.firstName.trim()} ${member.lastName.trim()}`.trim();
  }

  memberCountText(team: PublicTeamMatch): string {
    return teamMemberCountText(team.memberCount, key => this.i18n.translate(key));
  }

  /** Team problems show after a "Siguiente" press, or once the new team's name was touched. */
  teamErrors(): string[] {
    const errors = this.teamPrecheck().errors;
    if (this.attempted()) return errors;
    return this.team.name.touched ? errors.filter(e => e.startsWith('registration.public.team.errors.name')) : [];
  }

  memberErrors(slotNumber: number): string[] {
    return this.teamPrecheck().memberErrors[slotNumber] ?? [];
  }

  private goTo(step: WizardStep): void {
    if (step === 'verification') this.syncContactChoice();
    this.currentStep.set(step);
    this.focusLater(`#rw-${step}-title`);
  }

  /** Chooses a contact card and puts its address, or the address typed under "another email", in the input. */
  private selectContact(choice: string): void {
    if (this.contactChoice() === OTHER_CONTACT_EMAIL) this.otherEmail = this.contactEmail.value;
    this.contactChoice.set(choice);
    const candidate = this.contactCandidates().find(c => c.value === choice);
    this.contactEmail.setValue(choice === OTHER_CONTACT_EMAIL ? this.otherEmail : candidate?.kind === 'email' ? candidate.email : '');
  }

  /**
   * The API refused the chosen player as contact (409 `contact_player_unavailable`, polish S4): its card is gone, so
   * the visitor continues with "another email", with the focus in the input.
   */
  private fallBackFromRefusedPlayer(): void {
    const choice = this.contactChoice();
    if (!choice.startsWith('player:') || this.contactCandidates().some(c => c.value === choice)) return;
    this.selectContact(OTHER_CONTACT_EMAIL);
    this.focusLater('#contact-email');
  }

  private setEntry(slotNumber: number, entry: SlotEntry): void {
    this.entries.update(entries => ({ ...entries, [slotNumber]: entry }));
  }

  private buildParticipantForms(): void {
    this.participants.clear({ emitEvent: false });
    for (const slot of this.facade.slots()) {
      const names = slot.required ? [Validators.required, Validators.maxLength(NAME_MAX)] : [Validators.maxLength(NAME_MAX)];
      const text = (validators: ValidatorFn[] = []) => new FormControl('', { nonNullable: true, validators });
      this.participants.push(new FormGroup({
        firstName: text(names),
        lastName: text(names),
        email: text([Validators.email, Validators.maxLength(EMAIL_MAX)]),
        phone: text([Validators.maxLength(SHORT_FIELD_MAX)]),
        documentId: text([Validators.maxLength(SHORT_FIELD_MAX)]),
        birthDate: text(),
        genderId: text(),
        categoryId: text(),
        club: text([Validators.maxLength(CLUB_MAX)])
      }, { validators: slot.required ? [] : [namesTogether] }), { emitEvent: false });
    }
    this.entries.set({});
    this.attempted.set(false);
    this.applyDefaults();
    this.syncParticipants();
  }

  /**
   * Starting gender and category of each slot (S1): the slot rule, else the tournament's own value. Only a field the
   * visitor has not touched and that is still empty is filled, so a later catalog or info change never overwrites a
   * choice. Before, the values were written once while building the forms; a form built before the catalogs or the
   * tournament were known stayed on "Seleccionar …".
   */
  private applyDefaults(): void {
    const slots = this.facade.slots();
    if (this.participants.length !== slots.length) return;
    slots.forEach((slot, i) => {
      const defaults = this.facade.slotDefaults(slot);
      const controls = this.slotForm(i).controls;
      for (const field of ['genderId', 'categoryId'] as const) {
        const control = controls[field];
        if (defaults[field] && control.pristine && control.value === '') control.setValue(defaults[field], { emitEvent: false });
      }
    });
    this.syncParticipants();
  }

  private syncParticipants(): void {
    const groups = this.participants.controls;
    this.typed.set(this.participants.getRawValue());
    this.changedSlots.set(groups.map(g => g.dirty));
    this.typedValid.set(groups.map(g => g.valid));
  }

  /**
   * Keeps the contact choice valid for the participants as chosen and typed now: a contact card that is still there
   * or "another email" stays; otherwise the first card is proposed (S8, polish S4).
   */
  private syncContactChoice(): void {
    const candidates = this.contactCandidates();
    const choice = this.contactChoice();
    if (choice === OTHER_CONTACT_EMAIL || candidates.some(c => c.value === choice)) return;
    if (candidates.length === 0) {
      this.contactChoice.set('');
      return;
    }
    this.selectContact(candidates[0].value);
  }

  private syncEmail(): void {
    this.email.set(this.contactEmail.value.trim());
    this.emailValid.set(this.contactEmail.valid);
  }

  /** Moves the focus after the next render, to the element or to its first focusable child. */
  private focusLater(selector: string): void {
    afterNextRender(() => {
      const target = this.host.nativeElement.querySelector<HTMLElement>(selector);
      if (!target) return;
      const focusable = target.matches('input, button, select, textarea, [tabindex]') ? target
        : target.querySelector<HTMLElement>('input:not([disabled]), button:not([disabled]), select, textarea, [tabindex]');
      (focusable ?? target).focus();
    }, { injector: this.injector });
  }

  private formatAmount(amount: number): string {
    return new Intl.NumberFormat(this.i18n.locale(), { maximumFractionDigits: 2 }).format(amount);
  }
}

function emptyTyped(): TypedFields {
  return { firstName: '', lastName: '', email: '', phone: '', documentId: '', birthDate: '', genderId: '', categoryId: '', club: '' };
}
