# Public registrations API

Anonymous registration of a pair on the public tournament page, verified by an emailed code (S2, S4; D2, D3, D4 of `zonar-hub/odd/tasks/registrations.md`).
The player search, the players pending approval and the tournament's category tolerance come from S2 and S4 of `zonar-hub/odd/tasks/registration-experience.md` (migration `AddCategoryToleranceAndPlayerApproval`).
The availability, the registered and masked players of the search and the contact email of a chosen player come from S2, S4 and S5 of `zonar-hub/odd/tasks/registration-and-admin-polish.md` (migration `AddRegistrationAvailability`).
The team search and the team registrations come from S2 to S4 of `zonar-hub/odd/tasks/teams.md` (migration `AddTeams`, see [admin-teams.md](admin-teams.md)).
Code: `ZonarHub.ApiService/Endpoints/Public/MapPublicRegistrationsEndpoints.cs`, `ZonarHub.Application/Features/PublicRegistrations/`. The slot rules are shared with the backoffice (`ZonarHub.Application/Features/TournamentRegistrations/TournamentEligibilitySlots.cs`, see [admin-registrations.md](admin-registrations.md)).

## Endpoints

| Route | Result | Rate limit |
| --- | --- | --- |
| `GET /api/public/tournaments/{slug}/registration` | `200` form data | global |
| `POST /api/public/tournaments/{slug}/registration/code` | `202` `{ expiresInSeconds, resendAfterSeconds }` | `public-registration-code` |
| `POST /api/public/tournaments/{slug}/registration` | `201` `{ reference, status, payment }` | `anonymous-auth` |
| `GET /api/public/tournaments/{slug}/players?q=` | `200` `{ items }` | `public-player-search` |
| `GET /api/public/tournaments/{slug}/teams?q=` | `200` `{ items }` | `public-player-search` |
| `GET /api/public/tournaments/{slug}/confirmed-pairs` | `200` `{ items }` | global |

- No authentication. The group is opened explicitly with `AllowAnonymous`.
- Every route uses the visibility rule of the public tournament page. Unknown, malformed, non-public, inactive and cancelled slugs return `404 public_tournaments.not_found`.
- Errors are RFC 7807 problems: `code` is the stable error code and `detail` its message key (`public_registrations.errors.*`, `players.errors.*`, `registrations.errors.*`).
- No response carries organization ids, full emails, phones, documents or birth dates. Only the [player search](#player-search) returns player ids, of active approved players, so the form can send them back as `playerId` or as the [contact player](#contact-email-from-a-chosen-player), with a masked email.

## Form data

`GET …/registration` returns:

```json
{
  "slug": "open-norte-abc123",
  "state": "open",
  "isOpen": true,
  "opensOn": "2026-11-01",
  "closesOn": "2026-11-15",
  "capacity": { "maxPairs": 16, "placesLeft": 3, "waitlistOnly": false },
  "fee": { "amountPerPair": 20000, "required": true },
  "slots": [{ "slotNumber": 1, "label": null, "required": true, "genderId": "…", "categoryId": "…", "minAge": null, "maxAge": null }],
  "categoryTolerance": 0,
  "consentTextKey": "public_registrations.consent.public_name",
  "availabilityRequested": true,
  "teamMinMembers": null,
  "teamMaxMembers": null
}
```

- **Team size.** `teamMinMembers` and `teamMaxMembers` are the team size of a teams tournament (null when a bound does not restrict, always null for other modalities); see [Teams](#teams).

- **Availability.** `availabilityRequested` is always `true` for now: the form asks when the participants can (or cannot) play and sends it as the submission's [`availability`](#availability). It is reserved to become a per-tournament setting.

- **Window (D2).** `state` is `open`, `notStarted`, `ended` or `closed`. The window runs from `registrationStartDate` to `registrationEndDate`, both days included, with today taken in UTC. A missing date does not restrict its side.
- **Manual close.** While the organizer keeps the registrations closed (`POST /api/admin/tournaments/{id}/registrations/close`, see [admin-registrations.md](admin-registrations.md#manual-close)), `state` is `closed` and `isOpen` is false, whatever the dates. Reopening restores the date window.
- **Capacity.** `placesLeft` counts confirmed and pending registrations. `waitlistOnly` is true when a new registration would be waitlisted. Both `maxPairs` and `placesLeft` are null when the tournament has no limit.
- **Category tolerance.** `categoryTolerance` is the tournament's setting (0 to 3, 0 by default; organizers set it on the tournament, see [admin-registrations.md](admin-registrations.md#category-tolerance)). A player's category may be at most that many levels away from a slot's `categoryId`, including the slots of an eligibility profile.
- **Slots (D3).** The slots come from the tournament's active eligibility profile. Without a profile, or when it is inactive (L8), they come from the modality with the tournament's gender and category. `genderId` and `categoryId` are ids of the anonymous catalogs `/api/catalog/genders` and `/api/catalog/categories`. Null means no rule, and the `mixed` gender admits any player. A participant with the `unspecified` gender passes a `female` or `male` slot too, but the registration is then created `pending` and flagged for the organizer's review (`requiresGenderReview` in the admin API); a participant without gender still fails it. Participants pick their gender from the genders with `appliesToPlayers`. A referenced profile that is not the organization's returns `404 eligibility_profiles.not_found`.
- `200` responses send `Cache-Control: public, max-age=15`.

## Player search

`GET …/players?q=<text>` finds the players the form may pick for a participant:

```json
{ "items": [ { "id": "…", "displayName": "Ana Gil", "clubName": "Norte", "categoryName": "4ª", "genderKey": "female", "alreadyRegistered": false, "maskedEmail": "a•••@club.test" } ] }
```

- Only active, approved players (`status: active`) of the tournament's organization. Players pending approval, rejected or inactive players and players of other organizations are never returned.
- Each item carries only `id`, `displayName`, `clubName` (null without a club), `categoryName` (the category's catalog name, null without one), `genderKey` (`male`, `female`, `unspecified`, or null), `alreadyRegistered` and `maskedEmail`. Never a full email, nor a phone, document or birth date.
- **Already registered.** `alreadyRegistered` is `true` when the player holds a `pending`, `confirmed` or `waitlisted` registration in this tournament; a rejected or cancelled registration, or one in another tournament, does not count. The form shows such a player read-only; a submission that chooses it anyway is still `409 public_registrations.participant_unavailable`.
- **Masked email.** `maskedEmail` is the stored email's first character, `•••` and `@domain` (`ana@club.test` → `a•••@club.test`), or null when the player has no email. The form offers it as a contact option (see [Contact email from a chosen player](#contact-email-from-a-chosen-player)).
- `q` must have at least 3 characters once trimmed, else `400 public_registrations.search_too_short`. It is matched against the first name, the last name and the display name, ignoring case and accents (`gonzalez` finds `González`).
- At most 8 players, ordered by last name, then first name.
- `404 public_tournaments.not_found` while the tournament is not on the public page (checked before `q`).
- `200` responses send `Cache-Control: no-store`.
- The `public-player-search` policy allows `Security:PublicPlayerSearchPermitLimit` requests (default 30) per caller every `Security:WindowSeconds` (default 60). Beyond that the response is `429` without a body.
- The accent-insensitive match runs in the API over the organization's active, approved players (portable SQL has no accent folding), reading only their names, club, gender and category.

## Email code

`POST …/registration/code` with `{ contactEmail }` sends a 6-digit code to that address. With `{ playerId }` it sends it to that player's stored email instead (see [Contact email from a chosen player](#contact-email-from-a-chosen-player)).

- The code is valid for 15 minutes, and only for this tournament and address. It is not the sign-up verification code and does not use its cache key.
- Only a salted SHA-256 hash is cached, under `public-registration-code:{tournamentId}:{email}`.
- A code registers at most once: submissions for the same address and tournament run one at a time, so a double-clicked or retried submit gets `400 public_registrations.invalid_code` once the first one has used the code. Codes and this lock live in the API process, so they are not shared across replicas.
- A new code replaces the previous one. A new request for the same address and tournament within 60 seconds returns `429 public_registrations.code_cooldown` and sends nothing.
- `400 registrations.contact_email_required` or `registrations.invalid_contact_email`. `409 public_registrations.closed` outside the window or while the organizer keeps the registrations closed.
- The email uses the template `public_registrations.verification_code` (variables `code`, `expires_minutes`, `tournament_name`). Without a stored template it falls back to a built-in Spanish message.
- The `public-registration-code` policy allows `Security:PublicRegistrationCodePermitLimit` requests (default 10) per caller every `Security:WindowSeconds` (default 60). Beyond that the response is `429` without a body.

## Teams

A tournament of the `teams` modality registers a team instead of participants (S2 of teams: a delegate searches or creates the team).

### Team search

`GET …/teams?q=<text>` finds the teams the delegate may register:

```json
{ "items": [ { "id": "…", "name": "Los Halcones", "memberCount": 7, "alreadyRegistered": false } ] }
```

- Only active, approved teams (`status: active`) of the tournament's organization and sport. Teams pending approval, rejected or inactive teams and teams of other sports or organizations are never returned.
- Each item carries only `id`, `name`, `memberCount` and `alreadyRegistered` (the team holds a `pending`, `confirmed` or `waitlisted` registration in this tournament). Never its members, captain, notes or organization.
- `q` and the limits are those of the [player search](#player-search): at least 3 characters once trimmed (`400 public_registrations.search_too_short`), matched against the name ignoring case and accents, at most 8 teams ordered by name, `404 public_tournaments.not_found` first, `Cache-Control: no-store`, and the same `public-player-search` rate limit.

### Submit a team

The submission carries `team` instead of `participants` (which is then ignored):

```json
{ "contactEmail": "delegado@club.test", "code": "123456", "team": { "teamId": "…" }, "publicNameConsent": true }
```

```json
{ "contactEmail": "delegado@club.test", "code": "123456", "team": { "name": "Los Cóndores", "members": [ { "playerId": "…" }, { "firstName": "Bea", "lastName": "Paz", "email": "bea@club.test" } ] } }
```

- A teams tournament without `team` is `400 registrations.team_required`; any other tournament with `team` is `400 registrations.team_not_allowed`.
- **Chosen team.** `team.teamId` must be an active, approved team of the organization and the tournament's sport, else `404 registrations.team_not_found`. Its members, in the team's order, are registered as stored (a member may still be pending approval; a rejected or inactive one is `409 public_registrations.participant_unavailable`).
- **New team.** `team.name` and `team.members` create a team with `status: pending_approval` and the members in the given order (`slotNumber` is ignored). Each member is a [chosen player](#submit) (`playerId`) or a typed participant, which becomes a player pending approval exactly as in a pair registration. `400 teams.name_required`, `teams.name_too_long` or `teams.too_many_members` (over 50), and `409 teams.name_taken` when the organization already has a team of the sport with that name (any case). The organizer approves or rejects the team in the backoffice; confirming the registration approves it and its pending members.
- The member count must be within `teamMinMembers`..`teamMaxMembers`, else `400 registrations.team_size_out_of_range`.
- `409 registrations.team_already_registered` when the chosen team already has a `pending`, `confirmed` or `waitlisted` registration in the tournament. `409 registrations.member_already_registered` when a member of the chosen team, or a member chosen by `playerId`, is in another active registration of the tournament (S3: never two teams of one tournament); a typed member that matches such a player keeps the single `participant_unavailable` (L9).
- **Contact.** `contactPlayerId` may be any member (of the chosen team, or chosen by `playerId`) whose stored email received the code; see [Contact email from a chosen player](#contact-email-from-a-chosen-player).
- These checks run with the input checks, before the code is consumed, so a refused submission writes nothing and the code stays usable. After the code is consumed, the new players are written, then the new team, then the registration with its team.

## Contact email from a chosen player

The players chosen on the form may already have an email in the backoffice. The form lists them as contact options by name and [masked email](#player-search), and the visitor may still type a new address instead.

- **Code.** `POST …/registration/code` with `{ "playerId": "…" }` sends the code to that player's stored email. The player must be an active, approved player of the tournament's organization with an email; otherwise (unknown id, another organization, inactive, pending approval, rejected, no email) the response is `409 public_registrations.contact_player_unavailable` (detail `public_registrations.errors.contact_player_unavailable`) and nothing is sent. `playerId` takes precedence over `contactEmail` when both are sent. The response, the window check, the cooldown and the lifetime are those of an email code: the code is bound to the stored email exactly as an email code is bound to its address.
- **Submit.** Send `contactPlayerId` (instead of `contactEmail`, and taking precedence over it) with the same player. It must be the `playerId` of one of the submission's participants, else `409 public_registrations.contact_player_unavailable`; the player is checked again as above. The code must be the one sent to that player's stored email (a code of another address is `400 public_registrations.invalid_code`), and that email becomes the registration's `contactEmail`.
- The stored email never appears in a response; the organizer sees it in the backoffice.

## Submit

`POST …/registration` with:

```json
{
  "contactEmail": "contact@club.test",
  "code": "123456",
  "participants": [
    { "slotNumber": 1, "playerId": "…" },
    { "slotNumber": 2, "firstName": "Ana", "lastName": "Gil", "email": "ana@club.test", "phone": null, "documentId": "30111222", "birthDate": "1990-05-01", "genderId": "…", "categoryId": "…", "club": "Norte" }
  ],
  "publicNameConsent": true,
  "availability": { "kind": "available", "windows": [ { "date": "2026-11-20", "start": "18:00", "end": "21:00" } ] }
}
```

`contactPlayerId` may replace `contactEmail` (see [Contact email from a chosen player](#contact-email-from-a-chosen-player)). `availability` is optional.

It returns `201` with `{ "reference": "…", "status": "pending", "payment": { "status": "pending", "amount": 20000 } }`.

- **Chosen players.** A participant with `playerId` is a player picked from the [player search](#player-search). Its typed fields are ignored and not validated. It must be an active, approved player of the tournament's organization; any other id (unknown, of another organization, inactive, pending approval or rejected) is `409 public_registrations.participant_unavailable`. The same `playerId` in two slots is `400 registrations.duplicate_player`.
- **Typed players.** Any other participant becomes the organization's player with that email (any case), else with that document, else a new player. An existing player is reused as stored and is never written from the public form, not even its empty fields (L9); it may still be pending approval, but a rejected one is `409 public_registrations.participant_unavailable`. The eligibility rules read the stored data, not the typed data.
- **Players pending approval.** A new player is created with `status: pending_approval` and `pendingSince` set to the submission time, carrying the typed data. The organizer approves or rejects it in the backoffice (see [admin-registrations.md](admin-registrations.md#players-pending-approval)); confirming the registration approves it too. It never appears in the player search until it is approved.
- **Existing players stay private (L9).** When a participant matches a stored player and that player cannot join, the response is always `409 public_registrations.participant_unavailable` (detail `public_registrations.errors.participant_unavailable`, shown to the player as "one of the participants cannot register; contact the organizer"). The cause is never given: the email and the document belong to two players, the player was deactivated or rejected, a chosen `playerId` is not an active approved player of the organization, one player fills two slots, the player is in another active registration of the tournament, or the stored data fails a slot's gender, category or age rule (missing data fails the rule that needs it, L8). The player lookups and the tournament's registrations are read on every submission, matched or not. Errors about a new participant's typed data stay specific.
- **Status (S4, D2).** The registration is `pending`. It is `waitlisted` when confirmed plus pending registrations already reach `maxPairs`. The organizer confirms or rejects it in the backoffice.
- **Payment.** `payment.status` is `pending` with the fee as `amount` when the fee is positive, else `notRequired` with a null `amount`. Online payment fields will be added to `payment` without changing these.
- **Reference.** The registration's id, to quote to the organizer.
- <a id="availability"></a>**Availability (S5).** `availability` is `{ kind, windows }` or null: `kind` is `available` (the participants can play in the windows) or `unavailable` (they cannot); each window is `{ date: "YYYY-MM-DD", start: "HH:mm", end: "HH:mm" }` (24 h). The windows must fall inside the tournament's start and end dates, start before they end (so none crosses midnight), be at most 20, and not overlap on one date (touching ends are allowed). Anything else, an unknown kind or a malformed date or time, is `400 public_registrations.invalid_availability` (detail `public_registrations.errors.invalid_availability`). It is stored on the registration (windows ordered by date and start) and shown to the organizer (see [admin-registrations.md](admin-registrations.md#availability)).
- **Order of checks.** Nothing is written on an error, and the code stays usable:
  1. `409 public_registrations.closed` outside the window or while the organizer keeps the registrations closed. `404 eligibility_profiles.not_found` when the referenced profile is not the organization's.
  2. Input: `409 public_registrations.contact_player_unavailable` for a `contactPlayerId` that is not a chosen participant or not a usable contact, `400 registrations.contact_email_required`, `invalid_contact_email`, `participants_required`, `players.*` for typed participants (names, email, lengths, `birth_date_in_future`, `unknown_gender`, `gender_not_allowed` for a gender that does not apply to players, `unknown_category`), and `registrations.duplicate_player` when an email or document repeats, then `400 public_registrations.invalid_availability`.
  3. `400 public_registrations.invalid_code`: missing, wrong, expired, already used, or the code of another address or tournament. Five wrong attempts remove the code.
  4. Slots: `400 registrations.invalid_slot` (unknown or repeated slot), `registrations.duplicate_player` (one `playerId` twice) and `required_slot_missing`.
  5. D3 eligibility of the new participants' typed data, with the tournament's `categoryTolerance`: `400 registrations.gender_mismatch`, `category_out_of_range`, `age_out_of_range`. Missing data fails the rule that needs it (L8).
  6. Chosen and matched players: `409 public_registrations.participant_unavailable`, for every cause listed under **Existing players stay private**.
- After the checks, the code is consumed, then the players and the registration are written.

## Confirmed pairs

`GET …/confirmed-pairs` returns the confirmed registrations in registration order:

```json
{ "items": [
  { "position": 1, "displayName": "Ana Gil / Bea Paz", "members": ["Ana Gil", "Bea Paz"], "labelKey": null, "teamName": null },
  { "position": 2, "displayName": null, "members": [], "labelKey": "public_registrations.confirmed_pairs.anonymous", "teamName": "Los Halcones" }
] }
```

- Names appear only for registrations with `publicNameConsent`. The others carry only the translatable `labelKey`.
- `teamName` is the registered team's name for a team registration, with or without consent: the team name is public, as
  in the team search. It is `null` for a registration of players. Member names still follow the consent rule above.
- `200` responses send `Cache-Control: public, max-age=60`.
