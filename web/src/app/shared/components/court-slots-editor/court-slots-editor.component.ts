import { Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { AsyncButtonComponent } from '../async-button/async-button.component';
import { ZhOptionCard, ZhOptionCardsComponent, ZhOptionCardsValue } from '../zh-option-cards/zh-option-cards.component';
import { I18nService } from '../../../core/i18n/i18n.service';
import { availabilityWeekday } from '../../../core/models/registration-availability.model';
import {
  CourtSlot,
  CourtSlotIssue,
  courtSlotIssues,
  minutesToTime,
  sortCourtSlots,
  timeToMinutes
} from '../../../core/models/tournament-schedule.model';

/** A court the slots can use. */
export interface CourtSlotsEditorCourt {
  id: string;
  name: string;
}

/** Quick windows of a day; "Tarde" and "Noche" touch at 19:00, which is not an overlap. */
export interface CourtSlotPreset {
  key: 'morning' | 'afternoon' | 'night' | 'allDay';
  start: string;
  end: string;
}

export const COURT_SLOT_PRESETS: readonly CourtSlotPreset[] = [
  { key: 'morning', start: '09:00', end: '13:00' },
  { key: 'afternoon', start: '14:00', end: '19:00' },
  { key: 'night', start: '19:00', end: '23:00' },
  { key: 'allDay', start: '09:00', end: '23:00' }
];

type SlotGroup = FormGroup<{
  courtId: FormControl<string>;
  date: FormControl<string>;
  start: FormControl<string>;
  end: FormControl<string>;
}>;

/** A new window starts when the court's last window of the day ends, or at 09:00, and lasts four hours. */
const FIRST_START = 9 * 60;
const NEW_WINDOW_MINUTES = 4 * 60;

let nextId = 0;

/**
 * Court slots of a tournament (match scheduling, S2): for each tournament day and each court, the windows in which
 * matches can be played. One day is edited at a time (day chips); each court lists its windows with start and end
 * times, quick presets and a remove button; a day's windows can be copied to other days. Validated like the API
 * (`courtSlotIssues`); "Guardar franjas" emits the whole set, the host saves it (PUT replaces the set) and passes back
 * `saving` and the translated `errorKey`. A new `slots` value (the stored set) resets the editor.
 */
@Component({
  selector: 'zh-court-slots-editor',
  standalone: true,
  imports: [ReactiveFormsModule, MatIcon, TranslatePipe, AsyncButtonComponent, ZhOptionCardsComponent],
  templateUrl: './court-slots-editor.component.html',
  styleUrl: './court-slots-editor.component.scss'
})
export class CourtSlotsEditorComponent {
  private readonly i18n = inject(I18nService);
  private readonly destroyRef = inject(DestroyRef);

  /** Tournament days (`YYYY-MM-DD`) in order. */
  readonly days = input<string[]>([]);
  readonly courts = input<CourtSlotsEditorCourt[]>([]);
  /** The stored set. */
  readonly slots = input<CourtSlot[]>([]);
  readonly saving = input(false);
  /** Translation key of the last save failure. */
  readonly errorKey = input<string | null>(null);
  readonly inputId = input(`zh-court-slots-${nextId++}`);

  readonly saved = output<CourtSlot[]>();

  readonly presets = COURT_SLOT_PRESETS;
  readonly form = new FormArray<SlotGroup>([]);

  readonly selectedDay = signal<string>('');
  /** Days chosen as the target of "Copiar a". */
  readonly copyTargets = signal<string[]>([]);
  /** The person changed something since the stored set was loaded. */
  readonly dirty = signal(false);
  private readonly value = signal<CourtSlot[]>([]);

  readonly issues = computed(() => courtSlotIssues(this.value(), {
    days: this.days(),
    courtIds: this.courts().map(court => court.id)
  }));
  readonly issueCount = computed(() => Object.keys(this.issues()).length);
  /** Labels of the days with a window to fix, so an issue on another day than the shown one can be found. */
  readonly issueDays = computed(() => {
    this.i18n.locale();
    const dates = new Set(Object.keys(this.issues()).map(index => this.value()[Number(index)]?.date ?? ''));
    return [...dates].filter(Boolean).sort().map(date => this.dayLabel(date)).join(', ');
  });
  /** Windows of a court or day the tournament no longer has: they cannot be shown in a lane, only removed. */
  readonly staleCount = computed(() =>
    Object.values(this.issues()).filter(issue => issue === 'unknownCourt' || issue === 'outsideTournament').length);
  readonly canSave = computed(() => this.dirty() && this.issueCount() === 0 && !this.saving());

  /** Slots per day, for the day chips. */
  private readonly countByDay = computed(() => {
    const counts = new Map<string, number>();
    this.value().forEach(slot => counts.set(slot.date, (counts.get(slot.date) ?? 0) + 1));
    return counts;
  });

  readonly dayOptions = computed<ZhOptionCard[]>(() => {
    this.i18n.locale();
    const counts = this.countByDay();
    return this.days().map(day => ({
      value: day,
      label: this.dayLabel(day),
      ...(counts.get(day) ? { badge: String(counts.get(day)) } : {})
    }));
  });

  readonly copyOptions = computed<ZhOptionCard[]>(() =>
    this.dayOptions().filter(option => option.value !== this.selectedDay()).map(({ value, label }) => ({ value, label })));

  /** Indexes of the form rows of the selected day, per court, by start time. */
  readonly rowsByCourt = computed(() => {
    const day = this.selectedDay();
    const rows = this.value()
      .map((slot, index) => ({ slot, index }))
      .filter(row => row.slot.date === day)
      .sort((a, b) => a.slot.start.localeCompare(b.slot.start));
    return new Map(this.courts().map(court => [court.id, rows.filter(row => row.slot.courtId === court.id).map(row => row.index)]));
  });

  readonly selectedDayHasSlots = computed(() => (this.countByDay().get(this.selectedDay()) ?? 0) > 0);

  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.sync());
    // The stored set (first load, after a save) replaces the edits
    effect(() => {
      const slots = this.slots();
      untracked(() => this.reset(slots));
    });
    // Keep a valid selected day when the tournament days arrive or change
    effect(() => {
      const days = this.days();
      untracked(() => {
        if (!days.includes(this.selectedDay())) this.selectedDay.set(days[0] ?? '');
        this.copyTargets.update(targets => targets.filter(day => days.includes(day)));
      });
    });
  }

  dayLabel(day: string): string {
    return `${this.i18n.translate(`availability.weekday.short.${availabilityWeekday(day)}`)} ${day.slice(8, 10)}/${day.slice(5, 7)}`;
  }

  fieldId(index: number, field: string): string {
    return `${this.inputId()}-${field}-${index}`;
  }

  issueKey(index: number): string | null {
    const issue: CourtSlotIssue | undefined = this.issues()[index];
    return issue ? `courtSlotsEditor.issues.${issue}` : null;
  }

  rows(courtId: string): number[] {
    return this.rowsByCourt().get(courtId) ?? [];
  }

  group(index: number): SlotGroup {
    return this.form.at(index);
  }

  selectDay(value: ZhOptionCardsValue): void {
    if (typeof value === 'string' && value) {
      this.selectedDay.set(value);
      this.copyTargets.update(targets => targets.filter(day => day !== value));
    }
  }

  setCopyTargets(value: ZhOptionCardsValue): void {
    this.copyTargets.set(Array.isArray(value) ? value : []);
  }

  /** Adds a window to the court on the selected day, after its last window. */
  addWindow(courtId: string): void {
    const last = this.rows(courtId).map(index => this.value()[index].end).sort().at(-1);
    const start = last ? Math.min(timeToMinutes(last), 23 * 60) : FIRST_START;
    this.push({ courtId, date: this.selectedDay(), start: minutesToTime(start), end: minutesToTime(start + NEW_WINDOW_MINUTES) });
  }

  /** Adds the preset window to one court, or to every court when `courtId` is null; an identical window is not repeated. */
  applyPreset(preset: CourtSlotPreset, courtId: string | null): void {
    const day = this.selectedDay();
    const courts = courtId ? [courtId] : this.courts().map(court => court.id);
    for (const id of courts) {
      const exists = this.value().some(slot => slot.courtId === id && slot.date === day && slot.start === preset.start && slot.end === preset.end);
      if (!exists) this.push({ courtId: id, date: day, start: preset.start, end: preset.end });
    }
  }

  removeWindow(index: number): void {
    this.form.removeAt(index);
    this.dirty.set(true);
  }

  /** Every court of the selected day loses its windows. */
  clearDay(): void {
    const day = this.selectedDay();
    for (let index = this.form.length - 1; index >= 0; index--) {
      if (this.form.at(index).controls.date.value === day) this.form.removeAt(index, { emitEvent: false });
    }
    this.form.updateValueAndValidity();
    this.dirty.set(true);
  }

  /** Removes the windows of courts or days the tournament no longer has. */
  removeStale(): void {
    const issues = this.issues();
    for (let index = this.form.length - 1; index >= 0; index--) {
      if (issues[index] === 'unknownCourt' || issues[index] === 'outsideTournament') this.form.removeAt(index, { emitEvent: false });
    }
    this.form.updateValueAndValidity();
    this.dirty.set(true);
  }

  /** The target days get exactly the windows of the selected day (their own windows are replaced). */
  copyToTargets(): void {
    const source = this.selectedDay();
    const targets = new Set(this.copyTargets());
    if (targets.size === 0) return;
    const kept = this.value().filter(slot => !targets.has(slot.date));
    const copies = this.value().filter(slot => slot.date === source)
      .flatMap(slot => [...targets].map(date => ({ ...slot, date })));
    this.reset(sortCourtSlots([...kept, ...copies]), true);
    this.copyTargets.set([]);
  }

  save(): void {
    if (!this.canSave()) return;
    this.saved.emit(sortCourtSlots(this.value()));
  }

  private push(slot: CourtSlot): void {
    this.form.push(slotGroup(slot));
    this.dirty.set(true);
  }

  private reset(slots: CourtSlot[], dirty = false): void {
    this.form.clear({ emitEvent: false });
    slots.forEach(slot => this.form.push(slotGroup(slot), { emitEvent: false }));
    this.form.markAsPristine();
    this.form.updateValueAndValidity();
    this.sync();
    this.dirty.set(dirty);
  }

  private sync(): void {
    this.value.set(this.form.getRawValue());
    // Any edit after the load (typed times included) makes the set saveable
    if (this.form.dirty) this.dirty.set(true);
  }
}

function slotGroup(slot: CourtSlot): SlotGroup {
  return new FormGroup({
    courtId: new FormControl(slot.courtId, { nonNullable: true }),
    date: new FormControl(slot.date, { nonNullable: true }),
    start: new FormControl(slot.start, { nonNullable: true }),
    end: new FormControl(slot.end, { nonNullable: true })
  });
}
