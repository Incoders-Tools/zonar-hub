import { TournamentRule, tournamentRuleDescription, tournamentRuleLabel } from './tournament-rule.model';

const seeded: TournamentRule = {
  id: 'rule-1',
  name: 'Best of 3 + super tie-break',
  nameEs: 'Al mejor de 3 + super tie-break',
  nameEn: 'Best of 3 + super tie-break',
  namePt: 'Melhor de 3 + super tie-break',
  descriptionEs: 'Tres sets',
  descriptionEn: 'Three sets',
  descriptionPt: 'Três sets',
  sortOrder: 1,
  isActive: true,
  createdAt: '2026-12-19T00:00:00Z',
  updatedAt: '2026-12-19T00:00:00Z'
};

describe('tournament rule localization', () => {
  it('labels a rule set in the user locale', () => {
    expect(tournamentRuleLabel(seeded, 'es')).toBe('Al mejor de 3 + super tie-break');
    expect(tournamentRuleLabel(seeded, 'en')).toBe('Best of 3 + super tie-break');
    expect(tournamentRuleLabel(seeded, 'pt')).toBe('Melhor de 3 + super tie-break');
  });

  it('falls back to another locale, then to the base name', () => {
    expect(tournamentRuleLabel({ ...seeded, namePt: null }, 'pt')).toBe('Al mejor de 3 + super tie-break');
    expect(tournamentRuleLabel({ ...seeded, nameEs: '  ', nameEn: undefined, namePt: null }, 'es')).toBe('Best of 3 + super tie-break');
    expect(tournamentRuleLabel({ ...seeded, name: 'Formato propio', nameEs: null, nameEn: null, namePt: null }, 'en')).toBe('Formato propio');
  });

  it('describes a rule set in the user locale, falling back to the other locales', () => {
    expect(tournamentRuleDescription(seeded, 'en')).toBe('Three sets');
    expect(tournamentRuleDescription(seeded, 'pt')).toBe('Três sets');
    expect(tournamentRuleDescription({ ...seeded, descriptionEn: null }, 'en')).toBe('Tres sets');
    expect(tournamentRuleDescription({ ...seeded, descriptionEs: null, descriptionEn: null, descriptionPt: null }, 'es')).toBe('');
  });
});
