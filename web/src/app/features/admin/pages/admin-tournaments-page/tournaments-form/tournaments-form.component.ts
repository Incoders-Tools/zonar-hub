import { Component, inject, input, output, signal, computed, OnInit, OnChanges, SimpleChanges, DestroyRef, effect, untracked } from '@angular/core';
import { AbstractControl, FormBuilder, FormControl, FormGroup, ValidationErrors, Validators, ReactiveFormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { MatInputModule } from '@angular/material/input';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../../shared/pipes/translate.pipe';
import { FormShellComponent } from '../../../../../shared/components/form-shell/form-shell.component';
import { AsyncButtonComponent } from '../../../../../shared/components/async-button/async-button.component';
import { ZhFormActionsComponent } from '../../../../../shared/components/zh-form-actions/zh-form-actions.component';
import { CollapsibleSectionComponent } from '../../../../../shared/components/collapsible-section/collapsible-section.component';
import { ChildCollectionGridComponent, ChildGridColumn } from '../../../../../shared/components/child-collection-grid/child-collection-grid.component';
import {
  MATCH_DURATION_DEFAULT,
  MATCH_DURATION_MAX,
  MATCH_DURATION_MIN,
  TEAM_SIZE_MAX,
  TEAM_SIZE_MIN,
  Tournament,
  genderAppliesToTournaments,
  teamSizeIssue,
  tournamentRuleDescription,
  tournamentRuleLabel
} from '../../../../../core/models';
import { AuthService } from '../../../../../core/auth/auth.service';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { DateFormatService } from '../../../../../core/services/date-format.service';
import { TournamentsFacadeService } from '../tournaments-facade.service';
import { dateRangeValidator } from '../../../../../shared/validators/date-range.validator';
import { ActiveToggleComponent } from '../../../../../shared/components/active-toggle/active-toggle.component';
import { DateInputComponent } from '../../../../../shared/components/date-input/date-input.component';
import { ZhSelectComponent } from '../../../../../shared/components/zh-select/zh-select.component';
import { FieldHintComponent } from '../../../../../shared/components/field-hint/field-hint.component';
import { ZhOptionCard, ZhOptionCardsComponent, ZhOptionCardsValue } from '../../../../../shared/components/zh-option-cards/zh-option-cards.component';
import { PublicTournamentLinkService } from '../../../../../core/services/public-tournament-link.service';

/** Values of the category tolerance select; the API accepts integers 0–3. */
const CATEGORY_TOLERANCES = [0, 1, 2, 3] as const;

/** Save refusal of a tournament whose dates touch a month already at the organization plan's limit (round 4 S6). */
const PLAN_MONTH_LIMIT_KEY = 'tournaments.errors.plan_month_limit';

/** Empty input or a number: what a number input gives the form control. */
function toSize(value: unknown): number | null {
  return value == null || value === '' ? null : Number(value);
}

@Component({
  selector: 'app-tournaments-form',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    MatInputModule,
    MatIcon,
    TranslatePipe,
    FormShellComponent,
    AsyncButtonComponent,
    ZhFormActionsComponent,
    CollapsibleSectionComponent,
    ChildCollectionGridComponent,
    ActiveToggleComponent,
    DateInputComponent,
    ZhSelectComponent,
    ZhOptionCardsComponent,
    FieldHintComponent
  ],
  templateUrl: './tournaments-form.component.html',
  styleUrl: './tournaments-form.component.scss'
})
export class TournamentsFormComponent implements OnInit, OnChanges {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly i18n = inject(I18nService);
  readonly facade = inject(TournamentsFacadeService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly dateFormatService = inject(DateFormatService);
  private readonly publicLink = inject(PublicTournamentLinkService);

  readonly tournament = input<Tournament | null>(null);
  readonly saving = input(false);
  readonly saved = output<Partial<Tournament>>();
  readonly cancelled = output<void>();
  readonly isSystemAdmin = this.auth.isSystemAdmin;
  readonly dateFormatPlaceholder = this.dateFormatService.format;

  form!: FormGroup;
  isEditing = false;
  submitted = false;

  /**
   * Eligibility profile of the tournament (R2b). Kept out of `form` because the tournament contract does not carry
   * it: it is saved through its own route, and only when the choice changed.
   */
  readonly eligibilityProfileControl = new FormControl<string>('', { nonNullable: true });
  readonly loadingEligibilityProfile = signal(false);
  readonly eligibilityProfileLoadError = signal<string | null>(null);
  private initialEligibilityProfileId = '';

  readonly eligibilityProfileOptions = computed(() =>
    this.facade.eligibilityProfiles().map(p => ({
      value: p.id,
      label: p.isActive ? p.name : `${p.name} (${this.i18n.translate('admin.tournaments.form.eligibilityProfileInactive')})`
    }))
  );

  // Lookup options derived from facade
  readonly complexOptions = computed<ZhOptionCard[]>(() =>
    this.facade.complexes().map(c => ({
      value: c.id,
      label: c.name,
      description: [c.address, c.cityName].filter(Boolean).join(' · ') || undefined,
      icon: 'stadium',
      iconSource: 'material' as const
    }))
  );
  readonly sportOptions = computed(() =>
    this.facade.sports().filter(s => s.isActive).map(s => ({ value: s.id, label: s.name }))
  );
  readonly modalityOptionsForSport = computed(() => {
    const sportId = this._selectedSportId();
    if (!sportId) return [];
    const locale = this.i18n.locale();
    return this.facade.getModalitiesForSport(sportId).map(m => ({
      value: m.id,
      label: locale === 'en' ? m.nameEn : locale === 'pt' ? m.namePt : m.nameEs
    }));
  });
  /**
   * Genders a tournament may have (S4): the ones that apply to tournaments ("Mixto" yes, "Sin definir" no), plus the
   * stored one of the edited tournament so an older value still shows.
   */
  readonly genderOptions = computed(() => {
    const storedId = this.tournament()?.genderId;
    return this.facade.genders()
      .filter(g => genderAppliesToTournaments(g) || g.id === storedId)
      .map(g => ({ value: g.id, label: g.name }));
  });
  readonly categoryOptions = computed(() =>
    this.facade.categories().map(c => ({ value: c.id, label: c.name }))
  );
  /** Category tolerance of the tournament (registration-experience S4): 0 = only its category, up to ± 3. */
  readonly categoryToleranceOptions = computed(() => {
    this.i18n.locale(); // translated again when the language changes
    return CATEGORY_TOLERANCES.map(value => ({
      value: String(value),
      label: this.i18n.translate(`admin.tournaments.form.categoryTolerance.option${value}`)
    }));
  });
  readonly ruleSetOptions = computed(() => {
    const locale = this.i18n.locale();
    return this.facade.ruleSets().filter(r => r.isActive).map(r => ({
      value: r.id,
      label: tournamentRuleLabel(r, locale),
      description: tournamentRuleDescription(r, locale)
    }));
  });

  readonly showGenderField = signal(true);
  readonly showPointsField = signal(true);
  readonly registrationEnabled = signal(false);
  private readonly _selectedSportId = signal<string>('');
  private readonly _selectedModalityId = signal<string>('');

  // Multi-select complexes
  readonly selectedComplexIds = signal<string[]>([]);

  readonly hasSelectedComplexes = computed(() => this.selectedComplexIds().length > 0);

  /** The first selected complex is the tournament's primary complex. */
  onComplexesChange(value: ZhOptionCardsValue): void {
    const next = Array.isArray(value) ? value : [];
    this.selectedComplexIds.set(next);
    this.facade.loadCourtsForComplexes(next).then(() => {
      if (next.length > 0) {
        this.selectedCourtIds.set(new Set(this.facade.courtsForComplex().map(c => c.id)));
      } else {
        this.selectedCourtIds.set(new Set());
      }
    });
  }

  /** Dynamic label key for the max participants field, based on selected modality */
  readonly maxParticipantsLabelKey = computed(() => {
    const modalityId = this._selectedModalityId();
    if (!modalityId) return 'admin.tournaments.form.maxPairs';
    const sportId = this._selectedSportId();
    if (!sportId) return 'admin.tournaments.form.maxPairs';
    const modality = this.facade.getModalitiesForSport(sportId).find(m => m.id === modalityId);
    if (!modality) return 'admin.tournaments.form.maxPairs';
    switch (modality.key) {
      case 'single': return 'admin.tournaments.form.maxPlayers';
      case 'teams': return 'admin.tournaments.form.maxTeams';
      default: return 'admin.tournaments.form.maxPairs';
    }
  });

  /** The selected modality registers teams: the team size fields show (teams S4). */
  readonly isTeamsModality = computed(() => {
    const modalityId = this._selectedModalityId();
    const sportId = this._selectedSportId();
    if (!modalityId || !sportId) return false;
    return this.facade.getModalitiesForSport(sportId).find(m => m.id === modalityId)?.key === 'teams';
  });

  readonly teamSizeMin = TEAM_SIZE_MIN;
  readonly teamSizeMax = TEAM_SIZE_MAX;
  readonly matchDurationMin = MATCH_DURATION_MIN;
  readonly matchDurationMax = MATCH_DURATION_MAX;

  /**
   * Translation key of an invalid match duration (client mirror of `tournaments.invalid_match_duration`: integer
   * 15–300), once it was edited or a save was tried; empty while valid.
   */
  matchDurationErrorKey(): string {
    const control = this.form.get('matchDurationMinutes');
    return control?.invalid && (this.submitted || control.dirty) ? 'admin.tournaments.error.matchDurationRange' : '';
  }

  /**
   * Translation key of the plan month limit refusal (`409 tournaments.plan_month_limit`, round 4 S6) once this form
   * tried a save the API refused for it; empty otherwise. The rule needs the organization's other tournaments, so only
   * the API checks it.
   */
  planMonthLimitErrorKey(): string {
    return this.submitted && this.facade.error() === PLAN_MONTH_LIMIT_KEY ? PLAN_MONTH_LIMIT_KEY : '';
  }

  /**
   * Client mirror of `tournaments.invalid_team_size`: both bounds optional, integers 1–50, min ≤ max. Checked only
   * while the modality is teams; the hidden fields of any other modality never block the save.
   */
  private readonly teamSizeValidator = (group: AbstractControl): ValidationErrors | null => {
    if (!this.isTeamsModality()) return null;
    const issue = teamSizeIssue(toSize(group.get('teamMinMembers')?.value), toSize(group.get('teamMaxMembers')?.value));
    return issue ? { teamSize: issue } : null;
  };

  /**
   * Translation key of the team size issue once a size was edited (or a save was tried): it also explains why the save
   * button is disabled.
   */
  teamSizeErrorKey(): string {
    const edited = this.submitted || !!this.form.get('teamMinMembers')?.dirty || !!this.form.get('teamMaxMembers')?.dirty;
    const issue = edited ? this.form.errors?.['teamSize'] : null;
    return issue === 'order' ? 'admin.tournaments.error.teamSizeOrder' : issue ? 'admin.tournaments.error.teamSizeRange' : '';
  }

  // Courts selection
  readonly selectedCourtIds = signal<Set<string>>(new Set());

  // Public visibility: the slug belongs to the saved tournament and survives visibility changes.
  readonly isPublic = signal(false);
  private readonly publicSlug = computed(() => this.tournament()?.publicSlug ?? null);
  readonly publicShareUrl = computed(() => {
    const slug = this.publicSlug();
    return this.isPublic() && slug ? this.publicLink.shareUrl(slug) : null;
  });
  readonly publicLinkPending = computed(() => this.isPublic() && !this.publicSlug());

  onPublicToggled(value: boolean): void {
    this.form.get('isPublic')!.setValue(value);
    this.form.markAsDirty();
  }

  copyPublicLink(): void {
    const slug = this.publicSlug();
    if (slug) void this.publicLink.copyShareUrl(slug);
  }

  constructor() {
    // Safety-net effect: re-fires when modalities finish loading so that if the
    // user selected a sport before facade.load() populated modalities (race
    // condition — Bug #3), the primary modality is still preselected correctly.
    // We use untracked() for the form access to avoid cyclical tracking.
    effect(() => {
      const modalities = this.facade.modalities(); // track modalities
      const sportId = this._selectedSportId();      // track selected sport
      if (!sportId || modalities.length === 0) return;
      const candidates = this.facade.getModalitiesForSport(sportId);
      if (candidates.length === 0) return;
      untracked(() => {
        const modalityCtrl = this.form?.get('modalityId');
        if (!modalityCtrl) return;
        const current = modalityCtrl.value;
        const stillValid = current && candidates.some(m => m.id === current);
        if (!stillValid) {
          modalityCtrl.setValue(candidates[0].id, { emitEvent: false });
          this._selectedModalityId.set(candidates[0].id);
        }
      });
    });
  }

  readonly courtColumns: ChildGridColumn[] = [
    { key: 'name', labelKey: 'admin.tournaments.courts.column.name', type: 'display' },
    { key: 'surfaceType', labelKey: 'admin.tournaments.courts.column.surfaceType', type: 'display' },
    { key: 'isIndoor', labelKey: 'admin.tournaments.courts.column.isIndoor', type: 'checkbox' }
  ];

  // Date constraint computed signals
  readonly endDateMin = computed(() => this._startDate() || this.todayDate());
  readonly regStartMax = computed(() => this._startDate() || null);
  readonly regEndMin = computed(() => this._regStartDate() || null);
  readonly regEndMax = computed(() => this._startDate() || null);

  readonly todayDate = computed(() => {
    const d = new Date();
    return d.toISOString().split('T')[0];
  });

  readonly computedStatus = computed(() => {
    const startDate = this._startDate();
    const endDate = this._endDate();
    if (!startDate || !endDate) return null;
    return this.facade.computeStatus(startDate, endDate);
  });

  private readonly _startDate = signal<string>('');
  private readonly _endDate = signal<string>('');
  private readonly _regStartDate = signal<string>('');

  ngOnInit(): void {
    this.initializeForm();
    this.populateForm();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['tournament'] && !changes['tournament'].firstChange) {
      this.initializeForm();
      this.populateForm();
    }
  }

  private initializeForm(): void {
    this.form = this.fb.group({
      name: ['', [Validators.required]],
      sportId: ['', [Validators.required]],
      modalityId: ['', [Validators.required]],
      ruleSetId: [''],
      startDate: ['', [Validators.required]],
      endDate: ['', [Validators.required]],
      genderId: ['', [Validators.required]],
      categoryId: [''],
      categoryTolerance: ['0', [Validators.required, Validators.pattern(/^[0-3]$/)]],
      maxPairs: ['', [Validators.min(2)]],
      teamMinMembers: [''],
      teamMaxMembers: [''],
      matchDurationMinutes: [MATCH_DURATION_DEFAULT as number | string, [
        Validators.required, Validators.min(MATCH_DURATION_MIN), Validators.max(MATCH_DURATION_MAX), Validators.pattern(/^\d+$/)
      ]],
      isActive: [true],
      isPublic: [false],
      registrationStartDate: [{ value: '', disabled: true }],
      registrationEndDate: [{ value: '', disabled: true }],
      registrationFeePerPair: [''],
      prizeMoney: [''],
      pointsToAward: [''],
      coverImageUrl: [''],
      observations: [''],
      description: [''],
      rules: [''],
      key: ['', [Validators.pattern(/^[a-z_]+$/)]],
      sortOrder: ['', [Validators.min(0)]]
    }, {
      validators: [
        dateRangeValidator('startDate', 'endDate'),
        dateRangeValidator('registrationStartDate', 'registrationEndDate'),
        this.teamSizeValidator
      ]
    });

    // Auto-generate key from name
    this.form.get('name')!.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(name => {
      if (!this.isEditing && name) {
        const generatedKey = name
          .toLowerCase()
          .normalize('NFD')
          .replace(/[\u0300-\u036f]/g, '')
          .replace(/[^a-z0-9\s]/g, '')
          .replace(/\s+/g, '_')
          .replace(/_+/g, '_')
          .replace(/^_|_$/g, '');
        this.form.get('key')?.setValue(generatedKey, { emitEvent: false });
      }
    });

    // Sport changes: hydrate modality options (in sport.modalityIds order)
    // and preselect the primary modality (first in modalityIds). When
    // editing an existing tournament, the existing modality is kept if it
    // is still part of the sport's set; otherwise we fall back to the
    // primary so the form never shows an empty required modality after a
    // sport switch.
    this.form.get('sportId')!.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(sportId => {
      this._selectedSportId.set(sportId || '');
      const modalityCtrl = this.form.get('modalityId')!;

      if (!sportId) {
        modalityCtrl.setValue('', { emitEvent: false });
        this._selectedModalityId.set('');
        return;
      }

      const modalities = this.facade.getModalitiesForSport(sportId);
      if (modalities.length === 0) {
        modalityCtrl.setValue('', { emitEvent: false });
        this._selectedModalityId.set('');
        return;
      }

      const current = modalityCtrl.value;
      const stillValid = current && modalities.some(m => m.id === current);
      const next = stillValid ? current : modalities[0].id;
      modalityCtrl.setValue(next, { emitEvent: false });
      this._selectedModalityId.set(next);
    });

    // Modality changes: update the selected modality signal
    this.form.get('modalityId')!.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(modalityId => {
      this._selectedModalityId.set(modalityId || '');
    });

    // Date changes: update computed status and enable/disable registration fields
    this.form.get('startDate')!.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(value => {
      this._startDate.set(value || '');
      this.updateRegistrationFieldsState();
    });

    this.form.get('endDate')!.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(value => {
      this._endDate.set(value || '');
      this.updateRegistrationFieldsState();
    });

    this.form.get('registrationStartDate')!.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(value => {
      this._regStartDate.set(value || '');
    });

    this.form.get('isPublic')!.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(value => {
      this.isPublic.set(!!value);
    });
    this.isPublic.set(false);
  }

  private populateForm(): void {
    const tournament = this.tournament();
    this.submitted = false;
    void this.loadEligibilityProfile(tournament?.id ?? null);

    if (tournament) {
      this.isEditing = true;

      // Set sport first so modality options are populated
      this._selectedSportId.set(tournament.sportId || '');
      this._selectedModalityId.set(tournament.modalityId || '');

      // Restore complex selection
      const complexIds = tournament.complexIds?.length
        ? tournament.complexIds
        : tournament.complexId ? [tournament.complexId] : [];
      this.selectedComplexIds.set(complexIds);

      this.form.patchValue({
        name: tournament.name,
        sportId: tournament.sportId || '',
        modalityId: tournament.modalityId || '',
        ruleSetId: tournament.ruleSetId || '',
        startDate: tournament.startDate,
        endDate: tournament.endDate,
        genderId: tournament.genderId || '',
        categoryId: tournament.categoryId || '',
        categoryTolerance: String(tournament.categoryTolerance ?? 0),
        maxPairs: tournament.maxPairs,
        teamMinMembers: tournament.teamMinMembers ?? '',
        teamMaxMembers: tournament.teamMaxMembers ?? '',
        matchDurationMinutes: tournament.matchDurationMinutes ?? MATCH_DURATION_DEFAULT,
        isActive: tournament.isActive ?? true,
        isPublic: tournament.isPublic ?? false,
        registrationStartDate: tournament.registrationStartDate || '',
        registrationEndDate: tournament.registrationEndDate || '',
        registrationFeePerPair: tournament.registrationFeePerPair || '',
        prizeMoney: tournament.prizeMoney || '',
        pointsToAward: tournament.pointsToAward || '',
        coverImageUrl: tournament.coverImageUrl || '',
        observations: tournament.observations || '',
        description: tournament.description || '',
        rules: tournament.rules || '',
        key: tournament.key || '',
        sortOrder: ''
      });

      this.form.get('key')?.disable();

      this._startDate.set(tournament.startDate || '');
      this._endDate.set(tournament.endDate || '');

      this.updateRegistrationFieldsState();

      // Load courts for selected complexes and restore selection
      if (complexIds.length > 0) {
        this.facade.loadCourtsForComplexes(complexIds).then(() => {
          if (tournament.selectedCourtIds?.length) {
            this.selectedCourtIds.set(new Set(tournament.selectedCourtIds));
          } else {
            this.selectedCourtIds.set(new Set(this.facade.courtsForComplex().map(c => c.id)));
          }
        });
      }
    } else {
      this.isEditing = false;
      this.selectedComplexIds.set([]);
      this.selectedCourtIds.set(new Set());
      this.form.get('key')?.enable();
      const nextOrder = this.facade.getNextSortOrder();
      this.form.patchValue({
        sortOrder: nextOrder,
        categoryTolerance: '0',
        matchDurationMinutes: MATCH_DURATION_DEFAULT,
        isActive: true,
        isPublic: false
      });
    }
  }

  private updateRegistrationFieldsState(): void {
    const startDate = this.form.get('startDate')?.value;
    const endDate = this.form.get('endDate')?.value;
    const enabled = !!startDate && !!endDate;
    this.registrationEnabled.set(enabled);

    if (enabled) {
      this.form.get('registrationStartDate')?.enable({ emitEvent: false });
      this.form.get('registrationEndDate')?.enable({ emitEvent: false });
    } else {
      this.form.get('registrationStartDate')?.disable({ emitEvent: false });
      this.form.get('registrationEndDate')?.disable({ emitEvent: false });
    }
  }

  onCourtsSelectionChanged(ids: Set<string>): void {
    this.selectedCourtIds.set(ids);
  }

  async onSave(): Promise<void> {
    this.submitted = true;
    // The team size rule depends on the modality, which may have changed without a form event
    this.form.updateValueAndValidity();

    const complexIds = this.selectedComplexIds();
    if (!this.form.valid || !complexIds.length) {
      return;
    }

    const formValue = this.form.getRawValue();
    const primaryComplexId = complexIds[0] ?? '';

    // Validate that at least one complex is selected
    if (!complexIds.length) {
      return;
    }

    // Validate uniqueness
    if (!this.isEditing && formValue.key) {
      const keyExists = await this.facade.checkKeyExists(formValue.key);
      if (keyExists) {
        this.form.get('key')?.setErrors({ keyExists: true });
        return;
      }
    }

    const nameExists = await this.facade.checkNameExists(formValue.name, this.tournament()?.id);
    if (nameExists) {
      this.form.get('name')?.setErrors({ nameExists: true });
      return;
    }

    const status = this.facade.computeStatus(formValue.startDate, formValue.endDate);

    const payload: Partial<Tournament> = {
      ...formValue,
      complexId: primaryComplexId,
      complexIds: complexIds,
      complexName: this.facade.getComplexNames(complexIds),
      sportId: formValue.sportId,
      sportName: this.facade.getSportName(formValue.sportId),
      modalityId: formValue.modalityId,
      modalityName: this.facade.getModalityName(formValue.modalityId),
      ruleSetId: formValue.ruleSetId || undefined,
      ruleSetDescription: formValue.ruleSetId ? this.facade.getRuleSetDescription(formValue.ruleSetId) : undefined,
      genderLabel: this.facade.getGenderLabel(formValue.genderId),
      categoryName: this.facade.getCategoryName(formValue.categoryId),
      categoryTolerance: Number(formValue.categoryTolerance) || 0,
      statusLabel: status.labelKey,
      statusId: status.key,
      maxPairs: formValue.maxPairs ? Number(formValue.maxPairs) : null,
      // The API refuses a team size for any other modality (teams S4)
      teamMinMembers: this.isTeamsModality() ? toSize(formValue.teamMinMembers) : null,
      teamMaxMembers: this.isTeamsModality() ? toSize(formValue.teamMaxMembers) : null,
      matchDurationMinutes: Number(formValue.matchDurationMinutes),
      registrationFeePerPair: formValue.registrationFeePerPair ? Number(formValue.registrationFeePerPair) : undefined,
      prizeMoney: formValue.prizeMoney ? Number(formValue.prizeMoney) : undefined,
      pointsToAward: formValue.pointsToAward ? Number(formValue.pointsToAward) : undefined,
      isPublic: !!formValue.isPublic,
      selectedCourtIds: Array.from(this.selectedCourtIds())
    };

    if (this.isEditing) {
      (payload as Tournament).id = this.tournament()!.id;
      (payload as Tournament).createdAt = this.tournament()!.createdAt;
    }

    const success = await this.facade.saveTournament(payload as Tournament, this.changedEligibilityProfile());
    if (success) {
      this.saved.emit(payload);
    }
  }

  onCancel(): void {
    this.cancelled.emit();
  }

  /** Reads the assigned profile of an existing tournament; the picker stays disabled while unknown. */
  private async loadEligibilityProfile(tournamentId: string | null): Promise<void> {
    this.initialEligibilityProfileId = '';
    this.eligibilityProfileControl.setValue('');
    this.eligibilityProfileLoadError.set(null);
    if (!tournamentId) {
      this.eligibilityProfileControl.enable();
      return;
    }
    this.loadingEligibilityProfile.set(true);
    this.eligibilityProfileControl.disable();
    try {
      const assigned = await this.facade.loadEligibilityProfileId(tournamentId);
      if (this.tournament()?.id !== tournamentId) return;
      this.initialEligibilityProfileId = assigned ?? '';
      this.eligibilityProfileControl.setValue(this.initialEligibilityProfileId);
      this.eligibilityProfileControl.enable();
    } catch (error) {
      if (this.tournament()?.id !== tournamentId) return;
      // Unknown assignment: keep the picker disabled so a save can never clear it by accident
      this.eligibilityProfileLoadError.set((error as Error).message || 'toast.error');
    } finally {
      if (this.tournament()?.id === tournamentId) this.loadingEligibilityProfile.set(false);
    }
  }

  /** The profile to assign (null clears it), or undefined when the choice did not change or is unknown. */
  private changedEligibilityProfile(): string | null | undefined {
    if (this.eligibilityProfileControl.disabled) return undefined;
    const chosen = this.eligibilityProfileControl.value;
    if (chosen === this.initialEligibilityProfileId) return undefined;
    return chosen || null;
  }

  getCourtEmptyMessageKey(): string {
    const complexIds = this.selectedComplexIds();
    const courts = this.facade.courtsForComplex();
    const loading = this.facade.loadingCourts();

    if (loading) {
      return 'admin.tournaments.courts.loading';
    }

    if (!complexIds.length) {
      return 'admin.tournaments.courts.selectComplex';
    }

    if (courts.length === 0) {
      return 'admin.tournaments.courts.noCourtsForComplex';
    }

    return 'admin.tournaments.courts.empty';
  }

  getErrorMessage(controlName: string): string {
    const control = this.form.get(controlName);
    if (!control || !this.submitted || !control.errors) {
      return '';
    }

    if (control.errors['required']) {
      return `admin.tournaments.error.${controlName}Required`;
    }
    if (control.errors['pattern']) {
      return `admin.tournaments.error.${controlName}Pattern`;
    }
    if (control.errors['min']) {
      return `admin.tournaments.error.${controlName}Min`;
    }
    if (control.errors['keyExists']) {
      return 'admin.tournaments.error.keyExists';
    }
    if (control.errors['nameExists']) {
      return 'admin.tournaments.error.nameExists';
    }
    if (control.errors['dateRangeInvalid']) {
      return 'admin.tournaments.error.dateRangeInvalid';
    }

    return 'admin.tournaments.error.invalid';
  }

  isFieldInvalid(controlName: string): boolean {
    if (controlName === 'complexId') {
      return this.submitted && this.selectedComplexIds().length === 0;
    }
    const control = this.form.get(controlName);
    return (this.submitted && control?.invalid) || false;
  }
}
