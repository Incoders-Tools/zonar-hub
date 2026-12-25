# Admin players, eligibility profiles and registrations API

Backoffice side of the registrations feature (S3, S4; D2, D3, D5 of `zonar-hub/odd/tasks/registrations.md`).
Code: `ZonarHub.ApiService/Endpoints/Admin/Circuit/{Players,EligibilityProfiles,Tournaments}/`, `ZonarHub.Application/Features/{Players,EligibilityProfiles,TournamentRegistrations}/`, `ZonarHub.Domain/Registrations/RegistrationEligibility.cs`.
Persistence and the SQL functions are those of migration `20261110100000_tournament_registrations`; the manual close and the seed ranks (S1 of `zonar-hub/odd/tasks/public-registrations.md`) add the columns of migration `AddRegistrationClosingAndSeedRanks`; the gender scopes and the gender review (S4 of `zonar-hub/odd/tasks/results-and-registration-polish.md`) those of migration `AddGenderScopesAndRegistrationGenderReview`; the category tolerance and the players pending approval (S2, S4 of `zonar-hub/odd/tasks/registration-experience.md`) those of migration `AddCategoryToleranceAndPlayerApproval`; the registration availability (S5 of `zonar-hub/odd/tasks/registration-and-admin-polish.md`) the column of migration `AddRegistrationAvailability`; the team registrations (S1 to S4 of `zonar-hub/odd/tasks/teams.md`, see [admin-teams.md](admin-teams.md)) the columns of migration `AddTeams`.

## Genders

The gender catalog (`GET /api/catalog/genders`, anonymous; writes under the same route require authentication) returns `{ id, name, key, isActive, sortOrder, createdAt, updatedAt, appliesToPlayers, appliesToTournaments }`. Players pick from the genders with `appliesToPlayers`, tournaments from those with `appliesToTournaments`. Create and update accept both flags and default each to `true` when the body omits it.

| Key | Name | Players | Tournaments |
| --- | --- | --- | --- |
| `male` | Caballeros | yes | yes |
| `female` | Damas | yes | yes |
| `mixed` | Mixto | no | yes |
| `unspecified` | Sin definir | yes | no |

- A player whose gender does not apply to players is `400 players.gender_not_allowed` (after `players.unknown_gender`), in the backoffice and in the public registration.
- A tournament create or update whose gender does not apply to tournaments is `400 tournaments.gender_not_allowed` (detail `tournaments.errors.gender_not_allowed`). An id that is not in the catalog is not checked here.
- Migration `AddGenderScopesAndRegistrationGenderReview` moved every player stored with `mixed` to `unspecified`.

## Access

- Every route requires the `AdminOrAbove` policy.
- Organization routes (`/api/admin/organizations/{organizationId}/…`) apply the tournament tenant rule to the organization. System administrators may manage any organization; other callers only an organization of their own tenant. Unknown or foreign organizations return `403` (`tournaments.forbidden`).
- Tournament routes (`/api/admin/tournaments/{tournamentId}/registrations…` and `…/eligibility-profile`) return `404` (`tournaments.not_found`) for an unknown tournament and `403` (`tournaments.forbidden`) for a tournament outside the caller's tenant, before anything else.
- Errors are RFC 7807 problems: `code` is the stable error code and `detail` its message key (`players.errors.*`, `eligibility_profiles.errors.*`, `registrations.errors.*`).

## Players

| Route | Result |
| --- | --- |
| `GET …/players?search=&isActive=&status=&page=&pageSize=` | `200` page `{ items, page, pageSize, totalCount, totalPages, hasPreviousPage, hasNextPage }`, `400 players.invalid_status` |
| `GET …/players/{id}` | `200` player, `404 players.not_found` |
| `POST …/players` | `201` player, `400 players.*`, `409 players.email_taken` or `players.document_taken` |
| `PUT …/players/{id}` | `200` player, `400`, `404`, `409` as above |
| `POST …/players/{id}/approve` | `204`, `404 players.not_found` |
| `POST …/players/{id}/reject` | `204`, `404 players.not_found`, `409 players.invalid_status_transition` |

- `search` is a case-insensitive contains match on first name, last name, email or document. Results are ordered by last name, first name and id. `page` defaults to 1, `pageSize` to 20 (at most 200).
- Body: `{ firstName, lastName, email?, phone?, documentId?, birthDate?, genderId?, categoryId?, club?, isActive }`. `isActive` is only read on update. `genderId` and `categoryId` must exist in the catalogs (`players.unknown_gender`, `players.unknown_category`), and the gender must apply to players (`players.gender_not_allowed`, see [Genders](#genders)).
- Players are never deleted, because their registrations keep referencing them. To retire a player, set `isActive: false`; new registrations then refuse that player. The user link (`userId`) is read-only here.
- Every player carries `status` (`active`, `pending_approval` or `rejected`) and `pendingSince` (UTC, `null` unless `pending_approval`). The body does not carry them: a player created here is `active`, and an update keeps the status.
- `status` filters the list to that status. Without it the list shows every status except `rejected`, so the participant pickers show approved and pending players. Any other value is `400 players.invalid_status`.
- **Dashboard count.** `GET /api/admin/dashboard/summary` reports in `totalPlayers` the organization's active, approved players of this list (`isActive: true`, `status: active`), not the user accounts with the player role (most players never have an account). The response shape is unchanged; `totalRegistrations` counts its pending, confirmed and waitlisted registrations and `adminCount` its active admin users.

### Players pending approval

A participant typed on the public registration form who is not an existing player becomes a player with `status: pending_approval`, carrying the typed data (see [public-registrations.md](public-registrations.md#submit)).

- **Approve.** `POST …/players/{id}/approve` makes a pending (or rejected) player `active` with that data and clears `pendingSince`. An `active` player is left as it is. `204`.
- **Reject.** `POST …/players/{id}/reject` makes a pending player `rejected`. Its registrations still waiting for the organizer (`pending` or `waitlisted`, in any tournament of the organization) are cancelled first; confirmed, rejected and cancelled ones are left as they are. A `rejected` player is left as it is; an `active` one is `409 players.invalid_status_transition`. If a registration keeps changing meanwhile the request is `409 registrations.concurrent_modification` and the player stays pending, so it can be repeated. `204`.
- **Confirming approves.** Confirming a registration (`…/confirm`, or creating it as `confirmed`) approves its pending players.
- **Pickers.** The backoffice may register a pending player like an active one (it is shown with its status); a `rejected` player is refused like an inactive one (`404 registrations.player_not_found`).
- Pending and rejected players never appear in the public player search, and a public submission cannot choose them by id.

## Eligibility profiles

| Route | Result |
| --- | --- |
| `GET …/eligibility-profiles` | `200` profiles ordered by name |
| `GET …/eligibility-profiles/{id}` | `200` profile, `404 eligibility_profiles.not_found` |
| `POST …/eligibility-profiles` | `201` profile, `400 eligibility_profiles.*`, `409 eligibility_profiles.name_taken` |
| `PUT …/eligibility-profiles/{id}` | `200` profile, `400`, `404`, `409` as above |
| `DELETE …/eligibility-profiles/{id}` | `204`, `404`, `409 eligibility_profiles.in_use` while a tournament references it |

- Body: `{ name, description?, isActive, slots: [{ slotNumber, genderId?, categoryId?, minAge?, maxAge?, label?, required }] }`. `required` defaults to `true`. Slots are returned in slot order.
- A tournament that references an active profile uses the profile's slots for D3. An inactive profile is ignored, and the tournament's own rules apply (L8).

### Tournament profile

| Route | Result |
| --- | --- |
| `GET /api/admin/tournaments/{tournamentId}/eligibility-profile` | `200 { eligibilityProfileId }`, `null` when the tournament has none |
| `PUT /api/admin/tournaments/{tournamentId}/eligibility-profile` | `200` with the same body, `404 eligibility_profiles.not_found` |

- Body: `{ eligibilityProfileId }`. The profile must belong to the tournament's own organization; an unknown profile or one of another organization (even of the caller's tenant) is `404 eligibility_profiles.not_found`, and nothing is written. `null` clears the assignment.
- An inactive profile may be assigned. While it stays inactive it is ignored and the tournament's own rules apply (L8); reactivating it makes it apply again.
- The tournament create and update contracts do not carry this field, so a tournament update never changes or clears the assigned profile.

## Registrations

| Route | Result |
| --- | --- |
| `GET …/registrations?status=` | `200 { items, capacity: { maxPairs, confirmed, pending, waitlisted, placesLeft } }` |
| `GET …/registrations/{registrationId}` | `200` registration, `404 registrations.not_found` |
| `POST …/registrations` | `201` registration (see below) |
| `POST …/registrations/{registrationId}/confirm` · `/reject` · `/waitlist` · `/cancel` | `200` registration at its next revision |
| `PUT …/registrations/{registrationId}/payment` | `200` registration |
| `PUT …/registrations/{registrationId}/availability` | `200` registration (see [Availability](#availability)) |
| `GET …/registrations/draw-participants` | `200 [DrawParticipant]` |
| `POST …/registrations/close` · `/reopen` | `204` (see [Manual close](#manual-close)) |
| `PUT …/registrations/seeds` | `204` (see [Seeds](#seeds)) |

- Enum values are camelCase. `status` is one of `pending`, `confirmed`, `rejected`, `waitlisted`, `cancelled`. `source` is `public` or `admin`. `paymentStatus` is one of `notRequired`, `pending`, `paid`, `refunded`, `failed`.
- `capacity` always counts every registration of the tournament, even when `status` filters the items.
- **Create.** The body is `{ participants: [{ slotNumber, playerId }], status: pending|confirmed, contactEmail?, notes?, publicNameConsent, availability? }` ([availability](#availability) is checked after the other input, before the players). Every player must be an active player of the tournament's organization that is not rejected (`404 registrations.player_not_found`); a player pending approval may be registered, and a registration stored as `confirmed` approves it. The D3 check comes next. A registration that needs a [gender review](#gender-review) is always created as pending, even when `confirmed` was requested. The store then decides the final status: a pending registration becomes `waitlisted` when confirmed plus pending already reach `maxPairs`. It refuses `409 registrations.player_already_registered`, and `409 registrations.capacity_reached` for a confirmed request without a place. `paymentStatus` starts as `pending` when the tournament has a fee, else `notRequired`.
- **Team.** Every registration carries `team`: `{ id, name, memberCount, status }` of the registered team as it is now, or `null` for a registration of players. See [Team registrations](#team-registrations).
- **Status changes (D2).** A confirmation approves the registration's players pending approval (and, for a team registration, the team and its members pending approval). `pending` can move to `confirmed`, `rejected`, `waitlisted` or `cancelled`. `waitlisted` can move to `confirmed` or `cancelled`. `confirmed` can move to `cancelled`. Any other change is `409 registrations.invalid_transition`. Confirming beyond `maxPairs` is `409 registrations.capacity_reached`.
- **Payment (D5).** The body `{ paymentStatus, revision? }` accepts `paid` (from `pending` or `failed`) or `refunded` (from `paid`), in any registration status. Any other value is `400 registrations.invalid_payment_status`. Any other origin is `409 registrations.invalid_payment_transition`.
- **Seed rank.** Every registration carries `seedRank`: its seed for the draw (1 is the top seed), or `null` when unseeded. Only confirmed registrations have one; a move out of `confirmed` (for example a cancellation) clears it, and a newly confirmed registration starts unseeded.
- **Gender review.** Every registration carries `requiresGenderReview`; see [Gender review](#gender-review).
- **Revisions.** Status and payment requests accept an optional `revision`. When it is no longer current, the request fails with `409 registrations.concurrent_modification` and writes nothing. A change committed by someone else between the read and the write fails the same way.

### Team registrations

A tournament of the `teams` modality registers teams (S1, S3, S4 of teams); any other tournament keeps registering players.

- **Create.** The body carries `teamId` (required: `400 registrations.team_required`). Any other tournament refuses it (`400 registrations.team_not_allowed`). The team's members, in the team's order, become the participants in slots 1..n; `participants` is ignored.
- The team must be an active team of the tournament's organization and sport that is not rejected, else `404 registrations.team_not_found`. Its member count must be within the tournament's [team size](admin-teams.md#tournament-team-size), else `400 registrations.team_size_out_of_range`.
- The members then follow the rules of any participant (active players of the organization that are not rejected, D3 eligibility). A teams tournament without a profile has one optional slot per member, up to 50; a profile's slots still apply when one is assigned.
- One active registration per team and tournament: `409 registrations.team_already_registered`. A player may belong to several teams but never to two teams registered in the same tournament (S3): a member already in another `pending`, `confirmed` or `waitlisted` registration of the tournament is `409 registrations.member_already_registered`.
- A team still `pending_approval` keeps its registration `pending`, even when `confirmed` is requested. Confirming the registration approves the team and its members pending approval.
- Rejecting a team cancels its `pending` and `waitlisted` registrations (see [admin-teams.md](admin-teams.md)). Later changes to the team's members do not change the participants of registrations already made.

### Availability

Every registration carries `availability`: when its participants can (or cannot) play, captured for the match scheduler, or null when not given.

```json
{ "availability": { "kind": "available", "windows": [ { "date": "2026-11-20", "start": "18:00", "end": "21:00" } ] } }
```

- `kind` is `available` (they can play in the windows) or `unavailable` (they cannot). Windows are `{ date: "YYYY-MM-DD", start: "HH:mm", end: "HH:mm" }` (24 h), returned ordered by date and start.
- The rules: windows inside the tournament's start and end dates, `start` before `end`, at most 20 windows, no overlap on one date (touching ends are allowed). Anything else, an unknown kind or a malformed date or time, is `400 registrations.invalid_availability` (detail `registrations.errors.invalid_availability`) and nothing is written. The public form uses the same rules with `public_registrations.invalid_availability` (see [public-registrations.md](public-registrations.md#availability)).
- **Create** accepts it in the body. **Update** with `PUT …/registrations/{registrationId}/availability` and `{ availability, revision? }`: it replaces the availability (null clears it) in any registration status and returns the registration at its next revision. The tenant rule, then the availability, then `404 registrations.not_found` and `409 registrations.concurrent_modification` as for the payment.
- Status, payment and seed changes keep it.

### Manual close

`POST …/registrations/close` closes the tournament's registrations, `POST …/registrations/reopen` reopens them. Both return `204` and are idempotent.

- The tournament (`GET`/`PUT /api/admin/tournaments[/{id}]`, also the create and update responses) carries `registrationsClosed` (`false` by default) and `registrationsClosedAtUtc` (the close time, `null` while open). The create and update bodies do not accept them, and an update keeps them.
- Closing a closed tournament keeps the first close time. Reopening clears both fields.
- While closed, the public form reports `state: "closed"` and the public code and submit requests return `409 public_registrations.closed`, whatever the registration dates (see [public-registrations.md](public-registrations.md)). Reopening restores the date window: after the end date the form is still `ended`.
- The backoffice keeps working on a closed tournament: registrations can still be created, confirmed and seeded.

### Seeds

`PUT …/registrations/seeds` with:

```json
{ "seeds": [ { "registrationId": "<guid>", "seedRank": 1 }, { "registrationId": "<guid>", "seedRank": null } ] }
```

returns `204`. `seedRank` 1 is the top seed; `null` clears the seed. Registrations not listed keep their seed, so swapping two seeds lists both. Every registration whose seed changes moves to its next revision; an empty or missing list, or ranks that are already stored, write nothing.

The checks run per entry in order, then over the result. Each one returns `400` and writes nothing:

1. `registrations.not_found_in_tournament`: the id is not a registration of this tournament.
2. `registrations.seed_not_confirmed`: the registration is not `confirmed` (also when clearing).
3. `registrations.seed_out_of_range`: the rank is below 1 or above the number of confirmed registrations.
4. `registrations.seed_duplicate`: the registration is listed twice, or once applied two registrations would share a rank (an unlisted registration keeps its rank).

The range is checked on the requested ranks only. The store applies the same rules again when it writes, so a status changed meanwhile returns the same errors; a write that loses a race with another writer is `409 registrations.concurrent_modification`.

### Category tolerance

Every tournament carries `categoryTolerance` (`GET`/`PUT /api/admin/tournaments[/{id}]`, also the create and update responses): the number of levels a player's category may differ from the tournament's category, or from a profile slot's category.

- An integer from 0 to 3. Migration `AddCategoryToleranceAndPlayerApproval` set it to 0 on every existing tournament (it used to be the fixed constant 1).
- The create body defaults it to 0 when omitted. The update body replaces it, and keeps the stored value when omitted.
- A value outside 0..3 is `400 tournaments.invalid_category_tolerance` (detail `tournaments.errors.invalid_category_tolerance`), and nothing is written.
- The public form reads it as `categoryTolerance` (see [public-registrations.md](public-registrations.md#form-data)).

### D3 eligibility

The rules come from the slots of the tournament's active eligibility profile. Without a profile, or when the profile is inactive, they come from the modality:

| Modality | Slots |
| --- | --- |
| `single` | 1 required slot |
| `doubles`, none or unknown | 2 required slots |
| `teams` | up to 50 optional slots, one per team member |

Without a profile, each slot carries the tournament's gender and category and has no age limits. The checks run in this order:

1. A filled slot outside the rules returns `400 registrations.invalid_slot`.
2. An empty required slot returns `400 registrations.required_slot_missing`.
3. Then each slot, in slot order:
   - **Gender:** must be equal (`registrations.gender_mismatch`). The `mixed` gender admits any player. A player with the `unspecified` gender passes any gender rule; see [Gender review](#gender-review).
   - **Category:** must be at most the tournament's [category tolerance](#category-tolerance) levels away, also for a profile slot (`registrations.category_out_of_range`).
   - **Age:** whole years today (UTC) must fall within `minAge`..`maxAge` (`registrations.age_out_of_range`).

Missing player data (gender, category or birth date) fails any rule that needs it: a player without any gender still fails a `female` or `male` slot.

### Gender review

A player with the `unspecified` gender may register in a tournament (or a profile slot) without gender or with `mixed`, like any player. In a `female` or `male` slot the registration is accepted but held for the organizer:

- it is created as `pending` (the store may still make it `waitlisted` when the places are taken), never `confirmed`, from the backoffice and from the public registration;
- `requiresGenderReview` is `true` on the registration;
- the organizer confirms it like any pending registration, and confirming clears the flag. Other status changes keep it.

### DrawParticipant

The draw participants are the confirmed registrations in creation order, in the shape of the draw request participants (`TournamentDrawRequestBody.participants`):

```json
{ "id": "<registration id>", "displayName": "Ana Gil / Bea Paz", "members": ["Ana Gil", "Bea Paz"], "seedRank": 1, "separationKey": "Norte", "registrationId": "<registration id>" }
```

`seedRank` is the registration's seed rank (see [Seeds](#seeds)), `null` when unseeded.

`registrationId` is the registration's id. Sent back in the draw request, it is stored with the draw participant, so the [match schedule](admin-schedule.md) reads the participant's [availability](#availability) from the registration. Draws saved without it schedule without availability.

`members` are the player names in slot order. `displayName` is the team's name for a [team registration](#team-registrations), otherwise the members joined with ` / `. `separationKey` is the club that all members share, otherwise the first member's club. Both cases resolve to the first member's club, which is `null` when that member has no club.
