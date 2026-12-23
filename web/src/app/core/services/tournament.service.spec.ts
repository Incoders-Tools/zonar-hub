import { TestBed } from '@angular/core/testing';
import { Tournament } from '../models';
import { ApiCategoryRepository } from '../repositories/api/api-category.repository';
import { ApiComplexRepository } from '../repositories/api/api-complex.repository';
import { ApiGenderRepository } from '../repositories/api/api-gender.repository';
import { ApiSportRepository } from '../repositories/api/api-sport.repository';
import { ApiTournamentAdminRepository } from '../repositories/api/api-tournament-admin.repository';
import { ApiTournamentModalityRepository } from '../repositories/api/api-tournament-modality.repository';
import { TournamentService } from './tournament.service';
import { withTournamentDisplayNames } from './tournament-display-names.service';

/** A tournament as the admin API repository returns it: ids only, every display name empty (L2). */
function apiTournament(overrides: Partial<Tournament> = {}): Tournament {
  return {
    id: 't-1', organizationId: 'org-1', name: 'Copa Verano', complexId: 'cx-1', complexName: '', categoryId: 'cat-4',
    categoryName: '', genderId: 'g-m', genderLabel: '', tournamentTypeId: '', tournamentTypeName: '', sportId: 'sp-1',
    sportName: '', modalityId: 'mod-1', statusId: '', statusLabel: '', startDate: '2030-12-01', endDate: '2030-12-03',
    registrationStartDate: '', registrationEndDate: '', maxPairs: 16, description: '', rules: '',
    createdAt: '2026-01-01T00:00:00Z', ...overrides
  };
}

describe('TournamentService', () => {
  let service: TournamentService;
  let tournaments: jasmine.SpyObj<ApiTournamentAdminRepository>;
  let complexes: jasmine.Spy;
  let categories: jasmine.Spy;

  beforeEach(() => {
    tournaments = jasmine.createSpyObj<ApiTournamentAdminRepository>('ApiTournamentAdminRepository', ['getAll', 'getById', 'create', 'update', 'delete']);
    complexes = jasmine.createSpy('complexes').and.resolveTo([{ id: 'cx-1', name: 'Arena Norte' }, { id: 'cx-2', name: 'Club Sur' }]);
    categories = jasmine.createSpy('categories').and.resolveTo([{ id: 'cat-4', name: '4ta' }]);
    TestBed.configureTestingModule({
      providers: [
        { provide: ApiTournamentAdminRepository, useValue: tournaments },
        { provide: ApiComplexRepository, useValue: { getAll: complexes } },
        { provide: ApiCategoryRepository, useValue: { getAll: categories } },
        { provide: ApiGenderRepository, useValue: { getAll: () => Promise.resolve([{ id: 'g-m', name: 'Masculino' }]) } },
        {
          provide: ApiTournamentModalityRepository,
          useValue: { getAll: () => Promise.resolve([{ id: 'mod-1', key: 'single', nameEs: 'Singles' }]) }
        },
        { provide: ApiSportRepository, useValue: { getAll: () => Promise.resolve([{ id: 'sp-1', name: 'Tenis' }]) } }
      ]
    });
    service = TestBed.inject(TournamentService);
  });

  it('resolves the complex, category, gender, sport and modality of every loaded tournament (S13)', async () => {
    tournaments.getAll.and.resolveTo([apiTournament()]);

    await service.loadTournaments();

    const [loaded] = service.tournaments();
    expect(loaded.complexName).toBe('Arena Norte');
    expect(loaded.categoryName).toBe('4ta');
    expect(loaded.genderLabel).toBe('Masculino');
    expect(loaded.sportName).toBe('Tenis');
    expect(loaded.modalityName).toBe('Singles');
    expect(loaded.modalityKey).toBe('single');
    expect(service.error()).toBeNull();
    expect(service.loading()).toBeFalse();
  });

  it('still lists the tournaments when a catalog cannot be read, without that name', async () => {
    tournaments.getAll.and.resolveTo([apiTournament()]);
    categories.and.rejectWith(new Error('common.networkUnavailable'));

    await service.loadTournaments();

    const [loaded] = service.tournaments();
    expect(loaded.name).toBe('Copa Verano');
    expect(loaded.categoryName).toBe('');
    expect(loaded.complexName).toBe('Arena Norte');
    expect(service.error()).toBeNull();
  });

  it('keeps reporting the error key and an empty list when the tournaments cannot be read', async () => {
    tournaments.getAll.and.rejectWith(new Error('tournaments.errors.forbidden'));

    await service.loadTournaments();

    expect(service.tournaments()).toEqual([]);
    expect(service.error()).toBe('state.error');
  });

  it('resolves the names of a saved tournament too', async () => {
    tournaments.getAll.and.resolveTo([]);
    await service.loadTournaments();
    tournaments.create.and.resolveTo(apiTournament({ id: 't-9' }));

    const created = await service.saveTournament({ name: 'Copa Verano' });

    expect(created.complexName).toBe('Arena Norte');
    expect(service.getTournamentById('t-9')?.categoryName).toBe('4ta');
  });

  it('reads one tournament again and replaces it in the list with its names (S1)', async () => {
    tournaments.getAll.and.resolveTo([apiTournament(), apiTournament({ id: 't-2', name: 'Copa Invierno' })]);
    await service.loadTournaments();
    tournaments.getById.and.resolveTo(apiTournament({ registrationsClosed: true }));

    const refreshed = await service.refreshTournament('t-1');

    expect(tournaments.getById).toHaveBeenCalledOnceWith('t-1');
    expect(refreshed?.registrationsClosed).toBeTrue();
    expect(service.getTournamentById('t-1')?.registrationsClosed).toBeTrue();
    expect(service.getTournamentById('t-1')?.complexName).toBe('Arena Norte');
    expect(service.tournaments().map(t => t.id)).toEqual(['t-1', 't-2']);
  });
});

describe('withTournamentDisplayNames', () => {
  const lookups = {
    complexes: [{ id: 'cx-1', name: 'Arena Norte' }, { id: 'cx-2', name: 'Club Sur' }],
    categories: [{ id: 'cat-4', name: '4ta' }],
    genders: [{ id: 'g-m', name: 'Masculino' }]
  };

  it('lists every complex of a tournament held in several complexes', () => {
    const result = withTournamentDisplayNames(apiTournament({ complexIds: ['cx-1', 'cx-2'] }), lookups);
    expect(result.complexName).toBe('Arena Norte, Club Sur');
  });

  it('keeps the names the tournament had when an id is not in the catalog', () => {
    const result = withTournamentDisplayNames(
      apiTournament({ complexId: 'cx-x', complexName: 'Arena', categoryId: '', categoryName: '', modalityKey: 'doubles' }),
      lookups);
    expect(result.complexName).toBe('Arena');
    expect(result.categoryName).toBe('');
    expect(result.genderLabel).toBe('Masculino');
    expect(result.modalityKey).toBe('doubles');
  });
});
