import {
  PublicConfirmedPair,
  PublicRegistrationCodeSent,
  PublicRegistrationCodeTarget,
  PublicRegistrationInfo,
  PublicRegistrationResult,
  PublicRegistrationSubmission
} from '../models/public-registration.model';

/**
 * Anonymous registration of a public tournament, addressed by its share slug (S2, D4):
 * `/api/public/tournaments/{slug}/registration` and `…/confirmed-pairs`. Failures reject with an `Error` whose message
 * is a translation key (`publicRegistrationErrorKey`).
 */
export interface PublicRegistrationRepository {
  /** Form data; null when the tournament is not public (404). */
  getInfo(slug: string): Promise<PublicRegistrationInfo | null>;
  /**
   * Sends a 6-digit code to the contact email, valid for this tournament and address only: a typed address, or the
   * stored email of a chosen player (`{ playerId }`, polish S4).
   */
  requestCode(slug: string, target: PublicRegistrationCodeTarget): Promise<PublicRegistrationCodeSent>;
  submit(slug: string, submission: PublicRegistrationSubmission): Promise<PublicRegistrationResult>;
  /** Confirmed pairs in registration order; null when the tournament is not public (404). */
  getConfirmedPairs(slug: string): Promise<PublicConfirmedPair[] | null>;
}
