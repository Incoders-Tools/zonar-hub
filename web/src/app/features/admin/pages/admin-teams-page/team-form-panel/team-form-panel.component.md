# TeamFormPanelComponent

## Purpose
Create/edit form for a team in the teams admin page: name, sport, category, logo, members (with their order), captain,
notes and active status.

## Inputs
| Input | Type | Default | Use |
|---|---|---|---|
| `team` | `Team \| null` | `null` | Team being edited; `null` creates one. |
| `saving` | `boolean` | `false` | Submit in progress (spinner, submit disabled). |
| `sports` | `Sport[]` | `[]` | Sports; only active ones are offered. |
| `categories` | `Category[]` | `[]` | Categories; only active ones are offered. |

## Outputs
| Output | Payload | When |
|---|---|---|
| `saved` | `void` | The facade saved the team. |
| `cancelled` | `void` | Cancel was clicked. |

## Dependencies
`TeamFacadeService` (active players, names, `save`), `FormShellComponent`, `ZhSelectComponent`, `FieldHintComponent`,
`ChildCollectionGridComponent` (member selection and order), `ActiveToggleComponent`, `AsyncButtonComponent`,
`ZhFormActionsComponent`, `TranslatePipe`, `TranslatePluralPipe`.

## Layout (S13)
- Two-column grid like the players form (`team-form__grid`): name and sport, category and logo URL, captain and active
  status. Members and notes span both columns (`team-form__full`). Below 34rem of form width (container query) the
  grid becomes one column.
- Sport, category and captain are `zh-select`; text fields use the shared `form-control` mixins.

## Variants and states
- **Members**: the search lists active players after two characters (or the selected ones); a pill counts the
  selection with singular/plural (`admin.teams.form.selectedCount`). Without results the shared `app-field-hint`
  explains the search (`admin.teams.form.playerSearchHint`).
- **Captain**: shown once a member is selected; it lists only the selected members (hint
  `admin.teams.form.captainHint`). Removing the captain from the members clears the captain.
- **Validation**: name and sport are required; errors show after the field is touched (`role="alert"`). Submit stays
  disabled until the form is valid and, when editing, changed (the active toggle counts as a change).
- **Saving/success/error**: `saving` input and the facade's toasts.

## Accessibility
Every control has a visible label (`for`/`inputId`); the member search label points to the search input; the selection
count is `role="status"`; required errors use `role="alert"`.

## i18n
`admin.teams.form.*` (es, en, pt), `common.required`, `common.cancel`, `common.create`, `common.update`.

## Theming
Semantic tokens and shared mixins only.

## Reuse guidance
Follow the players form grid (`player-form__grid`) for other two-column admin forms; use `app-field-hint` for every
helper text under a field.
