import { Gender, gendersForPlayers, gendersForTournaments } from './catalog.model';

const gender = (key: string, flags: Partial<Pick<Gender, 'appliesToPlayers' | 'appliesToTournaments'>> = {}): Gender => ({
  id: `g-${key}`, name: key, key, isActive: true, sortOrder: 1, createdAt: '', updatedAt: '', ...flags
});

describe('gender scopes (S4)', () => {
  const seeds = [
    gender('female', { appliesToPlayers: true, appliesToTournaments: true }),
    gender('male', { appliesToPlayers: true, appliesToTournaments: true }),
    gender('mixed', { appliesToPlayers: false, appliesToTournaments: true }),
    gender('unspecified', { appliesToPlayers: true, appliesToTournaments: false })
  ];

  it('offers players every gender that applies to players: "Sin definir" yes, "Mixto" no', () => {
    expect(gendersForPlayers(seeds).map(g => g.key)).toEqual(['female', 'male', 'unspecified']);
  });

  it('offers tournaments every gender that applies to tournaments: "Mixto" yes, "Sin definir" no', () => {
    expect(gendersForTournaments(seeds).map(g => g.key)).toEqual(['female', 'male', 'mixed']);
  });

  it('follows the stored flags over the key, so the catalog decides', () => {
    const custom = [gender('mixed', { appliesToPlayers: true }), gender('non_binary', { appliesToTournaments: false })];
    expect(gendersForPlayers(custom).map(g => g.key)).toEqual(['mixed', 'non_binary']);
    expect(gendersForTournaments(custom).map(g => g.key)).toEqual(['mixed']);
  });

  it('applies the seed rule by key when a gender has no flags', () => {
    const legacy = [gender('female'), gender('mixed'), gender('unspecified')];
    expect(gendersForPlayers(legacy).map(g => g.key)).toEqual(['female', 'unspecified']);
    expect(gendersForTournaments(legacy).map(g => g.key)).toEqual(['female', 'mixed']);
  });
});
