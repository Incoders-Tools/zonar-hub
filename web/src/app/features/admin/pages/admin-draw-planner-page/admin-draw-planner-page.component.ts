import { Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormArray, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { AsyncButtonComponent } from '../../../../shared/components/async-button/async-button.component';
import { ZhFormActionsComponent } from '../../../../shared/components/zh-form-actions/zh-form-actions.component';
import { ConfirmDialogComponent } from '../../../../shared/components/confirm-dialog/confirm-dialog.component';
import { HelpButtonComponent, HelpSection } from '../../../../shared/components/help-button/help-button.component';
import { ZhSelectComponent, ZhSelectOption } from '../../../../shared/components/zh-select/zh-select.component';
import { ZhSwitchComponent } from '../../../../shared/components/zh-switch/zh-switch.component';
import { ZhOptionCard, ZhOptionCardsComponent } from '../../../../shared/components/zh-option-cards/zh-option-cards.component';
import { FormShellComponent } from '../../../../shared/components/form-shell/form-shell.component';
import { ChildCollectionGridComponent, ChildGridColumn } from '../../../../shared/components/child-collection-grid/child-collection-grid.component';
import { ProgressBarComponent } from '../../../../shared/components/progress-bar/progress-bar.component';
import { LoadingStateComponent } from '../../../../shared/components/loading-state/loading-state.component';
import { ErrorStateComponent } from '../../../../shared/components/error-state/error-state.component';
import { EmptyStateComponent } from '../../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../../shared/components/status-badge/status-badge.component';
import { TournamentBracketComponent } from '../../../../shared/components/tournament-bracket/tournament-bracket.component';
import { MatchResultDialogComponent } from './match-result-dialog/match-result-dialog.component';
import { DrawSchedulePanelComponent } from './draw-schedule-panel/draw-schedule-panel.component';
import { DrawShuffleComponent } from '../../../../shared/components/draw-shuffle/draw-shuffle.component';
import {
  drawShuffleMotionAllowed,
  drawShufflePapers,
  findDrawSlotTarget
} from '../../../../shared/components/draw-shuffle/draw-shuffle.sequence';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { DrawPlannerService } from '../../../../core/services/draw-planner.service';
import { TournamentService } from '../../../../core/services/tournament.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { PublicTournamentLinkService } from '../../../../core/services/public-tournament-link.service';
import {
  DrawFormat,
  DrawMatch,
  DrawParticipationFormat,
  DrawRandomizationMode,
  SCORING_KINDS,
  ScoringKind,
  Tournament,
  TournamentDraw,
  TournamentDrawMatchResultRequest,
  TournamentDrawRequest
} from '../../../../core/models';
import { matchResultAvailability } from '../../../../core/services/match-result-rules';
import {
  DRAW_IMPORT_CONFIRMED,
  DRAW_IMPORT_QUERY_PARAM,
  DRAW_MAX_PARTICIPANTS,
  DRAW_MIN_PARTICIPANTS,
  DrawFormatSettings,
  DrawParticipantEntry,
  DrawParticipantIssue,
  DrawParticipantPasteResult,
  drawEntriesFromParticipants,
  drawFormatSettingsFromOptions,
  drawOptionsForRequest,
  isValidDrawSeed,
  parseDrawParticipantPaste,
  toDrawRequestParticipants,
  validateDrawParticipantEntries
} from '../../../../core/services/draw-participant-entries';

/** D12: another user changed the draw since it was read; the page reloads it. */
const CONCURRENT_MODIFICATION_KEY = 'draws.errors.concurrent_modification';

/** Session memory of the collapsed participants section (S6). */
const PARTICIPANTS_EXPANDED_KEY = 'zh.adminDraw.participantsExpanded';

function readParticipantsExpanded(): boolean {
  try {
    return sessionStorage.getItem(PARTICIPANTS_EXPANDED_KEY) !== 'false';
  } catch {
    return true;
  }
}

function errorKeyOf(error: unknown): string {
  return error instanceof Error ? error.message : 'common.unexpectedError';
}

type DrawAction = 'preview' | 'regenerate' | 'save' | 'publish' | 'unpublish' | 'delete';

/** Steps of the draw page: the draw itself, then its schedule (match scheduling, available once the draw is saved). */
export type DrawPlannerTab = 'draw' | 'schedule';
const TABS: DrawPlannerTab[] = ['draw', 'schedule'];

/** Import of the confirmed registrations: idle, reading them, none confirmed yet, or failed. */
type ConfirmedImportStatus = 'idle' | 'loading' | 'empty' | 'error';

type ParticipantRow = FormGroup<{
  /** Draw-local id of a loaded participant; null for new rows. */
  id: FormControl<string | null>;
  /** Pair: optional override of "Member 1 / Member 2"; team: the team name. Unused for individual. */
  displayName: FormControl<string>;
  member1: FormControl<string>;
  member2: FormControl<string>;
  /** Team members separated by "/". */
  teamMembers: FormControl<string>;
  seedRank: FormControl<number | null>;
  separationKey: FormControl<string>;
  /** Registration an imported row came from (no column): the scheduler reads its availability. */
  registrationId: FormControl<string | null>;
}>;

const DEFAULT_SETTINGS: DrawFormatSettings = {
  thirdPlaceMatch: false,
  legs: 1,
  groupSizing: 'size',
  groupCount: 2,
  groupSize: 4,
  qualifiersPerGroup: 2,
  thirdSetSuperTiebreak: true,
  // A stored draw without a scoring kind is a sets draw; a new draw takes the tournament sport's kind.
  scoringKind: 'sets'
};

const FORMATS: DrawFormat[] = ['singleElimination', 'roundRobin', 'groupsThenKnockout'];
const PARTICIPATION_FORMATS: DrawParticipationFormat[] = ['pair', 'individual', 'team'];
const RANDOMIZATION_MODES: DrawRandomizationMode[] = ['seeded', 'random'];

function seedValidator(control: AbstractControl<string>): ValidationErrors | null {
  return isValidDrawSeed(control.value) ? null : { seed: true };
}

function interpolate(template: string, params: Record<string, string | number>): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? String(params[name]) : match));
}

/** Tournament modality → participation format: singles are individual, team modalities team, the rest pairs. */
function participationFormatFor(tournament: Tournament | null): DrawParticipationFormat {
  const modality = (tournament?.modalityKey ?? tournament?.modalityName ?? '').toLowerCase();
  if (modality.includes('single') || modality.includes('individual')) return 'individual';
  if (modality.includes('team') || modality.includes('equip')) return 'team';
  return 'pair';
}

/**
 * Admin draw page (D9) at `/admin/tournaments/:tournamentId/draw`: participants (rows, paste or the confirmed
 * registrations, S4), format and options, randomization, preview, save draft, publish/unpublish and delete for the
 * tournament's single draw (D1).
 * Without a tournament id (`/admin/draw-planner`) it is a tournament picker that opens the draw page.
 */
@Component({
  selector: 'app-admin-draw-planner-page',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatIcon,
    TranslatePipe,
    AsyncButtonComponent,
    ZhFormActionsComponent,
    ConfirmDialogComponent,
    HelpButtonComponent,
    ZhSelectComponent,
    ZhSwitchComponent,
    ZhOptionCardsComponent,
    FormShellComponent,
    ChildCollectionGridComponent,
    ProgressBarComponent,
    LoadingStateComponent,
    ErrorStateComponent,
    EmptyStateComponent,
    StatusBadgeComponent,
    TournamentBracketComponent,
    MatchResultDialogComponent,
    DrawSchedulePanelComponent,
    DrawShuffleComponent
  ],
  providers: [DrawPlannerService],
  templateUrl: './admin-draw-planner-page.component.html',
  styleUrl: './admin-draw-planner-page.component.scss'
})
export class AdminDrawPlannerPageComponent {
  protected readonly planner = inject(DrawPlannerService);
  protected readonly tournamentService = inject(TournamentService);
  private readonly notifications = inject(NotificationService);
  private readonly publicLinks = inject(PublicTournamentLinkService);
  private readonly i18n = inject(I18nService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);

  /** Animated draw (round 4 S5): the bowl and the papers flying into the grid's slots. */
  private readonly drawShuffle = viewChild(DrawShuffleComponent);
  private readonly drawResult = viewChild<ElementRef<HTMLElement>>('drawResult');
  /** Draw whose animation is playing; another shown draw (saved, discarded, reloaded) ends it at once. */
  private animatedDraw: TournamentDraw | null = null;
  /** Under `prefers-reduced-motion` the grid always shows at once and "Ver sorteo" is not offered. */
  readonly drawMotionAllowed = drawShuffleMotionAllowed();
  readonly drawAnimating = computed(() => this.drawShuffle()?.running() ?? false);

  readonly minParticipants = DRAW_MIN_PARTICIPANTS;
  readonly maxParticipants = DRAW_MAX_PARTICIPANTS;

  readonly form = new FormGroup({
    format: new FormControl<DrawFormat>('singleElimination', { nonNullable: true }),
    participationFormat: new FormControl<DrawParticipationFormat>('pair', { nonNullable: true }),
    randomizationMode: new FormControl<DrawRandomizationMode>('seeded', { nonNullable: true }),
    seed: new FormControl('', { nonNullable: true, validators: [seedValidator] }),
    thirdPlaceMatch: new FormControl(DEFAULT_SETTINGS.thirdPlaceMatch, { nonNullable: true }),
    legs: new FormControl(DEFAULT_SETTINGS.legs, { nonNullable: true, validators: [Validators.required, Validators.min(1), Validators.max(2)] }),
    groupSizing: new FormControl<'count' | 'size'>(DEFAULT_SETTINGS.groupSizing, { nonNullable: true }),
    groupCount: new FormControl(DEFAULT_SETTINGS.groupCount, { nonNullable: true, validators: [Validators.required, Validators.min(1)] }),
    groupSize: new FormControl(DEFAULT_SETTINGS.groupSize, { nonNullable: true, validators: [Validators.required, Validators.min(2)] }),
    qualifiersPerGroup: new FormControl(DEFAULT_SETTINGS.qualifiersPerGroup, { nonNullable: true, validators: [Validators.required, Validators.min(1)] }),
    thirdSetSuperTiebreak: new FormControl(DEFAULT_SETTINGS.thirdSetSuperTiebreak, { nonNullable: true }),
    scoringKind: new FormControl<ScoringKind>(DEFAULT_SETTINGS.scoringKind, { nonNullable: true }),
    participants: new FormArray<ParticipantRow>([])
  });

  /** Paste box: one participant per line (syntax in `parseDrawParticipantPaste` and the page help). */
  readonly pasteControl = new FormControl('', { nonNullable: true });
  /** Tournament picker of `/admin/draw-planner`. */
  readonly pickerControl = new FormControl('', { nonNullable: true });

  readonly tournamentId = signal<string | null>(null);
  readonly busyAction = signal<DrawAction | null>(null);
  readonly showDeleteConfirm = signal(false);
  readonly pasteResult = signal<DrawParticipantPasteResult | null>(null);
  readonly importStatus = signal<ConfirmedImportStatus>('idle');
  /** Translation key of the last failed import. */
  readonly importErrorKey = signal<string | null>(null);
  /** Confirmed registrations waiting for the replace confirmation (the list already had rows). */
  readonly pendingImport = signal<DrawParticipantEntry[] | null>(null);
  readonly progress = signal(0);
  /** Match whose result dialog is open (F3). */
  readonly resultMatch = signal<DrawMatch | null>(null);
  readonly resultSaving = signal(false);
  /** Translation key of the last result save failure, shown inside the dialog. */
  readonly resultErrorKey = signal<string | null>(null);
  /** Chosen step; the schedule needs a saved draw (`shownTab`). */
  readonly activeTab = signal<DrawPlannerTab>('draw');
  /** The participants section can be collapsed; the choice is kept for the browser session (S6). */
  readonly participantsExpanded = signal(readParticipantsExpanded());
  private progressTimer: ReturnType<typeof setInterval> | null = null;

  /** Raw form value as a signal, so the computed state below follows every edit. */
  private readonly formValue = signal(this.form.getRawValue());
  private readonly formValid = signal(this.form.valid);

  readonly participationFormat = computed(() => this.formValue().participationFormat);
  readonly format = computed(() => this.formValue().format);
  readonly scoringKind = computed(() => this.formValue().scoringKind);

  readonly entries = computed<DrawParticipantEntry[]>(() => {
    const format = this.participationFormat();
    return this.formValue().participants.map(row => this.rowToEntry(row, format));
  });

  readonly issues = computed(() => validateDrawParticipantEntries(this.entries(), this.participationFormat()));

  readonly draw = this.planner.draw;
  readonly shownDraw = this.planner.shownDraw;
  readonly hasResults = this.planner.hasResults;
  readonly isPreview = computed(() => this.planner.preview() != null);
  readonly drawStatus = computed(() => this.draw()?.status ?? 'none');
  readonly isBusy = computed(() => this.busyAction() != null);
  readonly isGenerating = computed(() => this.busyAction() === 'preview' || this.busyAction() === 'regenerate');

  /** Preview, regenerate and save need a valid form and participant list, no results (D1) and no running action. */
  readonly canSubmit = computed(() =>
    this.formValid() && this.issues().length === 0 && !this.hasResults() && !this.isBusy());
  readonly canPublish = computed(() =>
    this.drawStatus() === 'draft' && !this.isPreview() && !this.isBusy());
  readonly canDelete = computed(() =>
    this.drawStatus() === 'draft' && !this.hasResults() && !this.isBusy());
  /**
   * Public link of the published draw (S8): shown as soon as it is published and while it stays published, so the
   * admin can review it and unpublish it to edit. Null for a draft or a private tournament (it is not public yet).
   * It is the tournament's public URL, the same link as the tournament form (round 3 L2); "Open" lands on its
   * Cuadros tab.
   */
  readonly publicDrawLink = computed(() => {
    const tournament = this.planner.tournament();
    if (this.drawStatus() !== 'published' || !tournament?.isPublic || !tournament.publicSlug) return null;
    return {
      url: this.publicLinks.shareUrl(tournament.publicSlug),
      openUrl: this.publicLinks.tabUrl(tournament.publicSlug, 'bracket')
    };
  });
  /** Published draw of a tournament whose page is not public: explain why nobody else sees it and how to fix it. */
  readonly publishedButPrivate = computed(() =>
    this.drawStatus() === 'published' && !!this.planner.tournament() && !this.planner.tournament()?.isPublic);
  /** The schedule works on the saved draw: without one the "Cronograma" step is disabled. */
  readonly scheduleAvailable = computed(() => this.draw() != null);
  readonly shownTab = computed<DrawPlannerTab>(() => this.activeTab() === 'schedule' && this.scheduleAvailable() ? 'schedule' : 'draw');
  /** Results are entered on the saved draw only, never on an unsaved preview. */
  readonly canEnterResults = computed(() => this.draw() != null && !this.isPreview());

  readonly participantColumns = computed<ChildGridColumn[]>(() => {
    const seed: ChildGridColumn = { key: 'seedRank', labelKey: 'adminDraw.participants.columns.seed', type: 'number', width: '8rem' };
    const club: ChildGridColumn = { key: 'separationKey', labelKey: 'adminDraw.participants.columns.club', type: 'text' };
    switch (this.participationFormat()) {
      case 'individual':
        return [{ key: 'member1', labelKey: 'adminDraw.participants.columns.player', type: 'text', required: true }, seed, club];
      case 'team':
        return [
          { key: 'displayName', labelKey: 'adminDraw.participants.columns.team', type: 'text', required: true },
          { key: 'teamMembers', labelKey: 'adminDraw.participants.columns.teamMembers', type: 'text', required: true },
          seed,
          club
        ];
      default:
        return [
          { key: 'member1', labelKey: 'adminDraw.participants.columns.player1', type: 'text', required: true },
          { key: 'member2', labelKey: 'adminDraw.participants.columns.player2', type: 'text', required: true },
          { key: 'displayName', labelKey: 'adminDraw.participants.columns.displayNameOptional', type: 'text' },
          seed,
          club
        ];
    }
  });

  readonly formatOptions = computed<ZhSelectOption[]>(() =>
    FORMATS.map(value => ({ value, label: this.t(`adminDraw.options.format.${value}`) })));
  readonly participationOptions = computed<ZhSelectOption[]>(() =>
    PARTICIPATION_FORMATS.map(value => ({ value, label: this.t(`adminDraw.options.participation.${value}`) })));
  readonly randomizationOptions = computed<ZhSelectOption[]>(() =>
    RANDOMIZATION_MODES.map(value => ({
      value, label: this.t(`adminDraw.randomization.mode.${value}`), description: this.t(`adminDraw.randomization.mode.${value}Hint`)
    })));
  /** Sets (padel, tennis) or goals (football, rugby, S3); the default comes from the tournament sport. */
  readonly scoringKindOptions = computed<ZhOptionCard[]>(() =>
    SCORING_KINDS.map(value => ({
      value,
      label: this.t(`adminDraw.options.scoringKind.${value}`),
      description: this.t(`adminDraw.options.scoringKind.${value}Hint`),
      icon: value === 'goals' ? 'sports_soccer' : 'sports_tennis',
      iconSource: 'material' as const
    })));
  readonly legsOptions = computed<ZhSelectOption[]>(() =>
    [1, 2].map(legs => ({ value: String(legs), label: this.t(`adminDraw.options.legs.${legs}`) })));
  readonly tournamentOptions = computed<ZhSelectOption[]>(() =>
    this.tournamentService.tournaments().map(tournament => ({ value: tournament.id, label: tournament.name })));

  /** Separation conflicts of the shown draw with participant names resolved. */
  readonly conflicts = computed(() => {
    const draw = this.shownDraw();
    if (!draw) return [];
    const names = new Map(draw.participants.map(participant => [participant.id, participant.displayName]));
    return draw.separationConflicts.map(conflict => ({
      key: conflict.key,
      kindKey: `adminDraw.conflicts.kind.${conflict.kind}`,
      names: conflict.participantIds.map(id => names.get(id) ?? id).join(', ')
    }));
  });

  readonly progressStageKey = computed(() => {
    const value = this.progress();
    if (value < 35) return 'adminDraw.progress.validating';
    if (value < 75) return 'adminDraw.progress.generating';
    return 'adminDraw.progress.rendering';
  });

  readonly helpSections: HelpSection[] = [
    { titleKey: 'adminDraw.help.overview.title', contentKey: 'adminDraw.help.overview.content' },
    {
      titleKey: 'adminDraw.help.steps.title',
      items: ['adminDraw.help.steps.step1', 'adminDraw.help.steps.step2', 'adminDraw.help.steps.step3', 'adminDraw.help.steps.step4']
    },
    {
      titleKey: 'adminDraw.help.paste.title',
      items: ['adminDraw.help.paste.pair', 'adminDraw.help.paste.individual', 'adminDraw.help.paste.team', 'adminDraw.help.paste.markers']
    },
    { titleKey: 'adminDraw.help.import.title', contentKey: 'adminDraw.help.import.content' },
    { titleKey: 'adminDraw.help.states.title', contentKey: 'adminDraw.help.states.content' },
    { titleKey: 'adminDraw.help.animation.title', contentKey: 'adminDraw.help.animation.content' },
    { titleKey: 'adminDraw.help.results.title', contentKey: 'adminDraw.help.results.content' },
    {
      titleKey: 'adminDraw.help.resultEntry.title',
      items: [
        'adminDraw.help.resultEntry.open',
        'adminDraw.help.resultEntry.sets',
        'adminDraw.help.resultEntry.superTiebreak',
        'adminDraw.help.resultEntry.goals',
        'adminDraw.help.resultEntry.statuses',
        'adminDraw.help.resultEntry.lock',
        'adminDraw.help.resultEntry.clear',
        'adminDraw.help.resultEntry.court',
        'adminDraw.help.resultEntry.concurrency'
      ]
    },
    { titleKey: 'adminDraw.help.visibility.title', contentKey: 'adminDraw.help.visibility.content' },
    {
      titleKey: 'adminDraw.help.schedule.title',
      items: [
        'adminDraw.help.schedule.duration',
        'adminDraw.help.schedule.slots',
        'adminDraw.help.schedule.generate',
        'adminDraw.help.schedule.edit',
        'adminDraw.help.schedule.publish'
      ]
    }
  ];

  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.syncFormState());
    this.form.statusChanges.pipe(takeUntilDestroyed()).subscribe(() => this.formValid.set(this.form.valid));
    this.pasteControl.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.pasteResult.set(null));
    this.pickerControl.valueChanges.pipe(takeUntilDestroyed()).subscribe(id => {
      if (id) void this.router.navigate(['/admin/tournaments', id, 'draw']);
    });
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(params => {
      const id = params.get('tournamentId');
      this.tournamentId.set(id);
      if (id) {
        void this.openTournament(id);
      } else {
        void this.tournamentService.loadTournaments();
      }
    });
    this.destroyRef.onDestroy(() => this.stopProgress());
    effect(() => {
      const shown = this.shownDraw();
      untracked(() => {
        if (this.animatedDraw && shown !== this.animatedDraw) {
          this.animatedDraw = null;
          this.drawShuffle()?.skip();
        }
      });
    });
  }

  /**
   * Plays the animated draw over the rendered grid ("Ver sorteo" and after every preview): papers in slot order, each
   * flying to its slot (a `data-draw-slot`, a match-card name or a table row of the result section). Never blocks
   * saving; under reduced motion the component ends at once.
   */
  playDraw(): void {
    const draw = this.shownDraw();
    const root = this.drawResult()?.nativeElement;
    const shuffle = this.drawShuffle();
    if (!draw || !root || !shuffle) return;
    this.animatedDraw = draw;
    shuffle.play({
      seed: draw.seed ?? '',
      papers: drawShufflePapers(draw, key => this.t(key)),
      target: (paper, used) => findDrawSlotTarget(root, paper, used)
    });
  }

  onDrawShuffleFinished(): void {
    this.animatedDraw = null;
  }

  get participants(): FormArray<ParticipantRow> {
    return this.form.controls.participants;
  }

  readonly createRow = (): ParticipantRow => this.buildRow();

  issueText(issue: DrawParticipantIssue, prefixKey: string): string {
    const message = interpolate(this.t(`adminDraw.participants.issues.${issue.key}`), {
      min: DRAW_MIN_PARTICIPANTS, max: DRAW_MAX_PARTICIPANTS
    });
    return issue.position == null ? message : `${interpolate(this.t(prefixKey), { n: issue.position })}: ${message}`;
  }

  countText(): string {
    return interpolate(this.t('adminDraw.participants.count'), {
      count: this.entries().length, min: DRAW_MIN_PARTICIPANTS, max: DRAW_MAX_PARTICIPANTS
    });
  }

  async reload(): Promise<void> {
    const id = this.tournamentId();
    if (id) await this.loadTournament(id);
  }

  /** Replaces the participant rows (paste import, loaded draw). */
  replaceParticipants(entries: DrawParticipantEntry[]): void {
    this.participants.clear({ emitEvent: false });
    entries.forEach(entry => this.participants.push(this.buildRow(entry), { emitEvent: false }));
    this.participants.updateValueAndValidity();
  }

  /** Opens a step; the schedule step stays closed until the draw is saved and loads the tournament courts. */
  setTab(tab: DrawPlannerTab): void {
    if (tab === 'schedule' && !this.scheduleAvailable()) return;
    this.activeTab.set(tab);
    if (tab === 'schedule') void this.planner.loadCourts();
  }

  /** Arrow keys, Home and End move between the available steps (ARIA tabs). */
  onTabKeydown(event: KeyboardEvent): void {
    const available = TABS.filter(tab => tab === 'draw' || this.scheduleAvailable());
    const index = available.indexOf(this.shownTab());
    const next = event.key === 'ArrowRight' ? (index + 1) % available.length
      : event.key === 'ArrowLeft' ? (index - 1 + available.length) % available.length
        : event.key === 'Home' ? 0
          : event.key === 'End' ? available.length - 1 : -1;
    if (next < 0) return;
    event.preventDefault();
    this.setTab(available[next]);
    (event.currentTarget as HTMLElement | null)?.querySelector<HTMLElement>(`[data-tab="${available[next]}"]`)?.focus();
  }

  toggleParticipants(): void {
    this.setParticipantsExpanded(!this.participantsExpanded());
  }

  /** A row was added (S7): the grid focuses its first field (Jugador 1); the section must be open to show it. */
  onParticipantAdded(): void {
    this.setParticipantsExpanded(true);
  }

  checkPaste(): void {
    this.pasteResult.set(parseDrawParticipantPaste(this.pasteControl.value, this.participationFormat()));
  }

  canImportPaste(): boolean {
    const result = this.pasteResult();
    return !!result && result.issues.length === 0 && result.entries.length > 0;
  }

  importPaste(mode: 'replace' | 'append'): void {
    const result = this.pasteResult();
    if (!result || !this.canImportPaste()) return;
    this.replaceParticipants(mode === 'replace' ? result.entries : [...this.entries(), ...result.entries]);
    this.pasteControl.setValue('');
    this.notifications.success('adminDraw.messages.pasteImported');
  }

  /**
   * Reads the confirmed registrations (S4: only confirmed ones reach the draw) and replaces the list with them, so a
   * repeated import never duplicates a pair or keeps one that is no longer confirmed. Existing rows are replaced only
   * after the confirm-dialog; rows can still be added or edited by hand afterwards.
   */
  async importConfirmed(): Promise<void> {
    if (this.hasResults() || this.importStatus() === 'loading') return;
    this.importStatus.set('loading');
    this.importErrorKey.set(null);
    try {
      const entries = drawEntriesFromParticipants(await this.planner.loadConfirmedParticipants());
      if (entries.length === 0) {
        this.importStatus.set('empty');
        return;
      }
      this.importStatus.set('idle');
      if (this.participants.length > 0) {
        this.pendingImport.set(entries);
      } else {
        this.applyImport(entries);
      }
    } catch (error) {
      this.importErrorKey.set(errorKeyOf(error));
      this.importStatus.set('error');
    }
  }

  confirmImport(): void {
    const entries = this.pendingImport();
    this.pendingImport.set(null);
    if (entries) this.applyImport(entries);
  }

  cancelImport(): void {
    this.pendingImport.set(null);
  }

  async preview(): Promise<void> {
    if (!this.canSubmit()) return;
    await this.run('preview', async () => {
      const preview = await this.planner.generatePreview(this.buildRequest());
      // Keep the seed the API used, so saving reproduces exactly the previewed draw.
      this.form.controls.seed.setValue(preview.seed ?? this.form.controls.seed.value);
      this.playDrawAfterRender();
    });
  }

  /** New random seed: clears the seed so the API picks one, then previews. */
  async regenerate(): Promise<void> {
    if (!this.canSubmit()) return;
    this.form.controls.seed.setValue('');
    await this.run('regenerate', async () => {
      const preview = await this.planner.generatePreview(this.buildRequest());
      this.form.controls.seed.setValue(preview.seed ?? '');
      this.playDrawAfterRender();
    });
  }

  async save(): Promise<void> {
    if (!this.canSubmit()) return;
    await this.run('save', async () => {
      const draw = await this.planner.saveDraft(this.buildRequest());
      this.form.controls.seed.setValue(draw.seed ?? this.form.controls.seed.value);
      this.notifications.success('adminDraw.messages.saved');
    });
  }

  async publish(): Promise<void> {
    if (!this.canPublish()) return;
    await this.run('publish', async () => {
      await this.planner.publish();
      this.notifications.success('adminDraw.messages.published');
    });
  }

  async unpublish(): Promise<void> {
    if (this.drawStatus() !== 'published' || this.isBusy()) return;
    await this.run('unpublish', async () => {
      await this.planner.unpublish();
      this.notifications.success('adminDraw.messages.unpublished');
    });
  }

  copyPublicDrawLink(): void {
    const slug = this.planner.tournament()?.publicSlug;
    if (slug) void this.publicLinks.copyShareUrl(slug);
  }

  requestDelete(): void {
    if (this.canDelete()) this.showDeleteConfirm.set(true);
  }

  cancelDelete(): void {
    this.showDeleteConfirm.set(false);
  }

  async confirmDelete(): Promise<void> {
    await this.run('delete', async () => {
      await this.planner.delete();
      this.showDeleteConfirm.set(false);
      this.notifications.success('adminDraw.messages.deleted');
    });
  }

  discardPreview(): void {
    this.planner.discardPreview();
  }

  /** Opens the result dialog for a match with both participants known; otherwise explains why it cannot. */
  openResult(match: DrawMatch): void {
    if (!this.canEnterResults() || this.resultSaving()) return;
    const availability = matchResultAvailability(match);
    if (availability !== 'available') {
      this.notifications.warning(`draws.errors.results.${availability}`);
      return;
    }
    this.resultErrorKey.set(null);
    this.resultMatch.set(match);
    void this.planner.loadCourts();
  }

  retryCourts(): void {
    void this.planner.loadCourts();
  }

  closeResult(): void {
    if (this.resultSaving()) return;
    this.resultMatch.set(null);
    this.resultErrorKey.set(null);
  }

  saveResult(body: TournamentDrawMatchResultRequest): Promise<void> {
    return this.recordResult(body, 'adminDraw.resultDialog.messages.saved');
  }

  clearResult(body: TournamentDrawMatchResultRequest): Promise<void> {
    return this.recordResult(body, 'adminDraw.resultDialog.messages.cleared');
  }

  /** Saves through the planner, which replaces the stored draw with the re-resolved response (bracket refresh). */
  private async recordResult(body: TournamentDrawMatchResultRequest, successKey: string): Promise<void> {
    const match = this.resultMatch();
    if (!match || this.resultSaving()) return;
    this.resultSaving.set(true);
    this.resultErrorKey.set(null);
    try {
      await this.planner.saveMatchResult(match.id, body);
      this.resultMatch.set(null);
      this.notifications.success(successKey);
    } catch (error) {
      const key = errorKeyOf(error);
      if (key === CONCURRENT_MODIFICATION_KEY) {
        this.resultMatch.set(null);
        await this.reloadAfterConflict();
      } else {
        this.resultErrorKey.set(key);
      }
    } finally {
      this.resultSaving.set(false);
    }
  }

  isFieldInvalid(name: 'seed' | 'legs' | 'groupCount' | 'groupSize' | 'qualifiersPerGroup'): boolean {
    const control = this.form.controls[name];
    return control.invalid && (control.dirty || control.touched);
  }

  /** The new preview is drawn once the grid is rendered, so the papers know where their slots are. */
  private playDrawAfterRender(): void {
    afterNextRender({ read: () => this.playDraw() }, { injector: this.injector });
  }

  private setParticipantsExpanded(expanded: boolean): void {
    this.participantsExpanded.set(expanded);
    try {
      sessionStorage.setItem(PARTICIPANTS_EXPANDED_KEY, String(expanded));
    } catch {
      // Storage unavailable (privacy mode): the state lasts for this page only.
    }
  }

  private applyImport(entries: DrawParticipantEntry[]): void {
    this.replaceParticipants(entries);
    this.notifications.success(interpolate(this.t('adminDraw.import.done'), { count: entries.length }));
  }

  /** Loads the tournament, then runs the import the address asks for (`?import=confirmed`, from registrations). */
  private async openTournament(id: string): Promise<void> {
    await this.loadTournament(id);
    if (this.route.snapshot?.queryParamMap?.get(DRAW_IMPORT_QUERY_PARAM) !== DRAW_IMPORT_CONFIRMED) return;
    // The import runs once: the parameter leaves the address so a reload does not repeat it
    void this.router.navigate(['/admin/tournaments', id, 'draw'], { replaceUrl: true });
    if (this.hasResults()) {
      this.notifications.warning(this.t('adminDraw.import.lockedByResults'));
      return;
    }
    await this.importConfirmed();
  }

  private async loadTournament(id: string): Promise<void> {
    this.importStatus.set('idle');
    this.importErrorKey.set(null);
    this.pendingImport.set(null);
    await this.planner.load(id);
    this.applyDraw(this.planner.draw(), this.planner.tournament());
  }

  /** Fills the form from the stored draw, or resets it to the defaults of the tournament. */
  private applyDraw(draw: TournamentDraw | null, tournament: Tournament | null): void {
    if (!draw) {
      this.form.patchValue({
        ...DEFAULT_SETTINGS,
        format: 'singleElimination',
        participationFormat: participationFormatFor(tournament),
        randomizationMode: 'seeded',
        seed: '',
        scoringKind: this.planner.sportScoringKind()
      }, { emitEvent: false });
      this.replaceParticipants([]);
      return;
    }

    const settings = drawFormatSettingsFromOptions(draw.options, DEFAULT_SETTINGS);
    const hasSeeds = draw.participants.some(participant => participant.seedRank != null);
    this.form.patchValue({
      ...settings,
      format: draw.format,
      participationFormat: draw.participationFormat,
      randomizationMode: draw.randomizationMode ?? (hasSeeds ? 'seeded' : 'random'),
      seed: draw.seed ?? ''
    }, { emitEvent: false });
    this.replaceParticipants(drawEntriesFromParticipants(draw.participants));
  }

  private buildRow(entry?: DrawParticipantEntry): ParticipantRow {
    const format = this.form?.controls.participationFormat.value ?? 'pair';
    const members = entry?.members ?? [];
    const defaultName = members.join(' / ');
    const displayName = entry && (format === 'team' || entry.displayName !== defaultName) ? entry.displayName : '';
    return new FormGroup({
      id: new FormControl<string | null>(entry?.id ?? null),
      displayName: new FormControl(format === 'individual' ? '' : displayName, { nonNullable: true }),
      member1: new FormControl(format === 'team' ? '' : members[0] ?? '', { nonNullable: true }),
      member2: new FormControl(format === 'team' ? '' : members[1] ?? '', { nonNullable: true }),
      teamMembers: new FormControl(format === 'team' ? members.join(' / ') : '', { nonNullable: true }),
      seedRank: new FormControl<number | null>(entry?.seedRank ?? null),
      separationKey: new FormControl(entry?.separationKey ?? '', { nonNullable: true }),
      registrationId: new FormControl<string | null>(entry?.registrationId ?? null)
    });
  }

  private rowToEntry(row: ReturnType<ParticipantRow['getRawValue']>, format: DrawParticipationFormat): DrawParticipantEntry {
    const seedRank = row.seedRank == null || (row.seedRank as unknown) === '' ? null : Number(row.seedRank);
    const separationKey = row.separationKey.trim() || null;
    const origin = row.registrationId ? { registrationId: row.registrationId } : {};
    if (format === 'individual') {
      const name = row.member1.trim();
      return { id: row.id, displayName: name, members: [name], seedRank, separationKey, ...origin };
    }
    if (format === 'team') {
      const members = row.teamMembers.split('/').map(member => member.trim()).filter(Boolean);
      return { id: row.id, displayName: row.displayName.trim(), members, seedRank, separationKey, ...origin };
    }
    const members = [row.member1.trim(), row.member2.trim()];
    return { id: row.id, displayName: row.displayName.trim() || members.join(' / '), members, seedRank, separationKey, ...origin };
  }

  private buildRequest(): TournamentDrawRequest {
    const value = this.form.getRawValue();
    const seed = value.seed.trim();
    return {
      format: value.format,
      participationFormat: value.participationFormat,
      randomization: seed ? { mode: value.randomizationMode, seed } : { mode: value.randomizationMode },
      options: drawOptionsForRequest(value.format, {
        thirdPlaceMatch: value.thirdPlaceMatch,
        legs: Number(value.legs),
        groupSizing: value.groupSizing,
        groupCount: Number(value.groupCount),
        groupSize: Number(value.groupSize),
        qualifiersPerGroup: Number(value.qualifiersPerGroup),
        thirdSetSuperTiebreak: value.thirdSetSuperTiebreak,
        scoringKind: value.scoringKind
      }),
      participants: toDrawRequestParticipants(this.entries())
    };
  }

  private async run(action: DrawAction, work: () => Promise<void>): Promise<void> {
    this.busyAction.set(action);
    if (action === 'preview' || action === 'regenerate') this.startProgress();
    try {
      await work();
    } catch (error) {
      const key = errorKeyOf(error);
      if (key === CONCURRENT_MODIFICATION_KEY) {
        this.showDeleteConfirm.set(false);
        await this.reloadAfterConflict();
      } else {
        this.notifications.error(key);
      }
    } finally {
      this.stopProgress();
      this.busyAction.set(null);
    }
  }

  /** D12: the draw changed elsewhere; explain it and show the stored draw again (the form follows it). */
  private async reloadAfterConflict(): Promise<void> {
    this.notifications.warning(CONCURRENT_MODIFICATION_KEY);
    await this.reload();
  }

  /** Simulated staged progress (planner rule): fast at first, slowing down near the end until the API answers. */
  private startProgress(): void {
    this.stopProgress();
    this.progress.set(8);
    this.progressTimer = setInterval(() => this.progress.update(value => value + (95 - value) * 0.12), 150);
  }

  private stopProgress(): void {
    if (this.progressTimer) {
      clearInterval(this.progressTimer);
      this.progressTimer = null;
    }
    this.progress.set(0);
  }

  private syncFormState(): void {
    this.formValue.set(this.form.getRawValue());
    this.formValid.set(this.form.valid);
  }

  private t(key: string): string {
    return this.i18n.translate(key);
  }
}
