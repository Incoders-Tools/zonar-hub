import { Component, computed, inject, input, model, signal } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { ZhOptionCard, ZhOptionCardsComponent, ZhOptionCardsValue } from '../../../../shared/components/zh-option-cards/zh-option-cards.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import {
  AVAILABILITY_MAX_WINDOWS,
  AvailabilityKind,
  AvailabilityProblem,
  AvailabilityWindow,
  ParticipantAvailability,
  availabilityWindowProblem,
  sortAvailabilityWindows,
  tournamentDays
} from '../../../../core/models';

/** Quick time ranges the visitor adds with one press. */
export interface AvailabilityPreset {
  key: 'morning' | 'afternoon' | 'night';
  icon: string;
  start: string;
  end: string;
}

export const AVAILABILITY_PRESETS: readonly AvailabilityPreset[] = [
  { key: 'morning', icon: 'wb_twilight', start: '08:00', end: '12:00' },
  { key: 'afternoon', icon: 'wb_sunny', start: '12:00', end: '18:00' },
  { key: 'night', icon: 'dark_mode', start: '18:00', end: '23:00' }
];

/** Problems of an add attempt: the API rules, plus no day chosen. */
export type AvailabilityAddProblem = AvailabilityProblem | 'noDay';

/** Starting value: "when we can play" with no windows, which the wizard sends as no availability at all. */
export function emptyAvailability(): ParticipantAvailability {
  return { kind: 'available', windows: [] };
}

interface WindowView {
  window: AvailabilityWindow;
  label: string;
  removeLabel: string;
}

interface DayGroup {
  date: string;
  label: string;
  windows: WindowView[];
}

/**
 * Availability of the pair, player or team being registered (`odd/tasks/registration-and-admin-polish.md`, S5): the
 * visitor says whether the windows are when they can or cannot play, picks one or more tournament days, and adds a
 * quick range (morning, afternoon, night) or a custom one. Every add is checked against the API rules (at most 20
 * windows, inside the tournament dates, start before end, no overlap on the same day); a refused add changes nothing.
 * Presentational: the value is a two-way `model`, the wizard sends it.
 */
@Component({
  selector: 'app-registration-availability',
  standalone: true,
  imports: [MatIcon, TranslatePipe, ZhOptionCardsComponent],
  templateUrl: './registration-availability.component.html',
  styleUrl: './registration-availability.component.scss'
})
export class RegistrationAvailabilityComponent {
  private readonly i18n = inject(I18nService);

  /** Tournament dates, `YYYY-MM-DD`; every window must fall within them. */
  readonly startDate = input.required<string>();
  readonly endDate = input.required<string>();
  readonly disabled = input(false);
  readonly value = model<ParticipantAvailability>(emptyAvailability());

  readonly presets = AVAILABILITY_PRESETS;
  readonly maxWindows = AVAILABILITY_MAX_WINDOWS;
  readonly days = computed(() => tournamentDays({ startDate: this.startDate(), endDate: this.endDate() }));
  /** Days the next add applies to; a one-day tournament starts with that day chosen. */
  private readonly pickedDays = signal<string[] | null>(null);
  readonly selectedDays = computed(() => this.pickedDays() ?? (this.days().length === 1 ? [...this.days()] : []));
  readonly start = signal('');
  readonly end = signal('');
  readonly problem = signal<AvailabilityAddProblem | null>(null);
  /** Polite announcement of the last add or removal. */
  readonly announcement = signal('');

  readonly kindOptions = computed<ZhOptionCard[]>(() => {
    this.i18n.locale();
    const t = (key: string) => this.i18n.translate(key);
    return [
      { value: 'available', label: t('registration.public.availability.kind.available'),
        description: t('registration.public.availability.kind.availableHint'), icon: 'event_available', iconSource: 'material' },
      { value: 'unavailable', label: t('registration.public.availability.kind.unavailable'),
        description: t('registration.public.availability.kind.unavailableHint'), icon: 'event_busy', iconSource: 'material' }
    ];
  });
  readonly dayOptions = computed<ZhOptionCard[]>(() => this.days().map(day => ({ value: day, label: this.dayLabel(day) })));
  readonly windows = computed(() => this.value().windows);
  readonly full = computed(() => this.windows().length >= AVAILABILITY_MAX_WINDOWS);
  readonly groups = computed<DayGroup[]>(() => {
    const groups: DayGroup[] = [];
    for (const window of sortAvailabilityWindows(this.windows())) {
      let group = groups.find(g => g.date === window.date);
      if (!group) groups.push(group = { date: window.date, label: this.dayLabel(window.date), windows: [] });
      const label = `${window.start} – ${window.end}`;
      group.windows.push({
        window,
        label,
        removeLabel: this.i18n.translate('registration.public.availability.remove').replace('{window}', `${group.label} ${label}`)
      });
    }
    return groups;
  });
  readonly countText = computed(() => this.i18n.translate('registration.public.availability.count')
    .replace('{count}', String(this.windows().length)).replace('{max}', String(AVAILABILITY_MAX_WINDOWS)));
  readonly problemText = computed(() => {
    const problem = this.problem();
    return problem ? this.i18n.translate(`registration.public.availability.problem.${problem}`)
      .replace('{max}', String(AVAILABILITY_MAX_WINDOWS)) : '';
  });
  readonly fullText = computed(() => this.i18n.translate('registration.public.availability.problem.tooMany')
    .replace('{max}', String(AVAILABILITY_MAX_WINDOWS)));
  readonly listTitleKey = computed(() => this.value().kind === 'unavailable'
    ? 'registration.public.availability.listUnavailable' : 'registration.public.availability.listAvailable');

  presetLabel(preset: AvailabilityPreset): string {
    return this.i18n.translate('registration.public.availability.presetLabel')
      .replace('{name}', this.i18n.translate(`registration.public.availability.preset.${preset.key}`))
      .replace('{start}', preset.start).replace('{end}', preset.end);
  }

  chooseKind(value: ZhOptionCardsValue): void {
    const kind = value === 'unavailable' ? 'unavailable' : value === 'available' ? 'available' : null;
    if (kind && kind !== this.value().kind) this.value.update(current => ({ ...current, kind: kind as AvailabilityKind }));
  }

  chooseDays(value: ZhOptionCardsValue): void {
    this.pickedDays.set(Array.isArray(value) ? value : value ? [value] : []);
    this.problem.set(null);
  }

  onTime(field: 'start' | 'end', event: Event): void {
    (field === 'start' ? this.start : this.end).set((event.target as HTMLInputElement).value);
    this.problem.set(null);
  }

  addPreset(preset: AvailabilityPreset): void {
    this.add(preset.start, preset.end);
  }

  addCustom(): void {
    this.add(this.start(), this.end());
  }

  remove(target: AvailabilityWindow): void {
    this.value.update(current => ({ ...current, windows: current.windows.filter(w => w !== target) }));
    this.problem.set(null);
    this.announcement.set(this.i18n.translate('registration.public.availability.removed'));
  }

  /** Adds one window per chosen day, or none when any of them breaks a rule. */
  private add(start: string, end: string): void {
    const days = this.selectedDays();
    if (days.length === 0) {
      this.problem.set('noDay');
      return;
    }
    const range = { startDate: this.startDate(), endDate: this.endDate() };
    const windows = [...this.windows()];
    for (const date of [...days].sort()) {
      const candidate = { date, start, end };
      const problem = availabilityWindowProblem(candidate, windows, range);
      if (problem) {
        this.problem.set(problem);
        return;
      }
      windows.push(candidate);
    }
    this.value.update(current => ({ ...current, windows: sortAvailabilityWindows(windows) }));
    this.problem.set(null);
    this.announcement.set(this.i18n.translate('registration.public.availability.added').replace('{count}', String(days.length)));
  }

  private dayLabel(date: string): string {
    const [year, month, day] = date.split('-').map(Number);
    return new Intl.DateTimeFormat(this.i18n.locale(), { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' })
      .format(new Date(Date.UTC(year, month - 1, day)));
  }
}
