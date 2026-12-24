export interface PlayerSportAssignment {
  sportId: string;
  sportName: string;
  sortOrder: number;
}

/**
 * Review state of a player (registration-experience S2): a player typed in a public registration that matches no
 * existing one enters `pending_approval` until the organizer approves it (or confirms one of its registrations) or
 * rejects it.
 */
export type PlayerStatus = 'active' | 'pending_approval' | 'rejected';

/**
 * Organization player (S3). The API stores email, gender and category as optional; they are mapped to `''` when
 * missing, and the eligibility rules treat an empty value as missing data (D3, L8).
 */
export interface Player {
  id: string;
  organizationId?: string;
  organizationName?: string;
  userId?: string;
  firstName: string;
  lastName: string;
  email: string;
  phone?: string;
  documentId?: string;
  birthDate?: string;
  categoryId: string;
  categoryName: string;
  genderId: string;
  genderLabel: string;
  sportId?: string;
  sportName?: string;
  sports?: PlayerSportAssignment[];
  habitualPartnerId?: string;
  habitualPartnerName?: string;
  ranking?: number;
  photoUrl?: string;
  city?: string;
  /** Club of the player; the draw separation key of its pairs (D5). */
  club?: string;
  isActive: boolean;
  /** Review state; absent means `active` (players created by the organizer are active). */
  status?: PlayerStatus;
  /** When the player entered `pending_approval` (UTC ISO); null otherwise. */
  pendingSince?: string | null;
  createdAt: string;
  updatedAt?: string;
}
