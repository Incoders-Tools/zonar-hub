# TeamFormPanelComponent

## Purpose
Create/edit form for a team in the teams admin page (teams S1, S3): name, sport, category, logo, members (with their
order), captain, notes and active status, saved through the Teams contract (`odd/tasks/teams.md`).

## Inputs
| Input | Type | Default | Use |
|---|---|---|---|
| `team` | `Team \| null` | `null` | Team being edited; `null` creates one. |
| `saving` | `boolean` | `false` | Submit in progress (spinner, submit disabled). |
| `sports` | `Sport[]` | `[]` | Sports enabled for the organization; only active ones are offered. |
| `categories` | `Category[]` | `[]` | Categories; only active ones are offered. |

## Outputs
| Output | Payload | When |
|---|---|---|
| `saved` | `void` | The facade saved the team. |
| `cancelled` | `void` | Cancel was clicked. |

## Dependencies
`TeamFacadeService` (player search, sport names, `save`), `FormShellComponent`, `ZhSelectComponent`,
`FieldHintComponent`, `ChildCollectionGridComponent` (member selection and order), `ActiveToggleComponent`,
`AsyncButtonComponent`, `ZhFormActionsComponent`, `TranslatePipe`, `TranslatePluralPipe`.

## Layout (S13)
- Two-column grid like the players form (`team-form__grid`): name and sport, category and logo URL, captain and active
  status. Members and notes span both columns (`team-form__full`). Below 34rem of form width (container query) the
  grid becomes one column.
- Sport, category and captain are `zh-select`; text fields use the shared `form-control` mixins.

## Variants and states
- **Sport**: the sports enabled for the organization (`teams.sport_not_enabled` otherwise); an edited team whose sport
  is no longer enabled still shows it, and the API decides on save.
- **Members**: the search asks the organization players API (`ApiPlayerRepository.search`, active players, rejected
  ones left out) after two characters, 250 ms after the last keystroke; stale answers are ignored. The grid lists the
  members first, then the players found. A pill counts the members (`admin.teams.form.selectedCount`). Empty search
  (`admin.teams.form.playerSearchEmpty`), failed search (`admin.teams.form.playerSearchError`, `role="alert"`) and the
  hint before typing use the shared `app-field-hint`. A second hint states S3: a player may be in several teams, never
  in two teams registered in the same tournament.
- **Captain**: shown once there is a member; it lists only the members. Removing the captain from the members clears
  the captain.
- **Validation**: name and sport are required; errors show after the field is touched (`role="alert"`). Submit stays
  disabled until the form is valid and, when editing, changed.
- **Contract errors**: the facade returns the refusal key; the form shows it under its field (`name_required` and
  `name_taken` under the name, `sport_not_enabled` under the sport, `invalid_member` under the members,
  `invalid_captain` under the captain) or above the actions for any other key. The next change clears it.
- **Saving/success/error**: `saving` input and the facade's translated toasts.

## Request
`TeamWrite`: `{ name, sportId, categoryId, logoUrl, notes, memberPlayerIds (in member order), captainPlayerId, isActive }`
(blank optional fields as `null`); the repository sends `isActive` on the update only.

## Accessibility
Every control has a visible label (`for`/`inputId`); the member search label points to the search input; the member
count is `role="status"`; required and contract errors use `role="alert"`.

## i18n
`admin.teams.form.*`, `teams.errors.*` (es, en, pt), `common.required`, `common.cancel`, `common.create`,
`common.update`.

## Theming
Semantic tokens and shared mixins only.

## Reuse guidance
Follow the players form grid (`player-form__grid`) for other two-column admin forms; use `app-field-hint` for every
helper text under a field.
