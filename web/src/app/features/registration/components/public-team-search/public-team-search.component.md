# PublicTeamSearchComponent

## Purpose

Circuit team search of the public registration wizard for a teams tournament (`odd/tasks/teams.md`, S2): the delegate types a team name and picks an active, approved team of the tournament's organization and sport, so the registration carries that team (`team: { teamId }`).

## Reuse

The combobox behavior (debounce, 3-character minimum, out-of-order protection, keys, live status) is the shared `PublicSearchCombobox` base of `../public-search-combobox/public-search-combobox.ts`, which `PublicPlayerSearchComponent` also extends. The field, listbox and states reuse the player search styles (`styleUrls`); only the team marks are styled here.

## Data source

The `search` input: `(query) => Promise<PublicTeamMatch[]>`, rejecting with a translation key. The wizard binds it to `WizardFacadeService.searchTeams`, which calls `ApiPublicRegistrationRepository.searchTeams` (`GET /api/public/tournaments/{slug}/teams?q=`, anonymous, at most 8 results). The component never talks to HTTP.

## Inputs

| Input | Type | Default | Use |
|---|---|---|---|
| `search` | `PublicTeamSearchFn` (required) | — | Looks up teams for a trimmed query of at least 3 characters |
| `inputId` | `string` | generated | Id of the text input, for an outer `<label for>` and focus |
| `disabled` | `boolean` | `false` | Disables the input |

## Outputs

| Output | Payload | When |
|---|---|---|
| `selected` | `PublicTeamMatch` | A team is picked (Enter on the active option or a click) |
| `createRequested` | `void` | "Crear equipo nuevo" in the empty result |

## Behaviour and states

- Same timing as the player search: nothing below 3 trimmed characters (hint), a 300 ms debounce, the newest query wins.
- Loading: spinner and "Buscando equipos…" in the status.
- Results: each option shows the team icon, the name and "n integrantes" (singular for one).
- Already registered: a team with `alreadyRegistered` shows "Ya inscripto en este torneo" instead of the count, with `aria-disabled="true"` and `data-registered="true"`; it cannot be clicked, hovered into the active option, or reached with the keys.
- Empty: "No encontramos equipos con «…»." with "Crear equipo nuevo".
- Error: the translated error as an alert with "Reintentar".

## Accessibility

WAI-ARIA combobox with a listbox popup, as `public-player-search.component.md` describes: `role="combobox"`, `aria-autocomplete="list"`, `aria-expanded`, `aria-controls`, `aria-activedescendant`; ArrowUp/ArrowDown (skipping read-only teams), Home/End, Enter, Escape; one polite status region.

## i18n

`registration.public.team.searchPlaceholder`, `searchHint`, `searchLabel`, `searching`, `resultsOne`, `resultsMany`, `noResults`, `memberCount.one|other`, `create`; `registration.public.player.minChars`, `registration.public.player.alreadyRegistered`, `common.retry`, and the error keys of `PUBLIC_REGISTRATION_ERRORS`.

## Theming

`--zh-*` tokens only, through the player search styles; the member count uses the secondary text token.

## Reuse guidance

Use it wherever an anonymous visitor picks a public team of a tournament by name. For players use `PublicPlayerSearchComponent`; a new anonymous search box should extend `PublicSearchCombobox` instead of copying its behavior.
