import {
  RegistrationCapacity,
  allowedManualPayments,
  allowedRegistrationTransitions,
  isRegistrationCapacityFull,
  registrationSeedIssues,
  registrationUnitOf,
  registrationWindowStatus
} from './tournament-registration.model';

const capacity = (overrides: Partial<RegistrationCapacity> = {}): RegistrationCapacity => ({
  maxPairs: 8, confirmed: 3, pending: 2, waitlisted: 1, placesLeft: 5, ...overrides
});

describe('tournament registration rules (D2)', () => {
  it('lets a pending registration be confirmed, rejected, waitlisted or cancelled', () => {
    expect(allowedRegistrationTransitions('pending')).toEqual(['confirm', 'reject', 'waitlist', 'cancel']);
  });

  it('lets a waitlisted registration be confirmed or cancelled', () => {
    expect(allowedRegistrationTransitions('waitlisted')).toEqual(['confirm', 'cancel']);
  });

  it('lets a confirmed registration only be cancelled', () => {
    expect(allowedRegistrationTransitions('confirmed')).toEqual(['cancel']);
  });

  it('allows no change from the final statuses', () => {
    expect(allowedRegistrationTransitions('rejected')).toEqual([]);
    expect(allowedRegistrationTransitions('cancelled')).toEqual([]);
  });

  it('marks paid from pending or failed and refunded from paid only (D5)', () => {
    expect(allowedManualPayments('pending')).toEqual(['paid']);
    expect(allowedManualPayments('failed')).toEqual(['paid']);
    expect(allowedManualPayments('paid')).toEqual(['refunded']);
    expect(allowedManualPayments('refunded')).toEqual([]);
    expect(allowedManualPayments('notRequired')).toEqual([]);
  });

  it('is full when no place is left and never full without a limit', () => {
    expect(isRegistrationCapacityFull(capacity({ placesLeft: 0, confirmed: 8 }))).toBeTrue();
    expect(isRegistrationCapacityFull(capacity({ placesLeft: 1 }))).toBeFalse();
    expect(isRegistrationCapacityFull(capacity({ maxPairs: null, placesLeft: null }))).toBeFalse();
    expect(isRegistrationCapacityFull(null)).toBeFalse();
  });
});

describe('registration seed ranks (S1)', () => {
  it('accepts unique positive ranks up to the confirmed count and empty ranks', () => {
    expect(registrationSeedIssues([
      { registrationId: 'r-1', seedRank: 1 },
      { registrationId: 'r-2', seedRank: 3 },
      { registrationId: 'r-3', seedRank: null }
    ], 3)).toEqual({});
  });

  it('flags zero, negative and fractional ranks as invalid', () => {
    expect(registrationSeedIssues([
      { registrationId: 'r-1', seedRank: 0 },
      { registrationId: 'r-2', seedRank: -1 },
      { registrationId: 'r-3', seedRank: 1.5 }
    ], 3)).toEqual({ 'r-1': 'invalid', 'r-2': 'invalid', 'r-3': 'invalid' });
  });

  it('flags a rank above the confirmed count', () => {
    expect(registrationSeedIssues([{ registrationId: 'r-1', seedRank: 4 }], 3)).toEqual({ 'r-1': 'outOfRange' });
  });

  it('flags every registration that shares a rank', () => {
    expect(registrationSeedIssues([
      { registrationId: 'r-1', seedRank: 2 },
      { registrationId: 'r-2', seedRank: 2 },
      { registrationId: 'r-3', seedRank: 1 }
    ], 3)).toEqual({ 'r-1': 'duplicate', 'r-2': 'duplicate' });
  });
});

describe('registration window status (S1)', () => {
  const window = { registrationStartDate: '2026-11-01', registrationEndDate: '2026-11-15', registrationsClosed: false };

  it('is open between both days, inclusive', () => {
    expect(registrationWindowStatus(window, '2026-11-01')).toBe('open');
    expect(registrationWindowStatus(window, '2026-11-15')).toBe('open');
  });

  it('has not started before the first day and has ended after the last one', () => {
    expect(registrationWindowStatus(window, '2026-10-31')).toBe('notStarted');
    expect(registrationWindowStatus(window, '2026-11-16')).toBe('ended');
  });

  it('does not restrict a side without a date', () => {
    expect(registrationWindowStatus({ registrationStartDate: '', registrationEndDate: '' }, '2026-11-16')).toBe('open');
  });

  it('is closed whatever the dates say when the organizer closed it', () => {
    expect(registrationWindowStatus({ ...window, registrationsClosed: true }, '2026-11-05')).toBe('closed');
  });
});

describe('registrationUnitOf (S3)', () => {
  it('names a registration by the modality: player in singles, team in team sports, pair otherwise', () => {
    expect(registrationUnitOf({ modalityKey: 'single' })).toBe('player');
    expect(registrationUnitOf({ modalityName: 'Individual' })).toBe('player');
    expect(registrationUnitOf({ modalityKey: 'teams' })).toBe('team');
    expect(registrationUnitOf({ modalityName: 'Equipos' })).toBe('team');
    expect(registrationUnitOf({ modalityKey: 'doubles' })).toBe('pair');
    expect(registrationUnitOf(null)).toBe('pair');
  });
});
