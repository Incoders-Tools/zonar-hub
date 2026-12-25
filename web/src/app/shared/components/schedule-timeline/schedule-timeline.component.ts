import { Component, computed, input, output } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { minutesToTime, timeToMinutes } from '../../../core/models/tournament-schedule.model';
import { timelineRange } from '../../../core/services/draw-schedule-rules';

export interface ScheduleTimelineCourt {
  id: string;
  name: string;
}

/** One match on the timeline; texts come translated from the host. */
export interface ScheduleTimelineBlock {
  id: string;
  courtId: string;
  /** `HH:mm`. */
  start: string;
  end: string;
  /** Round of the match ("Semifinales"). */
  title: string;
  /** Participants ("Gil / Paz vs Ruiz / Sosa"). */
  detail: string;
  locked: boolean;
  /** The match has a conflict or a warning: it is outlined and the reason is in `flagLabel`. */
  flagged: boolean;
  flagLabel?: string;
  /** Round tone, 0–3 (`--zh-draw-zone-a..d`). */
  tone: number;
}

/** A window in which a court can be used that day; the timeline lights it. */
export interface ScheduleTimelineWindow {
  courtId: string;
  start: string;
  end: string;
}

interface PositionedBlock extends ScheduleTimelineBlock {
  left: number;
  width: number;
  ariaLabel: string;
}

/**
 * Day timeline of a schedule (match scheduling, S5): one lane per court, time running left to right, the court's
 * open windows lit and every match as a block at its start with its length. Each block is a button: selecting it
 * emits its id (the host opens the edit dialog), so every action has a keyboard path. Small screens get the same day
 * as an agenda list ordered by time.
 */
@Component({
  selector: 'zh-schedule-timeline',
  standalone: true,
  imports: [MatIcon, TranslatePipe],
  templateUrl: './schedule-timeline.component.html',
  styleUrl: './schedule-timeline.component.scss'
})
export class ScheduleTimelineComponent {
  readonly courts = input<ScheduleTimelineCourt[]>([]);
  readonly blocks = input<ScheduleTimelineBlock[]>([]);
  readonly windows = input<ScheduleTimelineWindow[]>([]);
  readonly selectedId = input<string | null>(null);
  /** Accessible name of the timeline region ("Cronograma del sábado 01/12"). */
  readonly label = input('');

  readonly blockSelected = output<string>();

  readonly range = computed(() => timelineRange(this.windows(), this.blocks()));

  /** Whole hours on the time axis, with their position in percent. */
  readonly hours = computed(() => {
    const { start, end } = this.range();
    const hours: { label: string; left: number }[] = [];
    for (let minute = start; minute < end; minute += 60) {
      hours.push({ label: minutesToTime(minute), left: this.percent(minute) });
    }
    return hours;
  });

  readonly hourCount = computed(() => (this.range().end - this.range().start) / 60);

  private readonly courtNames = computed(() => new Map(this.courts().map(court => [court.id, court.name])));

  private readonly positioned = computed<PositionedBlock[]>(() => this.blocks().map(block => {
    const left = this.percent(timeToMinutes(block.start));
    const right = this.percent(timeToMinutes(block.end || block.start));
    return {
      ...block,
      left,
      width: Math.max(right - left, 1),
      ariaLabel: [`${block.start}–${block.end}`, this.courtNames().get(block.courtId) ?? '', block.title, block.detail, block.flagLabel ?? '']
        .filter(Boolean).join('. ')
    };
  }));

  /** Blocks and lit windows of each court. */
  readonly lanes = computed(() => this.courts().map(court => ({
    court,
    blocks: this.positioned().filter(block => block.courtId === court.id),
    windows: this.windows().filter(window => window.courtId === court.id).map(window => {
      const left = this.percent(timeToMinutes(window.start));
      return { left, width: this.percent(timeToMinutes(window.end)) - left };
    })
  })));

  /** Agenda: every block by start time, then by court order. */
  readonly agenda = computed(() => {
    const order = new Map(this.courts().map((court, index) => [court.id, index]));
    return [...this.positioned()]
      .sort((a, b) => a.start.localeCompare(b.start) || (order.get(a.courtId) ?? 0) - (order.get(b.courtId) ?? 0))
      .map(block => ({ ...block, courtName: this.courtNames().get(block.courtId) ?? '' }));
  });

  select(id: string): void {
    this.blockSelected.emit(id);
  }

  private percent(minute: number): number {
    const { start, end } = this.range();
    return ((Math.min(Math.max(minute, start), end) - start) / (end - start)) * 100;
  }
}
