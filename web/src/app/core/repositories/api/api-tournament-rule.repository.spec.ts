import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { ApiTournamentRuleRepository } from './api-tournament-rule.repository';

const endpoint = '/api/admin/tournament-rules';

const dto = {
  id: 'rule-1',
  name: 'Best of 3 + super tie-break',
  nameEs: 'Al mejor de 3 + super tie-break',
  nameEn: 'Best of 3 + super tie-break',
  namePt: 'Melhor de 3 + super tie-break',
  descriptionEs: null,
  descriptionEn: null,
  descriptionPt: null,
  sortOrder: 1,
  isActive: true,
  createdAt: '2026-12-19T00:00:00Z',
  updatedAt: '2026-12-19T00:00:00Z'
};

describe('ApiTournamentRuleRepository', () => {
  let repository: ApiTournamentRuleRepository;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' }
      ]
    });
    repository = TestBed.inject(ApiTournamentRuleRepository);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the localized names from the API', async () => {
    const result = repository.getAll();
    http.expectOne(endpoint).flush({ items: [dto] });

    const [rule] = await result;

    expect(rule.nameEs).toBe('Al mejor de 3 + super tie-break');
    expect(rule.nameEn).toBe('Best of 3 + super tie-break');
    expect(rule.namePt).toBe('Melhor de 3 + super tie-break');
  });

  it('sends the localized names when creating, with blanks as null', async () => {
    const result = repository.create({
      name: 'Pro Set 9 games',
      nameEs: '  Pro set a 9 games  ',
      nameEn: ' ',
      namePt: null,
      descriptionEs: null,
      descriptionEn: null,
      descriptionPt: null,
      sortOrder: 2,
      isActive: true
    });

    const request = http.expectOne(endpoint);
    expect(request.request.body).toEqual(jasmine.objectContaining({
      name: 'Pro Set 9 games',
      nameEs: 'Pro set a 9 games',
      nameEn: null,
      namePt: null
    }));
    request.flush({ ...dto, name: 'Pro Set 9 games', nameEs: 'Pro set a 9 games', nameEn: null, namePt: null });

    expect((await result).nameEs).toBe('Pro set a 9 games');
  });

  it('sends the localized names when updating', async () => {
    const result = repository.update('rule-1', { nameEs: 'Al mejor de 3' });

    http.expectOne(`${endpoint}/rule-1`).flush(dto);
    await new Promise(resolve => setTimeout(resolve));
    const request = http.expectOne(r => r.method === 'PUT' && r.url === `${endpoint}/rule-1`);
    expect(request.request.body).toEqual(jasmine.objectContaining({
      nameEs: 'Al mejor de 3',
      nameEn: 'Best of 3 + super tie-break',
      namePt: 'Melhor de 3 + super tie-break'
    }));
    request.flush({ ...dto, nameEs: 'Al mejor de 3' });

    expect((await result).nameEs).toBe('Al mejor de 3');
  });
});
