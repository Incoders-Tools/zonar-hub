import { publicRegistrationClosedKey } from './public-registration.model';

describe('publicRegistrationClosedKey', () => {
  it('explains each closed registration window with its own message', () => {
    expect(publicRegistrationClosedKey('notStarted')).toBe('registration.public.closed.notStarted');
    expect(publicRegistrationClosedKey('closed')).toBe('registration.public.closed.manual');
    expect(publicRegistrationClosedKey('ended')).toBe('registration.public.closed.ended');
  });
});
