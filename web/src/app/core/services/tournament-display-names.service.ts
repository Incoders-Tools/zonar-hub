import { Injectable, inject } from '@angular/core';
import { Category, Complex, Gender, Sport, Tournament, TournamentModality } from '../models';
import { ApiCategoryRepository } from '../repositories/api/api-category.repository';
import { ApiComplexRepository } from '../repositories/api/api-complex.repository';
import { ApiGenderRepository } from '../repositories/api/api-gender.repository';
import { ApiSportRepository } from '../repositories/api/api-sport.repository';
import { ApiTournamentModalityRepository } from '../repositories/api/api-tournament-modality.repository';

/** Catalogs that resolve the display names of a tournament; a missing catalog leaves its names as they are. */
export interface TournamentNameLookups {
  complexes?: readonly Pick<Complex, 'id' | 'name'>[];
  categories?: readonly Pick<Category, 'id' | 'name'>[];
  genders?: readonly Pick<Gender, 'id' | 'name'>[];
  modalities?: readonly Pick<TournamentModality, 'id' | 'key' | 'nameEs'>[];
  /** `scoringKind` gives the draw planner the default scoring of the tournament sport (S3). */
  sports?: readonly Pick<Sport, 'id' | 'name' | 'scoringKind'>[];
}

/** Every complex of the tournament: `complexIds` when the form set several, else its single `complexId`. */
export function tournamentComplexIds(tournament: Pick<Tournament, 'complexId' | 'complexIds'>): string[] {
  if (tournament.complexIds?.length) return [...tournament.complexIds];
  return tournament.complexId ? [tournament.complexId] : [];
}

function nameOf(items: readonly { id: string; name: string }[] | undefined, id: string | undefined): string | undefined {
  return id ? items?.find(item => item.id === id)?.name : undefined;
}

/**
 * The API returns a tournament with ids only (L2): this fills the complex (every complex, comma separated), category,
 * gender, sport and modality names and the modality key from the catalogs. A name whose id is not in the catalog
 * keeps the value the tournament already had.
 */
export function withTournamentDisplayNames(tournament: Tournament, lookups: TournamentNameLookups): Tournament {
  const complexNames = lookups.complexes
    ? tournamentComplexIds(tournament).map(id => nameOf(lookups.complexes, id)).filter((name): name is string => !!name)
    : [];
  const modality = tournament.modalityId ? lookups.modalities?.find(m => m.id === tournament.modalityId) : undefined;

  return {
    ...tournament,
    complexName: complexNames.length ? complexNames.join(', ') : tournament.complexName ?? '',
    categoryName: nameOf(lookups.categories, tournament.categoryId) ?? tournament.categoryName ?? '',
    genderLabel: nameOf(lookups.genders, tournament.genderId) ?? tournament.genderLabel ?? '',
    sportName: nameOf(lookups.sports, tournament.sportId) ?? tournament.sportName ?? '',
    modalityName: modality?.nameEs ?? tournament.modalityName,
    modalityKey: modality?.key ?? tournament.modalityKey
  };
}

/**
 * Resolves the display names of tournaments read from the admin API for every consumer outside the tournaments ABM
 * (registrations, draw planner, players). Each catalog is optional: one that cannot be read never blocks the
 * tournaments, their names just stay empty.
 */
@Injectable({ providedIn: 'root' })
export class TournamentDisplayNamesService {
  private readonly complexRepo = inject(ApiComplexRepository);
  private readonly categoryRepo = inject(ApiCategoryRepository);
  private readonly genderRepo = inject(ApiGenderRepository);
  private readonly modalityRepo = inject(ApiTournamentModalityRepository);
  private readonly sportRepo = inject(ApiSportRepository);

  async loadLookups(): Promise<TournamentNameLookups> {
    const optional = <T>(read: () => Promise<T[]>): Promise<T[] | undefined> => read().catch(() => undefined);
    const [complexes, categories, genders, modalities, sports] = await Promise.all([
      optional(() => this.complexRepo.getAll()),
      optional(() => this.categoryRepo.getAll()),
      optional(() => this.genderRepo.getAll()),
      optional(() => this.modalityRepo.getAll()),
      optional(() => this.sportRepo.getAll())
    ]);
    return { complexes, categories, genders, modalities, sports };
  }

  async withDisplayNames(tournaments: Tournament[]): Promise<Tournament[]> {
    if (tournaments.length === 0) return tournaments;
    const lookups = await this.loadLookups();
    return tournaments.map(tournament => withTournamentDisplayNames(tournament, lookups));
  }
}
