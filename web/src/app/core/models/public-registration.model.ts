import { RegistrationPaymentStatus } from './tournament-registration.model';
import { ParticipantAvailability } from './registration-availability.model';

/**
 * Anonymous registration of a pair on the public tournament page (S2, S4; D2, D3, D4 of `odd/tasks/registrations.md`),
 * shaped like `/api/public/tournaments/{slug}/registration` (`docs/api/public-registrations.md` in the API repository).
 * Public responses carry no organization ids, emails, phones, documents or birth dates; only the player search returns
 * player ids, so a visitor can register a stored player without seeing their private data.
 */

/** Registration window (D2): both days included, today in UTC; a missing date does not restrict its side. */
export type PublicRegistrationWindowState = 'open' | 'notStarted' | 'ended' | 'closed';

/** Message key that explains why a public registration window is not open (`closed` = the organizer closed it). */
export function publicRegistrationClosedKey(state: PublicRegistrationWindowState): string {
  if (state === 'notStarted') return 'registration.public.closed.notStarted';
  if (state === 'closed') return 'registration.public.closed.manual';
  return 'registration.public.closed.ended';
}

/** Rules of one participant slot (D3); ids are of the anonymous catalogs, null means no rule. */
export interface PublicRegistrationSlot {
  slotNumber: number;
  label: string | null;
  required: boolean;
  genderId: string | null;
  categoryId: string | null;
  minAge: number | null;
  maxAge: number | null;
}

export interface PublicRegistrationInfo {
  slug: string;
  state: PublicRegistrationWindowState;
  isOpen: boolean;
  opensOn: string | null;
  closesOn: string | null;
  /** `placesLeft` counts confirmed and pending registrations; both numbers are null without a limit. */
  capacity: { maxPairs: number | null; placesLeft: number | null; waitlistOnly: boolean };
  fee: { amountPerPair: number | null; required: boolean };
  /** In slot order. */
  slots: PublicRegistrationSlot[];
  categoryTolerance: number;
  /** Translation key of the public name consent text. */
  consentTextKey: string;
  /**
   * The wizard asks for the participants' availability (polish S5). Always true for now, reserved to make it per
   * tournament; only an explicit `false` hides the step.
   */
  availabilityRequested?: boolean;
  /**
   * Members a team needs, for tournaments of the teams modality (`odd/tasks/teams.md`, S4); null or missing means no
   * limit on that side.
   */
  teamMinMembers?: number | null;
  teamMaxMembers?: number | null;
}

/**
 * Where `POST …/registration/code` sends the code: an address typed by the visitor, or the stored email of a player
 * the visitor chose (polish S4), which the page never sees in full.
 */
export type PublicRegistrationCodeTarget = { contactEmail: string } | { playerId: string };

/** `202` of `POST …/registration/code`. */
export interface PublicRegistrationCodeSent {
  expiresInSeconds: number;
  resendAfterSeconds: number;
}

/**
 * A participant typed by the visitor (a player not found in the search, or who never played). Optional fields are
 * null when empty. When it matches no stored player, the API creates one pending the organizer's approval with this
 * data (`odd/tasks/registration-experience.md`, S2).
 */
export interface PublicRegistrationTypedParticipant {
  slotNumber: number;
  firstName: string;
  lastName: string;
  email: string | null;
  phone: string | null;
  documentId: string | null;
  birthDate: string | null;
  genderId: string | null;
  categoryId: string | null;
  club: string | null;
}

/** A participant chosen from the public player search: only its id travels; the API reads the stored record. */
export interface PublicRegistrationChosenParticipant {
  slotNumber: number;
  playerId: string;
}

export type PublicRegistrationParticipant = PublicRegistrationTypedParticipant | PublicRegistrationChosenParticipant;

/**
 * One result of `GET /api/public/tournaments/{slug}/players?q=` (S2): an active, approved player of the tournament's
 * organization. Public data only: never email, phone, document or birth date.
 */
export interface PublicPlayerMatch {
  id: string;
  displayName: string;
  clubName: string | null;
  categoryName: string | null;
  genderKey: string | null;
  /** The player already holds a pending, confirmed or waitlisted registration in this tournament (polish S2). */
  alreadyRegistered?: boolean;
  /** `j•••@gmail.com`: first character and domain of the stored email, null without one (polish S4). */
  maskedEmail?: string | null;
}

/** Characters the player search needs after trimming (API `public_registrations.search_too_short` below it). */
export const PUBLIC_PLAYER_SEARCH_MIN_LENGTH = 3;

/**
 * One result of `GET /api/public/tournaments/{slug}/teams?q=` (teams S2): an active, approved team of the tournament's
 * organization and sport. Public data only: the members are not listed.
 */
export interface PublicTeamMatch {
  id: string;
  name: string;
  memberCount: number;
  /** The team already holds a pending, confirmed or waitlisted registration in this tournament. */
  alreadyRegistered: boolean;
}

/** A member of a new team: a player chosen from the search (only its id travels), or one typed by the visitor. */
export type PublicRegistrationTeamMember = { playerId: string } | PublicRegistrationTypedParticipant;

/**
 * The team of a submission for a teams tournament (teams S2): a circuit team from the search, or a new one that the API
 * creates pending the organizer's approval, its typed members as pending players.
 */
export type PublicRegistrationTeam = { teamId: string } | { name: string; members: PublicRegistrationTeamMember[] };

/**
 * The contact of a submission: a typed address, or the chosen player whose stored email received the code (polish S4).
 * Exactly one travels.
 */
export type PublicRegistrationContact = { contactEmail: string } | { contactPlayerId: string };

export type PublicRegistrationSubmission = PublicRegistrationContact & {
  code: string;
  participants: PublicRegistrationParticipant[];
  publicNameConsent: boolean;
  /** When the registered pair, player or team can or cannot play; null when the visitor skipped it (polish S5). */
  availability?: ParticipantAvailability | null;
  /** Only for a teams tournament, whose `participants` then travel empty (teams S2). */
  team?: PublicRegistrationTeam;
};

/** `201` of `POST …/registration`: public submissions arrive `pending`, or `waitlisted` when the places are taken (D2). */
export interface PublicRegistrationResult {
  /** The registration id, to quote to the organizer. */
  reference: string;
  status: 'pending' | 'waitlisted';
  /** `pending` with the fee as amount when a fee applies, else `notRequired` with a null amount. */
  payment: { status: RegistrationPaymentStatus; amount: number | null };
}

/** A confirmed pair: names only with public name consent, else only the translatable `labelKey` (D4). */
export interface PublicConfirmedPair {
  position: number;
  displayName: string | null;
  members: string[];
  labelKey: string | null;
  /** Team name of a team registration (public, regardless of the members' name consent); null otherwise. */
  teamName?: string | null;
}
