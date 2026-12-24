import { Tournament } from '../../../../core/models';
import {
  buildEightPairKnockoutDraw,
  buildGroupsThenKnockoutDraw,
  buildSixPairByeKnockoutDraw
} from '../../../../core/models/tournament-draw.testing';
import { buildDrawView } from '../../../../shared/components/tournament-bracket/draw-view.model';
import {
  countMatches,
  defaultResultsTournamentId,
  drawMatchGroups,
  filterMatchGroups,
  normalizeSearchText
} from './results-page.rules';

const t = (key: string) => key;
const ids = (groups: ReturnType<typeof filterMatchGroups>) => groups.flatMap(group => group.matches.map(match => match.id));

function tournament(id: string, startDate: string, endDate: string, statusId = 'upcoming'): Tournament {
  return { id, name: id, startDate, endDate, statusId, statusLabel: '' } as Tournament;
}

describe('results page rules (S2)', () => {
  describe('defaultResultsTournamentId', () => {
    const today = '2026-12-23';

    it('opens the most recent tournament being played today', () => {
      const tournaments = [
        tournament('older-running', '2026-12-01', '2026-12-31'),
        tournament('recent-running', '2026-12-20', '2026-12-24'),
        tournament('upcoming', '2027-01-05', '2027-01-06')
      ];

      expect(defaultResultsTournamentId(tournaments, today)).toBe('recent-running');
    });

    it('skips cancelled and finished tournaments, then falls back to the next one to start', () => {
      const tournaments = [
        tournament('cancelled', '2026-12-20', '2026-12-24', 'cancelled'),
        tournament('finished', '2026-12-21', '2026-12-24', 'finished'),
        tournament('later', '2027-02-01', '2027-02-02'),
        tournament('sooner', '2027-01-05', '2027-01-06')
      ];

      expect(defaultResultsTournamentId(tournaments, today)).toBe('sooner');
    });

    it('falls back to the most recent tournament of all, and to null without tournaments', () => {
      const tournaments = [tournament('old', '2025-01-01', '2025-01-02'), tournament('last', '2026-06-01', '2026-06-02')];

      expect(defaultResultsTournamentId(tournaments, today)).toBe('last');
      expect(defaultResultsTournamentId([], today)).toBeNull();
    });
  });

  describe('match groups and filters', () => {
    const groups = drawMatchGroups(buildDrawView(buildEightPairKnockoutDraw(), t), (group, round) => `${group} · ${round}`);

    it('groups the knockout by round in order, with the third-place match last', () => {
      expect(groups.map(group => group.key)).toEqual(['KO-R1', 'KO-R2', 'KO-R3', 'KO-third']);
      expect(groups[3].matches.map(match => match.isThirdPlace)).toEqual([true]);
    });

    it('keeps pending (scheduled and in progress) and played (completed, walkover, retired) matches apart', () => {
      expect(ids(filterMatchGroups(groups, 'played', ''))).toEqual(['KO-R1-M1', 'KO-R1-M2', 'KO-R1-M4']);
      expect(ids(filterMatchGroups(groups, 'pending', ''))).toEqual(['KO-R1-M3', 'KO-R2-M1', 'KO-R2-M2', 'KO-R3-M1', 'KO-R3-M2']);
      expect(ids(filterMatchGroups(groups, 'all', '')).length).toBe(8);
      expect(countMatches(groups, '')).toEqual({ pending: 5, played: 3, all: 8 });
    });

    it('drops empty rounds once filtered', () => {
      expect(filterMatchGroups(groups, 'played', '').map(group => group.key)).toEqual(['KO-R1']);
    });

    it('searches participants ignoring case and accents, never in placeholders', () => {
      expect(normalizeSearchText('  PÉREZ ')).toBe('perez');
      expect(ids(filterMatchGroups(groups, 'all', 'perez'))).toEqual(['KO-R1-M1', 'KO-R2-M1']);
      expect(ids(filterMatchGroups(groups, 'all', 'placeholder'))).toEqual([]);
      expect(countMatches(groups, 'perez')).toEqual({ pending: 1, played: 1, all: 2 });
    });

    it('leaves bye matches out', () => {
      const byeGroups = drawMatchGroups(buildDrawView(buildSixPairByeKnockoutDraw(), t), (group, round) => `${group} · ${round}`);

      expect(ids(filterMatchGroups(byeGroups, 'all', ''))).not.toContain('KO-R1-M1');
      expect(countMatches(byeGroups, '').all).toBe(5);
    });

    it('titles group stage matchdays with their group', () => {
      const stageGroups = drawMatchGroups(buildDrawView(buildGroupsThenKnockoutDraw(), t), (group, round) => `${group} · ${round}`);

      expect(stageGroups[0].title).toBe('bracket.group.title · bracket.round.matchday');
      expect(stageGroups.some(group => group.key.startsWith('KO-'))).toBeTrue();
    });
  });
});
