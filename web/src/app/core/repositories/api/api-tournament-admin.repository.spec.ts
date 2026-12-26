import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { ActiveOrganizationService } from '../../services/active-organization.service';
import { Tournament } from '../../models';
import { ApiTournamentAdminRepository } from './api-tournament-admin.repository';

const dto = {
  id: 't-1', organizationId: 'org-1', name: 'Copa Verano', key: 'copa_verano', complexId: 'c-1', sportId: 's-1',
  categoryId: null, genderId: 'g-1', modalityId: 'm-1', tournamentTypeId: null, ruleSetId: null, status: 'upcoming',
  startDate: '2026-12-01', endDate: '2026-12-03', registrationStartDate: null, registrationEndDate: null, maxPairs: 16,
  description: null, rules: null, imageUrl: null, coverImageUrl: null, registrationFeePerPair: null, prizeMoney: null,
  pointsToAward: null, sumValue: null, observations: null, isActive: true, selectedCourtIds: [],
  createdAtUtc: '2026-01-01T00:00:00Z', updatedAtUtc: '2026-01-01T00:00:00Z',
  isPublic: true, publicSlug: 'copa-verano-a1b2c3'
};

function createInput(overrides: Partial<Tournament> = {}): Omit<Tournament, 'id' | 'createdAt'> {
  return {
    organizationId: 'org-1', name: 'Copa Verano', key: 'copa_verano', complexId: 'c-1', complexName: '', categoryId: '',
    categoryName: '', genderId: 'g-1', genderLabel: '', tournamentTypeId: '', tournamentTypeName: '', sportId: 's-1',
    sportName: '', modalityId: 'm-1', statusId: 'upcoming', statusLabel: '', startDate: '2026-12-01', endDate: '2026-12-03',
    registrationStartDate: '', registrationEndDate: '', maxPairs: 16, description: '', rules: '', isActive: true,
    selectedCourtIds: [], ...overrides
  };
}

const settle = () => new Promise<void>(resolve => setTimeout(resolve, 0));

describe('ApiTournamentAdminRepository public visibility contract', () => {
  let repository: ApiTournamentAdminRepository;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ActiveOrganizationService, useValue: { activeOrganizationId: () => 'org-1' } }
      ]
    });
    repository = TestBed.inject(ApiTournamentAdminRepository);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('maps isPublic and publicSlug from the API response', async () => {
    const result = repository.getAll();
    http.expectOne('/api/admin/tournaments?organizationId=org-1').flush({
      items: [dto, { ...dto, id: 't-2', isPublic: false, publicSlug: null }]
    });

    const [publicOne, privateOne] = await result;
    expect(publicOne.isPublic).toBeTrue();
    expect(publicOne.publicSlug).toBe('copa-verano-a1b2c3');
    expect(privateOne.isPublic).toBeFalse();
    expect(privateOne.publicSlug).toBeUndefined();
  });

  it('sends isPublic on create and never sends publicSlug', async () => {
    const result = repository.create(createInput({ isPublic: true, publicSlug: 'client-made-up' }));

    const request = http.expectOne('/api/admin/tournaments');
    expect(request.request.method).toBe('POST');
    expect(request.request.body.isPublic).toBeTrue();
    expect('publicSlug' in request.request.body).toBeFalse();
    request.flush(dto);
    expect((await result).publicSlug).toBe('copa-verano-a1b2c3');
  });

  it('sends the new isPublic value on update without publicSlug', async () => {
    const result = repository.update('t-1', { isPublic: false });

    http.expectOne('/api/admin/tournaments/t-1').flush(dto);
    await settle();
    const request = http.expectOne(req => req.method === 'PUT' && req.url === '/api/admin/tournaments/t-1');
    expect(request.request.body.isPublic).toBeFalse();
    expect('publicSlug' in request.request.body).toBeFalse();
    request.flush({ ...dto, isPublic: false });

    const updated = await result;
    expect(updated.isPublic).toBeFalse();
    expect(updated.publicSlug).toBe('copa-verano-a1b2c3');
  });

  it('defaults isPublic to false when the stored tournament predates the field', async () => {
    const result = repository.update('t-1', { name: 'Copa Otoño' });

    const { isPublic: _p, publicSlug: _s, ...legacy } = dto;
    void _p; void _s;
    http.expectOne('/api/admin/tournaments/t-1').flush(legacy);
    await settle();
    const request = http.expectOne(req => req.method === 'PUT');
    expect(request.request.body.isPublic).toBeFalse();
    request.flush({ ...dto, isPublic: false, publicSlug: null });
    await result;
  });

  it('maps categoryTolerance and reads 0 when the response predates the field (registration-experience S4)', async () => {
    const result = repository.getAll();
    // `dto` has no categoryTolerance: the shape of a response from before the field
    http.expectOne('/api/admin/tournaments?organizationId=org-1').flush({
      items: [{ ...dto, categoryTolerance: 2 }, dto]
    });

    const [withTolerance, older] = await result;
    expect(withTolerance.categoryTolerance).toBe(2);
    expect(older.categoryTolerance).toBe(0);
  });

  it('sends categoryTolerance on create, 0 when unset, and the changed value on update', async () => {
    const created = repository.create(createInput({ categoryTolerance: 1 }));
    const createRequest = http.expectOne('/api/admin/tournaments');
    expect(createRequest.request.body.categoryTolerance).toBe(1);
    createRequest.flush({ ...dto, categoryTolerance: 1 });
    expect((await created).categoryTolerance).toBe(1);

    const defaulted = repository.create(createInput());
    const defaultRequest = http.expectOne('/api/admin/tournaments');
    expect(defaultRequest.request.body.categoryTolerance).toBe(0);
    defaultRequest.flush(dto);
    await defaulted;

    const updated = repository.update('t-1', { categoryTolerance: 3 });
    http.expectOne('/api/admin/tournaments/t-1').flush({ ...dto, categoryTolerance: 1 });
    await settle();
    const putRequest = http.expectOne(req => req.method === 'PUT' && req.url === '/api/admin/tournaments/t-1');
    expect(putRequest.request.body.categoryTolerance).toBe(3);
    putRequest.flush({ ...dto, categoryTolerance: 3 });
    expect((await updated).categoryTolerance).toBe(3);
  });

  it('maps the match duration and reads 90 when the response predates it (match scheduling)', async () => {
    const result = repository.getAll();
    http.expectOne('/api/admin/tournaments?organizationId=org-1').flush({ items: [{ ...dto, matchDurationMinutes: 60 }, dto] });

    const [set, older] = await result;
    expect([set.matchDurationMinutes, older.matchDurationMinutes]).toEqual([60, 90]);
  });

  it('sends the match duration on create, 90 when unset, and maps its refusal to the translation key', async () => {
    const created = repository.create(createInput({ matchDurationMinutes: 75 }));
    const createRequest = http.expectOne('/api/admin/tournaments');
    expect(createRequest.request.body.matchDurationMinutes).toBe(75);
    createRequest.flush({ ...dto, matchDurationMinutes: 75 });
    expect((await created).matchDurationMinutes).toBe(75);

    const unset = repository.create(createInput());
    const unsetRequest = http.expectOne('/api/admin/tournaments');
    expect(unsetRequest.request.body.matchDurationMinutes).toBe(90);
    unsetRequest.flush({ title: 'Bad Request', status: 400, code: 'tournaments.invalid_match_duration' }, { status: 400, statusText: 'Bad Request' });
    await expectAsync(unset).toBeRejectedWithError('tournaments.errors.invalid_match_duration');
  });

  it('maps the plan month limit refusal of a create and an update to its translation key (round 4 S6)', async () => {
    const created = repository.create(createInput());
    http.expectOne('/api/admin/tournaments')
      .flush({ title: 'Conflict', status: 409, code: 'tournaments.plan_month_limit' }, { status: 409, statusText: 'Conflict' });
    await expectAsync(created).toBeRejectedWithError('tournaments.errors.plan_month_limit');

    const updated = repository.update('t-1', { startDate: '2030-12-10' });
    http.expectOne('/api/admin/tournaments/t-1')
      .flush({ title: 'Conflict', status: 409, code: 'tournaments.plan_month_limit' }, { status: 409, statusText: 'Conflict' });
    await expectAsync(updated).toBeRejectedWithError('tournaments.errors.plan_month_limit');
  });

  it('maps the team size and reads no limit when the response predates it (teams S4)', async () => {
    const result = repository.getAll();
    http.expectOne('/api/admin/tournaments?organizationId=org-1').flush({
      items: [{ ...dto, teamMinMembers: 5, teamMaxMembers: 12 }, dto]
    });

    const [teams, older] = await result;
    expect([teams.teamMinMembers, teams.teamMaxMembers]).toEqual([5, 12]);
    expect([older.teamMinMembers, older.teamMaxMembers]).toEqual([null, null]);
  });

  it('sends the team size on create, null when unset, and maps its refusal to the translation key', async () => {
    const created = repository.create(createInput({ teamMinMembers: 5, teamMaxMembers: 12 }));
    const createRequest = http.expectOne('/api/admin/tournaments');
    expect([createRequest.request.body.teamMinMembers, createRequest.request.body.teamMaxMembers]).toEqual([5, 12]);
    createRequest.flush({ ...dto, teamMinMembers: 5, teamMaxMembers: 12 });
    await created;

    const unset = repository.create(createInput());
    const unsetRequest = http.expectOne('/api/admin/tournaments');
    expect([unsetRequest.request.body.teamMinMembers, unsetRequest.request.body.teamMaxMembers]).toEqual([null, null]);
    unsetRequest.flush({ title: 'Bad Request', status: 400, code: 'tournaments.invalid_team_size' }, { status: 400, statusText: 'Bad Request' });
    await expectAsync(unset).toBeRejectedWithError('tournaments.errors.invalid_team_size');
  });

  it('maps the tenant refusal to the translated forbidden key', async () => {
    const result = repository.create(createInput({ organizationId: 'org-9' }));

    http.expectOne('/api/admin/tournaments').flush(
      { title: 'Forbidden', status: 403, detail: 'tournaments.errors.forbidden', code: 'tournaments.forbidden' },
      { status: 403, statusText: 'Forbidden' }
    );

    await expectAsync(result).toBeRejectedWithError('tournaments.errors.forbidden');
  });
});

describe('ApiTournamentAdminRepository registrations close contract (S1)', () => {
  let repository: ApiTournamentAdminRepository;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ActiveOrganizationService, useValue: { activeOrganizationId: () => 'org-1' } }
      ]
    });
    repository = TestBed.inject(ApiTournamentAdminRepository);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('maps registrationsClosed and registrationsClosedAtUtc from the API response', async () => {
    const result = repository.getById('t-1');
    http.expectOne('/api/admin/tournaments/t-1')
      .flush({ ...dto, registrationsClosed: true, registrationsClosedAtUtc: '2026-12-20T10:00:00Z' });

    const tournament = await result;
    expect(tournament?.registrationsClosed).toBeTrue();
    expect(tournament?.registrationsClosedAtUtc).toBe('2026-12-20T10:00:00Z');
  });

  it('reads open registrations when the API predates the fields', async () => {
    const result = repository.getById('t-1');
    http.expectOne('/api/admin/tournaments/t-1').flush(dto);

    const tournament = await result;
    expect(tournament?.registrationsClosed).toBeFalse();
    expect(tournament?.registrationsClosedAtUtc).toBeNull();
  });

  it('never sends the closed flag in the tournament write: only close and reopen change it', async () => {
    const result = repository.update('t-1', { isPublic: true });

    http.expectOne('/api/admin/tournaments/t-1').flush({ ...dto, registrationsClosed: true });
    await settle();
    const request = http.expectOne(req => req.method === 'PUT');
    expect('registrationsClosed' in request.request.body).toBeFalse();
    expect('registrationsClosedAtUtc' in request.request.body).toBeFalse();
    request.flush({ ...dto, registrationsClosed: true });
    expect((await result).registrationsClosed).toBeTrue();
  });
});

describe('ApiTournamentAdminRepository eligibility profile assignment', () => {
  let repository: ApiTournamentAdminRepository;
  let http: HttpTestingController;
  const url = '/api/admin/tournaments/t-1/eligibility-profile';

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ActiveOrganizationService, useValue: { activeOrganizationId: () => 'org-1' } }
      ]
    });
    repository = TestBed.inject(ApiTournamentAdminRepository);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('reads the assigned profile id, null when the tournament has none', async () => {
    const assigned = repository.getEligibilityProfileId('t-1');
    const request = http.expectOne(url);
    expect(request.request.method).toBe('GET');
    request.flush({ eligibilityProfileId: 'ep-1' });
    expect(await assigned).toBe('ep-1');

    const none = repository.getEligibilityProfileId('t-1');
    http.expectOne(url).flush({ eligibilityProfileId: null });
    expect(await none).toBeNull();
  });

  it('puts the chosen profile and returns the stored assignment', async () => {
    const result = repository.setEligibilityProfile('t-1', 'ep-2');
    const request = http.expectOne(url);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ eligibilityProfileId: 'ep-2' });
    request.flush({ eligibilityProfileId: 'ep-2' });
    expect(await result).toBe('ep-2');
  });

  it('clears the assignment with null', async () => {
    const result = repository.setEligibilityProfile('t-1', null);
    const request = http.expectOne(url);
    expect(request.request.body).toEqual({ eligibilityProfileId: null });
    request.flush({ eligibilityProfileId: null });
    expect(await result).toBeNull();
  });

  it('maps 404 eligibility_profiles.not_found and tournaments.not_found to their translation keys', async () => {
    const unknownProfile = repository.setEligibilityProfile('t-1', 'ep-x');
    http.expectOne(url).flush({ code: 'eligibility_profiles.not_found' }, { status: 404, statusText: 'Not Found' });
    await expectAsync(unknownProfile).toBeRejectedWithError('eligibility_profiles.errors.not_found');

    const unknownTournament = repository.getEligibilityProfileId('t-1');
    http.expectOne(url).flush({ code: 'tournaments.not_found' }, { status: 404, statusText: 'Not Found' });
    await expectAsync(unknownTournament).toBeRejectedWithError('tournaments.errors.not_found');
  });

  it('maps the tenant refusal to the translated forbidden key', async () => {
    const result = repository.setEligibilityProfile('t-1', 'ep-1');
    http.expectOne(url).flush({ code: 'tournaments.forbidden' }, { status: 403, statusText: 'Forbidden' });
    await expectAsync(result).toBeRejectedWithError('tournaments.errors.forbidden');
  });
});
