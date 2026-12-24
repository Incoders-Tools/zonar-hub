import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { ApiGenderRepository } from './api-gender.repository';

describe('ApiGenderRepository', () => {
  let repository: ApiGenderRepository;
  let http: HttpTestingController;

  const row = (key: string, scopes: object = {}) =>
    ({ id: `g-${key}`, name: key, key, isActive: true, sortOrder: 1, createdAt: '', updatedAt: '', ...scopes });

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }]
    });
    repository = TestBed.inject(ApiGenderRepository);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('maps the player and tournament scopes of the catalog', async () => {
    const result = repository.getAll();
    http.expectOne('/api/catalog/genders').flush([
      row('mixed', { appliesToPlayers: false, appliesToTournaments: true }),
      row('unspecified', { appliesToPlayers: true, appliesToTournaments: false })
    ]);

    const genders = await result;
    expect(genders.map(g => [g.key, g.appliesToPlayers, g.appliesToTournaments]))
      .toEqual([['mixed', false, true], ['unspecified', true, false]]);
  });

  it('treats a catalog without scopes as applying to players and tournaments', async () => {
    const result = repository.getAll();
    http.expectOne('/api/catalog/genders').flush([row('female')]);

    const [female] = await result;
    expect(female.appliesToPlayers).toBeTrue();
    expect(female.appliesToTournaments).toBeTrue();
  });
});
