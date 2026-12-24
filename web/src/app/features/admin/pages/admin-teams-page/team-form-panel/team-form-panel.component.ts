import { Component, inject, input, output, signal, computed, OnInit } from '@angular/core';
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
import { TeamFacadeService } from '../team-facade.service';
import { Team, TeamMember, Sport, Category } from '../../../../../core/models';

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

  readonly team = input<Team | null>(null);
  readonly saving = input(false);
  readonly sports = input<Sport[]>([]);
  readonly categories = input<Category[]>([]);
  readonly saved = output<void>();
  readonly cancelled = output<void>();

  form!: FormGroup;

  readonly playerColumns: ChildGridColumn[] = [
    { key: 'fullName', labelKey: 'admin.teams.form.player.name', type: 'display' }
  ];

  readonly allPlayers = computed(() =>
    this.facade.players().filter(p => p.isActive).map(p => ({
      id: p.id,
      fullName: `${p.firstName} ${p.lastName}`,
      playerId: p.id,
      playerName: `${p.firstName} ${p.lastName}`
    }))
  );

  readonly sportOptions = computed<ZhSelectOption[]>(() =>
    this.sports().filter(s => s.isActive).map(s => ({ value: s.id, label: s.name })));

  readonly categoryOptions = computed<ZhSelectOption[]>(() =>
    this.categories().filter(c => c.isActive).map(c => ({ value: c.id, label: c.name })));

  readonly selectedPlayerIds = signal<Set<string>>(new Set());

  /** The captain is one of the selected members. */
  readonly captainOptions = computed<ZhSelectOption[]>(() => {
    const selected = this.selectedPlayerIds();
    return this.allPlayers().filter(p => selected.has(p.id)).map(p => ({ value: p.id, label: p.fullName }));
  });
  readonly orderedPlayerIds = signal<string[]>([]);
  readonly playerSearchTerm = signal('');

  /** Show all players when editing (already has some), otherwise show only after typing */
  readonly filteredPlayersForGrid = computed(() => {
    const term = this.playerSearchTerm().trim().toLowerCase();
    const all = this.allPlayers();
    const selected = this.selectedPlayerIds();
    if (selected.size > 0 || term.length >= 2) {
      if (!term) return all.filter(p => selected.has(p.id));
      return all.filter(p =>
        p.fullName.toLowerCase().includes(term) || selected.has(p.id)
      );
    }
    return [];
  });

  readonly showPlayerGrid = computed(() =>
    this.playerSearchTerm().trim().length >= 2 || this.selectedPlayerIds().size > 0
  );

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
      captainId: [t?.captainId ?? ''],
      logoUrl: [t?.logoUrl ?? ''],
      observations: [t?.observations ?? ''],
      isActive: [t?.isActive ?? true]
    });

    if (t?.players?.length) {
      const sorted = [...t.players].sort((a, b) => (a.sortOrder ?? 0) - (b.sortOrder ?? 0));
      const ids = sorted.map(p => p.playerId);
      this.selectedPlayerIds.set(new Set(ids));
      this.orderedPlayerIds.set(ids);
    }
  }

  isInvalid(controlName: string): boolean {
    const control = this.form.get(controlName);
    return !!control && control.invalid && control.touched;
  }

  get canSubmit(): boolean {
    return this.form.valid && !this.saving() && (!this.isEditing || this.form.dirty);
  }

  onPlayerSelectionChanged(ids: Set<string>): void {
    this.selectedPlayerIds.set(ids);
    // A captain who is no longer a member is dropped
    const captainId = this.form.get('captainId')?.value;
    if (captainId && !ids.has(captainId)) this.form.get('captainId')?.setValue('');
    this.form.markAsDirty();
  }

  onPlayerOrderChanged(orderedIds: string[]): void {
    this.orderedPlayerIds.set(orderedIds);
    this.form.markAsDirty();
  }

  async onSubmit(): Promise<void> {
    if (!this.canSubmit) return;

    const value = this.form.getRawValue();
    const selectedIds = this.selectedPlayerIds();
    const ordered = this.orderedPlayerIds();

    const allPlayerMap = new Map(
      this.allPlayers().map(p => [p.id, p.fullName])
    );

    const players: TeamMember[] = (ordered.length > 0 ? ordered : [...selectedIds])
      .filter(id => selectedIds.has(id))
      .map((id, idx) => ({
        playerId: id,
        playerName: allPlayerMap.get(id) ?? '',
        sortOrder: idx + 1
      }));

    const captainPlayer = players.find(p => p.playerId === value.captainId);

    const payload: Omit<Team, 'id' | 'createdAt'> = {
      name: value.name,
      sportId: value.sportId,
      sportName: this.facade.getSportName(value.sportId),
      categoryId: value.categoryId || undefined,
      categoryName: value.categoryId ? this.facade.getCategoryName(value.categoryId) : undefined,
      captainId: value.captainId || undefined,
      captainName: captainPlayer?.playerName,
      logoUrl: value.logoUrl || undefined,
      observations: value.observations || undefined,
      players,
      isActive: value.isActive
    };

    const success = await this.facade.save(payload, this.team()?.id);
    if (success) {
      this.saved.emit();
    }
  }

  onCancel(): void {
    this.cancelled.emit();
  }
}
