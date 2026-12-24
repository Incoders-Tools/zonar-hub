import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { ApiGenderRepository } from './api-gender.repository';

const gendersUrl = '/api/catalog/genders';

const dto = (key: string, flags: { appliesToPlayers?: boolean; appliesToTournaments?: boolean } = {}) => ({
  id: `g-${key}`, name: key, key, isActive: true, sortOrder: 1, createdAt: '2026-01-01', updatedAt: '2026-01-02', ...flags
});

describe('ApiGenderRepository', () => {
  let repository: ApiGenderRepository;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }]
    });
    repository = TestBed.inject(ApiGenderRepository);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('maps the player and tournament scopes of each gender (S4)', async () => {
    const result = repository.getAll();
    http.expectOne(gendersUrl).flush([
      dto('female', { appliesToPlayers: true, appliesToTournaments: true }),
      dto('mixed', { appliesToPlayers: false, appliesToTournaments: true }),
      dto('unspecified', { appliesToPlayers: true, appliesToTournaments: false })
    ]);

    const genders = await result;
    expect(genders.map(g => [g.key, g.appliesToPlayers, g.appliesToTournaments])).toEqual([
      ['female', true, true], ['mixed', false, true], ['unspecified', true, false]
    ]);
  });

  it('falls back to the seed rule by key when the API does not send the scopes yet', async () => {
    const result = repository.getAll();
    http.expectOne(gendersUrl).flush([dto('male'), dto('mixed'), dto('unspecified')]);

    const genders = await result;
    expect(genders.map(g => [g.key, g.appliesToPlayers, g.appliesToTournaments])).toEqual([
      ['male', true, true], ['mixed', false, true], ['unspecified', true, false]
    ]);
  });

  it('sends both scopes when a gender is created', async () => {
    const result = repository.create({
      name: 'Sin definir', key: 'unspecified', isActive: true, sortOrder: 4,
      appliesToPlayers: true, appliesToTournaments: false, createdAt: '', updatedAt: ''
    });
    const request = http.expectOne(gendersUrl);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      name: 'Sin definir', key: 'unspecified', isActive: true, sortOrder: 4, appliesToPlayers: true, appliesToTournaments: false
    });
    request.flush(dto('unspecified', { appliesToPlayers: true, appliesToTournaments: false }));
    expect((await result).appliesToTournaments).toBeFalse();
  });

  it('updates a scope and keeps the stored value of the other one', async () => {
    const result = repository.update('g-mixed', { appliesToPlayers: true });
    http.expectOne(`${gendersUrl}/g-mixed`).flush(dto('mixed', { appliesToPlayers: false, appliesToTournaments: true }));
    await new Promise(resolve => setTimeout(resolve));

    const request = http.expectOne(r => r.method === 'PUT' && r.url === `${gendersUrl}/g-mixed`);
    expect(request.request.body).toEqual({
      name: 'mixed', key: 'mixed', isActive: true, sortOrder: 1, appliesToPlayers: true, appliesToTournaments: true
    });
    request.flush(dto('mixed', { appliesToPlayers: true, appliesToTournaments: true }));
    expect((await result).appliesToPlayers).toBeTrue();
  });
});
