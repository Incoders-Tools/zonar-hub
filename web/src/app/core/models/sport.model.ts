export type SportIconSource = 'unicode' | 'svg';

/** How a sport's draws record results: sets and games (padel, tennis) or goals (football, rugby). */
export type ScoringKind = 'sets' | 'goals';

export const SCORING_KINDS: readonly ScoringKind[] = ['sets', 'goals'];

/** `sets`, `goals` in any case; anything else (absent, unknown) is `sets`, the API default. */
export function toScoringKind(value: unknown): ScoringKind {
  return typeof value === 'string' && value.trim().toLowerCase() === 'goals' ? 'goals' : 'sets';
}

export interface Sport {
  id: string;
  name: string;
  key: string;
  icon: string;
  iconSource: SportIconSource;
  modalityIds: string[];
  isActive: boolean;
  sortOrder: number;
  /** Default scoring of the sport's draws; absent means `sets`. */
  scoringKind?: ScoringKind;
  createdAt: string;
  updatedAt: string;
}
