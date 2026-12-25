import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../../shared/pipes/translate.pipe';
import { AsyncButtonComponent } from '../../../../../shared/components/async-button/async-button.component';
import { LoadingStateComponent } from '../../../../../shared/components/loading-state/loading-state.component';
import { ErrorStateComponent } from '../../../../../shared/components/error-state/error-state.component';
import { EmptyStateComponent } from '../../../../../shared/components/empty-state/empty-state.component';
import { ZhSwitchComponent } from '../../../../../shared/components/zh-switch/zh-switch.component';
import { ZhOptionCard, ZhOptionCardsComponent, ZhOptionCardsValue } from '../../../../../shared/components/zh-option-cards/zh-option-cards.component';
import { ZhSelectOption } from '../../../../../shared/components/zh-select/zh-select.component';
import { CourtSlotsEditorComponent } from '../../../../../shared/components/court-slots-editor/court-slots-editor.component';
import { ScheduleTimelineBlock, ScheduleTimelineComponent } from '../../../../../shared/components/schedule-timeline/schedule-timeline.component';
import { ScheduleMatchDialogComponent } from '../schedule-match-dialog/schedule-match-dialog.component';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { NotificationService } from '../../../../../core/services/notification.service';
import { DrawCourtsStatus } from '../../../../../core/services/draw-planner.service';
import { DrawScheduleService } from '../../../../../core/services/draw-schedule.service';
import {
  CourtSlot,
  DrawCourt,
  MATCH_DURATION_DEFAULT,
  MATCH_DURATION_MAX,
  MATCH_DURATION_MIN,
  ScheduleMatchUpdate,
  ScheduleWarning,
  Tournament,
  TournamentDraw,
  availabilityWeekday,
  isValidMatchDuration,
  registrationTournamentDays
} from '../../../../../core/models';
import {
  ScheduleMatchInfo,
  openScheduleMatches,
  scheduleConflicts,
  scheduleDays,
  scheduleMatches
} from '../../../../../core/services/draw-schedule-rules';

type ScheduleAction = 'duration' | 'slots' | 'generate' | 'match';

function errorKeyOf(error: unknown): string {
  return error instanceof Error ? error.message : 'common.unexpectedError';
}

function format(template: string, params: Record<string, string | number>): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? String(params[name]) : match));
}

function durationValidator(control: { value: unknown }) {
  return isValidMatchDuration(control.value) ? null : { matchDuration: true };
}

/**
 * "Cronograma" step of the draw planner (match scheduling, S2 and S5) for the saved draw: match duration, court slots
 * per day, "Generar cronograma" (keeping locked matches or not), the day timeline with conflicts and warnings, the
 * matches the engine could not place with their reason, and the edit dialog to place, move, lock or unschedule one
 * match. The schedule is public together with the published draw.
 */
@Component({
  selector: 'app-draw-schedule-panel',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatIcon,
    TranslatePipe,
    AsyncButtonComponent,
    LoadingStateComponent,
    ErrorStateComponent,
    EmptyStateComponent,
    ZhSwitchComponent,
    ZhOptionCardsComponent,
    CourtSlotsEditorComponent,
    ScheduleTimelineComponent,
    ScheduleMatchDialogComponent
  ],
  providers: [DrawScheduleService],
  templateUrl: './draw-schedule-panel.component.html',
  styleUrl: './draw-schedule-panel.component.scss'
})
export class DrawSchedulePanelComponent {
  protected readonly schedule = inject(DrawScheduleService);
  private readonly notifications = inject(NotificationService);
  private readonly i18n = inject(I18nService);

  readonly tournament = input.required<Tournament>();
  /** The saved draw whose matches are scheduled. */
  readonly draw = input.required<TournamentDraw>();
  /** Courts of the tournament (`GET draw/courts`), loaded by the page. */
  readonly courts = input<DrawCourt[]>([]);
  readonly courtsStatus = input<DrawCourtsStatus>('ready');

  readonly courtsRetried = output<void>();

  readonly durationMin = MATCH_DURATION_MIN;
  readonly durationMax = MATCH_DURATION_MAX;

  readonly durationControl = new FormControl<number | null>(MATCH_DURATION_DEFAULT, { validators: [Validators.required, durationValidator] });
  readonly keepLockedControl = new FormControl(true, { nonNullable: true });

  readonly busy = signal<ScheduleAction | null>(null);
  /** The duration the schedule uses: the tournament's stored value, then the last saved one. */
  readonly savedDuration = signal(MATCH_DURATION_DEFAULT);
  readonly slotsErrorKey = signal<string | null>(null);
  readonly selectedDay = signal('');
  /** Match whose edit dialog is open. */
  readonly editingMatchId = signal<string | null>(null);
  readonly matchErrorKey = signal<string | null>(null);
  /** Match of the last manual move that returned warnings, shown above the timeline. */
  readonly lastWarned = signal<string | null>(null);

  readonly days = computed(() => registrationTournamentDays(this.tournament().startDate, this.tournament().endDate));
  readonly matches = computed(() => {
    this.i18n.locale();
    return scheduleMatches(this.draw(), key => this.i18n.translate(key));
  });
  private readonly matchById = computed(() => new Map(this.matches().map(match => [match.id, match])));

  readonly entries = computed(() => this.schedule.schedule().items.filter(entry => this.matchById().has(entry.matchId)));
  readonly conflicts = computed(() => scheduleConflicts(this.entries(), this.matches()));
  readonly openMatches = computed(() => openScheduleMatches(this.matches(), this.entries(), this.schedule.schedule().unplaced));
  readonly allDays = computed(() => scheduleDays(this.days(), this.entries()));

  readonly summary = computed(() => format(this.t('adminSchedule.schedule.summary'), {
    scheduled: this.entries().length, total: this.matches().length
  }));

  /** What each match breaks: conflicts found in the schedule, then the API warnings of its last move. */
  readonly flags = computed(() => {
    const flags = new Map<string, ScheduleWarning[]>();
    this.conflicts().forEach((conflicts, matchId) => flags.set(matchId, [...conflicts]));
    this.schedule.warnings().forEach((warnings, matchId) =>
      flags.set(matchId, [...new Set([...(flags.get(matchId) ?? []), ...warnings])]));
    return flags;
  });
  readonly flaggedCount = computed(() => [...this.flags().keys()].filter(id => this.entries().some(entry => entry.matchId === id)).length);

  readonly dayOptions = computed<ZhOptionCard[]>(() => {
    this.i18n.locale();
    const counts = new Map<string, number>();
    this.entries().forEach(entry => counts.set(entry.date, (counts.get(entry.date) ?? 0) + 1));
    return this.allDays().map(day => ({
      value: day,
      label: this.dayLabel(day),
      ...(counts.get(day) ? { badge: String(counts.get(day)) } : {})
    }));
  });
  readonly daySelectOptions = computed<ZhSelectOption[]>(() => this.dayOptions().map(({ value, label }) => ({ value, label })));

  readonly blocks = computed<ScheduleTimelineBlock[]>(() => {
    const day = this.selectedDay();
    return this.entries().filter(entry => entry.date === day).map(entry => {
      const match = this.matchById().get(entry.matchId)!;
      const flags = this.flags().get(entry.matchId) ?? [];
      return {
        id: entry.matchId,
        courtId: entry.courtId,
        start: entry.start,
        end: entry.end,
        title: match.roundLabel,
        detail: this.versus(match),
        locked: entry.locked,
        flagged: flags.length > 0,
        flagLabel: flags.map(flag => this.t(`adminSchedule.warnings.${flag}`)).join(' '),
        tone: match.roundIndex
      };
    });
  });
  readonly dayWindows = computed(() => this.schedule.slots().filter(slot => slot.date === this.selectedDay()));
  readonly timelineCourts = computed(() => {
    const listed = this.courts().map(court => ({ id: court.id, name: court.name }));
    // A match on a court that is no longer listed still shows, on its own lane
    const extra = [...new Set(this.blocks().map(block => block.courtId))]
      .filter(id => !listed.some(court => court.id === id))
      .map(id => ({ id, name: this.t('adminSchedule.schedule.unknownCourt') }));
    return [...listed, ...extra];
  });
  readonly timelineLabel = computed(() => format(this.t('adminSchedule.schedule.dayLabel'), { day: this.dayLabel(this.selectedDay()) }));

  readonly editingMatch = computed(() => {
    const id = this.editingMatchId();
    return id ? this.matchById().get(id) ?? null : null;
  });
  readonly editingEntry = computed(() => this.entries().find(entry => entry.matchId === this.editingMatchId()) ?? null);
  readonly editingWarnings = computed(() => this.schedule.warnings().get(this.editingMatchId() ?? '') ?? []);

  readonly lastWarnedMatch = computed(() => {
    const id = this.lastWarned();
    const warnings = id ? this.schedule.warnings().get(id) : undefined;
    const match = id ? this.matchById().get(id) : undefined;
    return match && warnings?.length ? { match, warnings } : null;
  });

  /** Why "Generar cronograma" is disabled, or null when it can run. */
  readonly generateBlockerKey = computed(() => {
    if (this.matches().length === 0) return 'adminSchedule.generate.noMatches';
    if (this.schedule.slots().length === 0) return 'adminSchedule.generate.noSlots';
    return null;
  });

  constructor() {
    effect(() => {
      const tournament = this.tournament();
      untracked(() => {
        const duration = tournament.matchDurationMinutes ?? MATCH_DURATION_DEFAULT;
        this.savedDuration.set(duration);
        this.durationControl.reset(duration);
        void this.schedule.load(tournament.id);
      });
    });
    // Keep a shown day: the first day with matches, else the first tournament day
    effect(() => {
      const days = this.allDays();
      const entries = this.entries();
      untracked(() => {
        if (days.includes(this.selectedDay())) return;
        this.selectedDay.set(days.find(day => entries.some(entry => entry.date === day)) ?? days[0] ?? '');
      });
    });
  }

  dayLabel(day: string): string {
    if (!day) return '';
    return `${this.t(`availability.weekday.short.${availabilityWeekday(day)}`)} ${day.slice(8, 10)}/${day.slice(5, 7)}`;
  }

  versus(match: ScheduleMatchInfo): string {
    return `${match.homeName} ${this.t('adminDraw.resultDialog.versus')} ${match.awayName}`;
  }

  durationInvalid(): boolean {
    return this.durationControl.invalid && (this.durationControl.dirty || this.durationControl.touched);
  }

  canSaveDuration(): boolean {
    return this.durationControl.valid && Number(this.durationControl.value) !== this.savedDuration() && this.busy() == null;
  }

  selectDay(value: ZhOptionCardsValue): void {
    if (typeof value === 'string' && value) this.selectedDay.set(value);
  }

  reload(): void {
    void this.schedule.load(this.tournament().id);
  }

  retryCourts(): void {
    this.courtsRetried.emit();
  }

  async saveDuration(): Promise<void> {
    if (!this.canSaveDuration()) return;
    const minutes = Number(this.durationControl.value);
    await this.run('duration', async () => {
      const tournament = await this.schedule.saveMatchDuration(minutes);
      const saved = tournament.matchDurationMinutes ?? minutes;
      this.savedDuration.set(saved);
      this.durationControl.reset(saved);
      this.notifications.success('adminSchedule.duration.saved');
    });
  }

  async saveSlots(slots: CourtSlot[]): Promise<void> {
    if (this.busy()) return;
    this.slotsErrorKey.set(null);
    this.busy.set('slots');
    try {
      await this.schedule.saveSlots(slots);
      this.notifications.success('adminSchedule.slots.saved');
    } catch (error) {
      this.slotsErrorKey.set(errorKeyOf(error));
    } finally {
      this.busy.set(null);
    }
  }

  async generate(): Promise<void> {
    if (this.busy() || this.generateBlockerKey()) return;
    await this.run('generate', async () => {
      await this.schedule.generate(this.keepLockedControl.value);
      this.lastWarned.set(null);
      const open = this.openMatches().length;
      this.notifications[open > 0 ? 'warning' : 'success'](format(this.t('adminSchedule.generate.done'), {
        scheduled: this.entries().length, unplaced: open
      }));
    });
  }

  openMatch(matchId: string): void {
    if (this.busy()) return;
    this.matchErrorKey.set(null);
    this.editingMatchId.set(matchId);
  }

  closeMatch(): void {
    if (this.busy() === 'match') return;
    this.editingMatchId.set(null);
    this.matchErrorKey.set(null);
  }

  async saveMatch(update: ScheduleMatchUpdate): Promise<void> {
    const matchId = this.editingMatchId();
    if (!matchId || this.busy()) return;
    await this.runMatch(async () => {
      const warnings = await this.schedule.updateMatch(matchId, update, this.savedDuration());
      this.editingMatchId.set(null);
      this.selectedDay.set(update.date);
      if (warnings.length > 0) {
        this.lastWarned.set(matchId);
        this.notifications.warning('adminSchedule.dialog.savedWithWarnings');
      } else {
        if (this.lastWarned() === matchId) this.lastWarned.set(null);
        this.notifications.success('adminSchedule.dialog.saved');
      }
    });
  }

  async unscheduleMatch(): Promise<void> {
    const matchId = this.editingMatchId();
    if (!matchId || this.busy()) return;
    await this.runMatch(async () => {
      await this.schedule.unscheduleMatch(matchId);
      this.editingMatchId.set(null);
      if (this.lastWarned() === matchId) this.lastWarned.set(null);
      this.notifications.success('adminSchedule.dialog.unscheduled');
    });
  }

  private async runMatch(work: () => Promise<void>): Promise<void> {
    this.busy.set('match');
    this.matchErrorKey.set(null);
    try {
      await work();
    } catch (error) {
      this.matchErrorKey.set(errorKeyOf(error));
    } finally {
      this.busy.set(null);
    }
  }

  private async run(action: ScheduleAction, work: () => Promise<void>): Promise<void> {
    this.busy.set(action);
    try {
      await work();
    } catch (error) {
      this.notifications.error(errorKeyOf(error));
    } finally {
      this.busy.set(null);
    }
  }

  private t(key: string): string {
    return this.i18n.translate(key);
  }
}
