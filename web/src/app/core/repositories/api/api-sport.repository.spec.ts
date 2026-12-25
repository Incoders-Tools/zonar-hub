import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { ApiSportRepository } from './api-sport.repository';

describe('ApiSportRepository scoring kind', () => {
  let repository: ApiSportRepository;
  let http: HttpTestingController;
  const dto = {
    id: 'sport-1', name: 'Fútbol', key: 'futbol', icon: '⚽', iconSource: 'unicode', modalityIds: ['m-1'],
    isActive: true, sortOrder: 3, createdAt: '', updatedAt: '', scoringKind: 'goals'
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }] });
    repository = TestBed.inject(ApiSportRepository);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('reads the scoring kind of the catalog and of the scoped lists, sets when absent', async () => {
    const all = repository.getAll();
    http.expectOne('/api/admin/sports').flush({ items: [dto, { ...dto, id: 'sport-2', scoringKind: undefined }] });
    expect((await all).map(sport => sport.scoringKind)).toEqual(['goals', 'sets']);

    const scoped = repository.getForOrganization('org-1');
    http.expectOne('/api/admin/organizations/org-1/sports').flush({
      items: [
        { sportId: 'sport-1', name: 'Fútbol', key: 'futbol', icon: '⚽', iconSource: 'unicode', sortOrder: 3, isEnabled: true, scoringKind: 'goals' },
        { sportId: 'sport-3', name: 'Pádel', key: 'padel', icon: '🎾', iconSource: 'unicode', sortOrder: 1, isEnabled: true }
      ]
    });
    expect((await scoped).map(sport => sport.scoringKind)).toEqual(['goals', 'sets']);
  });

  it('sends the scoring kind on create, sets by default', async () => {
    const { id: _id, createdAt: _c, updatedAt: _u, ...sport } = { ...dto, iconSource: 'unicode' as const, scoringKind: 'goals' as const };
    const created = repository.create(sport);
    const request = http.expectOne('/api/admin/sports');
    expect(request.request.body.scoringKind).toBe('goals');
    request.flush(dto);
    await created;

    const { scoringKind: _kind, ...withoutKind } = sport;
    const defaulted = repository.create(withoutKind);
    const second = http.expectOne('/api/admin/sports');
    expect(second.request.body.scoringKind).toBe('sets');
    second.flush(dto);
    await defaulted;
  });

  it('sends the changed scoring kind on update and keeps the stored one otherwise', async () => {
    const changed = repository.update('sport-1', { scoringKind: 'sets' });
    http.expectOne('/api/admin/sports/sport-1').flush(dto);
    await new Promise(resolve => setTimeout(resolve));
    const put = http.expectOne(request => request.method === 'PUT');
    expect(put.request.body.scoringKind).toBe('sets');
    put.flush(dto);
    await changed;

    const kept = repository.update('sport-1', { name: 'Fútbol 5' });
    http.expectOne('/api/admin/sports/sport-1').flush(dto);
    await new Promise(resolve => setTimeout(resolve));
    const second = http.expectOne(request => request.method === 'PUT');
    expect(second.request.body.scoringKind).toBe('goals');
    second.flush(dto);
    await kept;
  });
});
