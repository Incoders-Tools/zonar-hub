import { DrawMatch, DrawPhase, DrawRound, DrawSlot, TournamentDraw } from '../models/tournament-draw.model';
import {
  CourtSlot,
  ScheduleEntry,
  ScheduleUnplacedReason,
  ScheduleWarning,
  timeToMinutes
} from '../models/tournament-schedule.model';

/**
 * Pure helpers of the draw planner "Cronograma" step (match scheduling): the schedulable matches of a draw with their
 * labels, the conflicts of a schedule, the hours a day's timeline spans and the schedule summary. No Angular
 * dependencies; translations come in through `Translate`.
 */

export type Translate = (key: string) => string;

/** A draw match that can be scheduled (byes never are), with what the schedule screens show of it. */
export interface ScheduleMatchInfo {
  id: string;
  /** "Semifinales", "Fecha 2", "Grupo A, fecha 1". */
  roundLabel: string;
  homeName: string;
  awayName: string;
  /** Known participants (decided slots only); a pending slot has none yet. */
  participantIds: string[];
  /** Position in draw order: phase, round, match. Also picks the round tone of the timeline. */
  order: number;
  /** 0-based round index across the draw (phases in order), for the round tone. */
  roundIndex: number;
}

/** What the schedule shows for a match without an entry: the engine's reason, or "not scheduled" after a manual removal. */
export type ScheduleOpenReason = ScheduleUnplacedReason | 'not_scheduled';

export interface ScheduleOpenMatch {
  match: ScheduleMatchInfo;
  reason: ScheduleOpenReason;
}

/** Conflict a schedule entry has with the others: same court at the same time, or a participant in two places. */
export type ScheduleConflict = Extract<ScheduleWarning, 'court_busy' | 'participant_busy'>;

function format(template: string, params: Record<string, string | number>): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? String(params[name]) : match));
}

function roundName(round: DrawRound, t: Translate): string {
  const roundOf = /^round_of_(\d+)$/.exec(round.name);
  if (roundOf) return format(t('bracket.round.roundOfLong'), { n: roundOf[1] });
  switch (round.name) {
    case 'final': return t('bracket.round.final');
    case 'semifinal': return t('bracket.round.semifinals');
    case 'quarterfinal': return t('bracket.round.quarterfinals');
    case 'matchday': return format(t('bracket.round.matchday'), { n: round.number });
    default: return format(t('bracket.round.number'), { n: round.number });
  }
}

/** Group letter of a group stage match id (`G-{group}-R{round}-M{n}`). */
function groupOf(matchId: string): string | null {
  return /^G-([^-]+)-R\d+-M\d+$/.exec(matchId)?.[1] ?? null;
}

function roundLabel(phase: DrawPhase, round: DrawRound, match: DrawMatch, t: Translate): string {
  const group = phase.kind === 'groupStage' ? groupOf(match.id) : null;
  if (group) return format(t('adminSchedule.match.groupRound'), { group, n: round.number });
  return roundName(round, t);
}

function slotParticipantId(slot: DrawSlot): string | null {
  return (slot.kind === 'participant' ? slot.participantId : slot.resolvedParticipantId) ?? null;
}

function isByeMatch(match: DrawMatch): boolean {
  return match.home.kind === 'bye' || match.away.kind === 'bye';
}

/** The schedulable matches of a draw in draw order (phases, rounds, matches); byes are left out. */
export function scheduleMatches(draw: TournamentDraw | null | undefined, t: Translate): ScheduleMatchInfo[] {
  if (!draw) return [];
  const names = new Map(draw.participants.map(participant => [participant.id, participant.displayName]));
  const tbd = t('bracket.tbd');
  const matches: ScheduleMatchInfo[] = [];
  let roundIndex = 0;
  for (const phase of draw.phases) {
    for (const round of phase.rounds) {
      for (const match of round.matches) {
        if (isByeMatch(match)) continue;
        const homeId = slotParticipantId(match.home);
        const awayId = slotParticipantId(match.away);
        matches.push({
          id: match.id,
          roundLabel: roundLabel(phase, round, match, t),
          homeName: (homeId && names.get(homeId)) || tbd,
          awayName: (awayId && names.get(awayId)) || tbd,
          participantIds: [homeId, awayId].filter((id): id is string => !!id),
          order: matches.length,
          roundIndex
        });
      }
      roundIndex++;
    }
  }
  return matches;
}

function overlaps(a: Pick<ScheduleEntry, 'date' | 'start' | 'end'>, b: Pick<ScheduleEntry, 'date' | 'start' | 'end'>): boolean {
  return a.date === b.date && a.start < b.end && b.start < a.end;
}

/**
 * Conflicts of each entry with the others, by match id: `court_busy` when another match uses the same court at the
 * same time, `participant_busy` when one of its participants plays another match at the same time.
 */
export function scheduleConflicts(
  entries: readonly ScheduleEntry[],
  matches: readonly ScheduleMatchInfo[]
): Map<string, ScheduleConflict[]> {
  const participants = new Map(matches.map(match => [match.id, match.participantIds]));
  const conflicts = new Map<string, Set<ScheduleConflict>>();
  const add = (matchId: string, conflict: ScheduleConflict) =>
    conflicts.set(matchId, (conflicts.get(matchId) ?? new Set()).add(conflict));
  entries.forEach((a, i) => {
    entries.forEach((b, j) => {
      if (i === j || !overlaps(a, b)) return;
      if (a.courtId === b.courtId) add(a.matchId, 'court_busy');
      const others = participants.get(b.matchId) ?? [];
      if ((participants.get(a.matchId) ?? []).some(id => others.includes(id))) add(a.matchId, 'participant_busy');
    });
  });
  return new Map([...conflicts.entries()].map(([matchId, set]) => [matchId, [...set]]));
}

/** Matches without an entry, in draw order, with the engine's reason when it gave one. */
export function openScheduleMatches(
  matches: readonly ScheduleMatchInfo[],
  entries: readonly ScheduleEntry[],
  unplaced: readonly { matchId: string; reason: ScheduleUnplacedReason }[]
): ScheduleOpenMatch[] {
  const scheduled = new Set(entries.map(entry => entry.matchId));
  const reasons = new Map(unplaced.map(row => [row.matchId, row.reason]));
  return matches
    .filter(match => !scheduled.has(match.id))
    .map(match => ({ match, reason: reasons.get(match.id) ?? 'not_scheduled' }));
}

/** First and last whole hour a day's timeline shows: its slots and entries, else 09:00–23:00. In minutes. */
export function timelineRange(
  slots: readonly Pick<CourtSlot, 'start' | 'end'>[],
  entries: readonly Pick<ScheduleEntry, 'start' | 'end'>[]
): { start: number; end: number } {
  const windows = [...slots, ...entries].filter(window => window.start && window.end);
  if (windows.length === 0) return { start: 9 * 60, end: 23 * 60 };
  const start = Math.min(...windows.map(window => timeToMinutes(window.start)));
  const end = Math.max(...windows.map(window => timeToMinutes(window.end)));
  const first = Math.floor(start / 60) * 60;
  return { start: first, end: Math.max(first + 60, Math.ceil(end / 60) * 60) };
}

/** Every date the schedule uses: the tournament days, then any other date an entry has, in order. */
export function scheduleDays(tournamentDays: readonly string[], entries: readonly ScheduleEntry[]): string[] {
  return [...new Set([...tournamentDays, ...entries.map(entry => entry.date)])].filter(Boolean).sort();
}
