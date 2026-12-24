import {
  REGISTRATION_AVAILABILITY_MAX_WINDOWS,
  RegistrationAvailability,
  availabilityCompactText,
  availabilityWeekday,
  hasRegistrationAvailabilityIssues,
  registrationAvailabilityIssues,
  toRegistrationAvailability,
  registrationTournamentDays
} from './registration-availability.model';

const tournament = { startDate: '2030-12-06', endDate: '2030-12-08' };
const available = (...windows: RegistrationAvailability['windows']): RegistrationAvailability => ({ kind: 'available', windows });
const short: Record<string, string> = { sun: 'Dom', mon: 'Lun', tue: 'Mar', wed: 'Mié', thu: 'Jue', fri: 'Vie', sat: 'Sáb' };

describe('registration availability rules (contract "Availability")', () => {
  it('accepts no availability and windows inside the tournament dates, both days included', () => {
    expect(hasRegistrationAvailabilityIssues(registrationAvailabilityIssues(null, tournament))).toBeFalse();
    const issues = registrationAvailabilityIssues(available(
      { date: '2030-12-06', start: '18:00', end: '23:00' },
      { date: '2030-12-08', start: '09:00', end: '13:00' }
    ), tournament);
    expect(issues).toEqual({ windows: {}, tooMany: false });
  });

  it('refuses a day outside the tournament, a start not before the end and a missing field', () => {
    const issues = registrationAvailabilityIssues(available(
      { date: '2030-12-05', start: '10:00', end: '12:00' },
      { date: '2030-12-07', start: '12:00', end: '12:00' },
      { date: '2030-12-07', start: '14:00', end: '13:00' },
      { date: '', start: '10:00', end: '12:00' },
      { date: '2030-12-07', start: '25:00', end: '26:00' }
    ), tournament);
    expect(issues.windows).toEqual({ 0: 'outsideTournament', 1: 'invalidRange', 2: 'invalidRange', 3: 'incomplete', 4: 'incomplete' });
  });

  it('marks every window that overlaps another of the same day; touching windows and other days do not overlap', () => {
    const issues = registrationAvailabilityIssues(available(
      { date: '2030-12-07', start: '09:00', end: '13:00' },
      { date: '2030-12-07', start: '12:00', end: '15:00' },
      { date: '2030-12-07', start: '15:00', end: '18:00' },
      { date: '2030-12-08', start: '09:00', end: '13:00' }
    ), tournament);
    expect(issues.windows).toEqual({ 0: 'overlap', 1: 'overlap' });
  });

  it('refuses more than 20 windows', () => {
    const windows = Array.from({ length: REGISTRATION_AVAILABILITY_MAX_WINDOWS + 1 }, (_, i) =>
      ({ date: '2030-12-07', start: `${String(i).padStart(2, '0')}:00`, end: `${String(i).padStart(2, '0')}:30` }));
    expect(registrationAvailabilityIssues(available(...windows), tournament).tooMany).toBeTrue();
    expect(registrationAvailabilityIssues(available(...windows.slice(0, 20)), tournament).tooMany).toBeFalse();
  });

  it('does not restrict the side of a missing tournament date', () => {
    const issues = registrationAvailabilityIssues(available({ date: '2040-01-01', start: '10:00', end: '11:00' }), { startDate: '2030-12-06' });
    expect(issues.windows).toEqual({});
  });
});

describe('availability texts', () => {
  it('reads the weekday of a date in UTC', () => {
    expect(availabilityWeekday('2030-12-06')).toBe('fri');
    expect(availabilityWeekday('2030-12-08')).toBe('sun');
  });

  it('summarizes the windows by day in date order with compact hours', () => {
    const text = availabilityCompactText([
      { date: '2030-12-07', start: '16:00', end: '20:30' },
      { date: '2030-12-06', start: '18:00', end: '23:00' },
      { date: '2030-12-07', start: '09:00', end: '13:00' }
    ], day => short[day]);
    expect(text).toBe('Vie 18–23, Sáb 9–13 / 16–20:30');
  });

  it('shows only the day name for a whole day', () => {
    expect(availabilityCompactText([{ date: '2030-12-08', start: '00:00', end: '23:59' }], day => short[day])).toBe('Dom');
    expect(availabilityCompactText([], day => short[day])).toBe('');
  });

  it('lists the tournament days, the start day alone without an end, nothing without dates', () => {
    expect(registrationTournamentDays('2030-12-30', '2031-01-01')).toEqual(['2030-12-30', '2030-12-31', '2031-01-01']);
    expect(registrationTournamentDays('2030-12-06T00:00:00Z', '')).toEqual(['2030-12-06']);
    expect(registrationTournamentDays('', '')).toEqual([]);
    expect(registrationTournamentDays('2030-12-08', '2030-12-06')).toEqual([]);
  });

  it('normalizes an API value and drops an unknown kind', () => {
    expect(toRegistrationAvailability({ kind: 'unavailable', windows: [{ date: '2030-12-08T00:00:00', start: '09:00:00', end: '13:00:00' }] }))
      .toEqual({ kind: 'unavailable', windows: [{ date: '2030-12-08', start: '09:00', end: '13:00' }] });
    expect(toRegistrationAvailability({ kind: 'other', windows: [] })).toBeNull();
    expect(toRegistrationAvailability(undefined)).toBeNull();
  });
});
