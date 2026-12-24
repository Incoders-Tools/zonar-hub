# ZhTournamentPickerComponent (`zh-tournament-picker`)

## Purpose

Backoffice tournament search picker (S10 of `odd/tasks/registration-and-admin-polish.md`). An organization may have many tournaments; instead of a long select, the organizer types part of the name, narrows by status and picks from a rich list. It is the primary context selector of the registrations workspace and is meant for any admin page that works on one tournament (draw planner, results).

## Inputs

| Input | Type | Default | Notes |
| --- | --- | --- | --- |
| `tournaments` | `Tournament[]` | required | Already scoped by the page (e.g. to the active organization). |
| `value` | `string \| null` | `null` | Id of the chosen tournament; its name shows in the field and a check marks it in the list. |
| `sports` | `Sport[]` | `[]` | Sports catalog for the icon (`app-sport-icon`); unknown sport → trophy icon. |
| `registrationCounts` | `Record<string, number>` | `{}` | Registrations per tournament id, shown only when known ("12 inscripciones", singular for 1). |
| `loading` | `boolean` | `false` | Disables the field and shows a spinner while the tournaments load. |
| `labelKey` | `string` | `tournamentPicker.label` | Translation key of the visible label. |
| `today` | `string` | UTC today | `YYYY-MM-DD` the statuses are read against (tests pass a fixed day). |
| `inputId` | `string` | generated | Id of the field; the listbox, options and live region derive from it. |

## Outputs

| Output | Payload | When |
| --- | --- | --- |
| `selected` | tournament id | An option is chosen with Enter or the pointer and differs from `value`. |

The picker is presentational: the page stores the selection and decides what to remember (`AdminTournamentSelectionService`).

## Behaviour

- **Search**: typing filters by name after `TOURNAMENT_PICKER_DEBOUNCE_MS` (200 ms); every word must appear, accent-insensitive ("cordoba" finds "Córdoba").
- **Status chips**: Todas, Abiertas, En curso, Próximas, Finalizadas, each with its count over the current search. Status (`tournamentPickerStatus`): finished after the last day, in progress between the dates, open while public sign-ups are accepted before it starts (`registrationWindowStatus`), else upcoming.
- **Order**: most recent first (latest start date, then name).
- **Options**: sport icon, name, dates (`formatDate`), sport name, registration count when known, status badge (`app-status-badge`), check on the chosen one.
- **Focus**: focusing the field opens the list and selects the chosen name, so typing replaces it. Leaving the picker (focus outside the field, chips and list) closes it and restores the chosen name.

## States

Closed with the chosen name or the placeholder; open with results; open with no match (`data-state="no-match"`); loading (disabled field and spinner). The page shows its own empty state when there are no tournaments at all.

## Accessibility

WAI-ARIA combobox with a listbox popup, like the public player search: `role="combobox"`, `aria-expanded`, `aria-controls`, `aria-activedescendant`; ArrowDown/ArrowUp (wrap), Home, End, Enter, Escape. Options take the pointer press without moving the focus (`mousedown` prevented). Chips are toggle buttons (`aria-pressed`) in a labelled group. A polite `role="status"` region announces the number of results.

## i18n

Keys under `tournamentPicker.*` (label, placeholders, `filter.*`, `status.*`, `registrations.one|other` and `results.none|one|other` with `{count}`, `noMatch`, `current`) in es, en and pt.

## Theming

`--zh-*` tokens only: control tokens for the field, popover tokens for the panel, `--zh-surface-hover` / `--zh-surface-selected` for the active and chosen option. The panel floats with `--zh-z-popover`; inside a dialog, prefer a CDK overlay version.

## Reuse guidance

Pass the tournaments the page may work on and bind `value` / `selected`. Keep business rules (which tournaments, what to remember) in the page. Pure helpers live in `tournament-picker.model.ts` (`tournamentPickerStatus`, `matchesTournamentQuery`, `compareTournamentsByRecency`).

## Tests

`zh-tournament-picker.component.spec.ts`: statuses, labelled closed combobox, list order with icon, dates, status and counts, debounced accent-insensitive filter, status chips with counts, keyboard (arrows, Home, End, Enter, Escape), pointer choice, chosen value shown and not emitted again, restore on focus out, loading.
