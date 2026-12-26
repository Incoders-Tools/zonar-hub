import {
  DrawGoalsScore,
  DrawMatch,
  DrawMatchStatus,
  DrawParticipant,
  DrawPhase,
  DrawParticipationFormat,
  DrawRound,
  DrawScoringKind,
  DrawSetScore,
  DrawSide,
  DrawSlot,
  DrawStanding,
  DrawStatisticsRow,
  TournamentDraw,
  drawScoringKind
} from '../../../core/models/tournament-draw.model';
import { MatchSchedule, matchScheduleOf } from '../../../core/models/public-tournament.model';

/**
 * Presentation model of a draw: every label already translated, every slot already resolved to a name or a
 * placeholder. Built by `buildDrawView` (pure); the draw view components only render it.
 */

export type Translate = (key: string) => string;

export interface DrawSetView {
  games: number;
  /** Tie-break points shown next to the games of the side that lost a tie-break set. */
  tiebreak: number | null;
  won: boolean;
}

/**
 * One set of the set-per-row score block (production review round 4 S9): `Set 1   7 – 6  (12–10)`. Games and tie-break
 * points read home – away, like the names above them.
 */
export interface DrawScoreRowView {
  /** `Set 1`, or `Super tie-break` for a deciding super tie-break. */
  label: string;
  home: number;
  away: number;
  homeWon: boolean;
  awayWon: boolean;
  /** `(12–10)` when the tie-break points of a 7-6 set are recorded, else null. */
  tiebreak: string | null;
  isSuperTiebreak: boolean;
  /** The set being played: the last set of a match in progress. */
  isLive: boolean;
  /** Spoken form: `Set 1: 7-6, tie-break 12-10`. */
  spoken: string;
}

export interface DrawSideView {
  state: 'participant' | 'bye' | 'pending';
  participantId: string | null;
  /** Accessible / plain-text name: display name, BYE or the translated placeholder. */
  name: string;
  /**
   * Visual name parts shown on one line: the team name for teams (round 4 S1), else member surnames in uppercase,
   * else the display name. Empty for bye and pending sides.
   */
  lines: string[];
  seedRank: number | null;
  /** Per-set games of this side; always empty in a goals draw. */
  sets: DrawSetView[];
  /** Goals of this side (goals draws, also live); null for set sports or without a score. */
  goals: number | null;
  /** Shoot-out goals of this side when penalties decided the match. */
  penalties: number | null;
  isWinner: boolean;
  isLoser: boolean;
  isHighlighted: boolean;
}

/** Status badge variants of the shared `app-status-badge`. */
export type DrawStatusBadge = 'upcoming' | 'in-progress' | 'completed' | 'warning';

export interface DrawMatchView {
  id: string;
  number: number;
  roundLabel: string;
  status: DrawMatchStatus;
  statusLabel: string;
  statusBadge: DrawStatusBadge;
  hasResult: boolean;
  home: DrawSideView;
  away: DrawSideView;
  isBye: boolean;
  isThirdPlace: boolean;
  courtName: string | null;
  scheduledAt: string | null;
  /** Day, time and court from the match schedule (match scheduling S5); null when the payload has none or for a bye. */
  schedule: MatchSchedule | null;
  durationMinutes: number | null;
  scoringKind: DrawScoringKind;
  /** `6-4, 7-6(5)` for sets; `2 – 1` or `2 – 2 (4–3 pen.)` for goals; empty without a score. */
  scoreText: string;
  /** Set-per-row score block (S9); empty for goals draws and before any set. */
  scoreRows: DrawScoreRowView[];
  /** Decided level on goals without a shoot-out (a group or round-robin draw): shown as "Empate", no winner. */
  isDraw: boolean;
  /** `(4–3 pen.)` when a shoot-out decided the match, else empty. */
  penaltiesText: string;
  ariaLabel: string;
  source: DrawMatch;
}

export interface DrawRoundView {
  key: string;
  number: number;
  /** Visible label (`R16`, `Cuartos de final`, `Fecha 2`). */
  label: string;
  /** Spoken label when it differs from the visible one (`Ronda de 16`). */
  spokenLabel: string | null;
  /** Compact label of the round jump buttons in the bracket header bar (`R16`, `Cuartos`, `Semis`). */
  shortLabel: string;
  matches: DrawMatchView[];
  restingNames: string[];
}

export interface DrawStandingRowView {
  participantId: string;
  position: number;
  name: string;
  played: number;
  won: number;
  drawn: number;
  lost: number;
  setsFor: number;
  setsAgainst: number;
  /** Signed: `+3`, `0`, `−2` (minus sign). */
  setsDiff: string;
  gamesFor: number;
  gamesAgainst: number;
  gamesDiff: string;
  goalsFor: number;
  goalsAgainst: number;
  goalsDiff: string;
  points: number;
  isHighlighted: boolean;
}

export interface DrawGroupView {
  id: string;
  label: string;
  standings: DrawStandingRowView[];
  matchdays: DrawRoundView[];
}

export interface DrawKnockoutPhaseView {
  kind: 'knockout';
  id: string;
  title: string;
  rounds: DrawRoundView[];
  thirdPlace: DrawMatchView | null;
}

export interface DrawGroupStagePhaseView {
  kind: 'groupStage';
  id: string;
  title: string;
  groups: DrawGroupView[];
}

export interface DrawRoundRobinPhaseView {
  kind: 'roundRobin';
  id: string;
  title: string;
  standings: DrawStandingRowView[];
  matchdays: DrawRoundView[];
}

export type DrawPhaseView = DrawKnockoutPhaseView | DrawGroupStagePhaseView | DrawRoundRobinPhaseView;

export interface DrawView {
  scoringKind: DrawScoringKind;
  participationFormat: DrawParticipationFormat;
  phases: DrawPhaseView[];
  hasKnockout: boolean;
  isEmpty: boolean;
}

const DECIDED_STATUSES: readonly DrawMatchStatus[] = ['completed', 'walkover', 'retired'];

const STATUS_BADGES: Record<DrawMatchStatus, DrawStatusBadge> = {
  scheduled: 'upcoming',
  inProgress: 'in-progress',
  completed: 'completed',
  walkover: 'warning',
  retired: 'warning'
};

function format(template: string, params: Record<string, string | number>): string {
  return Object.entries(params).reduce((text, [key, value]) => text.split(`{${key}}`).join(String(value)), template);
}

/**
 * Last word of a member name, uppercase, ignoring a trailing note in parentheses:
 * "Martín Gómez" → "GÓMEZ", "Martín Gómez (Demo)" → "GÓMEZ".
 */
function surname(member: string): string {
  const words = member.trim().replace(/\s*\([^()]*\)\s*$/, '').split(/\s+/);
  return (words[words.length - 1] ?? '').toLocaleUpperCase();
}

/** `6-4, 7-6(7-5)` from the home side; empty without sets. */
export function formatSetsScore(sets: readonly DrawSetScore[]): string {
  return sets.map(set => `${set.home}-${set.away}${set.tiebreak ? `(${set.tiebreak.home}-${set.tiebreak.away})` : ''}`).join(', ');
}

/** `2 – 1` from the home side. */
export function formatGoalsScore(goals: DrawGoalsScore): string {
  return `${goals.home} – ${goals.away}`;
}

/** `(4–3 pen.)` in the active locale. */
export function formatPenalties(penalties: DrawGoalsScore, t: Translate): string {
  return format(t('bracket.match.penalties'), { home: penalties.home, away: penalties.away });
}

/** A level goals result decided without a winner nor a shoot-out: a group or round-robin draw, shown as "Empate". */
export function isGoalsDraw(
  status: DrawMatchStatus,
  winnerSide: DrawSide | null,
  goals: DrawGoalsScore | null,
  penalties: DrawGoalsScore | null
): boolean {
  return goals != null && status === 'completed' && !winnerSide && !penalties && goals.home === goals.away;
}

/** Draws whose deciding third set is a super tie-break (`options.scoring.thirdSetSuperTiebreak`, older drafts at the root). */
function hasThirdSetSuperTiebreak(draw: TournamentDraw): boolean {
  const options = draw.options as { scoring?: { thirdSetSuperTiebreak?: unknown }; thirdSetSuperTiebreak?: unknown } | null;
  return (options?.scoring?.thirdSetSuperTiebreak ?? options?.thirdSetSuperTiebreak) === true;
}

/** `+3`, `0`, `−2`: a real minus sign, so the differences line up with the plus. */
function signed(value: number): string {
  if (value > 0) return `+${value}`;
  return value < 0 ? `−${-value}` : '0';
}

class DrawViewBuilder {
  private readonly participants = new Map<string, DrawParticipant>();
  private readonly matches = new Map<string, DrawMatch>();

  private readonly scoringKind: DrawScoringKind;
  private readonly superTiebreak: boolean;

  constructor(
    private readonly draw: TournamentDraw,
    private readonly t: Translate,
    private readonly highlightId: string | null
  ) {
    this.scoringKind = drawScoringKind(draw);
    this.superTiebreak = hasThirdSetSuperTiebreak(draw);
    for (const participant of draw.participants) {
      this.participants.set(participant.id, participant);
    }
    for (const phase of draw.phases) {
      for (const round of phase.rounds) {
        for (const match of round.matches) {
          this.matches.set(match.id, match);
        }
      }
    }
  }

  build(): DrawView {
    const phases = this.draw.phases.map(phase => this.phase(phase));
    return {
      scoringKind: this.scoringKind,
      participationFormat: this.draw.participationFormat,
      phases,
      hasKnockout: phases.some(phase => phase.kind === 'knockout'),
      isEmpty: phases.every(phase => this.phaseIsEmpty(phase))
    };
  }

  private phaseIsEmpty(phase: DrawPhaseView): boolean {
    if (phase.kind === 'knockout') return phase.rounds.every(round => round.matches.length === 0) && !phase.thirdPlace;
    if (phase.kind === 'groupStage') return phase.groups.length === 0;
    return phase.matchdays.every(round => round.matches.length === 0) && phase.standings.length === 0;
  }

  private phase(phase: DrawPhase): DrawPhaseView {
    if (phase.kind === 'knockout') {
      return this.knockout(phase);
    }
    if (phase.kind === 'groupStage') {
      return {
        kind: 'groupStage',
        id: phase.id,
        title: this.t('bracket.phase.groupStage'),
        groups: (phase.groups ?? []).map(group => {
          const label = format(this.t('bracket.group.title'), { group: group.id });
          const members = new Set(group.participantIds);
          const inGroup = (match: DrawMatch) =>
            members.has(match.home.participantId ?? '') || members.has(match.away.participantId ?? '');
          return {
            id: group.id,
            label,
            standings: this.standings(group.standings),
            matchdays: phase.rounds
              .map(round => this.round(phase.id, { ...round, matches: round.matches.filter(inGroup) },
                round.restingParticipantIds.filter(id => members.has(id))))
              .filter(round => round.matches.length > 0 || round.restingNames.length > 0)
          };
        })
      };
    }
    return {
      kind: 'roundRobin',
      id: phase.id,
      title: this.t('bracket.phase.roundRobin'),
      standings: this.standings(phase.groups?.[0]?.standings ?? []),
      matchdays: phase.rounds.map(round => this.round(phase.id, round, round.restingParticipantIds))
    };
  }

  private knockout(phase: DrawPhase): DrawKnockoutPhaseView {
    const rounds = [...phase.rounds].sort((a, b) => a.number - b.number);
    const finalRound = rounds[rounds.length - 1];
    const thirdPlaceSource = finalRound?.matches.find(match => match.home.kind === 'loserOf' && match.away.kind === 'loserOf') ?? null;
    const roundViews = rounds.map(round =>
      this.round(phase.id, { ...round, matches: round.matches.filter(match => match !== thirdPlaceSource) }, []));
    return {
      kind: 'knockout',
      id: phase.id,
      title: this.t('bracket.phase.knockout'),
      rounds: roundViews,
      thirdPlace: thirdPlaceSource ? this.match(thirdPlaceSource, this.t('bracket.round.thirdPlace'), true) : null
    };
  }

  private roundLabels(round: DrawRound): { label: string; spokenLabel: string | null; shortLabel?: string } {
    const roundOf = /^round_of_(\d+)$/.exec(round.name);
    if (roundOf) {
      return {
        label: format(this.t('bracket.round.roundOf'), { n: roundOf[1] }),
        spokenLabel: format(this.t('bracket.round.roundOfLong'), { n: roundOf[1] })
      };
    }
    switch (round.name) {
      case 'final': return { label: this.t('bracket.round.final'), spokenLabel: null };
      case 'semifinal':
        return { label: this.t('bracket.round.semifinals'), spokenLabel: null, shortLabel: this.t('bracket.round.semifinalsShort') };
      case 'quarterfinal':
        return { label: this.t('bracket.round.quarterfinals'), spokenLabel: null, shortLabel: this.t('bracket.round.quarterfinalsShort') };
      case 'matchday': return { label: format(this.t('bracket.round.matchday'), { n: round.number }), spokenLabel: null };
      default: return { label: format(this.t('bracket.round.number'), { n: round.number }), spokenLabel: null };
    }
  }

  private round(phaseId: string, round: DrawRound, restingIds: string[]): DrawRoundView {
    const { label, spokenLabel, shortLabel } = this.roundLabels(round);
    return {
      key: `${phaseId}-R${round.number}`,
      number: round.number,
      label,
      spokenLabel,
      shortLabel: shortLabel ?? label,
      matches: round.matches.map(match => this.match(match, spokenLabel ?? label, false)),
      restingNames: restingIds.map(id => this.participants.get(id)?.displayName ?? this.t('bracket.tbd'))
    };
  }

  private standings(standings: DrawStanding[]): DrawStandingRowView[] {
    return standings.map(standing => this.standingRow(standing, standing.position));
  }

  /** Whole-tournament rows in the API order, numbered by rank (1, 2, ...). */
  statistics(): DrawStandingRowView[] {
    return (this.draw.statistics ?? []).map((row, index) => this.standingRow(row, index + 1));
  }

  /** Totals as sent; the differences are computed here (the API does not send them). */
  private standingRow(standing: DrawStatisticsRow, position: number): DrawStandingRowView {
    const setsFor = standing.setsFor ?? 0;
    const setsAgainst = standing.setsAgainst ?? 0;
    const gamesFor = standing.gamesFor ?? 0;
    const gamesAgainst = standing.gamesAgainst ?? 0;
    const goalsFor = standing.goalsFor ?? 0;
    const goalsAgainst = standing.goalsAgainst ?? 0;
    return {
      participantId: standing.participantId,
      position,
      name: this.participants.get(standing.participantId)?.displayName ?? this.t('bracket.tbd'),
      played: standing.played,
      won: standing.won,
      drawn: standing.drawn ?? 0,
      lost: standing.lost,
      setsFor,
      setsAgainst,
      setsDiff: signed(setsFor - setsAgainst),
      gamesFor,
      gamesAgainst,
      gamesDiff: signed(gamesFor - gamesAgainst),
      goalsFor,
      goalsAgainst,
      goalsDiff: signed(goalsFor - goalsAgainst),
      points: standing.points ?? 0,
      isHighlighted: standing.participantId === this.highlightId
    };
  }

  private match(match: DrawMatch, roundLabel: string, isThirdPlace: boolean): DrawMatchView {
    const result = match.result;
    const status: DrawMatchStatus = result?.status ?? 'scheduled';
    const winnerSide: DrawSide | null = result && DECIDED_STATUSES.includes(status) ? result.winnerSide : null;
    const home = this.side(match, 'home', winnerSide);
    const away = this.side(match, 'away', winnerSide);
    const statusLabel = this.t(`bracket.status.${status}`);
    const isGoals = this.scoringKind === 'goals';
    const goals = isGoals ? result?.goals ?? null : null;
    const penalties = isGoals && goals ? result?.penalties ?? null : null;
    const goalsText = goals ? formatGoalsScore(goals) : '';
    const penaltiesText = penalties ? formatPenalties(penalties, this.t) : '';
    const scoreText = isGoals
      ? [goalsText, penaltiesText].filter(Boolean).join(' ')
      : formatSetsScore(result?.sets ?? []);
    const isDraw = isGoalsDraw(status, winnerSide, goals, penalties);
    const isBye = match.home.kind === 'bye' || match.away.kind === 'bye';

    const aria = [format(this.t('bracket.match.ariaLabel'), { round: roundLabel, number: match.number, home: home.name, away: away.name })];
    if (!isBye) {
      aria.push(statusLabel);
    }
    if (goalsText || (!isGoals && scoreText)) {
      aria.push(format(this.t('bracket.match.ariaScore'), { score: isGoals ? goalsText : scoreText }));
    }
    if (penalties) {
      aria.push(format(this.t('bracket.match.ariaPenalties'), { home: penalties.home, away: penalties.away }));
    }
    if (isDraw) {
      aria.push(this.t('bracket.match.draw'));
    }
    if (winnerSide) {
      aria.push(format(this.t('bracket.match.ariaWinner'), { name: (winnerSide === 'home' ? home : away).name }));
    }

    return {
      id: match.id,
      number: match.number,
      roundLabel,
      status,
      statusLabel,
      statusBadge: STATUS_BADGES[status],
      hasResult: result != null,
      home,
      away,
      isBye,
      isThirdPlace,
      courtName: result?.courtName ?? null,
      scheduledAt: result?.scheduledAt ?? null,
      schedule: isBye ? null : matchScheduleOf(match),
      durationMinutes: this.duration(result?.startedAt ?? null, result?.finishedAt ?? null),
      scoringKind: this.scoringKind,
      scoreText,
      scoreRows: isGoals ? [] : this.scoreRows(result?.sets ?? [], status === 'inProgress'),
      isDraw,
      penaltiesText,
      ariaLabel: aria.join('. '),
      source: match
    };
  }

  /**
   * One row per set (S9). The third set is a super tie-break when the draw plays one, or when its score can only be one
   * (10 or more points); a 7-6 set carries its tie-break points in parentheses.
   */
  private scoreRows(sets: readonly DrawSetScore[], inProgress: boolean): DrawScoreRowView[] {
    return sets.map((set, index) => {
      const isSuperTiebreak = index === 2 && (this.superTiebreak || Math.max(set.home, set.away) >= 10);
      const label = isSuperTiebreak ? this.t('bracket.score.superTiebreak') : format(this.t('bracket.detail.set'), { n: index + 1 });
      const games = { n: index + 1, home: set.home, away: set.away };
      const spoken = isSuperTiebreak
        ? format(this.t('bracket.score.superTiebreakSpoken'), games)
        : set.tiebreak
          ? format(this.t('bracket.score.setWithTiebreakSpoken'), { ...games, tiebreakHome: set.tiebreak.home, tiebreakAway: set.tiebreak.away })
          : format(this.t('bracket.score.setSpoken'), games);
      return {
        label,
        home: set.home,
        away: set.away,
        homeWon: set.home > set.away,
        awayWon: set.away > set.home,
        tiebreak: set.tiebreak && !isSuperTiebreak ? `(${set.tiebreak.home}–${set.tiebreak.away})` : null,
        isSuperTiebreak,
        isLive: inProgress && index === sets.length - 1,
        spoken
      };
    });
  }

  private duration(startedAt: string | null, finishedAt: string | null): number | null {
    if (!startedAt || !finishedAt) return null;
    const minutes = Math.round((Date.parse(finishedAt) - Date.parse(startedAt)) / 60000);
    return Number.isFinite(minutes) && minutes > 0 ? minutes : null;
  }

  private side(match: DrawMatch, side: DrawSide, winnerSide: DrawSide | null): DrawSideView {
    const slot = side === 'home' ? match.home : match.away;
    // Goals draws have no sets nor games (round 4 S1), whatever the payload carries.
    const sets: DrawSetView[] = (this.scoringKind === 'goals' ? [] : match.result?.sets ?? []).map(set => {
      const own = side === 'home' ? set.home : set.away;
      const other = side === 'home' ? set.away : set.home;
      const ownTiebreak = set.tiebreak ? (side === 'home' ? set.tiebreak.home : set.tiebreak.away) : null;
      return { games: own, tiebreak: ownTiebreak != null && own < other ? ownTiebreak : null, won: own > other };
    });
    const goals = this.scoringKind === 'goals' ? match.result?.goals ?? null : null;
    const penalties = goals ? match.result?.penalties ?? null : null;
    const base = {
      sets,
      goals: goals ? goals[side] : null,
      penalties: penalties ? penalties[side] : null,
      isWinner: winnerSide === side,
      isLoser: winnerSide != null && winnerSide !== side
    };

    if (slot.kind === 'bye') {
      return { ...base, state: 'bye', participantId: null, name: this.t('bracket.bye'), lines: [], seedRank: null, isHighlighted: false };
    }

    const participantId = slot.kind === 'participant' ? slot.participantId ?? null : slot.resolvedParticipantId ?? null;
    const participant = participantId ? this.participants.get(participantId) : undefined;
    if (participant) {
      return {
        ...base,
        state: 'participant',
        participantId: participant.id,
        name: participant.displayName,
        lines: this.draw.participationFormat !== 'team' && participant.members.length > 0
          ? participant.members.map(surname)
          : [participant.displayName],
        seedRank: participant.seedRank,
        isHighlighted: participant.id === this.highlightId
      };
    }

    return { ...base, state: 'pending', participantId: null, name: this.placeholder(slot), lines: [], seedRank: null, isHighlighted: false };
  }

  private placeholder(slot: DrawSlot): string {
    if ((slot.kind === 'winnerOf' || slot.kind === 'loserOf') && slot.matchId) {
      const source = this.matches.get(slot.matchId);
      if (source) {
        const key = slot.kind === 'winnerOf' ? 'bracket.placeholder.winnerOf' : 'bracket.placeholder.loserOf';
        return format(this.t(key), { round: source.roundNumber, match: source.number });
      }
    }
    if (slot.kind === 'groupPosition' && slot.groupId && slot.rank) {
      const ordinalKey = `bracket.ordinal.${slot.rank}`;
      const ordinal = this.t(ordinalKey);
      const rank = ordinal === ordinalKey ? format(this.t('bracket.ordinal.other'), { n: slot.rank }) : ordinal;
      return format(this.t('bracket.placeholder.groupPosition'), { rank, group: slot.groupId });
    }
    return this.t('bracket.tbd');
  }
}

export function buildDrawView(draw: TournamentDraw | null, t: Translate, highlightParticipantId: string | null = null): DrawView {
  if (!draw) {
    return { scoringKind: 'sets', participationFormat: 'pair', phases: [], hasKnockout: false, isEmpty: true };
  }
  return new DrawViewBuilder(draw, t, highlightParticipantId).build();
}

/** Whole-tournament statistics of a draw (standings statistics S2): its scoring kind and rows numbered by rank. */
export interface DrawStatisticsView {
  scoringKind: DrawScoringKind;
  participationFormat: DrawParticipationFormat;
  rows: DrawStandingRowView[];
}

export function buildDrawStatistics(
  draw: TournamentDraw | null,
  t: Translate,
  highlightParticipantId: string | null = null
): DrawStatisticsView {
  if (!draw) {
    return { scoringKind: 'sets', participationFormat: 'pair', rows: [] };
  }
  return {
    scoringKind: drawScoringKind(draw),
    participationFormat: draw.participationFormat,
    rows: new DrawViewBuilder(draw, t, highlightParticipantId).statistics()
  };
}

/** `85` → `1 h 25 min`; `40` → `40 min`. */
export function formatDuration(minutes: number, t: Translate): string {
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  return hours > 0
    ? format(t('bracket.duration.hoursMinutes'), { h: hours, m: rest })
    : format(t('bracket.duration.minutes'), { m: rest });
}
