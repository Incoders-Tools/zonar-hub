import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { AsyncButtonComponent } from '../../../../shared/components/async-button/async-button.component';
import { HelpButtonComponent, HelpSection } from '../../../../shared/components/help-button/help-button.component';
import { ZhSelectComponent, ZhSelectOption } from '../../../../shared/components/zh-select/zh-select.component';
import { ZhOptionCard, ZhOptionCardsComponent, ZhOptionCardsValue } from '../../../../shared/components/zh-option-cards/zh-option-cards.component';
import { LoadingStateComponent } from '../../../../shared/components/loading-state/loading-state.component';
import { ErrorStateComponent } from '../../../../shared/components/error-state/error-state.component';
import { EmptyStateComponent } from '../../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../../shared/components/status-badge/status-badge.component';
import { DrawMatchListComponent } from '../../../../shared/components/tournament-bracket/draw-match-list/draw-match-list.component';
import { DrawStatisticsTableComponent } from '../../../../shared/components/tournament-bracket/draw-statistics-table/draw-statistics-table.component';
import { buildDrawView } from '../../../../shared/components/tournament-bracket/draw-view.model';
import { MatchResultDialogComponent } from '../admin-draw-planner-page/match-result-dialog/match-result-dialog.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { DrawPlannerService } from '../../../../core/services/draw-planner.service';
import { TournamentService } from '../../../../core/services/tournament.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { PublicTournamentLinkService } from '../../../../core/services/public-tournament-link.service';
import { matchResultAvailability } from '../../../../core/services/match-result-rules';
import { DrawMatch, TournamentDrawMatchResultRequest } from '../../../../core/models';
import {
  RESULTS_STATUS_FILTERS,
  ResultsStatusFilter,
  countMatches,
  defaultResultsTournamentId,
  drawMatchGroups,
  filterMatchGroups
} from './results-page.rules';

/** D12: another user changed the draw since it was read; the page reloads it. */
const CONCURRENT_MODIFICATION_KEY = 'draws.errors.concurrent_modification';

function errorKeyOf(error: unknown): string {
  return error instanceof Error ? error.message : 'common.unexpectedError';
}

function localToday(): string {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
}

/**
 * Admin results screen (S2) at `/admin/results/:tournamentId`: the matches of the tournament's saved draw grouped by
 * round, filtered by status (pending / played / all) and participant, with the same result dialog and API call as the
 * draw page. Without a tournament id (`/admin/results`) it opens the most recent active tournament.
 */
@Component({
  selector: 'app-admin-results-page',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatIcon,
    TranslatePipe,
    AsyncButtonComponent,
    HelpButtonComponent,
    ZhSelectComponent,
    ZhOptionCardsComponent,
    LoadingStateComponent,
    ErrorStateComponent,
    EmptyStateComponent,
    StatusBadgeComponent,
    DrawMatchListComponent,
    DrawStatisticsTableComponent,
    MatchResultDialogComponent
  ],
  providers: [DrawPlannerService],
  templateUrl: './admin-results-page.component.html',
  styleUrl: './admin-results-page.component.scss'
})
export class AdminResultsPageComponent {
  protected readonly planner = inject(DrawPlannerService);
  protected readonly tournamentService = inject(TournamentService);
  private readonly notifications = inject(NotificationService);
  private readonly publicLinks = inject(PublicTournamentLinkService);
  private readonly i18n = inject(I18nService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly pickerControl = new FormControl('', { nonNullable: true });
  readonly searchControl = new FormControl('', { nonNullable: true });

  readonly tournamentId = signal<string | null>(null);
  readonly statusFilter = signal<ResultsStatusFilter>('pending');
  /** Match whose result dialog is open. */
  readonly resultMatch = signal<DrawMatch | null>(null);
  readonly resultSaving = signal(false);
  /** Translation key of the last result save failure, shown inside the dialog. */
  readonly resultErrorKey = signal<string | null>(null);

  private readonly search = toSignal(this.searchControl.valueChanges, { initialValue: '' });

  readonly draw = this.planner.draw;
  readonly tournament = this.planner.tournament;
  readonly drawStatus = computed(() => this.draw()?.status ?? 'none');
  /** The shown tournament is the one in the address: a refresh keeps the list visible while it reloads. */
  readonly loadedCurrent = computed(() => !!this.tournament() && this.tournament()?.id === this.tournamentId());

  readonly tournamentOptions = computed<ZhSelectOption[]>(() =>
    this.tournamentService.tournaments().map(tournament => ({ value: tournament.id, label: tournament.name })));

  private readonly groups = computed(() => {
    const view = buildDrawView(this.draw(), key => this.t(key));
    return drawMatchGroups(view, (group, round) => `${group} · ${round}`);
  });

  readonly counts = computed(() => countMatches(this.groups(), this.search()));
  readonly visibleGroups = computed(() => filterMatchGroups(this.groups(), this.statusFilter(), this.search()));
  readonly hasMatches = computed(() => this.counts().all > 0 || this.search().trim() !== '');

  readonly filterOptions = computed<ZhOptionCard[]>(() => {
    const counts = this.counts();
    return RESULTS_STATUS_FILTERS.map(value => ({ value, label: `${this.t(`adminResults.filters.${value}`)} (${counts[value]})` }));
  });

  /** Public draw link: only for a published draw of a public tournament with a share slug. */
  readonly publicLink = computed(() => {
    const tournament = this.tournament();
    if (this.drawStatus() !== 'published' || !tournament?.isPublic || !tournament.publicSlug) return null;
    return this.publicLinks.tabUrl(tournament.publicSlug, 'bracket');
  });

  readonly helpSections: HelpSection[] = [
    { titleKey: 'adminResults.help.overview.title', contentKey: 'adminResults.help.overview.content' },
    {
      titleKey: 'adminResults.help.steps.title',
      items: ['adminResults.help.steps.pick', 'adminResults.help.steps.filter', 'adminResults.help.steps.enter', 'adminResults.help.steps.public']
    },
    { titleKey: 'adminResults.help.draw.title', contentKey: 'adminResults.help.draw.content' },
    { titleKey: 'adminResults.help.integration.title', contentKey: 'adminResults.help.integration.content' }
  ];

  constructor() {
    this.pickerControl.valueChanges.pipe(takeUntilDestroyed()).subscribe(id => {
      if (id && id !== this.tournamentId()) void this.router.navigate(['/admin/results', id]);
    });
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(params => {
      const id = params.get('tournamentId');
      this.tournamentId.set(id);
      void this.open(id);
    });
  }

  setStatusFilter(value: ZhOptionCardsValue): void {
    if (typeof value === 'string' && (RESULTS_STATUS_FILTERS as readonly string[]).includes(value)) {
      this.statusFilter.set(value as ResultsStatusFilter);
    }
  }

  clearSearch(): void {
    this.searchControl.setValue('');
  }

  /** Reads the draw again (results recorded elsewhere, for example by the integration API). */
  async refresh(): Promise<void> {
    const id = this.tournamentId();
    if (id) await this.planner.load(id);
  }

  /** Opens the result dialog for a match with both participants known; otherwise explains why it cannot. */
  openResult(match: DrawMatch): void {
    if (!this.draw() || this.resultSaving()) return;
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

  /** Same call as the draw page: the planner replaces the stored draw with the re-resolved response, so the list follows. */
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
        this.notifications.warning(CONCURRENT_MODIFICATION_KEY);
        await this.refresh();
      } else {
        this.resultErrorKey.set(key);
      }
    } finally {
      this.resultSaving.set(false);
    }
  }

  /** Loads the picker list once; without an id, moves to the default tournament (or stays on the empty picker). */
  private async open(id: string | null): Promise<void> {
    if (id) {
      this.pickerControl.setValue(id, { emitEvent: false });
      if (this.tournamentService.tournaments().length === 0 && !this.tournamentService.loading()) {
        void this.tournamentService.loadTournaments();
      }
      await this.planner.load(id);
      return;
    }
    await this.tournamentService.loadTournaments();
    const defaultId = defaultResultsTournamentId(this.tournamentService.tournaments(), localToday());
    if (defaultId) void this.router.navigate(['/admin/results', defaultId], { replaceUrl: true });
  }

  private t(key: string): string {
    return this.i18n.translate(key);
  }
}
