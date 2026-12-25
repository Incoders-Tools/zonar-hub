import {
  CourtSlot,
  courtSlotIssues,
  isValidMatchDuration,
  minutesToTime,
  timeToMinutes,
  toScheduleWarnings,
  toTournamentSchedule
} from './tournament-schedule.model';

const rules = { days: ['2030-12-01', '2030-12-02'], courtIds: ['court-1', 'court-2'] };

function slot(overrides: Partial<CourtSlot> = {}): CourtSlot {
  return { courtId: 'court-1', date: '2030-12-01', start: '09:00', end: '13:00', ...overrides };
}

describe('tournament schedule model', () => {
  describe('courtSlotIssues (client mirror of schedule.invalid_slots)', () => {
    it('accepts windows of the tournament courts and days, including windows that touch', () => {
      expect(courtSlotIssues([slot(), slot({ start: '13:00', end: '19:00' }), slot({ courtId: 'court-2' })], rules)).toEqual({});
    });

    it('reports a missing field, an unknown court, a day outside the tournament and start not before end', () => {
      expect(courtSlotIssues([
        slot({ start: '' }),
        slot({ courtId: 'court-9' }),
        slot({ date: '2030-12-03' }),
        slot({ start: '13:00', end: '13:00' })
      ], rules)).toEqual({ 0: 'incomplete', 1: 'unknownCourt', 2: 'outsideTournament', 3: 'invalidRange' });
    });

    it('reports both windows of an overlap on the same court and day only', () => {
      expect(courtSlotIssues([
        slot(),
        slot({ start: '12:00', end: '14:00' }),
        slot({ courtId: 'court-2', start: '12:00', end: '14:00' }),
        slot({ date: '2030-12-02', start: '12:00', end: '14:00' })
      ], rules)).toEqual({ 0: 'overlap', 1: 'overlap' });
    });
  });

  it('validates the match duration as an integer from 15 to 300', () => {
    expect([15, 90, 300, '45'].map(isValidMatchDuration)).toEqual([true, true, true, true]);
    expect([14, 301, 45.5, '', null, 'abc'].map(isValidMatchDuration)).toEqual([false, false, false, false, false, false]);
  });

  it('converts times to minutes and back', () => {
    expect(timeToMinutes('09:30')).toBe(570);
    expect(minutesToTime(570)).toBe('09:30');
    expect(minutesToTime(25 * 60)).toBe('23:59');
  });

  it('normalises a schedule payload: trimmed times, locked flag, unknown reasons as no_slot', () => {
    expect(toTournamentSchedule({
      items: [{ matchId: 'KO-R1-M1', courtId: 'c', date: '2030-12-01T00:00:00Z', start: '09:00:00', end: '10:30:00' }],
      unplaced: [{ matchId: 'KO-R2-M1', reason: 'something_new' }]
    })).toEqual({
      items: [{ matchId: 'KO-R1-M1', courtId: 'c', date: '2030-12-01', start: '09:00', end: '10:30', locked: false }],
      unplaced: [{ matchId: 'KO-R2-M1', reason: 'no_slot' }]
    });
    expect(toTournamentSchedule(null)).toEqual({ items: [], unplaced: [] });
  });

  it('keeps the known warnings once each', () => {
    expect(toScheduleWarnings(['outside_slot', 'nope', 'outside_slot', 'before_previous_round'])).toEqual(['outside_slot', 'before_previous_round']);
    expect(toScheduleWarnings(undefined)).toEqual([]);
  });
});
