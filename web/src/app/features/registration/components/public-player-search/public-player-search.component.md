# PublicPlayerSearchComponent

## Purpose

Circuit player search of the public registration wizard (`odd/tasks/registration-experience.md`, S2): the visitor types a name and picks an active, approved player of the tournament's organization, so the registration carries that stored player instead of typed data.

## Why not the shared participant search

`shared/components/participant-search` serves the backoffice: it reads full `Player` records, checks eligibility and availability against stored registrations, and needs a tournament id and a sport. The public search returns only public data (`PublicPlayerMatch`: id, display name, club, category, gender key, `alreadyRegistered`, `maskedEmail`) for an anonymous visitor, and is addressed by the share slug. The two have different data, rules and privacy, so this one lives in the registration feature.

## Shared behavior

The combobox behavior lives in `PublicSearchCombobox` (`../public-search-combobox/public-search-combobox.ts`), an abstract directive also extended by `PublicTeamSearchComponent` (teams S2). This component supplies its template, its read-only rule (`isUnavailable`), its status messages and its outputs. `PLAYER_SEARCH_DEBOUNCE_MS` equals the shared `PUBLIC_SEARCH_DEBOUNCE_MS`.

## Data source

The `search` input: `(query) => Promise<PublicPlayerMatch[]>`, rejecting with a translation key. The wizard binds it to `WizardFacadeService.searchPlayers`, which calls `ApiPublicRegistrationRepository.searchPlayers` (`GET /api/public/tournaments/{slug}/players?q=`, anonymous, at most 8 results). The component never talks to HTTP.

## Inputs

| Input | Type | Default | Use |
|---|---|---|---|
| `search` | `PublicPlayerSearchFn` (required) | — | Looks up players for a trimmed query of at least 3 characters |
| `inputId` | `string` | generated | Id of the text input, for an outer `<label for>` and focus |
| `excludedIds` | `readonly string[]` | `[]` | Players chosen in other slots, or already members of the new team: listed with "Ya está en esta inscripción", not selectable |
| `disabled` | `boolean` | `false` | Disables the input |

## Outputs

| Output | Payload | When |
|---|---|---|
| `selected` | `PublicPlayerMatch` | A player is picked (Enter on the active option or a click) |
| `manualRequested` | `void` | "Cargar manualmente" in the empty result |

## Behaviour and states

- Below 3 trimmed characters (`PUBLIC_PLAYER_SEARCH_MIN_LENGTH`) nothing is requested and the hint says how many letters it needs; at once, cancelling a pending answer.
- From 3 characters it waits `PLAYER_SEARCH_DEBOUNCE_MS` (300 ms) after the last keystroke; a newer keystroke cancels the wait and the answer of an older query (`switchMap`), so results never arrive out of order. The query already shown or in flight is not requested again.
- Loading: a small spinner in the field and "Buscando jugadores…" in the status.
- Results: a listbox under the field; each option shows initials, the display name, the club and the category.
- Already registered (`odd/tasks/registration-and-admin-polish.md`, S2): a player with `alreadyRegistered` (pending, confirmed or waitlisted in this tournament) shows "Ya inscripto en este torneo" instead of club and category, with `aria-disabled="true"` and `data-registered="true"`; it cannot be clicked, hovered into the active option, or reached with the keys. Players chosen in another slot behave the same with "Ya está en esta inscripción" (`isUnavailable` covers both).
- Empty: "No encontramos jugadores con «…»." with "Cargar manualmente".
- Error: the translated error (for example the rate limit) as an alert with "Reintentar", which searches the same query at once.

## Accessibility

- WAI-ARIA combobox with a listbox popup: the input has `role="combobox"`, `aria-autocomplete="list"`, `aria-expanded`, `aria-controls` and `aria-activedescendant`; the focus never leaves the input.
- Keys: ArrowDown / ArrowUp move the active option (wrapping, skipping excluded and already registered players) and reopen a closed list; Home / End jump; Enter picks; Escape closes.
- Options are `role="option"` with `aria-selected` on the active one and `aria-disabled` on excluded and already registered players; a pointer press does not blur the input.
- One visually hidden `role="status"` region announces the outcome (searching, n players found, no results); the hint and the status describe the input.

## i18n

`registration.public.player.searchPlaceholder`, `searchHint`, `minChars`, `searching`, `resultsOne`, `resultsMany`, `noResults`, `alreadyChosen`, `alreadyRegistered`, `manual`, `searchLabel` (listbox name), `common.retry`, and the error keys of `PUBLIC_REGISTRATION_ERRORS`.

## Theming

`--zh-*` tokens only: input surface and focus ring, elevated listbox, `--zh-primary-soft` for the active option. The listbox drop and the spinner respect `prefers-reduced-motion`.

## Reuse guidance

Use it wherever an anonymous visitor picks a public player of a tournament by name. For backoffice selection of full player records use `participant-search`.
