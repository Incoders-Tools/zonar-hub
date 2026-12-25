import { Injectable, inject, signal } from '@angular/core';
import {
  CourtSlot,
  ScheduleEntry,
  ScheduleMatchUpdate,
  ScheduleWarning,
  Tournament,
  TournamentSchedule,
  minutesToTime,
  timeToMinutes
} from '../models';
import { ApiTournamentScheduleRepository } from '../repositories/api/api-tournament-schedule.repository';
import { ApiTournamentAdminRepository } from '../repositories/api/api-tournament-admin.repository';

/** Reading the slots and the schedule: not started, loading, loaded or failed. */
export type DrawScheduleStatus = 'idle' | 'loading' | 'ready' | 'error';

/**
 * State of the draw planner "Cronograma" step (match scheduling) for one tournament: its court slots, the schedule of
 * the stored draw and the warnings of the last manual moves. Provided by the step, so each visit reads fresh data.
 *
 * Write methods update the state and reject with an `Error` whose message is a translation key.
 */
@Injectable()
export class DrawScheduleService {
  private readonly repository = inject(ApiTournamentScheduleRepository);
  private readonly tournaments = inject(ApiTournamentAdminRepository);

  private tournamentId: string | null = null;
  private readonly statusState = signal<DrawScheduleStatus>('idle');
  private readonly errorState = signal<string | null>(null);
  private readonly slotsState = signal<CourtSlot[]>([]);
  private readonly scheduleState = signal<TournamentSchedule>({ items: [], unplaced: [] });
  private readonly warningsState = signal<ReadonlyMap<string, ScheduleWarning[]>>(new Map());

  readonly status = this.statusState.asReadonly();
  /** Translation key of the last load failure. */
  readonly error = this.errorState.asReadonly();
  readonly slots = this.slotsState.asReadonly();
  readonly schedule = this.scheduleState.asReadonly();
  /** Warnings the API returned for manual moves since the last generation, by match id. */
  readonly warnings = this.warningsState.asReadonly();

  async load(tournamentId: string): Promise<void> {
    this.tournamentId = tournamentId;
    this.statusState.set('loading');
    this.errorState.set(null);
    try {
      const [slots, schedule] = await Promise.all([
        this.repository.getSlots(tournamentId),
        this.repository.getSchedule(tournamentId)
      ]);
      if (this.tournamentId !== tournamentId) return;
      this.slotsState.set(slots);
      this.scheduleState.set(schedule);
      this.warningsState.set(new Map());
      this.statusState.set('ready');
    } catch (error) {
      if (this.tournamentId !== tournamentId) return;
      this.errorState.set(error instanceof Error ? error.message : 'common.unexpectedError');
      this.statusState.set('error');
    }
  }

  /** Saves the match duration on the tournament (`matchDurationMinutes`) and returns the updated tournament. */
  async saveMatchDuration(minutes: number): Promise<Tournament> {
    return this.tournaments.update(this.requireTournamentId(), { matchDurationMinutes: minutes });
  }

  async saveSlots(slots: CourtSlot[]): Promise<CourtSlot[]> {
    const saved = await this.repository.saveSlots(this.requireTournamentId(), slots);
    this.slotsState.set(saved);
    return saved;
  }

  /** Runs the engine; the warnings of earlier manual moves no longer apply. */
  async generate(keepLocked: boolean): Promise<TournamentSchedule> {
    const schedule = await this.repository.generate(this.requireTournamentId(), keepLocked);
    this.scheduleState.set(schedule);
    this.warningsState.set(new Map());
    return schedule;
  }

  /**
   * Places or moves one match by hand. The entry replaces the match's previous one and the match leaves the unplaced
   * list; an answer without an end gets `start + durationMinutes`. Returns the API warnings (they never block).
   */
  async updateMatch(matchId: string, update: ScheduleMatchUpdate, durationMinutes: number): Promise<ScheduleWarning[]> {
    const { entry, warnings } = await this.repository.updateMatch(this.requireTournamentId(), matchId, update);
    const saved: ScheduleEntry = entry.end ? entry : { ...entry, end: minutesToTime(timeToMinutes(entry.start) + durationMinutes) };
    this.scheduleState.update(schedule => ({
      items: [...schedule.items.filter(item => item.matchId !== matchId), saved],
      unplaced: schedule.unplaced.filter(row => row.matchId !== matchId)
    }));
    this.setWarnings(matchId, warnings);
    return warnings;
  }

  async unscheduleMatch(matchId: string): Promise<void> {
    await this.repository.unscheduleMatch(this.requireTournamentId(), matchId);
    this.scheduleState.update(schedule => ({ ...schedule, items: schedule.items.filter(item => item.matchId !== matchId) }));
    this.setWarnings(matchId, []);
  }

  private setWarnings(matchId: string, warnings: ScheduleWarning[]): void {
    this.warningsState.update(current => {
      const next = new Map(current);
      if (warnings.length > 0) next.set(matchId, warnings);
      else next.delete(matchId);
      return next;
    });
  }

  private requireTournamentId(): string {
    if (!this.tournamentId) throw new Error('common.notFound');
    return this.tournamentId;
  }
}
