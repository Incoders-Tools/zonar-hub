import { Tournament } from '../../../core/models/tournament.model';
import { registrationWindowStatus } from '../../../core/models/tournament-registration.model';

/**
 * Where a tournament stands for an organizer looking for it (S10): finished after its last day, in progress between
 * its dates, open while public sign-ups are accepted before it starts, else upcoming.
 */
export type TournamentPickerStatus = 'open' | 'inProgress' | 'upcoming' | 'finished';

export const TOURNAMENT_PICKER_STATUSES: TournamentPickerStatus[] = ['open', 'inProgress', 'upcoming', 'finished'];

/** Status chip of the picker: every status or one of them. */
export type TournamentPickerFilter = TournamentPickerStatus | 'all';

/** `app-status-badge` status of each picker status. */
export const TOURNAMENT_PICKER_BADGES: Record<TournamentPickerStatus, string> = {
  open: 'success', inProgress: 'warning', upcoming: 'info', finished: 'draft'
};

/** `today` is the UTC calendar day `YYYY-MM-DD`, the day the API compares the registration window with. */
export function tournamentPickerStatus(
  tournament: Pick<Tournament, 'startDate' | 'endDate' | 'registrationStartDate' | 'registrationEndDate' | 'registrationsClosed'>,
  today: string
): TournamentPickerStatus {
  const start = tournament.startDate?.slice(0, 10) ?? '';
  const end = tournament.endDate?.slice(0, 10) || start;
  if (end && end < today) return 'finished';
  if (start && start <= today) return 'inProgress';
  return registrationWindowStatus(tournament, today) === 'open' ? 'open' : 'upcoming';
}

/** Lower case without accents: "Córdoba" matches "cordoba". */
export function normalizeSearchText(value: string): string {
  return value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLocaleLowerCase().trim();
}

/** Tournaments whose name contains every word of the query (any order, accent-insensitive). */
export function matchesTournamentQuery(tournament: Pick<Tournament, 'name'>, query: string): boolean {
  const words = normalizeSearchText(query).split(/\s+/).filter(Boolean);
  if (words.length === 0) return true;
  const name = normalizeSearchText(tournament.name);
  return words.every(word => name.includes(word));
}

/** Most recent first: latest start date, then name. */
export function compareTournamentsByRecency(a: Pick<Tournament, 'startDate' | 'name'>, b: Pick<Tournament, 'startDate' | 'name'>): number {
  return (b.startDate ?? '').localeCompare(a.startDate ?? '') || a.name.localeCompare(b.name);
}
