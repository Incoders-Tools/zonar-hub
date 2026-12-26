# DrawMatchListComponent (`app-draw-match-list`)

## Purpose

The single list renderer of draw matches (S1 of `odd/tasks/registration-and-admin-polish.md`): headed groups (a round, a group matchday, the third-place match) of `app-draw-match-card`s. The list mode of `app-tournament-bracket` and the admin results screen both render through it, so the list looks and behaves the same in the backoffice and the public views.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `groups` | `DrawMatchListGroup[]` | required | `{ key, title, spokenTitle?, matches }`; `matches` are `DrawMatchView`s from `buildDrawView`. Empty groups render an empty heading; filter them out first when that is not wanted. |
| `idPrefix` | `string` | required | Heading ids are `{idPrefix}-{key}`; must be unique in the page. |
| `resultEntry` | `boolean` | `false` | Passed to every card: admin result entry state ("Cargar / Editar resultado", "Esperando rivales"). |
| `showCount` | `boolean` | `false` | Shows the number of matches next to each heading (admin results, where filters change it). |

## Outputs

| Output | Payload | When |
|---|---|---|
| `matchActivated` | `{ match: DrawMatchView, trigger: HTMLElement }` | A card button is activated; `trigger` lets the parent return focus. |

## Dependencies

`app-draw-match-card` only. No services, no HTTP.

## Variants and states

- Read-only (public) or result entry (`resultEntry`).
- With or without counts (`showCount`).
- Loading, error and empty states belong to the parent (the results page shows its own empty states for "no matches" and "no match for the filters").

## Accessibility notes

- Each group is a `section` labelled by its `h3` heading (`aria-labelledby`) and carries `data-round` = its key.
- A short visible title (`R16`) is hidden from assistive technology and replaced by the spoken title ("Ronda de 16").
- Matches are a `ul`; each card keeps its full `aria-label`.

## i18n considerations

Titles arrive translated (from `buildDrawView` or the page rules); the component has no copy of its own.

## Theming considerations

Each group's cards flow in a responsive grid (`repeat(auto-fill, minmax(min(100%, var(--draw-card-min, 17rem)), 1fr))`): as many columns as fit the width, one on a phone (`odd/tasks/production-review-round-4.md` S2). Headings use `--zh-primary` / `--zh-on-primary` like the bracket header bar; the count chip mixes `--zh-on-primary` with transparency. Semantic tokens only.

## Reuse guidance

Use it for any list of draw matches grouped by round. Do not build another round list from `app-draw-match-card`; extend this component instead.
