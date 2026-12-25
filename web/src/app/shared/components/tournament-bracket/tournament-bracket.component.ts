import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { BreakpointObserver } from '@angular/cdk/layout';
import { map } from 'rxjs';
import { NgTemplateOutlet } from '@angular/common';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { I18nService } from '../../../core/i18n/i18n.service';
import { DrawMatch, TournamentDraw, normalizeTournamentDraw } from '../../../core/models/tournament-draw.model';
import { EmptyStateComponent } from '../empty-state/empty-state.component';
import { DrawMatchCardComponent } from './draw-match-card/draw-match-card.component';
import { DrawStandingsTableComponent } from './draw-standings-table/draw-standings-table.component';
import { DrawStatisticsTableComponent } from './draw-statistics-table/draw-statistics-table.component';
import { DrawMatchDetailComponent } from './draw-match-detail/draw-match-detail.component';
import { DrawKnockoutPhaseView, DrawMatchView, DrawRoundView, buildDrawView } from './draw-view.model';
import { DrawMatchListComponent, DrawMatchListGroup } from './draw-match-list/draw-match-list.component';
import { DrawOverviewStageComponent } from './draw-overview-stage/draw-overview-stage.component';
import {
  DrawViewMode,
  OVERVIEW_MAX_ZOOM,
  OVERVIEW_MIN_ZOOM,
  FullscreenKind,
  readStoredDrawViewMode,
  requestDrawFullscreen,
  stepZoom,
  storeDrawViewMode
} from './draw-overview.rules';

/** Same breakpoint as the `desktop` SCSS mixin (`src/styles/_mixins.scss`). */
const WIDE_QUERY = '(min-width: 960px)';
const WIDE_COLUMNS = 3;
const NARROW_COLUMNS = 1;
/** Hidden rounds offered on each side of the header bar: every one on wide screens, the nearest one on narrow ones. */
const NARROW_JUMPS_PER_SIDE = 1;

export type { DrawViewMode } from './draw-overview.rules';

export interface KnockoutColumn {
  round: DrawRoundView;
  /** Index of the round in the phase. */
  index: number;
  /** CSS grid column of the bracket viewport (column 1 holds the previous arrow). */
  gridColumn: number;
  headingId: string;
  /** Its matches feed the next column, which is visible: draw outgoing connectors. */
  feeds: boolean;
  /** Fed by the previous column, which is visible: draw incoming connectors. */
  fed: boolean;
}

/** A hidden round reachable from the header bar (S2): a compact button beside the visible round labels. */
export interface KnockoutRoundJump {
  round: DrawRoundView;
  index: number;
}

export interface KnockoutPage {
  columns: KnockoutColumn[];
  /** More rounds than columns: the round labels of the header bar are buttons that select a round. */
  selectable: boolean;
  /** Hidden rounds before the first visible one, shown at the start of the bar (nearest last). */
  before: KnockoutRoundJump[];
  /** Hidden rounds after the last visible one, shown at the end of the bar (nearest first). */
  after: KnockoutRoundJump[];
  columnCount: number;
  canPrevious: boolean;
  canNext: boolean;
  /** Grid column of the final when it is visible, for the third-place match. */
  thirdPlaceColumn: number | null;
}

let nextId = 0;

function browserStorage(): Storage | null {
  try {
    return typeof localStorage === 'undefined' ? null : localStorage;
  } catch {
    return null;
  }
}

/**
 * Shared, presentational draw view (D8): knockout bracket with paging and connectors, group stage tables and
 * matchdays, round robin, the bracket / list / overview switch (S1) and the match detail panel. No HTTP.
 */
@Component({
  selector: 'app-tournament-bracket',
  standalone: true,
  imports: [
    NgTemplateOutlet,
    MatIcon,
    TranslatePipe,
    EmptyStateComponent,
    DrawMatchCardComponent,
    DrawMatchListComponent,
    DrawOverviewStageComponent,
    DrawStandingsTableComponent,
    DrawStatisticsTableComponent,
    DrawMatchDetailComponent
  ],
  templateUrl: './tournament-bracket.component.html',
  styleUrl: './tournament-bracket.component.scss'
})
export class TournamentBracketComponent {
  private readonly i18n = inject(I18nService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly breakpoints = inject(BreakpointObserver);
  private readonly injector = inject(Injector);

  readonly draw = input<TournamentDraw | null>(null);
  /** Admin mode: activating a match emits `matchSelected` instead of opening the detail panel. */
  readonly interactive = input(false);
  /** Draw-local participant id to emphasise in cards and standings. */
  readonly highlightParticipantId = input<string | null>(null);
  /**
   * Shows "Estadísticas del torneo" below the draw (standings statistics S2): the public Resultados tab and the admin
   * results views turn it on.
   */
  readonly showStatistics = input(false);

  readonly matchSelected = output<DrawMatch>();

  readonly idPrefix = `draw-view-${nextId++}`;
  /** Mode chosen by the visitor or the host page; starts with the one remembered in this browser. */
  private readonly chosenMode = signal<DrawViewMode>(readStoredDrawViewMode(browserStorage()) ?? 'bracket');
  readonly selectedMatch = signal<DrawMatchView | null>(null);
  readonly announcement = signal('');

  /** Index of the first visible round per knockout phase. */
  private readonly startByPhase = signal<Record<string, number>>({});
  private returnFocusTo: HTMLElement | null = null;

  private readonly isWide = toSignal(this.breakpoints.observe(WIDE_QUERY).pipe(map(state => state.matches)), { initialValue: false });
  readonly visibleColumns = computed(() => (this.isWide() ? WIDE_COLUMNS : NARROW_COLUMNS));

  readonly view = computed(() => {
    const draw = this.draw();
    return buildDrawView(draw ? normalizeTournamentDraw(draw) : null, key => this.i18n.translate(key), this.highlightParticipantId());
  });

  /** Mode shown: the list only exists for knockout phases, so a draw without one shows the bracket instead. */
  readonly mode = computed<DrawViewMode>(() => {
    const mode = this.chosenMode();
    return mode === 'list' && !this.view().hasKnockout ? 'bracket' : mode;
  });

  /** Overview zoom on top of the fit (1 = whole phase on screen). */
  readonly zoom = signal(1);
  readonly zoomLabel = computed(() => `${Math.round(this.zoom() * 100)}%`);
  readonly canZoomIn = computed(() => this.zoom() < OVERVIEW_MAX_ZOOM);
  readonly canZoomOut = computed(() => this.zoom() > OVERVIEW_MIN_ZOOM);
  /** Overview shown fullscreen through the Fullscreen API (`native`) or the in-page fallback (`overlay`). */
  readonly fullscreen = signal<FullscreenKind | null>(null);
  private readonly root = viewChild<ElementRef<HTMLElement>>('root');
  private readonly fullscreenButton = viewChild<ElementRef<HTMLButtonElement>>('fullscreenButton');

  /** List mode groups per knockout phase: its rounds, then the third-place match. */
  readonly listGroups = computed(() => {
    const groups = new Map<string, DrawMatchListGroup[]>();
    for (const phase of this.view().phases) {
      if (phase.kind !== 'knockout') continue;
      const rounds: DrawMatchListGroup[] = phase.rounds.map(round => ({
        key: round.key,
        title: round.label,
        spokenTitle: round.spokenLabel,
        matches: round.matches
      }));
      if (phase.thirdPlace) {
        rounds.push({ key: `third-${phase.id}`, title: phase.thirdPlace.roundLabel, matches: [phase.thirdPlace] });
      }
      groups.set(phase.id, rounds);
    }
    return groups;
  });

  constructor() {
    const doc = this.host.nativeElement.ownerDocument;
    const onFullscreenChange = () => {
      if (this.fullscreen() === 'native' && !doc.fullscreenElement) this.fullscreenClosed();
    };
    const onKeydown = (event: KeyboardEvent) => {
      // Native fullscreen leaves on Escape by itself; the overlay does it here. An open match detail closes first.
      if (event.key === 'Escape' && this.fullscreen() === 'overlay' && !this.selectedMatch()) {
        event.preventDefault();
        void this.exitFullscreen();
      }
    };
    doc.addEventListener('fullscreenchange', onFullscreenChange);
    doc.addEventListener('keydown', onKeydown);
    inject(DestroyRef).onDestroy(() => {
      doc.removeEventListener('fullscreenchange', onFullscreenChange);
      doc.removeEventListener('keydown', onKeydown);
      if (this.fullscreen() === 'native' && doc.fullscreenElement === this.root()?.nativeElement) {
        void doc.exitFullscreen?.().catch(() => undefined);
      }
    });

    // Fullscreen belongs to the overview: leaving the mode (or the draw becoming empty) leaves fullscreen.
    effect(() => {
      if (this.mode() !== 'overview' || this.view().isEmpty) {
        untracked(() => {
          if (this.fullscreen()) void this.exitFullscreen();
        });
      }
    });
  }

  readonly knockoutPages = computed(() => {
    const pages = new Map<string, KnockoutPage>();
    for (const phase of this.view().phases) {
      if (phase.kind === 'knockout') {
        pages.set(phase.id, this.buildPage(phase));
      }
    }
    return pages;
  });

  page(phase: DrawKnockoutPhaseView): KnockoutPage {
    return this.knockoutPages().get(phase.id) ?? this.buildPage(phase);
  }

  /** The visitor picked a mode: it applies and is remembered in this browser for the next draws. */
  setMode(mode: DrawViewMode): void {
    this.chosenMode.set(mode);
    storeDrawViewMode(browserStorage(), mode);
  }

  /** The host page shows a mode for its context (results tab = list) without changing the remembered one. */
  showMode(mode: DrawViewMode): void {
    this.chosenMode.set(mode);
  }

  /** Back to the remembered mode (bracket when none was chosen). */
  restoreMode(): void {
    this.chosenMode.set(readStoredDrawViewMode(browserStorage()) ?? 'bracket');
  }

  zoomIn(): void {
    this.zoom.set(stepZoom(this.zoom(), 1));
  }

  zoomOut(): void {
    this.zoom.set(stepZoom(this.zoom(), -1));
  }

  resetZoom(): void {
    this.zoom.set(1);
  }

  /** Keyboard zoom on the overview: `+` / `-` step, `0` fits again. */
  onOverviewKeydown(event: KeyboardEvent): void {
    if (event.ctrlKey || event.metaKey || event.altKey) return;
    const actions: Record<string, () => void> = { '+': () => this.zoomIn(), '=': () => this.zoomIn(), '-': () => this.zoomOut(), '0': () => this.resetZoom() };
    const action = actions[event.key];
    if (action) {
      event.preventDefault();
      action();
    }
  }

  async toggleFullscreen(): Promise<void> {
    if (this.fullscreen()) {
      await this.exitFullscreen();
      return;
    }
    const root = this.root()?.nativeElement;
    if (!root) return;
    this.fullscreen.set(await requestDrawFullscreen(root));
    this.focusFullscreenButton();
  }

  async exitFullscreen(): Promise<void> {
    const kind = this.fullscreen();
    if (!kind) return;
    const doc = this.host.nativeElement.ownerDocument;
    if (kind === 'native' && doc.fullscreenElement) {
      // `fullscreenchange` completes the exit; if the browser refuses, close the state anyway.
      try {
        await doc.exitFullscreen();
      } catch {
        this.fullscreenClosed();
      }
      if (this.fullscreen()) this.fullscreenClosed();
      return;
    }
    this.fullscreenClosed();
  }

  previous(phase: DrawKnockoutPhaseView): void {
    this.movePage(phase, -1);
  }

  next(phase: DrawKnockoutPhaseView): void {
    this.movePage(phase, 1);
  }

  /**
   * Header bar selector (S2): shows the round, as the first visible column when the rounds after it fill the page; a
   * visible round keeps the view. The focus moves to the label of the selected round, since its jump button is gone.
   */
  selectRound(phase: DrawKnockoutPhaseView, index: number): void {
    const size = this.visibleColumns();
    const start = this.startIndex(phase);
    if (index >= start && index < start + size) return;
    this.setStart(phase, Math.min(index, Math.max(0, phase.rounds.length - size)));
    const headingId = `${this.idPrefix}-${phase.rounds[index].key}`;
    afterNextRender(() => {
      this.host.nativeElement.ownerDocument.getElementById(headingId)?.querySelector<HTMLElement>('button')?.focus();
    }, { injector: this.injector });
  }

  jumpLabel(round: DrawRoundView): string {
    return this.i18n.translate('bracket.rounds.show').replace('{round}', round.spokenLabel ?? round.label);
  }

  onViewportKeydown(event: Event, phase: DrawKnockoutPhaseView, step: -1 | 1): void {
    if (this.movePage(phase, step)) {
      event.preventDefault();
      (event.currentTarget as HTMLElement | null)?.focus();
    }
  }

  onMatchActivated(match: DrawMatchView, trigger: HTMLElement): void {
    if (this.interactive()) {
      // The host's result dialog lives outside the fullscreen element, where it would stay hidden.
      if (this.fullscreen() === 'native') void this.exitFullscreen();
      this.matchSelected.emit(match.source);
      return;
    }
    this.returnFocusTo = trigger;
    this.selectedMatch.set(match);
  }

  closeDetail(): void {
    this.selectedMatch.set(null);
    const target = this.returnFocusTo;
    this.returnFocusTo = null;
    if (target && this.host.nativeElement.contains(target)) {
      target.focus();
    }
  }

  restingText(names: string[]): string {
    return this.i18n.translate('bracket.matchday.resting').replace('{names}', names.join(', '));
  }

  standingsCaption(label: string): string {
    return this.i18n.translate('bracket.standings.caption').replace('{group}', label);
  }

  private fullscreenClosed(): void {
    this.fullscreen.set(null);
    this.focusFullscreenButton();
  }

  private focusFullscreenButton(): void {
    afterNextRender(() => this.fullscreenButton()?.nativeElement.focus(), { injector: this.injector });
  }

  private movePage(phase: DrawKnockoutPhaseView, step: -1 | 1): boolean {
    const current = this.page(phase);
    if ((step < 0 && !current.canPrevious) || (step > 0 && !current.canNext)) {
      return false;
    }
    this.setStart(phase, Math.max(0, this.startIndex(phase) + step * this.visibleColumns()));
    return true;
  }

  private setStart(phase: DrawKnockoutPhaseView, start: number): void {
    this.startByPhase.update(starts => ({ ...starts, [phase.id]: start }));
    const labels = this.page(phase).columns.map(column => column.round.spokenLabel ?? column.round.label).join(', ');
    this.announcement.set(this.i18n.translate('bracket.paging.status').replace('{rounds}', labels));
  }

  private startIndex(phase: DrawKnockoutPhaseView): number {
    return Math.min(Math.max(this.startByPhase()[phase.id] ?? 0, 0), Math.max(0, phase.rounds.length - 1));
  }

  private buildPage(phase: DrawKnockoutPhaseView): KnockoutPage {
    const size = this.visibleColumns();
    const start = this.startIndex(phase);
    const visible = phase.rounds.slice(start, start + size);
    const lastIndex = phase.rounds.length - 1;
    const jumps = this.isWide() ? phase.rounds.length : NARROW_JUMPS_PER_SIDE;
    const toJump = (round: DrawRoundView, index: number): KnockoutRoundJump => ({ round, index });
    const before = phase.rounds.map(toJump).slice(Math.max(0, start - jumps), start);
    const after = phase.rounds.map(toJump).slice(start + visible.length, start + visible.length + jumps);

    const columns = visible.map((round, offset) => ({
      round,
      index: start + offset,
      gridColumn: offset + 2,
      headingId: `${this.idPrefix}-${round.key}`,
      feeds: offset < visible.length - 1,
      fed: offset > 0
    }));

    const finalColumn = start + visible.length - 1 === lastIndex && visible.length > 0 ? columns[columns.length - 1].gridColumn : null;
    return {
      columns,
      selectable: phase.rounds.length > size,
      before,
      after,
      columnCount: size,
      canPrevious: start > 0,
      canNext: start + size <= lastIndex,
      thirdPlaceColumn: phase.thirdPlace ? finalColumn : null
    };
  }
}
