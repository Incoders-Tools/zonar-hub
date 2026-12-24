# ConfirmedPairsPageComponent

## Purpose

Displays the confirmed pairs of a public tournament (S4: only confirmed registrations are listed), with the public aesthetic of the tournament pages (results polish S1).

## Business context

- Route: `/tournaments/:slug/confirmed-pairs`. The tournament is resolved by its public slug through `PublicTournamentService`; the back link uses `publicTournamentPath`.
- Pairs come from the anonymous `GET /api/public/tournaments/{slug}/confirmed-pairs` (`ApiPublicRegistrationRepository.getConfirmedPairs`), in registration order.
- Names appear only for registrations that gave public name consent (D4). The others carry only a `labelKey`, shown translated (`public_registrations.confirmed_pairs.anonymous`) with a hidden-eye icon; an unknown key falls back to that label so no raw key reaches the page. When at least one pair is anonymous a note explains why.
- The count compares the confirmed pairs with the tournament's `maxPairs` when it has one. The public API sends no seeds for confirmed pairs, so none are shown.
- Read-only public view; no ids, emails or phones are received.
- Teams tournament (`odd/tasks/teams.md`, S1; `isPublicTeamTournament`): the page reads "Equipos confirmados" with the team count, "Cupo de {max} equipos", "Equipos en orden de inscripción", the teams empty state and privacy note, and an anonymous row reads "Equipo confirmado" (the API label names a pair). The public payload (`position`, `displayName`, `members`, `labelKey`) carries no team name, so a consented team row lists its member names; the route stays `/confirmed-pairs`.

## Layout

- **Hero**: `app-public-court-backdrop` (floodlit court), back link pill to the tournament, sport icon and `app-public-status-chip`, the tournament name as the large title with "Parejas confirmadas" as its second line (one `h1`).
- **Tally** (glass panel in the hero): the pair count ("{count} parejas confirmadas", singular for one) and, with a limit, the places ("Cupo de {max} parejas") and the capacity strip: one segment per place lit in the ball colour for each confirmed pair (a continuous bar above 64 places). The strip fills once on load.
- **Roster**: one card-surface sheet with an ordered list, pairs split by hairlines, in as many columns of at least 19rem as fit (one on phones). Each row shows the registration position and the member names stacked.
- **Empty**: a quiet panel with the message, a hint that pairs appear once the organizer confirms them, and a link back to the tournament.

## Inputs / Outputs

Routed page. Reads `slug` from route params.

## Dependencies

- `PublicTournamentService` — tournament name, sport, status and `maxPairs`
- `ApiPublicRegistrationRepository` — confirmed pairs (public request, no credentials)
- `PublicCourtBackdropComponent`, `PublicStatusChipComponent`, `SportIconComponent`
- `LoadingStateComponent`, `ErrorStateComponent`, `MatIcon`

## States

| State | Description |
|-------|-------------|
| Loading | Shared loading state while both requests run |
| Empty | Hero with a zero count, then the empty panel with the link back to the tournament |
| Loaded | Hero with count and capacity, then the roster in registration order |
| Not found | The tournament is not public (404); link to the tournament list |
| Error | Shared error state with a retry that reloads both requests |

## Accessibility

- The pairs are an ordered list (`ol`) labelled by a visible heading ("Parejas en orden de inscripción"); the position numbers, icons and the capacity strip are decorative (`aria-hidden`), and the count and places are plain text.
- Not-found uses `role="status"`; the shared error state brings its own role.
- The hero keeps the white ink of the public tokens on the darkened theme colour (AA); links on the hero use a white focus ring, the rest the theme focus ring.
- `prefers-reduced-motion: reduce` turns off the strip fill and the court line drawing.

## i18n keys

- `confirmedPairs.title`, `confirmedPairs.empty`, `confirmedPairs.emptyHint`, `confirmedPairs.listLabel`, `confirmedPairs.count.one`, `confirmedPairs.count.other`, `confirmedPairs.capacity`, `confirmedPairs.privacyNote`, `confirmedPairs.loading`, `confirmedPairs.errorTitle`
- `confirmedPairs.teams.*` (`title`, `count.one|other`, `capacity`, `empty`, `emptyHint`, `listLabel`, `privacyNote`, `anonymous`) for a teams tournament
- `public_registrations.confirmed_pairs.anonymous`, `publicTournaments.detail.notFound.*`, `registration.public.backToTournament`, `tournaments.backToList`

## Theming

Hero colours come from the `--zh-public-*` tokens (derived from each theme's hero gradient); the roster and empty panel use the theme surfaces and text tokens. No literal colours.

## Test expectations

- Loading state while requests run; both requests carry the public-request marker
- Hero: tournament name, page name, back link, backdrop and status chip
- Consented names and the translated anonymised label, including an unknown label key; the privacy note only with anonymous pairs
- Count (singular and plural) and capacity strip against `maxPairs`; no strip without a limit
- Empty with the link back, not-found (with link to the list) and error with retry
- Teams tournament: teams wording for title, count, capacity, list label, privacy note, empty state and the anonymous row; member names listed
