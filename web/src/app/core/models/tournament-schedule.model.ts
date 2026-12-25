/**
 * Match scheduling contract (`odd/tasks/match-scheduling.md`, "Contracts"): the court slots of a tournament, the
 * schedule of its draw matches (court, day, start, end, locked) and the matches the engine could not place. Shapes
 * mirror the admin API camelCase payload; dates are `YYYY-MM-DD` and times `HH:mm`.
 *
 * The helpers mirror the API rules so the admin screens explain a refusal before the request.
 */

/** One window of one court on one tournament day in which matches can be played. */
export interface CourtSlot {
  courtId: string;
  date: string;
  start: string;
  end: string;
}

/** Where and when one draw match is played. `locked` entries are kept by "Generar cronograma" (`keepLocked`). */
export interface ScheduleEntry {
  matchId: string;
  courtId: string;
  date: string;
  start: string;
  end: string;
  locked: boolean;
}

/** Why the engine could not place a match. */
export type ScheduleUnplacedReason = 'no_slot' | 'participant_unavailable' | 'waiting_for_previous_round';

export interface ScheduleUnplacedMatch {
  matchId: string;
  reason: ScheduleUnplacedReason;
}

export interface TournamentSchedule {
  items: ScheduleEntry[];
  unplaced: ScheduleUnplacedMatch[];
}

/** What a manual move breaks; the API saves it anyway and reports it. */
export type ScheduleWarning =
  | 'court_busy'
  | 'outside_slot'
  | 'participant_unavailable'
  | 'participant_busy'
  | 'before_previous_round';

/** Body of `PUT .../schedule/matches/{matchId}`; the API computes the end from the match duration. */
export interface ScheduleMatchUpdate {
  courtId: string;
  date: string;
  start: string;
  locked: boolean;
}

/** Answer of `PUT .../schedule/matches/{matchId}`: the saved entry and what it breaks. */
export interface ScheduleMatchUpdateResult {
  entry: ScheduleEntry;
  warnings: ScheduleWarning[];
}

/** Match duration of a tournament, in minutes (`tournaments.invalid_match_duration` outside the range). */
export const MATCH_DURATION_MIN = 15;
export const MATCH_DURATION_MAX = 300;
export const MATCH_DURATION_DEFAULT = 90;

export const SCHEDULE_UNPLACED_REASONS: readonly ScheduleUnplacedReason[] = ['no_slot', 'participant_unavailable', 'waiting_for_previous_round'];
export const SCHEDULE_WARNINGS: readonly ScheduleWarning[] = [
  'court_busy', 'outside_slot', 'participant_unavailable', 'participant_busy', 'before_previous_round'
];

const DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;
const TIME_PATTERN = /^([01]\d|2[0-3]):[0-5]\d$/;

export function isScheduleDate(value: string | null | undefined): boolean {
  return DATE_PATTERN.test(value ?? '');
}

export function isScheduleTime(value: string | null | undefined): boolean {
  return TIME_PATTERN.test(value ?? '');
}

/** True for an integer from 15 to 300. */
export function isValidMatchDuration(value: unknown): boolean {
  const minutes = typeof value === 'string' && value.trim() !== '' ? Number(value) : value;
  return typeof minutes === 'number' && Number.isInteger(minutes) && minutes >= MATCH_DURATION_MIN && minutes <= MATCH_DURATION_MAX;
}

/** `09:30` → 570. */
export function timeToMinutes(time: string): number {
  const [hours, minutes] = time.split(':').map(Number);
  return hours * 60 + minutes;
}

/** 570 → `09:30`; values past midnight are clamped to `23:59`. */
export function minutesToTime(total: number): string {
  const clamped = Math.max(0, Math.min(total, 23 * 60 + 59));
  return `${String(Math.floor(clamped / 60)).padStart(2, '0')}:${String(clamped % 60).padStart(2, '0')}`;
}

// ---- Court slot validation (client mirror of `schedule.invalid_slots`) ----

/**
 * Why a slot cannot be saved: a missing or malformed field, a court that is not one of the tournament's, a day outside
 * the tournament dates, a start not before the end, or a window overlapping another one of the same court and day.
 * Windows that touch (one ends when the next starts) do not overlap.
 */
export type CourtSlotIssue = 'incomplete' | 'unknownCourt' | 'outsideTournament' | 'invalidRange' | 'overlap';

export interface CourtSlotRules {
  /** The tournament days (`YYYY-MM-DD`). */
  days: readonly string[];
  /** The tournament's courts. */
  courtIds: readonly string[];
}

/** Issue of each slot that breaks a rule, by its index; empty when the set can be saved. */
export function courtSlotIssues(slots: readonly CourtSlot[], rules: CourtSlotRules): Record<number, CourtSlotIssue> {
  const issues: Record<number, CourtSlotIssue> = {};
  const days = new Set(rules.days);
  const courts = new Set(rules.courtIds);
  const valid: { index: number; slot: CourtSlot }[] = [];
  slots.forEach((slot, index) => {
    if (!slot.courtId || !isScheduleDate(slot.date) || !isScheduleTime(slot.start) || !isScheduleTime(slot.end)) {
      issues[index] = 'incomplete';
    } else if (!courts.has(slot.courtId)) {
      issues[index] = 'unknownCourt';
    } else if (!days.has(slot.date)) {
      issues[index] = 'outsideTournament';
    } else if (slot.start >= slot.end) {
      issues[index] = 'invalidRange';
    } else {
      valid.push({ index, slot });
    }
  });
  for (const a of valid) {
    for (const b of valid) {
      if (a.index !== b.index && a.slot.courtId === b.slot.courtId && a.slot.date === b.slot.date
        && a.slot.start < b.slot.end && b.slot.start < a.slot.end) {
        issues[a.index] = 'overlap';
      }
    }
  }
  return issues;
}

/** Slots by day, court and start time. */
export function sortCourtSlots<T extends CourtSlot>(slots: readonly T[]): T[] {
  return [...slots].sort((a, b) =>
    a.date.localeCompare(b.date) || a.courtId.localeCompare(b.courtId) || a.start.localeCompare(b.start));
}

// ---- Normalisation of API payloads ----

/** `2030-12-01T00:00:00` → `2030-12-01`; `09:00:00` → `09:00`. */
function datePart(value: unknown): string {
  return String(value ?? '').slice(0, 10);
}

function timePart(value: unknown): string {
  return String(value ?? '').slice(0, 5);
}

export function toCourtSlot(value: unknown): CourtSlot {
  const row = (value ?? {}) as Record<string, unknown>;
  return { courtId: String(row['courtId'] ?? ''), date: datePart(row['date']), start: timePart(row['start']), end: timePart(row['end']) };
}

export function toScheduleEntry(value: unknown): ScheduleEntry {
  const row = (value ?? {}) as Record<string, unknown>;
  return {
    matchId: String(row['matchId'] ?? ''),
    courtId: String(row['courtId'] ?? ''),
    date: datePart(row['date']),
    start: timePart(row['start']),
    end: timePart(row['end']),
    locked: row['locked'] === true
  };
}

function toUnplacedReason(value: unknown): ScheduleUnplacedReason {
  const reason = String(value ?? '');
  return (SCHEDULE_UNPLACED_REASONS as readonly string[]).includes(reason) ? reason as ScheduleUnplacedReason : 'no_slot';
}

/** Normalises a schedule payload; a missing body is an empty schedule. Unknown reasons read as `no_slot`. */
export function toTournamentSchedule(value: unknown): TournamentSchedule {
  const body = (value ?? {}) as { items?: unknown; unplaced?: unknown };
  return {
    items: Array.isArray(body.items) ? body.items.map(toScheduleEntry) : [],
    unplaced: Array.isArray(body.unplaced)
      ? body.unplaced.map(row => {
        const unplaced = (row ?? {}) as Record<string, unknown>;
        return { matchId: String(unplaced['matchId'] ?? ''), reason: toUnplacedReason(unplaced['reason']) };
      })
      : []
  };
}

/** Known warnings only, in the order the API sent them, without repeats. */
export function toScheduleWarnings(value: unknown): ScheduleWarning[] {
  if (!Array.isArray(value)) return [];
  const known = value.filter((warning): warning is ScheduleWarning => (SCHEDULE_WARNINGS as readonly string[]).includes(warning));
  return [...new Set(known)];
}
