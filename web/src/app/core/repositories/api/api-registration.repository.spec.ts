import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { ApiRegistrationRepository, registrationErrorKey } from './api-registration.repository';

const baseUrl = '/api/admin/tournaments/t-1/registrations';

const registrationDto = {
  id: 'r-1', tournamentId: 't-1', status: 'pending', source: 'admin', paymentStatus: 'pending',
  contactEmail: null, notes: 'Paga en efectivo', publicNameConsent: true,
  participants: [
    { slotNumber: 2, playerId: 'p-2', firstName: 'Bea', lastName: 'Paz', displayName: 'Bea Paz', club: null },
    { slotNumber: 1, playerId: 'p-1', firstName: 'Ana', lastName: 'Gil', displayName: 'Ana Gil', club: 'Norte' }
  ],
  revision: 3, createdAt: '2026-11-10T10:00:00Z', updatedAt: '2026-11-10T11:00:00Z'
};

const capacityDto = { maxPairs: 8, confirmed: 7, pending: 1, waitlisted: 0, placesLeft: 1 };

const problem = (status: number, code: string) => ({
  status, statusText: 'Error', body: { type: 'about:blank', status, code, detail: code.replace('registrations.', 'registrations.errors.') }
});

describe('ApiRegistrationRepository', () => {
  let repository: ApiRegistrationRepository;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' }
      ]
    });
    repository = TestBed.inject(ApiRegistrationRepository);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  describe('list', () => {
    it('gets the tournament registrations and capacity, with participants in slot order', async () => {
      const result = repository.list('t-1');
      const request = http.expectOne(r => r.url === baseUrl);
      expect(request.request.method).toBe('GET');
      expect(request.request.params.has('status')).toBeFalse();
      request.flush({ items: [registrationDto], capacity: capacityDto });

      const list = await result;
      expect(list.capacity).toEqual(capacityDto);
      expect(list.items[0]).toEqual({
        id: 'r-1', tournamentId: 't-1', status: 'pending', source: 'admin', paymentStatus: 'pending',
        contactEmail: null, notes: 'Paga en efectivo', publicNameConsent: true,
        participants: [
          { slotNumber: 1, playerId: 'p-1', firstName: 'Ana', lastName: 'Gil', displayName: 'Ana Gil', club: 'Norte' },
          { slotNumber: 2, playerId: 'p-2', firstName: 'Bea', lastName: 'Paz', displayName: 'Bea Paz', club: null }
        ],
        revision: 3, seedRank: null, requiresGenderReview: false, availability: null, team: null,
        createdAt: '2026-11-10T10:00:00Z', updatedAt: '2026-11-10T11:00:00Z'
      });
    });

    it('maps the availability of a registration, null when absent or of an unknown kind (contract "Availability")', async () => {
      const availability = { kind: 'available', windows: [{ date: '2030-12-05', start: '18:00', end: '23:00' }] };
      const result = repository.list('t-1');
      http.expectOne(r => r.url === baseUrl).flush({
        items: [
          { ...registrationDto, availability },
          { ...registrationDto, id: 'r-2', availability: null },
          { ...registrationDto, id: 'r-3', availability: { kind: 'maybe', windows: [] } },
          { ...registrationDto, id: 'r-4' }
        ],
        capacity: capacityDto
      });

      const list = await result;
      expect(list.items.map(item => item.availability)).toEqual([availability as never, null, null, null]);
    });

    it('maps the team of a registration, null when absent (teams contract)', async () => {
      const team = { id: 'tm-1', name: 'Los Tigres', memberCount: 7, status: 'active' as const };
      const result = repository.list('t-1');
      http.expectOne(baseUrl).flush({ items: [{ ...registrationDto, team }, registrationDto], capacity: capacityDto });
      const { items } = await result;
      expect(items[0].team).toEqual(team);
      expect(items[1].team).toBeNull();
    });

    it('maps the gender review flag of a registration held for the organizer, false when absent (S4)', async () => {
      const result = repository.list('t-1');
      http.expectOne(r => r.url === baseUrl).flush({
        items: [{ ...registrationDto, requiresGenderReview: true }, { ...registrationDto, id: 'r-2', requiresGenderReview: false }, { ...registrationDto, id: 'r-3' }],
        capacity: capacityDto
      });

      const list = await result;
      expect(list.items.map(item => item.requiresGenderReview)).toEqual([true, false, false]);
    });

    it('maps the seed rank of a confirmed registration (S1)', async () => {
      const result = repository.list('t-1');
      http.expectOne(r => r.url === baseUrl).flush({
        items: [{ ...registrationDto, status: 'confirmed', seedRank: 2 }, { ...registrationDto, id: 'r-2', seedRank: null }],
        capacity: capacityDto
      });

      const list = await result;
      expect(list.items.map(item => item.seedRank)).toEqual([2, null]);
    });

    it('sends the status filter as the status query', async () => {
      const result = repository.list('t-1', 'waitlisted');
      const request = http.expectOne(r => r.url === baseUrl);
      expect(request.request.params.get('status')).toBe('waitlisted');
      request.flush({ items: [], capacity: capacityDto });
      expect((await result).items).toEqual([]);
    });

    it('rejects with the translated tenant refusal', async () => {
      const result = repository.list('t-1');
      const { body, ...options } = problem(403, 'tournaments.forbidden');
      http.expectOne(r => r.url === baseUrl).flush(body, options);
      await expectAsync(result).toBeRejectedWithError('tournaments.errors.forbidden');
    });
  });

  describe('getById', () => {
    it('gets one registration', async () => {
      const result = repository.getById('t-1', 'r-1');
      const request = http.expectOne(`${baseUrl}/r-1`);
      expect(request.request.method).toBe('GET');
      request.flush(registrationDto);
      expect((await result)?.revision).toBe(3);
    });

    it('resolves undefined for an unknown registration', async () => {
      const result = repository.getById('t-1', 'r-9');
      const { body, ...options } = problem(404, 'registrations.not_found');
      http.expectOne(`${baseUrl}/r-9`).flush(body, options);
      expect(await result).toBeUndefined();
    });
  });

  describe('create', () => {
    it('posts the participants, status, contact, notes and consent, blank optional values as null', async () => {
      const result = repository.create('t-1', {
        participants: [{ slotNumber: 1, playerId: 'p-1' }, { slotNumber: 2, playerId: 'p-2' }],
        status: 'confirmed', contactEmail: '  ', notes: ' Paga en efectivo ', publicNameConsent: false
      });
      const request = http.expectOne(baseUrl);
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({
        participants: [{ slotNumber: 1, playerId: 'p-1' }, { slotNumber: 2, playerId: 'p-2' }],
        status: 'confirmed', contactEmail: null, notes: 'Paga en efectivo', publicNameConsent: false
      });
      request.flush({ ...registrationDto, status: 'confirmed' });
      expect((await result).status).toBe('confirmed');
    });

    it('posts the availability when it is given, null to say it was not given', async () => {
      const availability = { kind: 'unavailable' as const, windows: [{ date: '2030-12-07', start: '00:00', end: '23:59' }] };
      const withWindows = repository.create('t-1', {
        participants: [{ slotNumber: 1, playerId: 'p-1' }], status: 'pending', publicNameConsent: false, availability
      });
      const first = http.expectOne(baseUrl);
      expect(first.request.body.availability).toEqual(availability);
      first.flush({ ...registrationDto, availability });
      expect((await withWindows).availability).toEqual(availability);

      const withoutWindows = repository.create('t-1', {
        participants: [{ slotNumber: 1, playerId: 'p-1' }], status: 'pending', publicNameConsent: false, availability: null
      });
      const second = http.expectOne(baseUrl);
      expect(second.request.body.availability).toBeNull();
      second.flush(registrationDto);
      await withoutWindows;
    });

    it('maps an availability refusal to its translation key', async () => {
      const result = repository.create('t-1', {
        participants: [{ slotNumber: 1, playerId: 'p-1' }], status: 'pending', publicNameConsent: false,
        availability: { kind: 'available', windows: [{ date: '2031-01-01', start: '10:00', end: '12:00' }] }
      });
      const { body, ...options } = problem(400, 'registrations.invalid_availability');
      http.expectOne(baseUrl).flush(body, options);
      await expectAsync(result).toBeRejectedWithError('registrations.errors.invalid_availability');
    });

    it('posts the team of a teams tournament with no participants (teams contract "Team registrations")', async () => {
      const result = repository.create('t-1', { participants: [], teamId: 'tm-1', status: 'pending', publicNameConsent: false });
      const request = http.expectOne(baseUrl);
      expect(request.request.body).toEqual({
        participants: [], teamId: 'tm-1', status: 'pending', contactEmail: null, notes: null, publicNameConsent: false
      });
      const team = { id: 'tm-1', name: 'Los Tigres', memberCount: 7, status: 'pending_approval' as const };
      request.flush({ ...registrationDto, participants: [], team });
      expect((await result).team).toEqual(team);
    });

    it('maps every team registration refusal to its translation key', async () => {
      for (const code of ['team_required', 'team_not_allowed', 'team_not_found', 'team_size_out_of_range',
        'member_already_registered', 'team_already_registered']) {
        const result = repository.create('t-1', { participants: [], teamId: 'tm-1', status: 'pending', publicNameConsent: false });
        const { body, ...options } = problem(code.endsWith('registered') ? 409 : 400, `registrations.${code}`);
        http.expectOne(baseUrl).flush(body, options);
        await expectAsync(result).toBeRejectedWithError(`registrations.errors.${code}`);
      }
    });

    it('maps D3 and capacity refusals to registrations.errors keys', async () => {
      const result = repository.create('t-1', {
        participants: [{ slotNumber: 1, playerId: 'p-1' }], status: 'pending', publicNameConsent: false
      });
      const { body, ...options } = problem(400, 'registrations.gender_mismatch');
      http.expectOne(baseUrl).flush(body, options);
      await expectAsync(result).toBeRejectedWithError('registrations.errors.gender_mismatch');
    });
  });

  describe('transition', () => {
    for (const transition of ['confirm', 'reject', 'waitlist', 'cancel'] as const) {
      it(`posts ${transition} with the revision that was read`, async () => {
        const result = repository.transition('t-1', 'r-1', transition, 3);
        const request = http.expectOne(`${baseUrl}/r-1/${transition}`);
        expect(request.request.method).toBe('POST');
        expect(request.request.body).toEqual({ revision: 3 });
        request.flush({ ...registrationDto, revision: 4 });
        expect((await result).revision).toBe(4);
      });
    }

    it('posts an empty body without a revision', async () => {
      const result = repository.transition('t-1', 'r-1', 'confirm');
      const request = http.expectOne(`${baseUrl}/r-1/confirm`);
      expect(request.request.body).toEqual({});
      request.flush(registrationDto);
      await result;
    });

    for (const code of ['invalid_transition', 'capacity_reached', 'concurrent_modification']) {
      it(`rejects a 409 ${code} with its translation key`, async () => {
        const result = repository.transition('t-1', 'r-1', 'confirm', 3);
        const { body, ...options } = problem(409, `registrations.${code}`);
        http.expectOne(`${baseUrl}/r-1/confirm`).flush(body, options);
        await expectAsync(result).toBeRejectedWithError(`registrations.errors.${code}`);
      });
    }
  });

  describe('setPayment', () => {
    it('puts the manual payment status with the revision', async () => {
      const result = repository.setPayment('t-1', 'r-1', 'paid', 3);
      const request = http.expectOne(`${baseUrl}/r-1/payment`);
      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({ paymentStatus: 'paid', revision: 3 });
      request.flush({ ...registrationDto, paymentStatus: 'paid', revision: 4 });
      expect((await result).paymentStatus).toBe('paid');
    });

    it('omits the revision when it is not known', async () => {
      const result = repository.setPayment('t-1', 'r-1', 'refunded');
      const request = http.expectOne(`${baseUrl}/r-1/payment`);
      expect(request.request.body).toEqual({ paymentStatus: 'refunded' });
      request.flush({ ...registrationDto, paymentStatus: 'refunded' });
      await result;
    });

    it('rejects an invalid payment origin with its translation key', async () => {
      const result = repository.setPayment('t-1', 'r-1', 'refunded', 3);
      const { body, ...options } = problem(409, 'registrations.invalid_payment_transition');
      http.expectOne(`${baseUrl}/r-1/payment`).flush(body, options);
      await expectAsync(result).toBeRejectedWithError('registrations.errors.invalid_payment_transition');
    });
  });

  describe('getDrawParticipants', () => {
    it('gets the confirmed registrations as draw participants (D5)', async () => {
      const result = repository.getDrawParticipants('t-1');
      const request = http.expectOne(`${baseUrl}/draw-participants`);
      expect(request.request.method).toBe('GET');
      request.flush([
        { id: 'r-1', displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], seedRank: null, separationKey: 'Norte' },
        { id: 'r-2', displayName: 'Caro Ruiz / Dani Sosa', members: ['Caro Ruiz', 'Dani Sosa'], seedRank: null, separationKey: null }
      ]);
      expect(await result).toEqual([
        { id: 'r-1', displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], seedRank: null, separationKey: 'Norte', registrationId: 'r-1' },
        { id: 'r-2', displayName: 'Caro Ruiz / Dani Sosa', members: ['Caro Ruiz', 'Dani Sosa'], seedRank: null, separationKey: null, registrationId: 'r-2' }
      ]);
    });

    it('keeps the registration id the API sends for each participant (match scheduling)', async () => {
      const result = repository.getDrawParticipants('t-1');
      http.expectOne(`${baseUrl}/draw-participants`).flush([
        { id: 'x-1', displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], seedRank: null, separationKey: null, registrationId: 'r-7' }
      ]);
      expect((await result)[0].registrationId).toBe('r-7');
    });

    it('carries the seed rank of each participant (S1)', async () => {
      const result = repository.getDrawParticipants('t-1');
      http.expectOne(`${baseUrl}/draw-participants`).flush([
        { id: 'r-1', displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], seedRank: 1, separationKey: null }
      ]);
      expect((await result)[0].seedRank).toBe(1);
    });
  });

  describe('close and reopen (S1)', () => {
    for (const action of ['close', 'reopen'] as const) {
      it(`posts ${action} and resolves on 204`, async () => {
        const result = repository[action]('t-1');
        const request = http.expectOne(`${baseUrl}/${action}`);
        expect(request.request.method).toBe('POST');
        request.flush(null, { status: 204, statusText: 'No Content' });
        await expectAsync(result).toBeResolved();
      });
    }

    it('rejects with the translated tenant refusal', async () => {
      const result = repository.close('t-1');
      const { body, ...options } = problem(403, 'tournaments.forbidden');
      http.expectOne(`${baseUrl}/close`).flush(body, options);
      await expectAsync(result).toBeRejectedWithError('tournaments.errors.forbidden');
    });
  });

  describe('saveSeeds (S1)', () => {
    it('puts every seed, null to clear, and resolves on 204', async () => {
      const result = repository.saveSeeds('t-1', [
        { registrationId: 'r-1', seedRank: 1 },
        { registrationId: 'r-2', seedRank: null }
      ]);
      const request = http.expectOne(`${baseUrl}/seeds`);
      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({
        seeds: [{ registrationId: 'r-1', seedRank: 1 }, { registrationId: 'r-2', seedRank: null }]
      });
      request.flush(null, { status: 204, statusText: 'No Content' });
      await expectAsync(result).toBeResolved();
    });

    for (const code of ['seed_duplicate', 'seed_out_of_range', 'seed_not_confirmed', 'not_found_in_tournament']) {
      it(`rejects a 400 ${code} with its translation key`, async () => {
        const result = repository.saveSeeds('t-1', [{ registrationId: 'r-1', seedRank: 9 }]);
        const { body, ...options } = problem(400, `registrations.${code}`);
        http.expectOne(`${baseUrl}/seeds`).flush(body, options);
        await expectAsync(result).toBeRejectedWithError(`registrations.errors.${code}`);
      });
    }

    it('explains any other seeds refusal with the generic seeds key', async () => {
      const result = repository.saveSeeds('t-1', [{ registrationId: 'r-1', seedRank: 1 }]);
      const { body, ...options } = problem(400, 'registrations.seeds_rejected');
      http.expectOne(`${baseUrl}/seeds`).flush(body, options);
      await expectAsync(result).toBeRejectedWithError('registrations.errors.invalid_seeds');
    });
  });

  describe('registrationErrorKey', () => {
    it('keeps network keys and falls back to the generic error for unknown codes', () => {
      expect(registrationErrorKey(new Error('x'))).toBe('common.unexpectedError');
    });
  });
});
