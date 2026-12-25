import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { API_BASE_URL } from '../../config/api-base-url.token';
import {
  CourtSlot,
  ScheduleMatchUpdate,
  ScheduleMatchUpdateResult,
  TournamentSchedule,
  toCourtSlot,
  toScheduleEntry,
  toScheduleWarnings,
  toTournamentSchedule
} from '../../models/tournament-schedule.model';
import { extractApiErrorCode } from './api-error.util';
import { drawErrorKey } from './api-tournament-draw.repository';

/**
 * Admin match scheduling endpoints (`odd/tasks/match-scheduling.md`, "Contracts") under
 * `/api/admin/tournaments/{tournamentId}/schedule`: court slots, the schedule of the draw matches, generation and the
 * manual move or unscheduling of one match. Payloads go through the `tournament-schedule.model` normalisers.
 * Failures reject with an `Error` whose message is a translation key (`scheduleErrorKey`).
 */

/**
 * Schedule codes with a `schedule.errors.*` translation. `schedule.invalid_slots` is the contract code; the others are
 * the natural refusals of a manual move, translated in case the API returns them.
 */
const KNOWN_SCHEDULE_CODES = new Set([
  'schedule.invalid_slots',
  'schedule.match_not_found',
  'schedule.invalid_match',
  'schedule.invalid_court',
  'schedule.invalid_date',
  'schedule.invalid_time'
]);

const SCHEDULE_CODE_PREFIX = 'schedule.';
const UNEXPECTED_SCHEDULE_KEY = 'schedule.errors.unexpected';

/**
 * Translation key of a schedule API failure: `schedule.<code>` → `schedule.errors.<code>` (unknown schedule codes →
 * `schedule.errors.unexpected`); draw codes and the tenant refusal as the draw endpoints (`drawErrorKey`); otherwise
 * the shared `common.*` key.
 */
export function scheduleErrorKey(error: unknown): string {
  const code = extractApiErrorCode(error);
  if (code.startsWith(SCHEDULE_CODE_PREFIX)) {
    return KNOWN_SCHEDULE_CODES.has(code) ? `schedule.errors.${code.slice(SCHEDULE_CODE_PREFIX.length)}` : UNEXPECTED_SCHEDULE_KEY;
  }
  return drawErrorKey(error);
}

@Injectable({ providedIn: 'root' })
export class ApiTournamentScheduleRepository {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private endpoint(tournamentId: string): string {
    return `${this.apiBaseUrl}/admin/tournaments/${encodeURIComponent(tournamentId)}/schedule`;
  }

  /** The court slots of the tournament (any order). */
  async getSlots(tournamentId: string): Promise<CourtSlot[]> {
    const body = await this.request(this.http.get<{ items?: unknown[] } | null>(`${this.endpoint(tournamentId)}/slots`));
    return (body?.items ?? []).map(toCourtSlot);
  }

  /** Replaces the whole set; a write answered without a body keeps the sent set. */
  async saveSlots(tournamentId: string, slots: CourtSlot[]): Promise<CourtSlot[]> {
    const items = slots.map(({ courtId, date, start, end }) => ({ courtId, date, start, end }));
    const body = await this.request(this.http.put<{ items?: unknown[] } | null>(`${this.endpoint(tournamentId)}/slots`, { items }));
    return body?.items ? body.items.map(toCourtSlot) : items;
  }

  /** The schedule of the stored draw; a tournament without a draw or schedule (404) has an empty one. */
  async getSchedule(tournamentId: string): Promise<TournamentSchedule> {
    try {
      return toTournamentSchedule(await firstValueFrom(this.http.get<unknown>(this.endpoint(tournamentId))));
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        return { items: [], unplaced: [] };
      }
      throw new Error(scheduleErrorKey(error));
    }
  }

  /** Replaces the unlocked entries (all of them when `keepLocked` is false) with the engine's placement. */
  async generate(tournamentId: string, keepLocked: boolean): Promise<TournamentSchedule> {
    return toTournamentSchedule(await this.request(this.http.post<unknown>(`${this.endpoint(tournamentId)}/generate`, { keepLocked })));
  }

  /** Places or moves one match by hand; the API saves it even when it breaks a rule and lists the warnings. */
  async updateMatch(tournamentId: string, matchId: string, update: ScheduleMatchUpdate): Promise<ScheduleMatchUpdateResult> {
    const url = `${this.endpoint(tournamentId)}/matches/${encodeURIComponent(matchId)}`;
    const body: ScheduleMatchUpdate = { courtId: update.courtId, date: update.date, start: update.start, locked: update.locked };
    const response = await this.request(this.http.put<Record<string, unknown> | null>(url, body));
    return {
      entry: toScheduleEntry({ matchId, ...body, ...(response ?? {}) }),
      warnings: toScheduleWarnings(response?.['warnings'])
    };
  }

  async unscheduleMatch(tournamentId: string, matchId: string): Promise<void> {
    await this.request(this.http.delete<void>(`${this.endpoint(tournamentId)}/matches/${encodeURIComponent(matchId)}`));
  }

  private async request<T>(call: Observable<T>): Promise<T> {
    try {
      return await firstValueFrom(call);
    } catch (error) {
      throw new Error(scheduleErrorKey(error));
    }
  }
}
