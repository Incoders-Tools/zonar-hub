/**
 * Tournament registrations of the admin API (S4; D2, D5 of `odd/tasks/registrations.md`), shaped like
 * `GET /api/admin/tournaments/{tournamentId}/registrations` (`docs/api/admin-registrations.md` in the API repository).
 * Enum values are the API camelCase spelling. The legacy `Registration` model stays only for the player registrations list.
 */

import { Tournament } from './tournament.model';
import { ParticipantAvailability } from './registration-availability.model';
import { TeamStatus } from './team.model';

export type TournamentRegistrationStatus = 'pending' | 'confirmed' | 'rejected' | 'waitlisted' | 'cancelled';
export type TournamentRegistrationSource = 'public' | 'admin';
export type RegistrationPaymentStatus = 'notRequired' | 'pending' | 'paid' | 'refunded' | 'failed';

/** Status endpoints: `POST .../registrations/{registrationId}/{transition}`. */
export type RegistrationTransition = 'confirm' | 'reject' | 'waitlist' | 'cancel';

/** Payment values an organizer may set by hand (cash payments): `PUT .../registrations/{registrationId}/payment`. */
export type ManualPaymentStatus = 'paid' | 'refunded';

export interface TournamentRegistrationParticipant {
  slotNumber: number;
  playerId: string;
  firstName: string;
  lastName: string;
  /** First and last name separated by a space. */
  displayName: string;
  club: string | null;
}

/** Team of a teams-modality registration (teams contract "Team registrations"). */
export interface TournamentRegistrationTeam {
  id: string;
  name: string;
  memberCount: number;
  /** A `pending_approval` team is approved when its registration is confirmed. */
  status: TeamStatus;
}

export interface TournamentRegistration {
  id: string;
  tournamentId: string;
  status: TournamentRegistrationStatus;
  source: TournamentRegistrationSource;
  paymentStatus: RegistrationPaymentStatus;
  contactEmail: string | null;
  notes: string | null;
  publicNameConsent: boolean;
  /** In slot order. */
  participants: TournamentRegistrationParticipant[];
  /** Sent back with status and payment changes so a stale change fails with 409 `concurrent_modification`. */
  revision: number;
  /**
   * Seed rank chosen by the organizer (1 = first seed); only confirmed registrations keep one, and the draw import
   * (`draw-participants`) carries it. Null without a seed.
   */
  seedRank: number | null;
  /**
   * A player with gender `unspecified` registered in a `female` or `male` tournament: the API keeps it pending and the
   * organizer reviews it before confirming (results-and-registration-polish, contract "Genders").
   */
  requiresGenderReview: boolean;
  /** When the participants can (or cannot) play; null when not given (contract "Availability"). */
  availability: ParticipantAvailability | null;
  /** The registered team of a teams-modality tournament; null for players and pairs. */
  team: TournamentRegistrationTeam | null;
  createdAt: string;
  updatedAt: string;
}

/** One line of `PUT .../registrations/seeds`: a confirmed registration and its rank, null to clear it. */
export interface RegistrationSeedAssignment {
  registrationId: string;
  seedRank: number | null;
}

/** Why a seed rank cannot be saved: not a positive integer, above the confirmed count, or used twice. */
export type RegistrationSeedIssue = 'invalid' | 'outOfRange' | 'duplicate';

/**
 * Client mirror of the seeds rules of the API: ranks are positive integers, unique, and at most the number of confirmed
 * registrations; null clears. Returns the issue of every assignment that breaks a rule, by registration id; every
 * assignment that shares a rank is marked.
 */
export function registrationSeedIssues(
  seeds: RegistrationSeedAssignment[],
  confirmedCount: number
): Record<string, RegistrationSeedIssue> {
  const issues: Record<string, RegistrationSeedIssue> = {};
  const byRank = new Map<number, string[]>();
  for (const { registrationId, seedRank } of seeds) {
    if (seedRank == null) continue;
    if (!Number.isInteger(seedRank) || seedRank < 1) {
      issues[registrationId] = 'invalid';
    } else if (seedRank > confirmedCount) {
      issues[registrationId] = 'outOfRange';
    } else {
      byRank.set(seedRank, [...(byRank.get(seedRank) ?? []), registrationId]);
    }
  }
  for (const ids of byRank.values()) {
    if (ids.length > 1) ids.forEach(id => (issues[id] = 'duplicate'));
  }
  return issues;
}

/**
 * Where public sign-ups stand for the organizer: closed by hand (`registrationsClosed`), or the date window of the API
 * (both days included; a missing date does not restrict its side).
 */
export type RegistrationWindowStatus = 'open' | 'notStarted' | 'ended' | 'closed';

/** `today` is the UTC calendar day `YYYY-MM-DD`, the day the API compares the window with. */
export function registrationWindowStatus(
  tournament: Pick<Tournament, 'registrationStartDate' | 'registrationEndDate' | 'registrationsClosed'>,
  today: string
): RegistrationWindowStatus {
  if (tournament.registrationsClosed) return 'closed';
  const opensOn = tournament.registrationStartDate?.slice(0, 10);
  const closesOn = tournament.registrationEndDate?.slice(0, 10);
  if (opensOn && opensOn > today) return 'notStarted';
  if (closesOn && closesOn < today) return 'ended';
  return 'open';
}

/** Places of the tournament, counted over every registration even when the list is filtered. */
export interface RegistrationCapacity {
  /** Limit of confirmed registrations; null means no limit. */
  maxPairs: number | null;
  confirmed: number;
  pending: number;
  waitlisted: number;
  /** Places still free for confirmation; null without a limit. */
  placesLeft: number | null;
}

export interface TournamentRegistrationList {
  items: TournamentRegistration[];
  capacity: RegistrationCapacity;
}

/**
 * Body of the admin create: players of the tournament's organization, one per filled slot, or the team of a
 * teams-modality tournament (`teamId`, required there and refused elsewhere; no participants then).
 */
export interface TournamentRegistrationCreate {
  participants: { slotNumber: number; playerId: string }[];
  teamId?: string;
  /** `pending` becomes `waitlisted` on the server when the places are taken; `confirmed` needs a free place. */
  status: 'pending' | 'confirmed';
  contactEmail?: string | null;
  notes?: string | null;
  publicNameConsent: boolean;
  /** Optional; the API checks the windows against the tournament dates (`registrations.invalid_availability`). */
  availability?: ParticipantAvailability | null;
}

/** D2: the status changes the API accepts from each status; final statuses accept none. */
const TRANSITIONS: Record<TournamentRegistrationStatus, RegistrationTransition[]> = {
  pending: ['confirm', 'reject', 'waitlist', 'cancel'],
  waitlisted: ['confirm', 'cancel'],
  confirmed: ['cancel'],
  rejected: [],
  cancelled: []
};

/** D5: `paid` from `pending` or `failed`, `refunded` from `paid`, in any registration status. */
const MANUAL_PAYMENTS: Record<RegistrationPaymentStatus, ManualPaymentStatus[]> = {
  notRequired: [],
  pending: ['paid'],
  failed: ['paid'],
  paid: ['refunded'],
  refunded: []
};

export function allowedRegistrationTransitions(status: TournamentRegistrationStatus): RegistrationTransition[] {
  return [...(TRANSITIONS[status] ?? [])];
}

export function allowedManualPayments(paymentStatus: RegistrationPaymentStatus): ManualPaymentStatus[] {
  return [...(MANUAL_PAYMENTS[paymentStatus] ?? [])];
}

/** What one registration of the tournament holds: a player (singles), a team, or a pair (doubles, the default). */
export type RegistrationUnit = 'player' | 'pair' | 'team';

/** Reads the modality key, else its name, the way the admin create labels its "max participants" line. */
export function registrationUnitOf(tournament: Pick<Tournament, 'modalityKey' | 'modalityName'> | null | undefined): RegistrationUnit {
  const modality = (tournament?.modalityKey ?? tournament?.modalityName ?? '').toLowerCase();
  if (modality.includes('single') || modality.includes('individual')) return 'player';
  if (modality.includes('team') || modality.includes('equip')) return 'team';
  return 'pair';
}

/** True when confirmed registrations already reach `maxPairs`; a tournament without a limit is never full. */
export function isRegistrationCapacityFull(capacity: RegistrationCapacity | null | undefined): boolean {
  return capacity?.placesLeft != null && capacity.placesLeft <= 0;
}
