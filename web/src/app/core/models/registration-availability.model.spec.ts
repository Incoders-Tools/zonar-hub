import {
  AVAILABILITY_MAX_WINDOWS,
  AvailabilityWindow,
  availabilityWindowProblem,
  sortAvailabilityWindows,
  tournamentDays,
  windowsOverlap
} from './registration-availability.model';

const range = { startDate: '2099-11-20', endDate: '2099-11-22' };
const window = (date: string, start: string, end: string): AvailabilityWindow => ({ date, start, end });

describe('registration availability rules (polish S5, API mirror)', () => {
  it('lists every tournament day, both ends included, across a month change', () => {
    expect(tournamentDays(range)).toEqual(['2099-11-20', '2099-11-21', '2099-11-22']);
    expect(tournamentDays({ startDate: '2099-11-30', endDate: '2099-12-01' })).toEqual(['2099-11-30', '2099-12-01']);
    expect(tournamentDays({ startDate: '2099-11-20', endDate: '2099-11-19' })).toEqual(['2099-11-20']);
    expect(tournamentDays({ startDate: '', endDate: '' })).toEqual([]);
  });

  it('accepts a window inside the dates with start before end', () => {
    expect(availabilityWindowProblem(window('2099-11-22', '08:00', '12:00'), [], range)).toBeNull();
  });

  it('refuses a day outside the tournament dates', () => {
    expect(availabilityWindowProblem(window('2099-11-23', '08:00', '12:00'), [], range)).toBe('outsideDates');
    expect(availabilityWindowProblem(window('2099-11-19', '08:00', '12:00'), [], range)).toBe('outsideDates');
  });

  it('refuses a start that is not before the end, and malformed times', () => {
    expect(availabilityWindowProblem(window('2099-11-20', '12:00', '12:00'), [], range)).toBe('startNotBeforeEnd');
    expect(availabilityWindowProblem(window('2099-11-20', '13:00', '12:00'), [], range)).toBe('startNotBeforeEnd');
    expect(availabilityWindowProblem(window('2099-11-20', '', '12:00'), [], range)).toBe('invalidTime');
    expect(availabilityWindowProblem(window('2099-11-20', '24:00', '25:00'), [], range)).toBe('invalidTime');
  });

  it('refuses an overlap on the same day only; touching windows are fine', () => {
    const existing = [window('2099-11-20', '08:00', '12:00')];
    expect(availabilityWindowProblem(window('2099-11-20', '11:00', '13:00'), existing, range)).toBe('overlap');
    expect(availabilityWindowProblem(window('2099-11-20', '12:00', '13:00'), existing, range)).toBeNull();
    expect(availabilityWindowProblem(window('2099-11-21', '09:00', '10:00'), existing, range)).toBeNull();
    expect(windowsOverlap(window('2099-11-20', '09:00', '10:00'), existing[0])).toBeTrue();
  });

  it(`refuses a window beyond ${AVAILABILITY_MAX_WINDOWS}`, () => {
    const full = Array.from({ length: AVAILABILITY_MAX_WINDOWS }, (_, i) =>
      window('2099-11-20', `${String(i).padStart(2, '0')}:00`, `${String(i).padStart(2, '0')}:30`));
    expect(availabilityWindowProblem(window('2099-11-21', '08:00', '09:00'), full, range)).toBe('tooMany');
    expect(availabilityWindowProblem(window('2099-11-21', '08:00', '09:00'), full.slice(1), range)).toBeNull();
  });

  it('sorts by date, then start time', () => {
    expect(sortAvailabilityWindows([
      window('2099-11-21', '08:00', '09:00'), window('2099-11-20', '18:00', '19:00'), window('2099-11-20', '08:00', '09:00')
    ])).toEqual([
      window('2099-11-20', '08:00', '09:00'), window('2099-11-20', '18:00', '19:00'), window('2099-11-21', '08:00', '09:00')
    ]);
  });
});
