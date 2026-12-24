import { Component, DestroyRef, inject, input, output, signal, computed, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, FormGroup, Validators, ReactiveFormsModule } from '@angular/forms';
import { TranslatePipe } from '../../../../../shared/pipes/translate.pipe';
import { TranslatePluralPipe } from '../../../../../shared/pipes/translate-plural.pipe';
import { ZhSelectComponent, ZhSelectOption } from '../../../../../shared/components/zh-select/zh-select.component';
import { FieldHintComponent } from '../../../../../shared/components/field-hint/field-hint.component';
import { FormShellComponent } from '../../../../../shared/components/form-shell/form-shell.component';
import { AsyncButtonComponent } from '../../../../../shared/components/async-button/async-button.component';
import { ZhFormActionsComponent } from '../../../../../shared/components/zh-form-actions/zh-form-actions.component';
import { ActiveToggleComponent } from '../../../../../shared/components/active-toggle/active-toggle.component';
import { ChildCollectionGridComponent, ChildGridColumn } from '../../../../../shared/components/child-collection-grid/child-collection-grid.component';
import { TEAM_MEMBER_SEARCH_MIN_LENGTH, TeamFacadeService } from '../team-facade.service';
import { Team, TeamWrite, Sport, Category } from '../../../../../core/models';

/** Where the form shows each API refusal of the Teams contract; any other one shows above the actions. */
const ERROR_FIELDS: Record<string, 'name' | 'sportId' | 'members' | 'captainPlayerId'> = {
  'teams.errors.name_required': 'name',
  'teams.errors.name_taken': 'name',
  'teams.errors.sport_not_enabled': 'sportId',
  'teams.errors.invalid_member': 'members',
  'teams.errors.invalid_captain': 'captainPlayerId'
};

/** Wait after the last keystroke before the players API is asked. */
const SEARCH_DEBOUNCE_MS = 250;

interface MemberRow {
  id: string;
  fullName: string;
}

/**
 * Create/edit form of a team (teams S1, S3): name, sport (enabled for the organization), category, logo URL, members
 * found with the organization players search, captain among the members, notes and active status. A player may be in
 * several teams; the API refuses two of them in the same tournament when the second one registers.
 */
@Component({
  selector: 'app-team-form-panel',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    TranslatePipe,
    TranslatePluralPipe,
    ZhSelectComponent,
    FieldHintComponent,
    FormShellComponent,
    AsyncButtonComponent,
    ZhFormActionsComponent,
    ActiveToggleComponent,
    ChildCollectionGridComponent
  ],
  templateUrl: './team-form-panel.component.html',
  styleUrl: './team-form-panel.component.scss'
})
export class TeamFormPanelComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly facade = inject(TeamFacadeService);
  private readonly destroyRef = inject(DestroyRef);

  readonly team = input<Team | null>(null);
  readonly saving = input(false);
  /** Sports enabled for the organization. */
  readonly sports = input<Sport[]>([]);
  readonly categories = input<Category[]>([]);
  readonly saved = output<void>();
  readonly cancelled = output<void>();

  form!: FormGroup;

  readonly playerColumns: ChildGridColumn[] = [
    { key: 'fullName', labelKey: 'admin.teams.form.player.name', type: 'display' }
  ];

  /** Enabled sports, plus the stored sport of an edited team so its value still shows (the API decides on save). */
  readonly sportOptions = computed<ZhSelectOption[]>(() => {
    const options = this.sports().filter(s => s.isActive).map(s => ({ value: s.id, label: s.name }));
    const stored = this.team()?.sportId;
    if (stored && !options.some(o => o.value === stored)) {
      options.push({ value: stored, label: this.facade.getSportName(stored) || stored });
    }
    return options;
  });

  readonly categoryOptions = computed<ZhSelectOption[]>(() =>
    this.categories().filter(c => c.isActive).map(c => ({ value: c.id, label: c.name })));

  /** Members in their chosen order, with the name to show. */
  readonly members = signal<MemberRow[]>([]);
  readonly selectedPlayerIds = computed(() => new Set(this.members().map(m => m.id)));
  readonly initialOrderedIds = signal<string[]>([]);

  readonly playerSearchTerm = signal('');
  readonly searchResults = signal<MemberRow[]>([]);
  readonly searching = signal(false);
  readonly searchFailed = signal(false);
  readonly searchMinLength = TEAM_MEMBER_SEARCH_MIN_LENGTH;
  private searchTimer: ReturnType<typeof setTimeout> | null = null;
  private searchRequestId = 0;

  /** Translation key of the last refusal of the API and where it shows. */
  readonly apiError = signal<{ key: string; field: string | null } | null>(null);

  /** The members first, then the players found that are not members yet. */
  readonly gridItems = computed<MemberRow[]>(() => {
    const selected = this.selectedPlayerIds();
    return [...this.members(), ...this.searchResults().filter(p => !selected.has(p.id))];
  });

  readonly searchActive = computed(() => this.playerSearchTerm().trim().length >= TEAM_MEMBER_SEARCH_MIN_LENGTH);
  readonly showPlayerGrid = computed(() => this.searchActive() || this.members().length > 0);
  readonly noResults = computed(() =>
    this.searchActive() && !this.searching() && !this.searchFailed() && this.searchResults().length === 0);

  /** The captain is one of the members. */
  readonly captainOptions = computed<ZhSelectOption[]>(() =>
    this.members().map(m => ({ value: m.id, label: m.fullName })));

  get isEditing(): boolean {
    return !!this.team();
  }

  get titleKey(): string {
    return this.isEditing ? 'admin.teams.form.editTitle' : 'admin.teams.form.createTitle';
  }

  ngOnInit(): void {
    const t = this.team();
    this.form = this.fb.group({
      name: [t?.name ?? '', [Validators.required, Validators.maxLength(100)]],
      sportId: [t?.sportId ?? '', [Validators.required]],
      categoryId: [t?.categoryId ?? ''],
      captainPlayerId: [t?.captainPlayerId ?? t?.members.find(m => m.isCaptain)?.playerId ?? ''],
      logoUrl: [t?.logoUrl ?? ''],
      notes: [t?.notes ?? ''],
      isActive: [t?.isActive ?? true]
    });

    if (t?.members.length) {
      this.members.set(t.members.map(m => ({ id: m.playerId, fullName: m.displayName })));
      this.initialOrderedIds.set(t.members.map(m => m.playerId));
    }

    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.apiError.set(null));
    this.destroyRef.onDestroy(() => this.clearSearchTimer());
  }

  isInvalid(controlName: string): boolean {
    const control = this.form.get(controlName);
    return !!control && control.invalid && control.touched;
  }

  /** The refusal of the API shown under the field, if it belongs to it. */
  fieldError(field: string): string | null {
    const error = this.apiError();
    return error?.field === field ? error.key : null;
  }

  get canSubmit(): boolean {
    return this.form.valid && !this.saving() && (!this.isEditing || this.form.dirty);
  }

  /** Asks the players API once typing pauses; shorter terms clear the results. */
  onSearchInput(term: string): void {
    this.playerSearchTerm.set(term);
    this.clearSearchTimer();
    const requestId = ++this.searchRequestId;
    this.searchFailed.set(false);
    if (term.trim().length < TEAM_MEMBER_SEARCH_MIN_LENGTH) {
      this.searchResults.set([]);
      this.searching.set(false);
      return;
    }
    this.searching.set(true);
    this.searchTimer = setTimeout(() => void this.runSearch(term, requestId), SEARCH_DEBOUNCE_MS);
  }

  private async runSearch(term: string, requestId: number): Promise<void> {
    try {
      const players = await this.facade.searchPlayers(term);
      if (requestId !== this.searchRequestId) return;
      this.searchResults.set(players.map(p => ({ id: p.id, fullName: `${p.firstName} ${p.lastName}`.trim() })));
    } catch {
      if (requestId !== this.searchRequestId) return;
      this.searchResults.set([]);
      this.searchFailed.set(true);
    } finally {
      if (requestId === this.searchRequestId) this.searching.set(false);
    }
  }

  private clearSearchTimer(): void {
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = null;
  }

  onPlayerSelectionChanged(ids: Set<string>): void {
    const known = new Map([...this.members(), ...this.searchResults()].map(p => [p.id, p]));
    const kept = this.members().filter(m => ids.has(m.id));
    const added = [...ids].filter(id => !kept.some(m => m.id === id)).map(id => known.get(id)).filter((m): m is MemberRow => !!m);
    this.members.set([...kept, ...added]);
    // A captain who is no longer a member is dropped
    const captain = this.form.get('captainPlayerId');
    if (captain?.value && !ids.has(captain.value)) captain.setValue('');
    this.form.markAsDirty();
    this.apiError.set(null);
  }

  onPlayerOrderChanged(orderedIds: string[]): void {
    const byId = new Map(this.members().map(m => [m.id, m]));
    this.members.set(orderedIds.map(id => byId.get(id)).filter((m): m is MemberRow => !!m));
    this.form.markAsDirty();
  }

  async onSubmit(): Promise<void> {
    if (!this.canSubmit) return;

    const value = this.form.getRawValue();
    const memberPlayerIds = this.members().map(m => m.id);
    const payload: TeamWrite = {
      name: value.name,
      sportId: value.sportId,
      categoryId: value.categoryId || null,
      logoUrl: value.logoUrl || null,
      notes: value.notes || null,
      memberPlayerIds,
      captainPlayerId: memberPlayerIds.includes(value.captainPlayerId) ? value.captainPlayerId : null,
      isActive: value.isActive
    };

    const result = await this.facade.save(payload, this.team()?.id);
    if (result.saved) {
      this.saved.emit();
    } else if (result.errorKey) {
      this.apiError.set({ key: result.errorKey, field: ERROR_FIELDS[result.errorKey] ?? null });
    }
  }

  onCancel(): void {
    this.cancelled.emit();
  }
}
