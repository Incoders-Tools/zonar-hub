import { DrawMatchStatus, Tournament } from '../../../../core/models';
import { DrawMatchView, DrawView } from '../../../../shared/components/tournament-bracket/draw-view.model';

/**
 * Pure rules of the admin results screen (S2): which tournament opens by default, how the draw matches are grouped by
 * round, and the status and participant filters. No Angular dependencies.
 */

export type ResultsStatusFilter = 'pending' | 'played' | 'all';

export const RESULTS_STATUS_FILTERS: readonly ResultsStatusFilter[] = ['pending', 'played', 'all'];

/** One round (or group matchday) of the draw with the matches that pass the filters. */
export interface ResultsMatchGroup {
  key: string;
  title: string;
  matches: DrawMatchView[];
}

export type ResultsFilterCounts = Record<ResultsStatusFilter, number>;

const PLAYED_STATUSES: readonly DrawMatchStatus[] = ['completed', 'walkover', 'retired'];
const CLOSED_STATUS_WORDS = ['cancel', 'finish', 'complet', 'finaliz', 'termin'];

/** Lowercase, without accents: "Pérez" and "perez" match (same rule as the integration API `participant` filter). */
export function normalizeSearchText(value: string): string {
  return value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();
}

/** A decided match (completed, walkover or retired); scheduled and in progress matches are pending. */
export function isPlayedMatch(match: DrawMatchView): boolean {
  return PLAYED_STATUSES.includes(match.status);
}

function isClosedTournament(tournament: Tournament): boolean {
  const status = normalizeSearchText(`${tournament.statusId ?? ''} ${tournament.statusLabel ?? ''}`);
  return CLOSED_STATUS_WORDS.some(word => status.includes(word));
}

function byStartDesc(left: Tournament, right: Tournament): number {
  return (right.startDate ?? '').localeCompare(left.startDate ?? '');
}

/**
 * Tournament the screen opens with: the most recent one that is being played today (started, not ended, not cancelled
 * or finished), else the next one to start, else the most recent of all. `today` is `YYYY-MM-DD`.
 */
export function defaultResultsTournamentId(tournaments: Tournament[], today: string): string | null {
  const open = tournaments.filter(tournament => !isClosedTournament(tournament));
  const running = open
    .filter(tournament => !!tournament.startDate && tournament.startDate <= today && (!tournament.endDate || tournament.endDate >= today))
    .sort(byStartDesc);
  if (running.length > 0) return running[0].id;

  const upcoming = open
    .filter(tournament => !tournament.startDate || tournament.startDate > today)
    .sort((left, right) => (left.startDate ?? '').localeCompare(right.startDate ?? ''));
  if (upcoming.length > 0) return upcoming[0].id;

  return [...tournaments].sort(byStartDesc)[0]?.id ?? null;
}

/** Every round of the draw in order: knockout rounds (then the third-place match), group matchdays, round robin. */
export function drawMatchGroups(view: DrawView, groupTitle: (group: string, round: string) => string): ResultsMatchGroup[] {
  const groups: ResultsMatchGroup[] = [];
  for (const phase of view.phases) {
    if (phase.kind === 'knockout') {
      for (const round of phase.rounds) {
        groups.push({ key: round.key, title: round.spokenLabel ?? round.label, matches: round.matches });
      }
      if (phase.thirdPlace) {
        groups.push({ key: `${phase.id}-third`, title: phase.thirdPlace.roundLabel, matches: [phase.thirdPlace] });
      }
    } else if (phase.kind === 'groupStage') {
      for (const group of phase.groups) {
        for (const round of group.matchdays) {
          groups.push({ key: `${group.id}-${round.key}`, title: groupTitle(group.label, round.label), matches: round.matches });
        }
      }
    } else {
      for (const round of phase.matchdays) {
        groups.push({ key: round.key, title: round.label, matches: round.matches });
      }
    }
  }
  return groups;
}

function matchesSearch(match: DrawMatchView, search: string): boolean {
  if (!search) return true;
  return [match.home, match.away]
    .some(side => side.state === 'participant'
      && normalizeSearchText([side.name, ...side.lines].join(' ')).includes(search));
}

function matchesStatus(match: DrawMatchView, filter: ResultsStatusFilter): boolean {
  if (filter === 'all') return true;
  return filter === 'played' ? isPlayedMatch(match) : !isPlayedMatch(match);
}

/** Bye matches never take a result, so the screen leaves them out. */
function resultMatches(groups: ResultsMatchGroup[]): ResultsMatchGroup[] {
  return groups.map(group => ({ ...group, matches: group.matches.filter(match => !match.isBye) }));
}

/** Groups with the matches that pass the status filter and the participant search; empty groups are dropped. */
export function filterMatchGroups(groups: ResultsMatchGroup[], filter: ResultsStatusFilter, search: string): ResultsMatchGroup[] {
  const term = normalizeSearchText(search);
  return resultMatches(groups)
    .map(group => ({ ...group, matches: group.matches.filter(match => matchesStatus(match, filter) && matchesSearch(match, term)) }))
    .filter(group => group.matches.length > 0);
}

/** Matches per status filter for the current search, shown on the filter chips. */
export function countMatches(groups: ResultsMatchGroup[], search: string): ResultsFilterCounts {
  const term = normalizeSearchText(search);
  const matches = resultMatches(groups).flatMap(group => group.matches).filter(match => matchesSearch(match, term));
  const played = matches.filter(isPlayedMatch).length;
  return { pending: matches.length - played, played, all: matches.length };
}
