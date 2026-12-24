import { Component, ElementRef, OnDestroy, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { FormatDatePipe } from '../../pipes/format-date.pipe';
import { SportIconComponent } from '../sport-icon/sport-icon.component';
import { StatusBadgeComponent } from '../status-badge/status-badge.component';
import { I18nService } from '../../../core/i18n/i18n.service';
import { Tournament } from '../../../core/models/tournament.model';
import { Sport } from '../../../core/models/sport.model';
import {
  TOURNAMENT_PICKER_BADGES,
  TOURNAMENT_PICKER_STATUSES,
  TournamentPickerFilter,
  TournamentPickerStatus,
  compareTournamentsByRecency,
  matchesTournamentQuery,
  tournamentPickerStatus
} from './tournament-picker.model';

/** Typing settles for this long before the list is filtered again. */
export const TOURNAMENT_PICKER_DEBOUNCE_MS = 200;

interface PickerOption {
  tournament: Tournament;
  status: TournamentPickerStatus;
  sport: Sport | null;
}

let nextId = 0;

function interpolate(template: string, params: Record<string, string | number>): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? String(params[name]) : match));
}

/**
 * Backoffice tournament search picker (S10 of `odd/tasks/registration-and-admin-polish.md`): a combobox that filters
 * the given tournaments by name while typing (debounced, accent-insensitive), status chips (open, in progress,
 * upcoming, finished) and a listbox with the most recent first showing sport icon, dates, status and the registration
 * count when the page knows it. Keyboard: arrows, Home, End, Enter, Escape, like the public player search.
 * Presentational: the page owns the tournaments, the selection and what is remembered.
 */
@Component({
  selector: 'zh-tournament-picker',
  standalone: true,
  imports: [MatIcon, TranslatePipe, FormatDatePipe, SportIconComponent, StatusBadgeComponent],
  templateUrl: './zh-tournament-picker.component.html',
  styleUrl: './zh-tournament-picker.component.scss'
})
export class ZhTournamentPickerComponent implements OnDestroy {
  private readonly i18n = inject(I18nService);
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');
  private debounceTimer: ReturnType<typeof setTimeout> | null = null;

  /** Tournaments to choose from (already scoped by the page, e.g. to the active organization). */
  readonly tournaments = input.required<Tournament[]>();
  /** Id of the chosen tournament. */
  readonly value = input<string | null>(null);
  /** Sports catalog, to show each tournament's icon; a tournament without a known sport shows a trophy. */
  readonly sports = input<Sport[]>([]);
  /** Registrations per tournament id, shown when known. */
  readonly registrationCounts = input<Readonly<Record<string, number>>>({});
  readonly loading = input(false);
  readonly labelKey = input('tournamentPicker.label');
  /** UTC calendar day `YYYY-MM-DD` the statuses are read against. */
  readonly today = input(new Date().toISOString().slice(0, 10));
  readonly inputId = input(`zh-tournament-picker-${nextId++}`);

  readonly selected = output<string>();

  readonly filters: TournamentPickerFilter[] = ['all', ...TOURNAMENT_PICKER_STATUSES];
  readonly badges = TOURNAMENT_PICKER_BADGES;

  /** What the person typed since the field took the focus. */
  readonly query = signal('');
  /** The query the list is filtered with, after the debounce. */
  readonly appliedQuery = signal('');
  /** The person typed since the field took the focus: the field shows the query, not the chosen name. */
  readonly dirty = signal(false);
  readonly open = signal(false);
  readonly statusFilter = signal<TournamentPickerFilter>('all');
  readonly activeIndex = signal(-1);

  readonly listboxId = computed(() => `${this.inputId()}-listbox`);
  readonly statusRegionId = computed(() => `${this.inputId()}-status`);

  readonly selectedTournament = computed(() => this.tournaments().find(t => t.id === this.value()) ?? null);

  readonly displayValue = computed(() => (this.dirty() ? this.query() : this.selectedTournament()?.name ?? ''));

  /** Tournaments matching the applied query, most recent first, with their status and sport. */
  private readonly matching = computed<PickerOption[]>(() => {
    const today = this.today();
    const sports = new Map(this.sports().map(s => [s.id, s]));
    const query = this.appliedQuery();
    return this.tournaments()
      .filter(t => matchesTournamentQuery(t, query))
      .sort(compareTournamentsByRecency)
      .map(tournament => ({ tournament, status: tournamentPickerStatus(tournament, today), sport: sports.get(tournament.sportId) ?? null }));
  });

  /** Matches per status chip; `all` counts every match. */
  readonly statusCounts = computed<Record<TournamentPickerFilter, number>>(() => {
    const counts: Record<TournamentPickerFilter, number> = { all: 0, open: 0, inProgress: 0, upcoming: 0, finished: 0 };
    for (const option of this.matching()) {
      counts.all++;
      counts[option.status]++;
    }
    return counts;
  });

  readonly options = computed<PickerOption[]>(() => {
    const filter = this.statusFilter();
    return filter === 'all' ? this.matching() : this.matching().filter(option => option.status === filter);
  });

  readonly expanded = computed(() => this.open() && !this.loading());

  readonly activeDescendant = computed(() =>
    this.expanded() && this.activeIndex() >= 0 ? this.optionId(this.activeIndex()) : null);

  /** Polite summary for screen readers: how many tournaments the list shows. */
  readonly resultsText = computed(() => {
    if (!this.expanded()) return '';
    const count = this.options().length;
    const key = count === 0 ? 'tournamentPicker.results.none' : count === 1 ? 'tournamentPicker.results.one' : 'tournamentPicker.results.other';
    return interpolate(this.i18n.translate(key), { count });
  });

  ngOnDestroy(): void {
    if (this.debounceTimer) clearTimeout(this.debounceTimer);
  }

  optionId(index: number): string {
    return `${this.inputId()}-option-${index}`;
  }

  registrationsText(tournamentId: string): string {
    const count = this.registrationCounts()[tournamentId];
    if (count == null) return '';
    return interpolate(this.i18n.translate(count === 1 ? 'tournamentPicker.registrations.one' : 'tournamentPicker.registrations.other'), { count });
  }

  onFocus(): void {
    if (this.open()) return;
    this.openList();
    // The chosen name stays visible and selected: typing replaces it
    this.field().nativeElement.select();
  }

  onInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.query.set(value);
    this.dirty.set(true);
    this.open.set(true);
    if (this.debounceTimer) clearTimeout(this.debounceTimer);
    this.debounceTimer = setTimeout(() => {
      this.debounceTimer = null;
      this.appliedQuery.set(value);
      this.activeIndex.set(this.options().length ? 0 : -1);
    }, TOURNAMENT_PICKER_DEBOUNCE_MS);
  }

  onKeydown(event: KeyboardEvent): void {
    const count = this.options().length;
    switch (event.key) {
      case 'ArrowDown':
      case 'ArrowUp':
        event.preventDefault();
        if (!this.expanded()) {
          this.openList();
          return;
        }
        if (count === 0) return;
        this.activeIndex.set(event.key === 'ArrowDown'
          ? (this.activeIndex() + 1) % count
          : (this.activeIndex() - 1 + count) % count);
        return;
      case 'Home':
      case 'End':
        if (!this.expanded() || count === 0) return;
        event.preventDefault();
        this.activeIndex.set(event.key === 'Home' ? 0 : count - 1);
        return;
      case 'Enter': {
        if (!this.expanded()) return;
        event.preventDefault();
        const option = this.options()[this.activeIndex()];
        if (option) this.choose(option.tournament);
        return;
      }
      case 'Escape':
        if (this.expanded()) {
          event.preventDefault();
          this.close();
        }
        return;
    }
  }

  /** The list closes when the focus leaves the picker (chips and options are part of it). */
  onFocusOut(event: FocusEvent, host: HTMLElement): void {
    const next = event.relatedTarget as Node | null;
    if (!next || !host.contains(next)) this.close();
  }

  setStatusFilter(filter: TournamentPickerFilter): void {
    this.statusFilter.set(filter);
    this.open.set(true);
    this.activeIndex.set(this.options().length ? 0 : -1);
  }

  choose(tournament: Tournament): void {
    this.close();
    if (tournament.id !== this.value()) this.selected.emit(tournament.id);
  }

  hover(index: number): void {
    this.activeIndex.set(index);
  }

  /** Options take the pointer press without moving the focus off the field. */
  keepFocus(event: Event): void {
    event.preventDefault();
  }

  private openList(): void {
    this.open.set(true);
    const selectedIndex = this.options().findIndex(option => option.tournament.id === this.value());
    this.activeIndex.set(selectedIndex >= 0 ? selectedIndex : this.options().length ? 0 : -1);
  }

  private close(): void {
    if (this.debounceTimer) clearTimeout(this.debounceTimer);
    this.debounceTimer = null;
    this.open.set(false);
    this.dirty.set(false);
    this.query.set('');
    this.appliedQuery.set('');
    this.activeIndex.set(-1);
  }
}
