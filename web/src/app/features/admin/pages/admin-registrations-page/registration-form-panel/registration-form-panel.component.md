# RegistrationFormPanelComponent

## Purpose

Inline panel of the admin registrations page that creates a registration for the selected tournament from players of its organization (S3, S4). There is no edit mode: a stored registration only changes status or payment from the list.

## Business context

- The slots are the client mirror of D3: the tournament's active eligibility profile, else its own modality, gender and category (L8). An inactive profile is ignored. The `mixed` gender admits any player.
- The API checks the same rules again and decides the final status: `pending` becomes `waitlisted` when the places are taken; `confirmed` needs a free place (`registrations.errors.capacity_reached` otherwise).
- A player may hold one active registration (`pending`, `confirmed`, `waitlisted`) per tournament (D1).

## Teams tournaments (teams S1, S3, S4)

A tournament whose modality is teams (`registrationUnitOf` = `team`) registers one team instead of players in slots;
the eligibility slots and their rules are not read.

- Search (`#registration-team-search`, at least 2 characters, debounced): `RegistrationFacadeService.searchTeams(sportId,
  term)` over `GET .../teams?sportId=&search=` (the API leaves rejected teams out). Loading, empty
  (`data-state="team-no-results"`) and error (`data-state="team-search-error"`) states.
- Each result shows the name, member count and the pending badge; a team the API would refuse is disabled with its
  reason (`registrations.team.state.*`, `data-state` on the option), checked in the API order:
  `alreadyRegistered` (it holds a pending, confirmed or waitlisted registration of the tournament,
  `team_already_registered`), `inactive`, `sizeOutOfRange` (member count outside `teamMinMembers`–`teamMaxMembers`,
  `team_size_out_of_range`), `memberAlreadyRegistered` (a member is a participant of another active registration,
  `member_already_registered`).
- Hints: the size range of the tournament (`registrations.team.sizeHint.range|min|max`, none without bounds) and the
  one-team-per-tournament membership rule (S3). A pending team explains that confirming the registration approves it.
- The chosen team shows as a selected row with "Cambiar equipo". The create body is `participants: []` plus `teamId`;
  other tournaments never send `teamId`. Every contract refusal has a `registrations.errors.*` translation.

## Tournament details

The details card lists the tournament, its complex ("Complexes" with every name when it is held in several), dates, category, gender, modality and the maximum (labelled by modality: players, pairs or teams). The names come from `TournamentService`, which resolves them from the catalogs (`TournamentDisplayNamesService`; the API returns ids only). A detail the tournament does not set shows `registrations.form.notDefined` instead of an empty value. Rows carry `data-field="tournament-*"`.

## Data flow

```
tournament input
  -> ApiTournamentAdminRepository.getEligibilityProfileId + ApiCategoryRepository.getAll + ApiGenderRepository.getAll
  -> ApiEligibilityProfileRepository.getById (when a profile is assigned)
  -> EligibilityValidationService.resolveSlots(profile, tournament rules)
  -> one ParticipantSearchComponent per slot
  -> EligibilityValidationService.validateAllParticipants(..., { tournament, genders })
  -> RegistrationFacadeService.create(body)
```

## Inputs

| Input | Type | Default | Description |
| --- | --- | --- | --- |
| `tournament` | `Tournament` | required | Tournament of the registration. |
| `capacity` | `RegistrationCapacity \| null` | `null` | Places of the tournament; a full tournament refuses the `confirmed` status. |
| `registrations` | `TournamentRegistration[]` | `[]` | Players of active registrations appear as unavailable in every slot. |
| `saving` | `boolean` | `false` | Create in progress (facade). |

## Outputs

| Output | Type | Description |
| --- | --- | --- |
| `saved` | `void` | The API created the registration. |
| `cancelled` | `void` | The user closed the panel. |

## Form

| Control | Rules |
| --- | --- |
| `status` | `pending` (default) or `confirmed`; `confirmed` with a full tournament shows `registrations.capacity.fullExplanation` and keeps save disabled. |
| `contactEmail` | Optional, `Validators.email`. |
| `notes` | Optional, at most 2000 characters. |
| `publicNameConsent` | Shows the pair's names on the public confirmed list (D4); a `zh-switch` with its hint, off by default. |
| `availability` | Optional (registration-and-admin-polish S5): the shared `zh-availability-editor` on the tournament dates; null when not given. Its validator mirrors the API rules, so an invalid window keeps save disabled; the API refusal `registrations.invalid_availability` is translated. Admin edit of a stored registration is not offered: the API has no admin update endpoint. |

Save (`app-async-button`) needs: valid fields, every required slot filled, no slot outside the rules, every player eligible, a free place for `confirmed`, the rules loaded and no running save. While disabled, `registrations.form.saveDisabledHint` explains why.

## States

- Loading the tournament rules (status region).
- Rules error: the translated key with `data-state="rules-error"`; no slots, save disabled.
- Per-slot eligibility errors (`validation.eligibility.*`) under the slot; structure errors after a save attempt.
- Refused create: the facade shows the translated API error and the panel stays open.

## Dependencies

`RegistrationStrategyService` (sport config), `EligibilityValidationService`, `ApiTournamentAdminRepository`, `ApiEligibilityProfileRepository`, `ApiCategoryRepository`, `ApiGenderRepository`, `RegistrationFacadeService` (from the page), `FormShellComponent`, `AsyncButtonComponent`, `CollapsibleSectionComponent`, `ParticipantSearchComponent`, `FormatDatePipe`.

## Accessibility notes

The status choice is a `fieldset` with a `legend`; inputs have labels; the capacity and rules errors use `role="alert"`; the loading line is a `status` region.

## i18n notes

Keys under `registrations.form.*`, `registrations.capacity.*`, `registrations.errors.*` and `validation.eligibility.*`, in es, en and pt.

## Theming notes

Only semantic `--zh-*` tokens in the SCSS.

## Tests

`registration-form-panel.component.spec.ts`: teams tournament (team search instead of slots, size hints, disabled states
with reasons, empty and failed searches, create with `teamId`, change team; a pairs create sends no `teamId`); tournament details (complex, several complexes, category, gender, modality, max label by modality, "not set"), tournament slots without a profile, active and inactive profiles, rules error, save disabled until every slot holds an eligible player, gender mismatch, `mixed` gender, unavailable players, confirmed refused while full, create body in slot order, refused create keeps the panel open, invalid email, cancel; availability editor on the tournament days (not given by default), availability sent with the create, invalid window keeps save disabled.

## Reuse guidance

Eligibility rules live in `EligibilityValidationService`; do not re-implement them here. The public wizard (F3) uses the same service.
