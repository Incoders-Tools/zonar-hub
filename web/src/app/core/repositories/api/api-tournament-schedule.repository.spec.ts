import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { TRANSLATIONS } from '../../i18n/i18n.translations';
import { ApiTournamentScheduleRepository, scheduleErrorKey } from './api-tournament-schedule.repository';

const URL = '/api/admin/tournaments/t-1/schedule';

function problem(code: string | undefined, status: number): [Record<string, unknown>, { status: number; statusText: string }] {
  return [code ? { code } : {}, { status, statusText: 'Error' }];
}

describe('ApiTournamentScheduleRepository', () => {
  let repository: ApiTournamentScheduleRepository;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }]
    });
    repository = TestBed.inject(ApiTournamentScheduleRepository);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  describe('court slots', () => {
    it('reads the slots and trims dates and times to YYYY-MM-DD and HH:mm', async () => {
      const result = repository.getSlots('t-1');
      const call = http.expectOne(`${URL}/slots`);
      expect(call.request.method).toBe('GET');
      call.flush({ items: [{ courtId: 'court-1', date: '2030-12-01T00:00:00', start: '09:00:00', end: '13:00:00' }] });
      expect(await result).toEqual([{ courtId: 'court-1', date: '2030-12-01', start: '09:00', end: '13:00' }]);
    });

    it('replaces the set with PUT { items } and returns the stored set', async () => {
      const slots = [{ courtId: 'court-1', date: '2030-12-01', start: '09:00', end: '13:00' }];
      const result = repository.saveSlots('t-1', slots);
      const call = http.expectOne(`${URL}/slots`);
      expect(call.request.method).toBe('PUT');
      expect(call.request.body).toEqual({ items: slots });
      call.flush({ items: slots });
      expect(await result).toEqual(slots);
    });

    it('keeps the sent set when the API answers without a body', async () => {
      const slots = [{ courtId: 'court-1', date: '2030-12-01', start: '09:00', end: '13:00' }];
      const result = repository.saveSlots('t-1', slots);
      http.expectOne(`${URL}/slots`).flush(null, { status: 204, statusText: 'No Content' });
      expect(await result).toEqual(slots);
    });

    it('rejects an invalid set with its translation key', async () => {
      const result = repository.saveSlots('t-1', []);
      http.expectOne(`${URL}/slots`).flush(...problem('schedule.invalid_slots', 400));
      await expectAsync(result).toBeRejectedWithError('schedule.errors.invalid_slots');
    });
  });

  describe('schedule', () => {
    it('reads the schedule with its unplaced matches', async () => {
      const result = repository.getSchedule('t-1');
      const call = http.expectOne(URL);
      expect(call.request.method).toBe('GET');
      call.flush({
        items: [{ matchId: 'KO-R1-M1', courtId: 'court-1', date: '2030-12-01', start: '09:00', end: '10:30', locked: true }],
        unplaced: [{ matchId: 'KO-R2-M1', reason: 'waiting_for_previous_round' }]
      });
      expect(await result).toEqual({
        items: [{ matchId: 'KO-R1-M1', courtId: 'court-1', date: '2030-12-01', start: '09:00', end: '10:30', locked: true }],
        unplaced: [{ matchId: 'KO-R2-M1', reason: 'waiting_for_previous_round' }]
      });
    });

    it('reads a missing schedule (404) as an empty one', async () => {
      const result = repository.getSchedule('t-1');
      http.expectOne(URL).flush(...problem(undefined, 404));
      expect(await result).toEqual({ items: [], unplaced: [] });
    });

    it('generates with { keepLocked } and returns the new schedule', async () => {
      const result = repository.generate('t-1', false);
      const call = http.expectOne(`${URL}/generate`);
      expect(call.request.method).toBe('POST');
      expect(call.request.body).toEqual({ keepLocked: false });
      call.flush({ items: [], unplaced: [{ matchId: 'KO-R1-M1', reason: 'no_slot' }] });
      expect(await result).toEqual({ items: [], unplaced: [{ matchId: 'KO-R1-M1', reason: 'no_slot' }] });
    });

    it('moves a match with PUT and returns the entry and its known warnings', async () => {
      const result = repository.updateMatch('t-1', 'KO-R1-M1', { courtId: 'court-2', date: '2030-12-02', start: '19:00', locked: true });
      const call = http.expectOne(`${URL}/matches/KO-R1-M1`);
      expect(call.request.method).toBe('PUT');
      expect(call.request.body).toEqual({ courtId: 'court-2', date: '2030-12-02', start: '19:00', locked: true });
      call.flush({
        matchId: 'KO-R1-M1', courtId: 'court-2', date: '2030-12-02', start: '19:00', end: '20:30', locked: true,
        warnings: ['court_busy', 'future_warning', 'participant_busy']
      });
      expect(await result).toEqual({
        entry: { matchId: 'KO-R1-M1', courtId: 'court-2', date: '2030-12-02', start: '19:00', end: '20:30', locked: true },
        warnings: ['court_busy', 'participant_busy']
      });
    });

    it('unschedules a match with DELETE', async () => {
      const result = repository.unscheduleMatch('t-1', 'G-A-R1-M1');
      const call = http.expectOne(`${URL}/matches/G-A-R1-M1`);
      expect(call.request.method).toBe('DELETE');
      call.flush(null, { status: 204, statusText: 'No Content' });
      await expectAsync(result).toBeResolved();
    });
  });

  describe('scheduleErrorKey', () => {
    it('maps schedule, draw and tenant codes to translated keys', () => {
      expect(scheduleErrorKey(httpError('schedule.invalid_slots', 400))).toBe('schedule.errors.invalid_slots');
      expect(scheduleErrorKey(httpError('schedule.something_new', 400))).toBe('schedule.errors.unexpected');
      expect(scheduleErrorKey(httpError('schedule.invalid_entry', 400))).toBe('schedule.errors.invalid_entry');
      expect(scheduleErrorKey(httpError('schedule.unknown_match', 404))).toBe('schedule.errors.unknown_match');
      expect(scheduleErrorKey(httpError('draws.not_found', 404))).toBe('draws.errors.not_found');
      expect(scheduleErrorKey(httpError('tournaments.forbidden', 403))).toBe('tournaments.errors.forbidden');
      expect(scheduleErrorKey(httpError(undefined, 500))).toBe('common.unexpectedError');
    });

    it('has a translation in every locale for each key it returns', () => {
      const keys = ['schedule.errors.invalid_slots', 'schedule.errors.unexpected', 'schedule.errors.invalid_entry',
        'schedule.errors.unknown_match'];
      for (const locale of Object.keys(TRANSLATIONS) as (keyof typeof TRANSLATIONS)[]) {
        expect(keys.filter(key => !TRANSLATIONS[locale][key])).withContext(locale).toEqual([]);
      }
    });
  });
});

function httpError(code: string | undefined, status: number): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: code ? { code } : null });
}
