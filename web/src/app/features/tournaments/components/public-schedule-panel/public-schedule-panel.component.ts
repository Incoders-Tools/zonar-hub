import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { TranslatePluralPipe } from '../../../../shared/pipes/translate-plural.pipe';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PublicScheduleItem } from '../../../../core/models/public-tournament.model';
import { PublicTournamentService } from '../../../../core/services/public-tournament.service';
import { LoadingStateComponent } from '../../../../shared/components/loading-state/loading-state.component';
import { ErrorStateComponent } from '../../../../shared/components/error-state/error-state.component';
import { ScheduleDayView, buildScheduleDays } from './public-schedule.view';

export type PublicScheduleState = 'loading' | 'loaded' | 'error';

let nextId = 0;

/**
 * Public "Programación" view (match scheduling S5): the scheduled matches of the published draw grouped by day, with
 * the time, court, round, participants and the result once played, and a day filter when the schedule spans several
 * days. Reads `GET /api/public/tournaments/{slug}/schedule` through `PublicTournamentService.getSchedule`. Without
 * scheduled matches it shows the host's projected empty state. A new `refreshToken` (the live draw's last update)
 * reloads it quietly: the last schedule stays on screen, and a failed refresh keeps it.
 */
@Component({
  selector: 'app-public-schedule-panel',
  standalone: true,
  imports: [MatIcon, TranslatePipe, TranslatePluralPipe, LoadingStateComponent, ErrorStateComponent],
  templateUrl: './public-schedule-panel.component.html',
  styleUrl: './public-schedule-panel.component.scss'
})
export class PublicSchedulePanelComponent {
  private readonly i18n = inject(I18nService);
  private readonly publicTournaments = inject(PublicTournamentService);
  private requestedSlug: string | null = null;
  private requestId = 0;

  readonly slug = input.required<string>();
  /** Any value that changes when the schedule may have changed (the live draw's `updatedAt`). */
  readonly refreshToken = input<unknown>(null);

  readonly idPrefix = `public-schedule-${nextId++}`;
  readonly state = signal<PublicScheduleState>('loading');
  readonly errorKey = signal('common.unexpectedError');
  readonly items = signal<PublicScheduleItem[]>([]);
  private readonly selectedDay = signal<string | null>(null);

  readonly days = computed<ScheduleDayView[]>(() =>
    buildScheduleDays(this.items(), this.i18n.locale(), key => this.i18n.translate(key)));
  /** The chosen day, or null (all days) when none is chosen or it left the schedule. */
  readonly activeDay = computed(() => {
    const day = this.selectedDay();
    return day && this.days().some(entry => entry.date === day) ? day : null;
  });
  readonly visibleDays = computed(() => {
    const day = this.activeDay();
    return day ? this.days().filter(entry => entry.date === day) : this.days();
  });

  constructor() {
    effect(() => {
      const slug = this.slug();
      this.refreshToken();
      untracked(() => void this.load(slug));
    });
  }

  selectDay(date: string | null): void {
    this.selectedDay.set(date);
  }

  retry(): void {
    void this.load(this.slug());
  }

  /** A first load shows the loading state; once loaded, the same slug reloads quietly. */
  private async load(slug: string): Promise<void> {
    const sameSlug = slug === this.requestedSlug;
    // The first request of this slug is still running: a refresh now would only repeat it.
    if (sameSlug && this.state() === 'loading') return;
    const quiet = sameSlug && this.state() === 'loaded';
    this.requestedSlug = slug;
    const requestId = ++this.requestId;
    if (!quiet) {
      this.state.set('loading');
      this.items.set([]);
      this.selectedDay.set(null);
    }
    try {
      const items = await this.publicTournaments.getSchedule(slug);
      if (requestId !== this.requestId) return;
      this.items.set(items);
      this.state.set('loaded');
    } catch (error) {
      if (requestId !== this.requestId || quiet) return;
      this.errorKey.set(error instanceof Error ? error.message : 'common.unexpectedError');
      this.state.set('error');
    }
  }
}
