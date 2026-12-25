import { AppLocale } from '../../../core/i18n/i18n.types';
import { MatchSchedule } from '../../../core/models/public-tournament.model';

/** Locale-aware labels of a match schedule (`odd/tasks/match-scheduling.md`, S5). */
export interface MatchScheduleLabel {
  /** Short weekday and day: `Sáb 27/12` (es), `Sat 12/27` (en). */
  day: string;
  /** Long weekday and date for day headers and screen readers: `Sábado, 27 de diciembre`. */
  longDay: string;
  /** Start time in the locale's clock: `18:30` (es, pt), `06:30 PM` (en). */
  time: string;
  court: string | null;
  /** Compact line of the match card: `Sáb 27/12 · 18:30 · Cancha 2`. */
  text: string;
  /** `yyyy-MM-ddTHH:mm` for `<time datetime>`. */
  dateTime: string;
}

function capitalize(value: string, locale: AppLocale): string {
  return value ? value.charAt(0).toLocaleUpperCase(locale) + value.slice(1) : value;
}

/** Local date of a `yyyy-MM-dd` day and `HH:mm` time; the schedule is in the venue's time, never shifted by UTC. */
function toLocalDate(date: string, start = '00:00'): Date {
  const [year, month, day] = date.split('-').map(Number);
  const [hours, minutes] = start.split(':').map(Number);
  return new Date(year, month - 1, day, hours, minutes);
}

/** `Sábado, 27 de diciembre` (es), `Saturday, December 27` (en), `Sábado, 27 de dezembro` (pt). */
export function formatScheduleDay(date: string, locale: AppLocale): string {
  const value = new Intl.DateTimeFormat(locale, { weekday: 'long', day: 'numeric', month: 'long' }).format(toLocalDate(date));
  return capitalize(value, locale);
}

/** `Sáb 27/12`: short weekday (without the abbreviation dot) and the day and month in the locale's order. */
export function formatScheduleShortDay(date: string, locale: AppLocale): string {
  const local = toLocalDate(date);
  const weekday = new Intl.DateTimeFormat(locale, { weekday: 'short' }).format(local).replace(/\.$/, '');
  const dayMonth = new Intl.DateTimeFormat(locale, { day: '2-digit', month: '2-digit' }).format(local);
  return `${capitalize(weekday, locale)} ${dayMonth}`;
}

export function formatScheduleTime(date: string, start: string, locale: AppLocale): string {
  return new Intl.DateTimeFormat(locale, { hour: '2-digit', minute: '2-digit' }).format(toLocalDate(date, start));
}

export function formatMatchSchedule(schedule: MatchSchedule, locale: AppLocale): MatchScheduleLabel {
  const day = formatScheduleShortDay(schedule.date, locale);
  const time = formatScheduleTime(schedule.date, schedule.start, locale);
  return {
    day,
    longDay: formatScheduleDay(schedule.date, locale),
    time,
    court: schedule.courtName,
    text: [day, time, schedule.courtName].filter(Boolean).join(' · '),
    dateTime: `${schedule.date}T${schedule.start}`
  };
}

/** Spoken schedule from a template like `Programado para el {day} a las {time}` plus `en {court}` when known. */
export function spokenMatchSchedule(label: MatchScheduleLabel, template: string, courtTemplate: string): string {
  const when = template.split('{day}').join(label.longDay).split('{time}').join(label.time);
  return label.court ? `${when} ${courtTemplate.split('{court}').join(label.court)}` : when;
}
