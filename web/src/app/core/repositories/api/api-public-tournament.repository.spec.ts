import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { PUBLIC_REQUEST } from '../../http/public-request.context';
import { ActiveOrganizationService } from '../../services/active-organization.service';
import { buildPublicTournament } from '../../models/public-tournament.testing';
import { buildKnockoutDraw } from '../../models/tournament-draw.testing';
import { ApiPublicTournamentRepository } from './api-public-tournament.repository';

describe('ApiPublicTournamentRepository', () => {
  let repository: ApiPublicTournamentRepository;
  let http: HttpTestingController;
  let activeOrganizationReads: number;

  beforeEach(() => {
    activeOrganizationReads = 0;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        {
          provide: ActiveOrganizationService,
          useValue: { activeOrganizationId: () => { activeOrganizationReads++; return null; } }
        }
      ]
    });
    repository = TestBed.inject(ApiPublicTournamentRepository);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('lists from GET /api/public/tournaments without an organization or credentials', async () => {
    const tournament = buildPublicTournament();
    const result = repository.getAll();

    const request = http.expectOne('/api/public/tournaments');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual([]);
    expect(request.request.headers.has('X-Organization-Id')).toBeFalse();
    expect(request.request.withCredentials).toBeFalse();
    expect(request.request.context.get(PUBLIC_REQUEST)).toBeTrue();
    request.flush({ items: [tournament] });

    expect(await result).toEqual([tournament]);
    expect(activeOrganizationReads).toBe(0);
  });

  it('sends the limit query parameter when one is requested', async () => {
    const result = repository.getAll(6);

    http.expectOne('/api/public/tournaments?limit=6').flush({ items: [] });

    expect(await result).toEqual([]);
  });

  it('loads one tournament from GET /api/public/tournaments/{slug} with the slug URL-encoded', async () => {
    const tournament = buildPublicTournament({ slug: 'copa verano/ñ' });
    const result = repository.getBySlug('copa verano/ñ');

    const request = http.expectOne('/api/public/tournaments/copa%20verano%2F%C3%B1');
    expect(request.request.method).toBe('GET');
    expect(request.request.context.get(PUBLIC_REQUEST)).toBeTrue();
    request.flush(tournament);

    expect(await result).toEqual(tournament);
  });

  it('maps missing organization links to an empty object and an unknown icon source to unicode', async () => {
    const tournament = buildPublicTournament();
    const result = repository.getBySlug(tournament.slug);

    http.expectOne(`/api/public/tournaments/${tournament.slug}`).flush({
      ...tournament,
      sport: { key: 'tenis', name: 'Tenis', icon: '🎾', iconSource: 'emoji' },
      organization: { displayName: 'Club Norte', logoUrl: null, description: null, type: 'estandar' }
    });

    const mapped = await result;
    expect(mapped?.sport?.iconSource).toBe('unicode');
    expect(mapped?.organization?.links).toEqual({});
  });

  it('keeps a null organization as null', async () => {
    const tournament = buildPublicTournament({ organization: null });
    const result = repository.getAll();

    http.expectOne('/api/public/tournaments').flush({ items: [tournament] });

    expect((await result)[0].organization).toBeNull();
  });

  it('resolves to undefined when the API answers 404 not found', async () => {
    const result = repository.getBySlug('missing-slug');

    http.expectOne('/api/public/tournaments/missing-slug').flush(
      { code: 'public_tournaments.not_found', detail: 'public_tournaments.errors.not_found' },
      { status: 404, statusText: 'Not Found' }
    );

    expect(await result).toBeUndefined();
  });

  it('rejects other failures with the translated network error key', async () => {
    const result = repository.getAll();

    http.expectOne('/api/public/tournaments').flush(null, { status: 503, statusText: 'Service Unavailable' });

    await expectAsync(result).toBeRejectedWithError('common.networkUnavailable');
  });

  describe('getDraw', () => {
    it('loads the published draw from GET /api/public/tournaments/{slug}/draw as a public request', async () => {
      const result = repository.getDraw('copa verano/ñ');

      const request = http.expectOne('/api/public/tournaments/copa%20verano%2F%C3%B1/draw');
      expect(request.request.method).toBe('GET');
      expect(request.request.context.get(PUBLIC_REQUEST)).toBeTrue();
      expect(request.request.withCredentials).toBeFalse();
      expect(request.request.headers.has('X-Organization-Id')).toBeFalse();
      request.flush({ ...buildKnockoutDraw(4), status: 'published' });

      const draw = await result;
      expect(draw?.status).toBe('published');
      expect(draw?.phases[0].kind).toBe('knockout');
      expect(activeOrganizationReads).toBe(0);
    });

    it('normalises the draw enums and optional collections', async () => {
      const raw = buildKnockoutDraw(2) as unknown as Record<string, unknown>;
      const result = repository.getDraw('open-norte-abc123');

      http.expectOne('/api/public/tournaments/open-norte-abc123/draw').flush({
        ...raw,
        format: 'SingleElimination',
        separationConflicts: undefined
      });

      const draw = await result;
      expect(draw?.format).toBe('singleElimination');
      expect(draw?.separationConflicts).toEqual([]);
    });

    for (const code of ['public_draws.not_found', 'public_tournaments.not_found']) {
      it(`resolves to null when the API answers 404 ${code}`, async () => {
        const result = repository.getDraw('open-norte-abc123');

        http.expectOne('/api/public/tournaments/open-norte-abc123/draw').flush(
          { code, detail: `${code.split('.')[0]}.errors.not_found` },
          { status: 404, statusText: 'Not Found' }
        );

        expect(await result).toBeNull();
      });
    }

    it('rejects other failures with the translated error key', async () => {
      const result = repository.getDraw('open-norte-abc123');

      http.expectOne('/api/public/tournaments/open-norte-abc123/draw').flush(null, { status: 503, statusText: 'Service Unavailable' });

      await expectAsync(result).toBeRejectedWithError('common.networkUnavailable');
    });

    it('maps the schedule of every match: day, time and court, null when missing or malformed (match scheduling S5)', async () => {
      const raw = buildKnockoutDraw(4);
      const [first, second] = raw.phases[0].rounds[0].matches as unknown as Record<string, unknown>[];
      first['schedule'] = { date: '2026-12-26', start: '18:30:00', courtName: ' Cancha 2 ' };
      second['schedule'] = { date: 'sábado', start: '18:30', courtName: 'Cancha 1' };
      const result = repository.getDraw('open-norte-abc123');

      http.expectOne('/api/public/tournaments/open-norte-abc123/draw').flush(raw);

      const matches = (await result)!.phases[0].rounds.flatMap(round => round.matches) as unknown as Record<string, unknown>[];
      expect(matches[0]['schedule']).toEqual({ date: '2026-12-26', start: '18:30', courtName: 'Cancha 2' });
      expect(matches[1]['schedule']).toBeNull();
      expect(matches[2]['schedule']).toBeNull();
    });
  });

  describe('getSchedule (match scheduling S5)', () => {
    const scheduleUrl = '/api/public/tournaments/copa%20verano/schedule';

    it('reads GET /api/public/tournaments/{slug}/schedule as a public request', async () => {
      const result = repository.getSchedule('copa verano');

      const request = http.expectOne(scheduleUrl);
      expect(request.request.method).toBe('GET');
      expect(request.request.withCredentials).toBeFalse();
      expect(request.request.headers.has('X-Organization-Id')).toBeFalse();
      expect(request.request.context.get(PUBLIC_REQUEST)).toBeTrue();
      request.flush({ items: [] });

      expect(await result).toEqual([]);
      expect(activeOrganizationReads).toBe(0);
    });

    it('maps the rows, ordered by date, time and court, with the result once the match started', async () => {
      const result = repository.getSchedule('copa verano');

      http.expectOne(scheduleUrl).flush({
        items: [
          { matchId: 'KO-R2-M1', roundName: 'final', date: '2026-12-27', start: '10:00', courtName: 'Central', participants: ['A / B', null], result: null },
          {
            matchId: 'KO-R1-M2', roundName: 'semifinal', date: '2026-12-26', start: '18:30', courtName: 'Cancha 10', participants: ['C / D', 'E / F'],
            result: { status: 'Completed', sets: [{ home: 6, away: 4 }, { home: 7, away: 6, tiebreak: { home: 7, away: 5 } }], winnerSide: 'Home' }
          },
          { matchId: 'KO-R1-M1', roundName: 'semifinal', date: '2026-12-26', start: '18:30:00', courtName: 'Cancha 2', participants: ['G / H', 'I / J'], result: { status: 'scheduled', sets: [] } },
          { matchId: 'KO-R1-M3', roundName: 'semifinal', date: null, start: '20:00', courtName: 'Cancha 2', participants: [], result: null }
        ]
      });

      expect(await result).toEqual([
        { matchId: 'KO-R1-M1', roundName: 'semifinal', date: '2026-12-26', start: '18:30', courtName: 'Cancha 2', participants: ['G / H', 'I / J'], result: null },
        {
          matchId: 'KO-R1-M2', roundName: 'semifinal', date: '2026-12-26', start: '18:30', courtName: 'Cancha 10', participants: ['C / D', 'E / F'],
          result: {
            status: 'completed',
            sets: [{ home: 6, away: 4, tiebreak: null }, { home: 7, away: 6, tiebreak: { home: 7, away: 5 } }],
            winnerSide: 'home'
          }
        },
        { matchId: 'KO-R2-M1', roundName: 'final', date: '2026-12-27', start: '10:00', courtName: 'Central', participants: ['A / B', ''], result: null }
      ]);
    });

    it('keeps the goals and penalties of a goal result, and drops malformed ones (standings statistics S3)', async () => {
      const result = repository.getSchedule('copa verano');

      http.expectOne(scheduleUrl).flush({
        items: [
          {
            matchId: 'KO-R1-M1', roundName: 'final', date: '2026-12-26', start: '09:00', courtName: null, participants: ['A', 'B'],
            result: { status: 'completed', sets: [], winnerSide: 'away', goals: { home: 2, away: 2 }, penalties: { home: 3, away: 4 } }
          },
          {
            matchId: 'KO-R1-M2', roundName: 'final', date: '2026-12-26', start: '10:00', courtName: null, participants: ['C', 'D'],
            result: { status: 'completed', sets: [], winnerSide: null, goals: { home: -1, away: 'x' }, penalties: null }
          }
        ]
      });

      const [withGoals, malformed] = await result;
      expect(withGoals.result).toEqual({
        status: 'completed', sets: [], winnerSide: 'away', goals: { home: 2, away: 2 }, penalties: { home: 3, away: 4 }
      });
      expect(malformed.result).toEqual({ status: 'completed', sets: [], winnerSide: null });
    });

    it('keeps a result sent as plain text', async () => {
      const result = repository.getSchedule('copa verano');

      http.expectOne(scheduleUrl).flush({
        items: [{ matchId: 'RR-R1-M1', roundName: 'matchday', date: '2026-12-26', start: '09:00', courtName: null, participants: ['A', 'B'], result: '6-3 6-2' }]
      });

      expect((await result)[0].result).toEqual({ status: 'completed', sets: [], winnerSide: null, text: '6-3 6-2' });
    });

    it('resolves to an empty schedule when the API answers 404', async () => {
      const result = repository.getSchedule('copa verano');

      http.expectOne(scheduleUrl).flush({ code: 'public_draws.not_found' }, { status: 404, statusText: 'Not Found' });

      expect(await result).toEqual([]);
    });

    it('rejects other failures with the translated error key', async () => {
      const result = repository.getSchedule('copa verano');

      http.expectOne(scheduleUrl).flush(null, { status: 503, statusText: 'Service Unavailable' });

      await expectAsync(result).toBeRejectedWithError('common.networkUnavailable');
    });
  });

  it('rejects a server error on the detail route instead of reporting not found', async () => {
    const result = repository.getBySlug('open-norte-abc123');

    http.expectOne('/api/public/tournaments/open-norte-abc123').flush(null, { status: 500, statusText: 'Server Error' });

    await expectAsync(result).toBeRejectedWithError('common.unexpectedError');
  });
});
