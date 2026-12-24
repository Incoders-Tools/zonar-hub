import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { ActiveOrganizationService } from '../../services/active-organization.service';
import { ApiTeamRepository, teamErrorKey } from './api-team.repository';

const teamsUrl = '/api/admin/organizations/org-1/teams';

const dto = {
  id: 'tm-1', organizationId: 'org-1', sportId: 's-fut', name: 'Los Tigres', categoryId: null, logoUrl: null,
  notes: 'Martes', isActive: true, status: 'pending_approval', pendingSince: '2026-12-01T10:00:00Z',
  captainPlayerId: 'p-2',
  members: [
    { playerId: 'p-1', displayName: 'Ana Gil', isCaptain: false },
    { playerId: 'p-2', displayName: 'Bea Paz', isCaptain: true }
  ],
  createdAt: '2026-12-01T10:00:00Z', updatedAt: '2026-12-02T10:00:00Z'
};

const problem = (status: number, code: string) =>
  ({ status, statusText: 'Error', body: { code } });

describe('ApiTeamRepository', () => {
  let repository: ApiTeamRepository;
  let http: HttpTestingController;
  const activeOrganizationId = signal<string | null>('org-1');

  beforeEach(() => {
    activeOrganizationId.set('org-1');
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ActiveOrganizationService, useValue: { activeOrganizationId } }
      ]
    });
    repository = TestBed.inject(ApiTeamRepository);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists the organization teams with sport, status, search and paging and maps the page', async () => {
    const result = repository.getPage({ page: 2, pageSize: 25, sportId: 's-fut', status: 'pending_approval', search: ' tig ' });
    const request = http.expectOne(r => r.url === teamsUrl);
    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('25');
    expect(request.request.params.get('sportId')).toBe('s-fut');
    expect(request.request.params.get('status')).toBe('pending_approval');
    expect(request.request.params.get('search')).toBe('tig');
    request.flush({ items: [dto], page: 2, pageSize: 25, totalCount: 26 });

    const page = await result;
    expect(page).toEqual({ items: [jasmine.objectContaining({ id: 'tm-1', name: 'Los Tigres', status: 'pending_approval' })], page: 2, pageSize: 25, totalCount: 26 });
    expect(page.items[0].members).toEqual(dto.members);
    expect(page.items[0].captainPlayerId).toBe('p-2');
  });

  it('sends no status, sport or search when they are not given (the API then leaves rejected teams out)', async () => {
    const result = repository.getPage({ page: 1, pageSize: 25 });
    const request = http.expectOne(r => r.url === teamsUrl);
    expect(request.request.params.keys().sort()).toEqual(['page', 'pageSize']);
    request.flush({ items: [], page: 1, pageSize: 25, totalCount: 0 });
    expect((await result).items).toEqual([]);
  });

  it('reads nothing without an active organization', async () => {
    activeOrganizationId.set(null);
    expect(await repository.getPage({ page: 1, pageSize: 25 })).toEqual({ items: [], page: 1, pageSize: 25, totalCount: 0 });
    http.expectNone(() => true);
  });

  it('gets one team and answers undefined on 404', async () => {
    const found = repository.getById('tm-1');
    http.expectOne(`${teamsUrl}/tm-1`).flush(dto);
    expect((await found)?.name).toBe('Los Tigres');

    const missing = repository.getById('tm-9');
    http.expectOne(`${teamsUrl}/tm-9`).flush(null, { status: 404, statusText: 'Not Found' });
    expect(await missing).toBeUndefined();
  });

  it('creates with the contract body: trimmed name, blank optional fields as null, members and captain', async () => {
    const result = repository.create({
      name: '  Los Tigres ', sportId: 's-fut', categoryId: '', logoUrl: ' ', notes: 'Martes',
      memberPlayerIds: ['p-1', 'p-2'], captainPlayerId: 'p-2'
    });
    const request = http.expectOne(teamsUrl);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      name: 'Los Tigres', sportId: 's-fut', categoryId: null, logoUrl: null, notes: 'Martes',
      memberPlayerIds: ['p-1', 'p-2'], captainPlayerId: 'p-2'
    });
    request.flush(dto, { status: 201, statusText: 'Created' });
    await result;
  });

  it('updates with the same body plus isActive', async () => {
    const result = repository.update('tm-1', {
      name: 'Los Tigres', sportId: 's-fut', memberPlayerIds: [], captainPlayerId: null, isActive: false
    });
    const request = http.expectOne(`${teamsUrl}/tm-1`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      name: 'Los Tigres', sportId: 's-fut', categoryId: null, logoUrl: null, notes: null,
      memberPlayerIds: [], captainPlayerId: null, isActive: false
    });
    request.flush(dto);
    await result;
  });

  it('deletes, approves and rejects through their routes', async () => {
    const deleted = repository.delete('tm-1');
    const del = http.expectOne(`${teamsUrl}/tm-1`);
    expect(del.request.method).toBe('DELETE');
    del.flush(null, { status: 204, statusText: 'No Content' });
    await deleted;

    const approved = repository.approve('tm-1');
    const approve = http.expectOne(`${teamsUrl}/tm-1/approve`);
    expect(approve.request.method).toBe('POST');
    approve.flush(null, { status: 204, statusText: 'No Content' });
    await approved;

    const rejected = repository.reject('tm-1');
    const reject = http.expectOne(`${teamsUrl}/tm-1/reject`);
    expect(reject.request.method).toBe('POST');
    reject.flush(null, { status: 204, statusText: 'No Content' });
    await rejected;
  });

  it('turns the delete refusal of a team in use into its translation key', async () => {
    const result = repository.delete('tm-1');
    const { status, statusText, body } = problem(409, 'teams.in_use');
    http.expectOne(`${teamsUrl}/tm-1`).flush(body, { status, statusText });
    await expectAsync(result).toBeRejectedWithError('teams.errors.in_use');
  });

  describe('teamErrorKey', () => {
    const httpError = (status: number, code?: string) =>
      new HttpErrorResponse({ status, error: code ? { code } : null });

    it('maps every contract code to its teams.errors translation', () => {
      for (const code of ['name_required', 'name_taken', 'sport_not_enabled', 'invalid_member', 'invalid_captain', 'in_use', 'not_found']) {
        expect(teamErrorKey(httpError(400, `teams.${code}`))).toBe(`teams.errors.${code}`);
      }
    });

    it('keeps the tenant refusal, network and unknown codes on shared keys', () => {
      expect(teamErrorKey(httpError(403, 'tournaments.forbidden'))).toBe('common.forbidden');
      expect(teamErrorKey(httpError(0))).toBe('common.networkUnavailable');
      expect(teamErrorKey(httpError(400, 'teams.something_new'))).toBe('common.unexpectedError');
    });
  });
});
