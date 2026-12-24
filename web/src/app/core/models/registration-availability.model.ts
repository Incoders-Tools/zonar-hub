/**
 * When a registered pair, player or team can (or cannot) play, captured at registration so the organizer can schedule
 * (`odd/tasks/registration-and-admin-polish.md`, S5, contract "Availability"). Shared by the public submission and the
 * admin registration DTOs. The API decides; these helpers mirror its rules so the form can explain a refusal early.
 */

/** `available`: the windows are when they can play; `unavailable`: when they cannot. */
export type AvailabilityKind = 'available' | 'unavailable';

/** One window of one tournament day: `date` is `YYYY-MM-DD`, `start` and `end` are `HH:mm` with `start < end`. */
export interface AvailabilityWindow {
  date: string;
  start: string;
  end: string;
}

export interface ParticipantAvailability {
  kind: AvailabilityKind;
  windows: AvailabilityWindow[];
}

/** API limit of windows per registration (`*.invalid_availability` above it). */
export const AVAILABILITY_MAX_WINDOWS = 20;

/** Why a window is refused, mirroring the API rules. */
export type AvailabilityProblem = 'tooMany' | 'outsideDates' | 'startNotBeforeEnd' | 'overlap' | 'invalidTime';

/** The tournament dates a window must fall within, both included (`YYYY-MM-DD`). */
export interface AvailabilityDateRange {
  startDate: string;
  endDate: string;
}

const DATE = /^\d{4}-\d{2}-\d{2}$/;
const TIME = /^([01]\d|2[0-3]):[0-5]\d$/;

/** Every day from `startDate` to `endDate`, both included; an end before the start yields the start day only. */
export function tournamentDays(range: AvailabilityDateRange): string[] {
  if (!DATE.test(range.startDate)) return [];
  const end = DATE.test(range.endDate) && range.endDate >= range.startDate ? range.endDate : range.startDate;
  const days: string[] = [];
  const cursor = new Date(`${range.startDate}T00:00:00Z`);
  // A guard against absurd ranges: a tournament longer than a year lists its first year only.
  while (days.length < 366) {
    const day = cursor.toISOString().slice(0, 10);
    days.push(day);
    if (day >= end) break;
    cursor.setUTCDate(cursor.getUTCDate() + 1);
  }
  return days;
}

/** Two windows of the same date overlap when each starts before the other ends; touching windows do not. */
export function windowsOverlap(a: AvailabilityWindow, b: AvailabilityWindow): boolean {
  return a.date === b.date && a.start < b.end && b.start < a.end;
}

/** The first rule `candidate` breaks next to the windows already kept, or null when it can be added. */
export function availabilityWindowProblem(
  candidate: AvailabilityWindow,
  existing: readonly AvailabilityWindow[],
  range: AvailabilityDateRange
): AvailabilityProblem | null {
  if (existing.length >= AVAILABILITY_MAX_WINDOWS) return 'tooMany';
  if (!TIME.test(candidate.start) || !TIME.test(candidate.end)) return 'invalidTime';
  if (!DATE.test(candidate.date) || !tournamentDays(range).includes(candidate.date)) return 'outsideDates';
  if (candidate.start >= candidate.end) return 'startNotBeforeEnd';
  if (existing.some(window => windowsOverlap(window, candidate))) return 'overlap';
  return null;
}

/** Windows by date, then by start time. */
export function sortAvailabilityWindows(windows: readonly AvailabilityWindow[]): AvailabilityWindow[] {
  return [...windows].sort((a, b) => a.date.localeCompare(b.date) || a.start.localeCompare(b.start));
}

// ---- Admin registration availability (registrations workspace and availability editor) ----

/**
 * Availability of a registration (contract "Availability" of `odd/tasks/registration-and-admin-polish.md`): the days
 * and hours the pair, player or team can play, or the ones they cannot. Shared by the public submit, the admin create
 * and the admin registration DTOs; null means "not given".
 */

export type RegistrationAvailabilityKind = 'available' | 'unavailable';

export interface RegistrationAvailabilityWindow {
  /** Tournament day, `YYYY-MM-DD`. */
  date: string;
  /** `HH:mm`, before `end`. */
  start: string;
  /** `HH:mm`, after `start`. */
  end: string;
}

export interface RegistrationAvailability {
  kind: RegistrationAvailabilityKind;
  windows: RegistrationAvailabilityWindow[];
}

/** The API refuses more windows than this (`registrations.invalid_availability`). */
export const REGISTRATION_AVAILABILITY_MAX_WINDOWS = 20;

/**
 * Why a window cannot be saved: a missing field, a day outside the tournament dates, a start not before the end, or a
 * window that overlaps another one of the same day.
 */
export type RegistrationAvailabilityWindowIssue = 'incomplete' | 'outsideTournament' | 'invalidRange' | 'overlap';

export interface RegistrationAvailabilityIssues {
  /** Issue of each window that breaks a rule, by its index. */
  windows: Record<number, RegistrationAvailabilityWindowIssue>;
  /** More windows than `REGISTRATION_AVAILABILITY_MAX_WINDOWS`. */
  tooMany: boolean;
}

const DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;
const TIME_PATTERN = /^([01]\d|2[0-3]):[0-5]\d$/;

/**
 * Client mirror of the availability rules of the API: every window inside the tournament dates (both days included;
 * a missing tournament date does not restrict its side), `start < end`, at most 20 windows and no overlapping windows
 * on the same date. Windows that touch (one ends when the next starts) do not overlap.
 */
export function registrationAvailabilityIssues(
  availability: RegistrationAvailability | null,
  tournament: { startDate?: string | null; endDate?: string | null }
): RegistrationAvailabilityIssues {
  const issues: RegistrationAvailabilityIssues = { windows: {}, tooMany: false };
  if (!availability) return issues;
  const first = tournament.startDate?.slice(0, 10) || null;
  const last = tournament.endDate?.slice(0, 10) || null;
  const valid: { index: number; window: RegistrationAvailabilityWindow }[] = [];
  availability.windows.forEach((window, index) => {
    if (!DATE_PATTERN.test(window.date) || !TIME_PATTERN.test(window.start) || !TIME_PATTERN.test(window.end)) {
      issues.windows[index] = 'incomplete';
    } else if ((first && window.date < first) || (last && window.date > last)) {
      issues.windows[index] = 'outsideTournament';
    } else if (window.start >= window.end) {
      issues.windows[index] = 'invalidRange';
    } else {
      valid.push({ index, window });
    }
  });
  for (const a of valid) {
    for (const b of valid) {
      if (a.index !== b.index && a.window.date === b.window.date
        && a.window.start < b.window.end && b.window.start < a.window.end) {
        issues.windows[a.index] = 'overlap';
      }
    }
  }
  issues.tooMany = availability.windows.length > REGISTRATION_AVAILABILITY_MAX_WINDOWS;
  return issues;
}

export function hasRegistrationAvailabilityIssues(issues: RegistrationAvailabilityIssues): boolean {
  return issues.tooMany || Object.keys(issues.windows).length > 0;
}

/** Weekday keys by `Date.getUTCDay()`; translations live under `availability.weekday.short.*` and `.long.*`. */
export const AVAILABILITY_WEEKDAYS = ['sun', 'mon', 'tue', 'wed', 'thu', 'fri', 'sat'] as const;
export type AvailabilityWeekday = (typeof AVAILABILITY_WEEKDAYS)[number];

export function availabilityWeekday(date: string): AvailabilityWeekday {
  const [y, m, d] = date.split('-').map(Number);
  return AVAILABILITY_WEEKDAYS[new Date(Date.UTC(y, m - 1, d)).getUTCDay()];
}

/** The window covers the whole day: `00:00` to `23:59`. */
export function isWholeDayWindow(window: Pick<RegistrationAvailabilityWindow, 'start' | 'end'>): boolean {
  return window.start <= '00:00' && window.end >= '23:59';
}

/** `18:00` → `18`, `09:30` → `9:30`. */
export function compactTime(time: string): string {
  const [hours, minutes] = time.split(':');
  const h = String(Number(hours));
  return minutes === '00' ? h : `${h}:${minutes}`;
}

/**
 * Compact text of the windows, without the kind: days in date order, each with its hour ranges
 * (`Vie 18–23, Sáb 9–13 / 16–20`); a whole day shows only its name (`Dom`). Empty without windows.
 */
export function availabilityCompactText(
  windows: RegistrationAvailabilityWindow[],
  weekdayLabel: (weekday: AvailabilityWeekday) => string
): string {
  const byDate = new Map<string, RegistrationAvailabilityWindow[]>();
  [...windows]
    .sort((a, b) => a.date.localeCompare(b.date) || a.start.localeCompare(b.start))
    .forEach(window => byDate.set(window.date, [...(byDate.get(window.date) ?? []), window]));
  return [...byDate.entries()].map(([date, dayWindows]) => {
    const day = weekdayLabel(availabilityWeekday(date));
    if (dayWindows.some(isWholeDayWindow)) return day;
    return `${day} ${dayWindows.map(w => `${compactTime(w.start)}–${compactTime(w.end)}`).join(' / ')}`;
  }).join(', ');
}

/** Every tournament day from `startDate` to `endDate` (`YYYY-MM-DD`), at most `limit`; empty without valid dates. */
export function registrationTournamentDays(startDate: string | null | undefined, endDate: string | null | undefined, limit = 31): string[] {
  const first = startDate?.slice(0, 10) ?? '';
  const last = endDate?.slice(0, 10) || first;
  if (!DATE_PATTERN.test(first) || !DATE_PATTERN.test(last) || last < first) return [];
  const days: string[] = [];
  const [y, m, d] = first.split('-').map(Number);
  const cursor = new Date(Date.UTC(y, m - 1, d));
  while (days.length < limit) {
    const day = cursor.toISOString().slice(0, 10);
    if (day > last) break;
    days.push(day);
    cursor.setUTCDate(cursor.getUTCDate() + 1);
  }
  return days;
}

/** Normalizes an API value: anything without a known kind is "not given". */
export function toRegistrationAvailability(value: unknown): RegistrationAvailability | null {
  if (!value || typeof value !== 'object') return null;
  const { kind, windows } = value as { kind?: unknown; windows?: unknown };
  if (kind !== 'available' && kind !== 'unavailable') return null;
  return {
    kind,
    windows: Array.isArray(windows)
      ? windows
        .filter((w): w is Record<string, unknown> => !!w && typeof w === 'object')
        .map(w => ({ date: String(w['date'] ?? '').slice(0, 10), start: String(w['start'] ?? '').slice(0, 5), end: String(w['end'] ?? '').slice(0, 5) }))
      : []
  };
}
