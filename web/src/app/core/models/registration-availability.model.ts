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
