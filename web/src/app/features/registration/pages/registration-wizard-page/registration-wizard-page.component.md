# RegistrationWizardPageComponent

## Purpose

Anonymous registration of a pair (or of the modality's participants) on a public tournament, verified by an emailed code (S2, S4; D2, D3, D4 of `odd/tasks/registrations.md`). Redesigned in `odd/tasks/registration-experience.md` (S1, S2, S3, S5): circuit player search per slot, manual entry for new players, validation that waits for the visitor, and the public tournament style. Extended in `odd/tasks/registration-and-admin-polish.md` (S2, S3, S4, S5): registered players read-only in the search, contact email from a chosen player, the availability step, and the organizer contact for a disputed registration.

## Business context

- Route: `/tournaments/:slug/register`, reached from the register call to action of the public tournament page. The tournament is addressed only by its share slug; no session or organization is needed.
- Reads only the public API (`docs/api/public-registrations.md` in the API repository) through `WizardFacadeService`: the tournament (`PublicTournamentService.getBySlug`), the form data (`GET …/registration`), the anonymous catalogs `/api/catalog/genders` and `/api/catalog/categories`, the player search (`GET …/players?q=`), the code (`POST …/registration/code`) and the submission (`POST …/registration`).
- Each slot starts in the circuit search (`PublicPlayerSearchComponent`, label "Buscar jugador del circuito"): active, approved players of the tournament's organization, at least 3 characters, debounced, showing name, club and category. Choosing one shows a compact card with "Cambiar"; the submission sends that slot as `{ slotNumber, playerId }`. A player already chosen in another slot is listed but cannot be picked again; a player the API marks `alreadyRegistered` (pending, confirmed or waitlisted in this tournament) is listed with "Ya inscripto en este torneo" and is read-only too (polish S2).
- "Cargar manualmente" (next to the search, and in the empty result) opens the typed form for a player who is not listed or never played: first and last name, gender, category, birth date, email, phone, document, club, with a note that the organizer reviews new players before adding them. A typed participant that matches no stored player arrives at the API pending approval with this data (S2). "Buscar en el circuito" goes back to the search; the typed data stays in the form but is not sent while the slot is in the search.
- Slot rules come from the API info and are shown per slot (gender, category with the tournament tolerance `categoryTolerance`, age limits). `EligibilityValidationService` mirrors them as a live pre-check with the tournament tolerance (D3, L8: missing data a rule needs fails that rule). For a chosen player only its public data is checked: gender by key and category by name; age rules and unknown data are left to the server. The server decides; its refusals are shown translated.
- Defaults (S1): in the manual form, gender and category start with the slot rule, else the tournament's own value (matched by catalog key). They are applied whenever the slots, catalogs and tournament are all known (an effect over `slotChoices`), only to fields still pristine and empty, so a later change never overwrites a choice. A gender players cannot have (Mixto) is never preselected or offered.
- Choices: only player genders (`appliesToPlayers`: Damas, Caballeros, Sin definir; never Mixto). With a Damas or Caballeros rule, that gender and "Sin definir"; with a category rule, the categories within the tolerance. Up to 4 choices show as large `zh-option-cards` (`variant="subtle"`); more use the shared `zh-select`.
- "Sin definir" in a Damas or Caballeros slot passes the pre-check and shows a neutral notice: the API keeps the registration Pending for the organizer.
- Contact email (S8, polish S4): `zh-option-cards` in slot order with the first one chosen: a chosen circuit player whose search result carries `maskedEmail` ("Usar el email de Juana Pérez" with `j•••@gmail.com` under it), the distinct emails typed for manual participants, and "Usar otro email" with its input. The full email of a stored player never reaches the page (L3): the code goes with `{ playerId }` and the submission carries `contactPlayerId`; a typed address goes as `{ contactEmail }` and `contactEmail`. A code only works for the target it was sent to, so switching cards asks for a new one. A `409 public_registrations.contact_player_unavailable` (the player has no usable email) shows its message, drops that card and moves to "Usar otro email" with the focus in the input.
- Availability (polish S5): an optional step between the participants and the verification, shown unless the registration info sends `availabilityRequested: false` (`RegistrationAvailabilityComponent`, see its `.md`). The visitor says whether the windows are when they can or cannot play, and adds windows on the tournament days. Without windows the button reads "Seguir sin indicar" and the submission sends `availability: null`; with windows it sends `{ kind, windows }` sorted. The windows stay when going back and forth.
- Steps: participants → availability → verification (contact email, code, public name consent, submit) → result. Nothing is written until the submission succeeds; on a refusal the data and the code stay.

## Teams tournament (`odd/tasks/teams.md`, S2)

When the tournament's modality is teams (`isPublicTeamTournament`: the modality key or names say team / equip), the first step is "Equipo" instead of the slot players; the slots of the info are not used. A delegate registers the team:

- Two `zh-option-cards`: "Buscar equipo del circuito" and "Crear equipo nuevo".
- Search: `PublicTeamSearchComponent` (`GET …/teams?q=`, at least 3 characters, at most 8) lists each team with its member count; a team with `alreadyRegistered` shows "Ya inscripto en este torneo" and is read-only. Choosing one shows a compact card with the name, the count and "Cambiar"; the submission carries `team: { teamId }`. "Crear equipo nuevo" also appears in the empty result.
- New team: the team name (required, 100 characters) and the members. Each member comes from the circuit player search (sent as `{ playerId }`, read-only once in the team) or from "Cargar manualmente" (first and last name required; email, document, gender, category, birth date) and "Agregar integrante" (sent with the typed participant fields, `slotNumber` being the member position). Members can be removed. The counter reads "n de min–max integrantes" from the info's `teamMinMembers` / `teamMaxMembers` ("n de max" when both match, "n integrantes (mínimo min)" without a maximum; at least one member). At the maximum the member search is replaced by a note. A note says that the organizer reviews new teams and players. The submission carries `team: { name, members }`.
- "Siguiente" with no team, a missing name, a count out of range or the same player, email or document twice stays on the step and shows the reasons (`WizardFacadeService.validateTeam`, the server decides).
- Contact: the chosen members with a stored email (masked, sent as `contactPlayerId`), the typed member emails, or "Usar otro email". A circuit team lists no members publicly, so it only offers the email input. The facade refuses to submit a contact player who is not a member.
- Submission: `participants` travels empty next to `team`; availability, code and consent are as for pairs. Team refusals (`registrations.team_size_out_of_range`, `member_already_registered`, `team_already_registered`, `team_required`, `teams.name_taken`, `teams.invalid_member`) show under `registration.public.team.errors.*`.
- The hero line-up shows the team name and its member count instead of the slots; the fee reads "Inscripción por equipo"; the result links to "Ver equipos confirmados".
- The team state (`TeamStepState`) lives in the page, so going back from later steps keeps the chosen or new team.
- Result: the reference, the `pending` or `waitlisted` explanation (D2), the fee due or "no fee", and the disputed-registration notice (`RegistrationDisputeNoticeComponent`, polish S3): "¿Te inscribieron sin tu acuerdo?" with the organization's public email and WhatsApp when its public profile has them. There is no online payment yet.

## Layout and design (S3)

- Hero (`RegistrationHeroComponent`, see its `.md`): the floodlit court of the public tournament page, a pill back to the tournament and the tutorial, the tournament name as the title with "Inscripción al torneo" under it, the facts strip (dates, complex, category, gender, fee) and the places or waitlist chip.
- Line-up panel ("Inscribís a"): one row per slot with its number, lit in the ball colour once the slot has a chosen or typed name. It tells at a glance who the registration carries.
- Steps: numbered segments along the bottom of the hero (a real sequence; four with availability, three without), the current one lit; on phones only the current step keeps its label.
- One sheet per step, max 820 px; each slot is a roomy player card with its number badge, requirement chips, and the search, the chosen card or the manual form. Mobile first: one column, full-width buttons; two columns of fields from 600 px.
- Motion: the step sheet slides in when it opens and the chosen card settles in; the result seal pops. All are answers to the visitor's action, CSS only, and disabled with `prefers-reduced-motion: reduce`.
- Shared controls are used as they are (`zh-option-cards`, `zh-select`, `app-date-input`, `app-phone-input`, `app-otp-input`, `app-async-button`); only the wizard's own classes are styled.

## Inputs / Outputs

Routed page. Reads `slug` from the route snapshot.

## Dependencies

- `WizardFacadeService` (component-scoped) — state, pre-check, search, code wait, single submission
- `PublicPlayerSearchComponent` (feature component) — the circuit search combobox
- `PublicTeamSearchComponent` (feature component) — the circuit team search of a teams tournament
- `TeamStepState` (plain class) — the team mode, chosen team, new team name and members, typed member form
- `RegistrationHeroComponent` (feature component) — hero, facts, line-up and steps
- `RegistrationAvailabilityComponent` (feature component) — availability windows of the tournament days
- `RegistrationDisputeNoticeComponent` (feature component) — organizer contact for a disputed registration
- `AsyncButtonComponent`, `OtpInputComponent`, `DateInputComponent`, `PhoneInputComponent`, `ZhOptionCardsComponent`, `ZhSelectComponent`
- `LoadingStateComponent`, `ErrorStateComponent`, `TutorialModalComponent`, `MatIcon`
- `NormalizeNameDirective`, `NormalizeLowercaseDirective`, `TranslatePipe`, `FormatDatePipe`

## States

| State | Description |
|-------|-------------|
| Loading | Shared loading state while tournament, info and catalogs load |
| Error | Shared error state with a retry |
| Not found | Tournament not public (404): message and link back to the tournament page |
| Closed | Window not started or ended, or a `public_registrations.closed` answer meanwhile: reason, window dates, link back |
| Participants | One player card per slot in search, chosen or manual mode |
| Availability | Kind toggle, day chips, presets and custom range, the windows by day; optional |
| Verification | Contact cards (chosen players, typed emails, another email) or input, send/resend code, 6-digit code, consent, submit |
| Result | Seal, status explanation, reference, payment, disputed-registration notice, links to the tournament and its confirmed pairs |

## Validation and action enablement

- Validation waits for the visitor (S5): nothing is flagged on load. A field shows its error once it was changed, or after "Siguiente"; a format error (email) also after leaving the field. A required field the focus only passed through stays quiet, since the page moves the focus into the first name when the manual form opens. Pre-check errors of a slot show once something in it changed, a player was chosen, or after "Siguiente".
- "Siguiente" is always enabled on the participants step: with something left to fix it marks every field, shows each problem (including "Buscá al jugador o cargalo manualmente." for a required slot without player), shows the footer hint as an alert, and moves the focus into the first slot to fix. This replaces the disabled button, which could not explain itself before an attempt.
- A step is complete when every required slot has a chosen player or valid typed data (names 100, phone and document 40, club 120, email 200; an optional slot has both names or none), and the pre-check passes (slot rules, missing data, the same player, email or document twice).
- Send code needs a contact (a chosen player card, or a valid email) and no running wait; after `202` the API wait counts down. A `429 code_cooldown` or a rate-limit `429` shows its message and a 60-second countdown.
- Submit needs the participants complete, the code sent to the current contact, and 6 digits; it is disabled with a spinner while submitting and the facade ignores a second call in flight.
- The consent checkbox is optional; its text is the API `consentTextKey`, translated.

## Errors

Every documented code has a translation (`publicRegistrationErrorKey`): `public_registrations.errors.*` (`invalid_code`, `code_cooldown`, `too_many_requests`, `closed`, `participant_unavailable` with the L9 text, `not_found`, `search_too_short`, `contact_player_unavailable`, `invalid_availability`), `players.errors.*`, `registrations.errors.*`, `eligibility_profiles.errors.not_found`; an undocumented code becomes `common.unexpectedError`. Search errors show inside the search with a retry.

## Accessibility

- Each slot is an `article` named by its heading; requirements are a list; inputs have labels bound by id; required fields are marked and flagged with `aria-invalid` when their error shows.
- The search is a WAI-ARIA combobox (see `public-player-search.component.md`): `aria-expanded`, `aria-controls`, `aria-activedescendant`, arrow keys, Home/End, Enter and Escape, and a polite status with the result count.
- "Cambiar" is named after the player it replaces ("Cambiar a Juana Pérez"). Choosing a player focuses "Cambiar"; "Cambiar" and "Buscar en el circuito" focus the search; "Cargar manualmente" focuses the first name; each step change focuses the new step heading.
- The steps are an ordered list with `aria-current="step"` and a polite "Paso n de N" line.
- Pre-check errors, the footer hint after "Siguiente", code and submission errors use `role="alert"`; the code-sent confirmation, the gender review notice and the result status use `role="status"`.
- The hero is always dark and uses the white public ink tokens; its focus ring is white.

## i18n keys

`registration.public.*` (including `player.*`, `lineup.*`, `steps.*`, `facts.places`, `contactEmailOther*`, `contactEmailPlayer`, `availability.*`, `dispute.*`, `genderReviewNotice`), `registration.step.*`, `registration.title`, `registration.sendCode`, `registration.resendCode`, `registration.enterCode`, `registration.verificationCode`, `registration.submit`, `registration.tutorial.*`, `admin.players.form.*` field labels, `tournaments.dates|complex|category|gender`, `publicTournaments.detail.factsLabel`, `publicTournaments.field.registrationFee`, `public_registrations.*`, `validation.eligibility.*`, `publicTournaments.detail.notFound.*`. Amounts use `Intl.NumberFormat` with the active locale.

## Theming

All colours via `--zh-*` tokens: the hero and the number badges use the public showcase tokens (`--zh-public-hero-*`, `--zh-public-glass*`, `--zh-public-ball*`), the sheet uses the theme surfaces. It follows court-energy, clay-match and night-arena like the tournament page.

## Test expectations

- `registration-wizard-defaults.spec.ts`: the production shape of L2 (seeded ids, two male / seventh slots, tolerance 1, Mixto not for players) preselects Caballeros and 7ª, offers Caballeros and Sin definir only, and keeps a visitor's choice when the defaults run again. It fails on the wizard before results polish dd0c2b7, which matches the reported screenshot.
- `registration-wizard-page.component.spec.ts`: hero, steps and player cards; S5 timing (nothing on load, quiet focus pass, hint and focus after a failed "Siguiente"); search (3 characters, debounce, results, Enter selects, chosen card, `{ slotNumber, playerId }` payload, change, exclusion, empty → manual, error); defaults with cards and with the shared select; contact cards; code; submit; refusals; result with the dispute notice; page states; polish S2 (registered player read-only), S4 (player contact card, `{ playerId }` code, `contactPlayerId`, 409 fallback) and S5 (step order, preset windows submitted, kept on back, skipped → null, step hidden by `availabilityRequested: false`).
- `wizard-facade.service.spec.ts`: pre-check for typed and chosen players with the tournament tolerance, search delegation, payload shape, contact candidates and targets, refused contact players, availability payload; teams S2: modality detection, team size defaults, team pre-check, member contacts, `team: { teamId }` and `team: { name, members }` payloads, refused submissions.
- Teams S2 in `registration-wizard-page.component.spec.ts` ("Equipo" step, team search with a read-only registered team, chosen card and "Cambiar", new team counter and maximum, typed members, contacts from members, payloads, state kept on back) and `team-step.state.spec.ts`.
