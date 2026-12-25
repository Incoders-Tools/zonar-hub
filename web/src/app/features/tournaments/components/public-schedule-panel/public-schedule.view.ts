import { AppLocale } from '../../../../core/i18n/i18n.types';
import { PublicScheduleItem } from '../../../../core/models/public-tournament.model';
import { DrawMatchStatus } from '../../../../core/models/tournament-draw.model';
import {
  formatScheduleDay,
  formatScheduleShortDay,
  formatScheduleTime
} from '../../../../shared/components/tournament-bracket/match-schedule.format';
import {
  formatGoalsScore,
  formatPenalties,
  formatSetsScore,
  isGoalsDraw
} from '../../../../shared/components/tournament-bracket/draw-view.model';

/**
 * Presentation model of the public "Programación" view (`odd/tasks/match-scheduling.md`, S5): scheduled matches grouped
 * by day, every label already translated and formatted for the active locale. Built by `buildScheduleDays` (pure).
 */

export type Translate = (key: string) => string;

export interface ScheduleSideView {
  name: string;
  isWinner: boolean;
  /** Still to be decided: the API sent no name for this side. */
  isPending: boolean;
}

export interface ScheduleRowView {
  matchId: string;
  /** `18:30` in the locale's clock. */
  time: string;
  /** `yyyy-MM-ddTHH:mm`. */
  dateTime: string;
  court: string | null;
  /** `Cuartos de final`, `Grupo A · Fecha 2`. */
  roundLabel: string;
  home: ScheduleSideView;
  away: ScheduleSideView;
  /** Null while the match has not started. */
  status: DrawMatchStatus | null;
  statusLabel: string | null;
  /**
   * `6-4, 7-6(5)` from the home side; `2 – 1` or `2 – 2 (4–3 pen.)` for goals (standings statistics S3); the API text
   * when it sends one; empty without a score.
   */
  scoreText: string;
  /** A completed goals match level without a winner nor a shoot-out (a group or round-robin draw): shown as "Empate". */
  isDraw: boolean;
}

export interface ScheduleDayView {
  /** `yyyy-MM-dd`. */
  date: string;
  /** `Sábado, 27 de diciembre`. */
  label: string;
  /** `Sáb 27/12`, for the day filter. */
  shortLabel: string;
  rows: ScheduleRowView[];
}

function format(template: string, params: Record<string, string | number>): string {
  return Object.entries(params).reduce((text, [key, value]) => text.split(`{${key}}`).join(String(value)), template);
}

const GROUP_MATCH_ID = /^G-([^-]+)-R(\d+)-M\d+$/;
const ROUND_NUMBER_ID = /-R(\d+)-M\d+$/;

/**
 * Round label from the draw round key and the stable match id: a group match reads `Grupo A · Fecha 2`, a round robin
 * match `Fecha 2`, a knockout match the round name (`Final`, `R16`). An unknown key is shown as sent.
 */
export function scheduleRoundLabel(item: Pick<PublicScheduleItem, 'matchId' | 'roundName'>, t: Translate): string {
  const group = GROUP_MATCH_ID.exec(item.matchId);
  if (group) {
    return `${format(t('bracket.group.title'), { group: group[1] })} · ${format(t('bracket.round.matchday'), { n: group[2] })}`;
  }
  const roundNumber = ROUND_NUMBER_ID.exec(item.matchId)?.[1];
  const key = item.roundName.trim();
  const roundOf = /^round_of_(\d+)$/.exec(key);
  if (roundOf) return format(t('bracket.round.roundOfLong'), { n: roundOf[1] });
  switch (key) {
    case 'final': return t('bracket.round.final');
    case 'semifinal': return t('bracket.round.semifinals');
    case 'quarterfinal': return t('bracket.round.quarterfinals');
    case 'third_place':
    case 'thirdPlace': return t('bracket.round.thirdPlace');
    case 'matchday': return roundNumber ? format(t('bracket.round.matchday'), { n: roundNumber }) : key;
    case '': return roundNumber ? format(t('bracket.round.number'), { n: roundNumber }) : t('bracket.tbd');
    default: return key;
  }
}

function row(item: PublicScheduleItem, locale: AppLocale, t: Translate): ScheduleRowView {
  const result = item.result;
  const side = (index: number, winner: boolean): ScheduleSideView => {
    const name = item.participants[index] ?? '';
    return { name: name || t('bracket.tbd'), isWinner: winner, isPending: !name };
  };
  const goals = result?.goals ?? null;
  const penalties = goals ? result?.penalties ?? null : null;
  const goalsText = goals
    ? [formatGoalsScore(goals), penalties ? formatPenalties(penalties, t) : ''].filter(Boolean).join(' ')
    : '';
  const scoreText = result ? result.text ?? (goalsText || formatSetsScore(result.sets)) : '';
  return {
    matchId: item.matchId,
    time: formatScheduleTime(item.date, item.start, locale),
    dateTime: `${item.date}T${item.start}`,
    court: item.courtName,
    roundLabel: scheduleRoundLabel(item, t),
    home: side(0, result?.winnerSide === 'home'),
    away: side(1, result?.winnerSide === 'away'),
    status: result?.status ?? null,
    statusLabel: result ? t(`bracket.status.${result.status}`) : null,
    scoreText,
    isDraw: result ? isGoalsDraw(result.status, result.winnerSide, goals, penalties) : false
  };
}

/** Groups the schedule by day, in date order; inside a day the rows keep the API order (time, then court). */
export function buildScheduleDays(items: PublicScheduleItem[], locale: AppLocale, t: Translate): ScheduleDayView[] {
  const days = new Map<string, PublicScheduleItem[]>();
  for (const item of items) {
    const list = days.get(item.date) ?? [];
    list.push(item);
    days.set(item.date, list);
  }
  return [...days.entries()]
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([date, dayItems]) => ({
      date,
      label: formatScheduleDay(date, locale),
      shortLabel: formatScheduleShortDay(date, locale),
      rows: dayItems.map(item => row(item, locale, t))
    }));
}
