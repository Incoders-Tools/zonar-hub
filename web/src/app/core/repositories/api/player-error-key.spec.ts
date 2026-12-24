import { HttpErrorResponse } from '@angular/common/http';
import { playerErrorKey } from './api-player.repository';

const problem = (status: number, code: string) =>
  new HttpErrorResponse({ status, error: { status, code, detail: code } });

describe('playerErrorKey', () => {
  it('translates the approve/reject refusals the API returns', () => {
    expect(playerErrorKey(problem(409, 'players.invalid_status_transition'))).toBe('players.errors.invalid_status_transition');
    expect(playerErrorKey(problem(409, 'registrations.concurrent_modification'))).toBe('registrations.errors.concurrent_modification');
    expect(playerErrorKey(problem(404, 'players.not_found'))).toBe('players.errors.not_found');
  });
});
