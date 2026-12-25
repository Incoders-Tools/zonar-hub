import { TRANSLATIONS } from '../i18n/i18n.translations';
import { ScheduleEntry } from '../models/tournament-schedule.model';
import { buildGroupsThenKnockoutDraw, buildKnockoutDraw, buildSixPairByeKnockoutDraw } from '../models/tournament-draw.testing';
import { openScheduleMatches, scheduleConflicts, scheduleDays, scheduleMatches, timelineRange } from './draw-schedule-rules';

const t = (key: string) => TRANSLATIONS.es[key] ?? key;

function entry(matchId: string, overrides: Partial<ScheduleEntry> = {}): ScheduleEntry {
  return { matchId, courtId: 'court-1', date: '2030-12-01', start: '09:00', end: '10:30', locked: false, ...overrides };
}

describe('draw schedule rules', () => {
  describe('scheduleMatches', () => {
    it('lists the matches in draw order with round labels and names; pending slots read "Por definir"', () => {
      const matches = scheduleMatches(buildKnockoutDraw(4), t);
      expect(matches.map(match => [match.id, match.roundLabel, match.homeName, match.awayName])).toEqual([
        ['KO-R1-M1', 'Semifinales', 'Gómez / Pérez', 'Torres / Molina'],
        ['KO-R1-M2', 'Semifinales', 'Fernández / Ruiz', 'Sosa / Díaz'],
        ['KO-R2-M1', 'Final', 'Por definir', 'Por definir']
      ]);
      expect(matches.map(match => match.roundIndex)).toEqual([0, 0, 1]);
      expect(matches[2].participantIds).toEqual([]);
    });

    it('leaves byes out', () => {
      const ids = scheduleMatches(buildSixPairByeKnockoutDraw(), t).map(match => match.id);
      expect(ids).not.toContain('KO-R1-M1');
      expect(ids).not.toContain('KO-R1-M3');
      expect(ids).toContain('KO-R1-M2');
    });

    it('labels group matches with their group and matchday', () => {
      const group = scheduleMatches(buildGroupsThenKnockoutDraw(), t).find(match => match.id.startsWith('G-B-R2'));
      expect(group?.roundLabel).toBe('Grupo B, fecha 2');
    });

    it('is empty without a draw', () => {
      expect(scheduleMatches(null, t)).toEqual([]);
    });
  });

  describe('scheduleConflicts', () => {
    const matches = scheduleMatches(buildKnockoutDraw(4), t);

    it('flags two matches on the same court at the same time as court_busy', () => {
      const conflicts = scheduleConflicts([entry('KO-R1-M1'), entry('KO-R1-M2', { start: '10:00', end: '11:30' })], matches);
      expect(conflicts.get('KO-R1-M1')).toEqual(['court_busy']);
      expect(conflicts.get('KO-R1-M2')).toEqual(['court_busy']);
    });

    it('does not flag matches that only touch, or that are on other courts or days', () => {
      const conflicts = scheduleConflicts([
        entry('KO-R1-M1'),
        entry('KO-R1-M2', { start: '10:30', end: '12:00' }),
        entry('KO-R2-M1', { courtId: 'court-2' })
      ], matches);
      expect(conflicts.size).toBe(0);
    });

    it('flags a participant playing two matches at the same time as participant_busy', () => {
      const shared = [...matches];
      shared[1] = { ...shared[1], participantIds: ['p1', 'p9'] };
      const conflicts = scheduleConflicts([entry('KO-R1-M1'), entry('KO-R1-M2', { courtId: 'court-2' })], shared);
      expect(conflicts.get('KO-R1-M1')).toEqual(['participant_busy']);
    });
  });

  it('lists the matches without an entry with the engine reason, or not_scheduled', () => {
    const matches = scheduleMatches(buildKnockoutDraw(4), t);
    const open = openScheduleMatches(matches, [entry('KO-R1-M1')], [{ matchId: 'KO-R2-M1', reason: 'waiting_for_previous_round' }]);
    expect(open.map(row => [row.match.id, row.reason])).toEqual([
      ['KO-R1-M2', 'not_scheduled'],
      ['KO-R2-M1', 'waiting_for_previous_round']
    ]);
  });

  describe('timelineRange', () => {
    it('spans the whole hours of the slots and entries', () => {
      expect(timelineRange([{ start: '09:30', end: '13:00' }], [{ start: '18:00', end: '19:15' }])).toEqual({ start: 9 * 60, end: 20 * 60 });
    });

    it('shows 09:00–23:00 for an empty day', () => {
      expect(timelineRange([], [])).toEqual({ start: 9 * 60, end: 23 * 60 });
    });
  });

  it('keeps the tournament days and adds any other date an entry uses, in order', () => {
    expect(scheduleDays(['2030-12-01', '2030-12-02'], [entry('KO-R1-M1', { date: '2030-11-30' })]))
      .toEqual(['2030-11-30', '2030-12-01', '2030-12-02']);
  });
});
