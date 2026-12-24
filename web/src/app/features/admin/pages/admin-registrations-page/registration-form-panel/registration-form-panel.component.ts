import { Component, inject, input, output, signal, computed, OnInit, DestroyRef } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule, FormGroup, FormControl, Validators } from '@angular/forms';
import { merge } from 'rxjs';
import { TranslatePipe } from '../../../../../shared/pipes/translate.pipe';
import { FormShellComponent } from '../../../../../shared/components/form-shell/form-shell.component';
import { AsyncButtonComponent } from '../../../../../shared/components/async-button/async-button.component';
import { ZhFormActionsComponent } from '../../../../../shared/components/zh-form-actions/zh-form-actions.component';
import { CollapsibleSectionComponent } from '../../../../../shared/components/collapsible-section/collapsible-section.component';
import { ParticipantSearchComponent } from '../../../../../shared/components/participant-search/participant-search.component';
import { ZhSwitchComponent } from '../../../../../shared/components/zh-switch/zh-switch.component';
import { AvailabilityEditorComponent } from '../../../../../shared/components/availability-editor/availability-editor.component';
import { ParticipantAvailability } from '../../../../../core/models/registration-availability.model';
import { FormatDatePipe } from '../../../../../shared/pipes/format-date.pipe';
import { RegistrationStrategyService } from '../../../../../core/services/registration-strategy.service';
import { EligibilityValidationService, TournamentEligibilityRules } from '../../../../../core/services/eligibility-validation.service';
import { ApiEligibilityProfileRepository } from '../../../../../core/repositories/api/api-eligibility-profile.repository';
import { ApiTournamentAdminRepository } from '../../../../../core/repositories/api/api-tournament-admin.repository';
import { ApiCategoryRepository } from '../../../../../core/repositories/api/api-category.repository';
import { ApiGenderRepository } from '../../../../../core/repositories/api/api-gender.repository';
import { RegistrationFacadeService } from '../registration-facade.service';
import { tournamentComplexIds } from '../../../../../core/services/tournament-display-names.service';
import {
  RegistrationCapacity,
  TournamentRegistration,
  TournamentRegistrationCreate,
  isRegistrationCapacityFull,
  registrationUnitOf
} from '../../../../../core/models/tournament-registration.model';
import { Team, teamSizeFits } from '../../../../../core/models/team.model';
import { StatusBadgeComponent } from '../../../../../shared/components/status-badge/status-badge.component';
import { TranslatePluralPipe } from '../../../../../shared/pipes/translate-plural.pipe';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { Tournament } from '../../../../../core/models/tournament.model';
import { TournamentEligibilityProfile, TournamentEligibilitySlot } from '../../../../../core/models/tournament-admin.model';
import { Category, Gender } from '../../../../../core/models/catalog.model';
import { Player } from '../../../../../core/models/player.model';
import { SportParticipantConfig, ParticipantValidationResult } from '../../../../../core/models/sport-config.model';

/** Registrations that still hold their players: a player may be in one of them per tournament (D1). */
const ACTIVE_STATUSES = new Set(['pending', 'confirmed', 'waitlisted']);

const NOTES_MAX_LENGTH = 2000;

/** Teams are searched after this many characters. */
export const TEAM_SEARCH_MIN_LENGTH = 2;

/** Wait after the last keystroke before the teams API is asked. */
const TEAM_SEARCH_DEBOUNCE_MS = 250;

/**
 * Why a team cannot register in the tournament, the client mirror of the contract refusals: it already holds a place
 * (`team_already_registered`), it is inactive, its member count is outside the tournament's range
 * (`team_size_out_of_range`) or a member already plays in another registration (`member_already_registered`).
 */
export type TeamRegistrationState = 'available' | 'alreadyRegistered' | 'inactive' | 'sizeOutOfRange' | 'memberAlreadyRegistered';

export interface TeamOption {
  team: Team;
  state: TeamRegistrationState;
}

/**
 * Admin create of a tournament registration from organization players (S3, S4). The slots and their rules are the
 * client mirror of D3: the tournament's active eligibility profile, else its own modality, gender and category (L8),
 * with the `mixed` gender admitting anyone. The API checks the same rules again and decides `pending` or `waitlisted`.
 */
@Component({
  selector: 'app-registration-form-panel',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    TranslatePipe,
    FormShellComponent,
    AsyncButtonComponent,
    ZhFormActionsComponent,
    CollapsibleSectionComponent,
    ParticipantSearchComponent,
    ZhSwitchComponent,
    AvailabilityEditorComponent,
    FormatDatePipe,
    StatusBadgeComponent,
    TranslatePluralPipe
  ],
  templateUrl: './registration-form-panel.component.html',
  styleUrl: './registration-form-panel.component.scss'
})
export class RegistrationFormPanelComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);
  private readonly strategyService = inject(RegistrationStrategyService);
  private readonly eligibilityService = inject(EligibilityValidationService);
  private readonly eligibilityRepo = inject(ApiEligibilityProfileRepository);
  private readonly tournamentRepo = inject(ApiTournamentAdminRepository);
  private readonly categoryRepo = inject(ApiCategoryRepository);
  private readonly genderRepo = inject(ApiGenderRepository);
  private readonly facade = inject(RegistrationFacadeService);
  private readonly i18n = inject(I18nService);

  // Inputs
  readonly tournament = input.required<Tournament>();
  readonly capacity = input<RegistrationCapacity | null>(null);
  /** Registrations of the tournament, to mark players that already hold a place. */
  readonly registrations = input<TournamentRegistration[]>([]);
  readonly saving = input(false);

  // Outputs
  readonly saved = output<void>();
  readonly cancelled = output<void>();

  readonly notesMaxLength = NOTES_MAX_LENGTH;

  readonly form = new FormGroup({
    status: new FormControl<'pending' | 'confirmed'>('pending', { nonNullable: true }),
    contactEmail: new FormControl('', { nonNullable: true, validators: [Validators.email] }),
    notes: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(NOTES_MAX_LENGTH)] }),
    publicNameConsent: new FormControl(false, { nonNullable: true }),
    /** When the participants can or cannot play (S5); the editor validates it against the tournament dates. */
    availability: new FormControl<ParticipantAvailability | null>(null)
  });

  // State
  readonly config = signal<SportParticipantConfig | null>(null);
  readonly eligibilityProfile = signal<TournamentEligibilityProfile | null>(null);
  readonly slots = signal<TournamentEligibilitySlot[]>([]);
  readonly participants = signal<Map<number, Player>>(new Map());
  readonly categories = signal<Category[]>([]);
  readonly genders = signal<Gender[]>([]);
  readonly validationErrors = signal<ParticipantValidationResult[]>([]);
  readonly submitted = signal(false);
  readonly loadingTournament = signal(true);
  /** Translation key when the rules of the tournament could not be read. */
  readonly loadError = signal<string | null>(null);
  readonly formValid = signal(true);
  readonly status = signal<'pending' | 'confirmed'>('pending');

  /** The tournament's own rules, used without an active eligibility profile (D3, L8). */
  readonly tournamentRules = computed<TournamentEligibilityRules>(() => {
    const t = this.tournament();
    return { modalityKey: t.modalityKey, genderId: t.genderId, categoryId: t.categoryId };
  });

  readonly capacityFull = computed(() => isRegistrationCapacityFull(this.capacity()));

  // ---- Teams tournaments (teams S1, S3, S4) ----

  /** A teams tournament registers one team instead of players in slots. */
  readonly isTeamTournament = computed(() => registrationUnitOf(this.tournament()) === 'team');
  readonly teamSearchMinLength = TEAM_SEARCH_MIN_LENGTH;
  readonly teamSearchTerm = signal('');
  readonly teamResults = signal<Team[]>([]);
  readonly teamSearching = signal(false);
  readonly teamSearchFailed = signal(false);
  readonly selectedTeam = signal<Team | null>(null);
  private teamSearchTimer: ReturnType<typeof setTimeout> | null = null;
  private teamSearchRequestId = 0;

  /** Teams that already hold a place in this tournament. */
  readonly registeredTeamIds = computed(() => new Set(
    this.registrations()
      .filter(r => ACTIVE_STATUSES.has(r.status) && !!r.team)
      .map(r => r.team!.id)));

  readonly teamOptions = computed<TeamOption[]>(() => this.teamResults().map(team => ({ team, state: this.teamState(team) })));

  readonly teamSearchActive = computed(() => this.teamSearchTerm().trim().length >= TEAM_SEARCH_MIN_LENGTH);
  readonly teamNoResults = computed(() =>
    this.teamSearchActive() && !this.teamSearching() && !this.teamSearchFailed() && this.teamResults().length === 0);

  /** "Teams need between 5 and 7 members", "at least 5", "at most 7", or nothing without limits. */
  readonly teamSizeHint = computed(() => {
    const { teamMinMembers: min, teamMaxMembers: max } = this.tournament();
    const key = min != null && max != null ? 'range' : min != null ? 'min' : max != null ? 'max' : null;
    if (!key) return '';
    return this.i18n.translate(`registrations.team.sizeHint.${key}`)
      .replace('{min}', String(min ?? ''))
      .replace('{max}', String(max ?? ''));
  });

  readonly selectedTeamState = computed<TeamRegistrationState | null>(() => {
    const team = this.selectedTeam();
    return team ? this.teamState(team) : null;
  });

  /** "Complexes" when the tournament is held in several of them (`complexName` then lists them all). */
  readonly tournamentComplexLabelKey = computed(() => tournamentComplexIds(this.tournament()).length > 1
    ? 'registrations.form.tournamentComplexes'
    : 'registrations.form.tournamentComplex');

  /**
   * Translation key for the "max participants" line on the tournament detail card: single sports show
   * "Max players", doubles "Max pairs" and team sports "Max teams".
   */
  readonly tournamentMaxLabelKey = computed<string>(() => {
    const tournament = this.tournament();
    const modality = (tournament.modalityKey ?? tournament.modalityName ?? '').toLowerCase();
    if (modality.includes('single') || modality.includes('individual')) {
      return 'registrations.form.tournamentMaxPlayers';
    }
    if (modality.includes('team') || modality.includes('equip')) {
      return 'registrations.form.tournamentMaxTeams';
    }
    return 'registrations.form.tournamentMaxPairs';
  });

  /** Players already holding a place in this tournament. */
  readonly registeredPlayerIds = computed(() => new Set(
    this.registrations()
      .filter(r => ACTIVE_STATUSES.has(r.status))
      .flatMap(r => r.participants.map(p => p.playerId))));

  readonly structureErrors = computed(() =>
    this.eligibilityService.validateSlotStructure([...this.participants().keys()], this.slots()));

  readonly allSlotsFilledAndValid = computed(() =>
    this.slots().length > 0
    && this.structureErrors().length === 0
    && this.validationErrors().every(e => e.valid));

  /** The players of a pair or single tournament, or the team of a teams tournament, are ready to register. */
  private readonly participantsReady = computed(() => this.isTeamTournament()
    ? this.selectedTeamState() === 'available'
    : this.allSlotsFilledAndValid());

  /** Submit needs valid fields, every required slot with an eligible player (or a team that may register), and a free place to confirm. */
  readonly canSave = computed(() =>
    this.formValid()
    && this.participantsReady()
    && !(this.status() === 'confirmed' && this.capacityFull())
    && !this.loadingTournament()
    && !this.saving());

  ngOnInit(): void {
    merge(this.form.statusChanges, this.form.valueChanges)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.formValid.set(this.form.valid);
        this.status.set(this.form.controls.status.value);
      });

    this.destroyRef.onDestroy(() => this.clearTeamSearchTimer());
    // The slots and their rules belong to players; a teams tournament registers a team
    if (this.isTeamTournament()) {
      this.loadingTournament.set(false);
      return;
    }
    void this.loadTournamentRules();
  }

  /** The client mirror of the contract refusals for one team, in the order the API checks them. */
  teamState(team: Team): TeamRegistrationState {
    if (this.registeredTeamIds().has(team.id)) return 'alreadyRegistered';
    if (!team.isActive) return 'inactive';
    const { teamMinMembers, teamMaxMembers } = this.tournament();
    if (!teamSizeFits(team.members.length, teamMinMembers, teamMaxMembers)) return 'sizeOutOfRange';
    const registered = this.registeredPlayerIds();
    if (team.members.some(m => registered.has(m.playerId))) return 'memberAlreadyRegistered';
    return 'available';
  }

  /** Asks the teams API once typing pauses; shorter terms clear the results. */
  onTeamSearchInput(term: string): void {
    this.teamSearchTerm.set(term);
    this.clearTeamSearchTimer();
    const requestId = ++this.teamSearchRequestId;
    this.teamSearchFailed.set(false);
    if (term.trim().length < TEAM_SEARCH_MIN_LENGTH) {
      this.teamResults.set([]);
      this.teamSearching.set(false);
      return;
    }
    this.teamSearching.set(true);
    this.teamSearchTimer = setTimeout(() => void this.runTeamSearch(term, requestId), TEAM_SEARCH_DEBOUNCE_MS);
  }

  private async runTeamSearch(term: string, requestId: number): Promise<void> {
    try {
      const teams = await this.facade.searchTeams(this.tournament().sportId, term);
      if (requestId !== this.teamSearchRequestId) return;
      this.teamResults.set(teams);
    } catch {
      if (requestId !== this.teamSearchRequestId) return;
      this.teamResults.set([]);
      this.teamSearchFailed.set(true);
    } finally {
      if (requestId === this.teamSearchRequestId) this.teamSearching.set(false);
    }
  }

  private clearTeamSearchTimer(): void {
    if (this.teamSearchTimer) clearTimeout(this.teamSearchTimer);
    this.teamSearchTimer = null;
  }

  /** Only a team that may register can be chosen. */
  selectTeam(option: TeamOption): void {
    if (option.state !== 'available') return;
    this.selectedTeam.set(option.team);
  }

  clearTeam(): void {
    this.selectedTeam.set(null);
  }

  /** Players of other slots and players already registered appear as unavailable in a slot's search. */
  unavailablePlayerIds(slotNumber: number): Set<string> {
    const ids = new Set(this.registeredPlayerIds());
    for (const [slot, player] of this.participants()) {
      if (slot !== slotNumber) ids.add(player.id);
    }
    return ids;
  }

  private async loadTournamentRules(): Promise<void> {
    const tournament = this.tournament();
    this.loadingTournament.set(true);
    this.loadError.set(null);
    this.config.set(this.strategyService.getConfig(tournament.sportId, tournament.tournamentTypeId));
    try {
      const [profileId, categories, genders] = await Promise.all([
        this.tournamentRepo.getEligibilityProfileId(tournament.id),
        this.categoryRepo.getAll(),
        this.genderRepo.getAll()
      ]);
      const profile = profileId ? await this.eligibilityRepo.getById(profileId) ?? null : null;
      this.categories.set(categories);
      this.genders.set(genders);
      this.eligibilityProfile.set(profile);
      this.slots.set(this.eligibilityService.resolveSlots(profile, this.tournamentRules()));
    } catch (error) {
      this.loadError.set(error instanceof Error && error.message ? error.message : 'common.unexpectedError');
      this.slots.set([]);
    } finally {
      this.loadingTournament.set(false);
    }
  }

  onParticipantSelected(event: { slotNumber: number; player: Player }): void {
    this.participants.update(map => new Map(map).set(event.slotNumber, event.player));
    this.validateAllParticipants();
  }

  onParticipantCleared(slotNumber: number): void {
    this.participants.update(map => {
      const next = new Map(map);
      next.delete(slotNumber);
      return next;
    });
    this.validateAllParticipants();
  }

  private validateAllParticipants(): void {
    const config = this.config();
    const participants = this.participants();
    if (!config || participants.size === 0) {
      this.validationErrors.set([]);
      return;
    }
    this.validationErrors.set(this.eligibilityService.validateAllParticipants(
      [...participants.entries()].map(([slotNumber, player]) => ({ slotNumber, player })),
      this.eligibilityProfile(),
      config,
      this.categories(),
      { tournament: this.tournamentRules(), genders: this.genders() }
    ));
  }

  async onSave(): Promise<void> {
    this.submitted.set(true);
    if (!this.canSave()) return;

    const value = this.form.getRawValue();
    const team = this.isTeamTournament() ? this.selectedTeam() : null;
    const registration: TournamentRegistrationCreate = {
      participants: team ? [] : [...this.participants().entries()]
        .sort(([a], [b]) => a - b)
        .map(([slotNumber, player]) => ({ slotNumber, playerId: player.id })),
      ...(team ? { teamId: team.id } : {}),
      status: value.status,
      contactEmail: value.contactEmail,
      notes: value.notes,
      publicNameConsent: value.publicNameConsent,
      availability: value.availability
    };

    if (await this.facade.create(registration)) {
      this.saved.emit();
    }
  }

  onCancel(): void {
    this.cancelled.emit();
  }

  hasValidationError(slotNumber: number): boolean {
    return this.validationErrors().some(e => e.slotNumber === slotNumber && !e.valid);
  }

  getValidationErrors(slotNumber: number): string[] {
    return this.validationErrors().find(e => e.slotNumber === slotNumber)?.errors ?? [];
  }
}
