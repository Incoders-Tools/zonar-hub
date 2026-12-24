// ============================================================
// Zonar Hub — Team Domain Model
// ============================================================

/**
 * Teams of an organization (teams S1, contract "Teams" of `odd/tasks/teams.md`): a team is made of organization
 * players, one of them optionally its captain, for one sport. A team created by a public registration arrives
 * `pending_approval` until the organizer approves it (or confirms one of its registrations) or rejects it.
 */
export type TeamStatus = 'active' | 'pending_approval' | 'rejected';

export interface TeamMember {
  playerId: string;
  /** First and last name separated by a space. */
  displayName: string;
  isCaptain: boolean;
}

export interface Team {
  id: string;
  organizationId: string;
  sportId: string;
  name: string;
  categoryId: string | null;
  logoUrl: string | null;
  notes: string | null;
  isActive: boolean;
  status: TeamStatus;
  /** When the team entered `pending_approval` (UTC ISO); null otherwise. */
  pendingSince: string | null;
  captainPlayerId: string | null;
  members: TeamMember[];
  createdAt: string;
  updatedAt: string;
}

/** Body of the admin create and update; `isActive` is read by the update only. */
export interface TeamWrite {
  name: string;
  sportId: string;
  categoryId?: string | null;
  logoUrl?: string | null;
  notes?: string | null;
  memberPlayerIds: string[];
  captainPlayerId?: string | null;
  isActive?: boolean;
}

/** Server page of `GET .../teams`; without `status` the API leaves rejected teams out. */
export interface TeamPageQuery {
  page: number;
  pageSize: number;
  sportId?: string;
  status?: TeamStatus;
  search?: string;
}

export interface TeamPage {
  items: Team[];
  page: number;
  pageSize: number;
  totalCount: number;
}

/** Bounds of a tournament's team size (teams S4): `teamMinMembers` and `teamMaxMembers` are integers 1–50. */
export const TEAM_SIZE_MIN = 1;
export const TEAM_SIZE_MAX = 50;

/** Why a team size range is refused: a bound outside 1–50 (or not an integer), or the minimum above the maximum. */
export type TeamSizeIssue = 'range' | 'order';

/** Client mirror of `tournaments.invalid_team_size`; null bounds are "no limit". */
export function teamSizeIssue(min: number | null, max: number | null): TeamSizeIssue | null {
  const outOfRange = (value: number | null) =>
    value != null && (!Number.isInteger(value) || value < TEAM_SIZE_MIN || value > TEAM_SIZE_MAX);
  if (outOfRange(min) || outOfRange(max)) return 'range';
  if (min != null && max != null && min > max) return 'order';
  return null;
}

/** Client mirror of `registrations.team_size_out_of_range`: the member count is within the tournament's bounds. */
export function teamSizeFits(memberCount: number, min: number | null | undefined, max: number | null | undefined): boolean {
  return (min == null || memberCount >= min) && (max == null || memberCount <= max);
}
