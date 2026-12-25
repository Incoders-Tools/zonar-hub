import {
  drawScoringKind,
  normalizeTournamentDraw,
  toDrawMatchStatus,
  toDrawPhaseKind,
  tournamentDrawHasResults,
  TournamentDraw
} from './tournament-draw.model';
import {
  buildEightPairKnockoutDraw,
  buildGoalsKnockoutDraw,
  buildGoalsRoundRobinDraw,
  buildKnockoutDraw,
  buildMatchResult,
  withResults
} from './tournament-draw.testing';

describe('tournament draw enum normalisation', () => {
  it('maps phase kinds from camelCase, PascalCase, snake_case and API enum numbers', () => {
    expect(toDrawPhaseKind('groupStage')).toBe('groupStage');
    expect(toDrawPhaseKind('GroupStage')).toBe('groupStage');
    expect(toDrawPhaseKind('group_stage')).toBe('groupStage');
    expect(toDrawPhaseKind('Knockout')).toBe('knockout');
    expect(toDrawPhaseKind(3)).toBe('roundRobin');
    expect(toDrawPhaseKind('swiss')).toBeNull();
  });

  it('maps match statuses including the D3 snake_case spelling', () => {
    expect(toDrawMatchStatus('inProgress')).toBe('inProgress');
    expect(toDrawMatchStatus('in_progress')).toBe('inProgress');
    expect(toDrawMatchStatus('InProgress')).toBe('inProgress');
    expect(toDrawMatchStatus('Walkover')).toBe('walkover');
    expect(toDrawMatchStatus('unknown')).toBeNull();
  });

  it('normalises a payload idempotently and fills optional collections', () => {
    const raw = buildEightPairKnockoutDraw() as unknown as Record<string, unknown>;
    const phase = (raw['phases'] as Array<Record<string, unknown>>)[0];
    phase['kind'] = 2;
    delete phase['groups'];
    const round = (phase['rounds'] as Array<Record<string, unknown>>)[0];
    delete round['restingParticipantIds'];
    const match = (round['matches'] as Array<Record<string, unknown>>)[0];
    (match['result'] as Record<string, unknown>)['status'] = 'Completed';
    (match['result'] as Record<string, unknown>)['winnerSide'] = 'Home';

    const normalized = normalizeTournamentDraw(raw as unknown as TournamentDraw);

    expect(normalized.phases[0].kind).toBe('knockout');
    expect(normalized.phases[0].groups).toEqual([]);
    expect(normalized.phases[0].rounds[0].restingParticipantIds).toEqual([]);
    expect(normalized.phases[0].rounds[0].matches[0].result?.status).toBe('completed');
    expect(normalized.phases[0].rounds[0].matches[0].result?.winnerSide).toBe('home');
    expect(normalizeTournamentDraw(normalized)).toEqual(normalized);
  });

  it('keeps the { home, away } tie-break object and maps the legacy numeric loser points', () => {
    const draw = buildKnockoutDraw(2);
    const withSets = withResults(draw, {
      'KO-R1-M1': buildMatchResult({
        status: 'completed',
        winnerSide: 'away',
        sets: [
          { home: 6, away: 7, tiebreak: { home: 5, away: 7 } },
          { home: 7, away: 6, tiebreak: 9 as never },
          { home: 4, away: 6 }
        ]
      })
    });

    const sets = normalizeTournamentDraw(withSets).phases[0].rounds[0].matches[0].result?.sets;

    expect(sets).toEqual([
      { home: 6, away: 7, tiebreak: { home: 5, away: 7 } },
      { home: 7, away: 6, tiebreak: { home: 11, away: 9 } },
      { home: 4, away: 6, tiebreak: null }
    ]);
  });

  it('keeps the goals and penalties of a goal result and leaves them out of a set result', () => {
    const draw = withResults(buildKnockoutDraw(4), {
      'KO-R1-M1': buildMatchResult({
        status: 'completed', winnerSide: 'away', goals: { home: 1, away: 1 }, penalties: { home: 3, away: 4 }
      }),
      'KO-R1-M2': buildMatchResult({ status: 'completed', winnerSide: 'home', goals: null, penalties: null })
    });

    const [goalMatch, setMatch] = normalizeTournamentDraw(draw).phases[0].rounds[0].matches;

    expect(goalMatch.result?.goals).toEqual({ home: 1, away: 1 });
    expect(goalMatch.result?.penalties).toEqual({ home: 3, away: 4 });
    expect(setMatch.result && 'goals' in setMatch.result).toBeFalse();
    expect(setMatch.result && 'penalties' in setMatch.result).toBeFalse();
  });

  it('reads the randomization mode when the payload carries it', () => {
    const raw = { ...buildKnockoutDraw(2), randomization: { mode: 'Random', seed: 42 } } as unknown as TournamentDraw;

    expect(normalizeTournamentDraw(raw).randomizationMode).toBe('random');
    expect(normalizeTournamentDraw(buildKnockoutDraw(2)).randomizationMode).toBeNull();
  });

  it('reports results only when a match has started or been decided, like the API (scheduled rows do not count)', () => {
    expect(tournamentDrawHasResults(null)).toBeFalse();
    expect(tournamentDrawHasResults(buildKnockoutDraw(4))).toBeFalse();
    expect(tournamentDrawHasResults(buildEightPairKnockoutDraw())).toBeTrue();
    const scheduledOnly = withResults(buildKnockoutDraw(4), {
      'KO-R1-M1': buildMatchResult({ status: 'scheduled', courtName: 'Central', scheduledAt: '2026-11-20T10:00:00Z' })
    });
    expect(tournamentDrawHasResults(scheduledOnly)).toBeFalse();
    const started = withResults(buildKnockoutDraw(4), { 'KO-R1-M1': buildMatchResult({ status: 'inProgress' }) });
    expect(tournamentDrawHasResults(started)).toBeTrue();
  });

  it('drops phases of an unknown kind', () => {
    const draw = buildEightPairKnockoutDraw();
    draw.phases[0] = { ...draw.phases[0], kind: 'swiss' as never };

    expect(normalizeTournamentDraw(draw).phases).toEqual([]);
  });
});

describe('tournament draw goals and statistics (standings statistics S1-S3)', () => {
  it('reads an old sets payload without the new fields: sets kind, no goals, empty statistics', () => {
    const raw = buildEightPairKnockoutDraw();
    delete raw.statistics;

    const normalized = normalizeTournamentDraw(raw);

    expect(drawScoringKind(normalized)).toBe('sets');
    expect(normalized.statistics).toEqual([]);
    const result = normalized.phases[0].rounds[0].matches[0].result!;
    expect('goals' in result).toBeFalse();
    expect('penalties' in result).toBeFalse();
    expect(normalizeTournamentDraw(normalized)).toEqual(normalized);
  });

  it('reads the scoring kind from options.scoring.kind in any casing, sets when absent or unknown', () => {
    expect(drawScoringKind(buildGoalsRoundRobinDraw())).toBe('goals');
    expect(drawScoringKind({ options: { scoring: { kind: 'Goals' } } })).toBe('goals');
    expect(drawScoringKind({ options: { scoring: { bestOf: 3, thirdSetSuperTiebreak: true } } })).toBe('sets');
    expect(drawScoringKind({ options: { scoring: { kind: 'points' } } })).toBe('sets');
    expect(drawScoringKind({ options: null })).toBe('sets');
    expect(drawScoringKind(null)).toBe('sets');
  });

  it('keeps goals and penalties of a result and drops malformed ones', () => {
    const draw = withResults(buildGoalsKnockoutDraw(), {
      'KO-R1-M2': buildMatchResult({ status: 'completed', winnerSide: 'away', goals: { home: -1, away: 'x' } as never })
    });

    const [first, second] = normalizeTournamentDraw(draw).phases[0].rounds[0].matches;

    expect(first.result?.goals).toEqual({ home: 2, away: 2 });
    expect(first.result?.penalties).toEqual({ home: 4, away: 3 });
    expect(second.result && 'goals' in second.result).toBeFalse();
  });

  it('keeps the statistics rows in the order given by the API', () => {
    const statistics = normalizeTournamentDraw(buildGoalsKnockoutDraw()).statistics ?? [];

    expect(statistics.map(row => row.participantId)).toEqual(['p3', 'p1', 'p4', 'p2']);
    expect(statistics[1]).toEqual(jasmine.objectContaining({ drawn: 1, goalsFor: 2, goalsAgainst: 2, points: 1 }));
  });
});
