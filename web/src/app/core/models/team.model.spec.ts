import { teamSizeFits, teamSizeIssue } from './team.model';

describe('team size rules (teams S4)', () => {
  it('accepts no bounds, either bound alone and min ≤ max within 1–50', () => {
    expect(teamSizeIssue(null, null)).toBeNull();
    expect(teamSizeIssue(1, null)).toBeNull();
    expect(teamSizeIssue(null, 50)).toBeNull();
    expect(teamSizeIssue(5, 5)).toBeNull();
    expect(teamSizeIssue(5, 12)).toBeNull();
  });

  it('refuses a bound outside 1–50 or not an integer', () => {
    expect(teamSizeIssue(0, null)).toBe('range');
    expect(teamSizeIssue(null, 51)).toBe('range');
    expect(teamSizeIssue(2.5, 10)).toBe('range');
  });

  it('refuses a minimum above the maximum', () => {
    expect(teamSizeIssue(8, 5)).toBe('order');
  });

  it('fits a member count within the tournament bounds, both inclusive, and any count without bounds', () => {
    expect(teamSizeFits(5, 5, 7)).toBeTrue();
    expect(teamSizeFits(7, 5, 7)).toBeTrue();
    expect(teamSizeFits(4, 5, 7)).toBeFalse();
    expect(teamSizeFits(8, 5, 7)).toBeFalse();
    expect(teamSizeFits(30, null, undefined)).toBeTrue();
  });
});
