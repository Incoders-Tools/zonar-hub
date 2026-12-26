# Design system

Tokens live in `src/styles/_tokens.scss` (defaults) and `src/styles/_themes.scss` (court-energy, clay-match,
night-arena, set as `data-theme` on `<html>`). Shared SCSS mixins live in `src/styles/_mixins.scss`. Components consume
tokens only; no color literals in feature styles.

The public tournament pages set the visual direction: a dark floodlit hero, padel-ball accent (`--zh-public-*`), glass
surfaces, rounded shapes and heavy display type. Forms carry the same character through rounded controls, a brand focus
ring with a soft glow and a rounded popover listbox, without the hero's dark surface.

## Form controls

One look for every field, so fields side by side line up and every form feels like one product.

| Piece | Where | Use |
|---|---|---|
| Select | `zh-select` (`shared/components/zh-select`) | Every single-choice select. Custom listbox in a CDK overlay: keyboard, type-ahead, search above 8 options, groups, check mark. |
| Date | `app-date-input` | Dates in the user's format, stored as ISO. |
| Phone | `app-phone-input` | Country code (a `zh-select`) + number. |
| Tournament (backoffice) | `zh-tournament-picker` (`shared/components/zh-tournament-picker`) | Choosing the tournament an admin page works on: search combobox with status chips, sport icon, dates, status and counts. Use it instead of a `zh-select` of tournaments. |
| Availability (backoffice) | `zh-availability-editor` (`shared/components/availability-editor`) | Days and hours a registration can or cannot play, validated like the API. |
| Court slots (backoffice) | `zh-court-slots-editor` (`shared/components/court-slots-editor`) | Windows per tournament day and court, with presets and copy to other days, validated like the API. |
| Native input / textarea | mixins `form-control`, `form-control-multiline` | Text, number, email, search fields in a component's SCSS. |
| Unstyled native fields | `styles.scss` (`:where(...)` base) | Zero-specificity fallback for colors, border, radius and focus; any component rule wins. |
| Search field | `app-filter-panel` text field | Magnifier inside the control, clear button, `type="search"`; Enter applies the filters. Every list's search uses it. |
| Native `<select>` not migrated yet | `styles.scss` | Same closed look; in Chromium 135+ `appearance: base-select` gives its open list the listbox look. Migrate to `zh-select` when the screen is touched. |

### Tokens

- Size: `--zh-control-height` (40px), `--zh-control-radius` (10px), `--zh-control-font-size`,
  `--zh-control-padding-inline`.
- Color: `--zh-control-bg`, `--zh-control-text`, `--zh-control-border` (≥3:1 on the control background),
  `--zh-control-border-hover`, `--zh-control-border-focus`, `--zh-control-placeholder` (≥4.5:1),
  `--zh-control-bg-disabled`, `--zh-control-text-disabled`, `--zh-control-invalid`.
- Focus: `--zh-control-focus-ring` and `--zh-control-invalid-ring` (3px glow of the brand or danger hue).
- Text: `--zh-control-label-size`/`-weight`, `--zh-control-message-size`; mixins `form-label`, `form-message`,
  `form-error`.
- Popover: `--zh-popover-bg`, `--zh-popover-border`, `--zh-popover-radius`, `--zh-popover-shadow`, `--zh-z-popover`.

Contrast measured per theme on the control background (WCAG AA):

| Theme | Border | Placeholder | Focus (brand) |
|---|---|---|---|
| court-energy | `#83998a` 3.05:1 | `#617a60` 4.71:1 | `#1b6b3a` 6.54:1 |
| clay-match | `#a08671` 3.42:1 | `#856e5c` 4.79:1 | `#a0522d` 5.62:1 |
| night-arena | `#73719f` 3.58:1 | `#9290b8` 5.38:1 | `#818cf8` 5.49:1 |

### States

Rest, hover (stronger border), focus (brand border + glow), filled, disabled (muted background and text), invalid
(`aria-invalid="true"` or the component error class: danger border, danger glow on focus, error text below with
`role="alert"`). The label sits above the control, the hint or the error below it, never both.

### Motion

`--zh-motion-duration-instant|fast|base|slow` (90/150/200/320ms) and `--zh-motion-ease-standard|decelerate|accelerate`.
Motion answers an action: control hover/focus transitions (`control-transition` mixin), the listbox entering and
leaving, the chevron turning, the check mark appearing. Nothing moves on its own. Under
`prefers-reduced-motion: reduce` the durations collapse to 1ms (tokens) and the listbox animation is removed.

### Rules

- New selects use `zh-select`; do not add native `<select>` or ad-hoc dropdowns.
- Style native fields with the mixins, not with local borders, radii or focus outlines.
- Overlays that must float above dialogs use the CDK overlay container (`--zh-z-popover`), not a local `z-index`.
- Specs of screens with `zh-select` use `shared/components/zh-select/zh-select.testing.ts`.

## Lists

- Sortable table headers (`app-data-table`, `sortable: true`) are buttons with `aria-sort` and a CSS-drawn indicator:
  a faint up/down hint at rest, a brand arrow when sorted (it turns for descending). A click sorts ascending, the next
  one descending.
- Sorting rows in the browser (a server page or a local list) uses `sortRows` (`data-table-sort.ts`) with the filter
  panel's sort builder for multi-criteria order; the host passes the first criterion as `sortState`.
- Standings and tournament statistics use `app-draw-standings-table` (`shared/components/tournament-bracket`), not
  `app-data-table`: API order, abbreviated headers with `abbr` titles, signed differences (`+3`, `0`, `−2`), sideways
  scroll with the number and participant columns sticky (`scroll` false in the Completo overview: the table takes the width
  it needs). Goals tables tint the points column with `--zh-primary-soft`.

## Draw matches

- Match cards (`app-draw-match-card`) show one line per side: the team name for team draws (never the members), pair
  surnames joined by ` / `. Goals draws show one goals figure per side and never set or game cells.
- Set scores use `app-draw-set-scores` everywhere (cards and detail): one row per set below the names,
  `Set 1   7 – 6  (12–10)`, tie-break points in parentheses at the same size, never superscripts.
- Matchdays, rounds and group matches flow in a responsive grid, `repeat(auto-fill, minmax(min(100%, var(--draw-card-min)), 1fr))`
  with `--draw-card-min` 17rem: as many columns as fit, one on a phone.

## Public tournament page on phones

Most visitors read a tournament on a phone, so its page is built from 360 px up and never scrolls sideways at 360, 390
or 768 px (`scrollWidth <= innerWidth`): a fluid hero title, the facts strip and the registration panel full width,
four tabs in one segmented track (short labels below 600 px), the draw's view toggle full width with 44 px buttons, and
no zoom or Pantalla completa tools on phones. Every visit opens on Cuadros in the Cuadro mode; Completo and Pantalla
completa only on the visitor's click. Wide tables scroll inside their own container, never the page.

Check it with a real viewport: headless Chrome's `--window-size` cannot go below about 500 px, so a narrower
screenshot is a crop of a 500 px layout. Use a device-metrics override (DevTools device mode, or CDP
`Emulation.setDeviceMetricsOverride`) instead.

## The rest of the app on phones

Every route passes the same check at 360, 390, 768 and 1366 px: `scrollWidth <= innerWidth` and `innerWidth` equal to
the device width (with a mobile viewport Chrome zooms out instead of scrolling, so a 360 px page that is 382 px wide
reports `innerWidth` 382). Shared pieces carry the rules, so a new screen gets them for free:

- Admin layout: below 960 px a bottom nav of five items that may shrink (labels end in an ellipsis), a logo that
  shrinks before the avatar leaves the screen, and the open menu above the floating assistant. It sets
  `--zh-floating-action-bottom` so floating buttons sit above the bottom nav.
- Page spacing: `.admin-main` pads the page. Pages read `--zh-admin-page-padding` for their own padding and
  `--zh-admin-panel-padding` for their inline form panels; below 600 px they are `0` and `--zh-space-md`, so fields
  are not squeezed by three nested paddings. New pages use the same variables instead of a fixed padding.
- Lists: `zh-collection-view` opens as cards on a phone unless the person chose the table before.
- Editable rows: `app-child-collection-grid` stacks each row as labelled fields below 600 px.
- Form dialogs: the mixins `dialog-overlay-phone` and `dialog-panel-phone` make a dialog fill a phone screen; mark its
  panel `data-dialog-panel` so the `app-form-shell` inside drops its own card.
- Text: `body` sets `overflow-wrap: break-word`, so a long email or URL wraps instead of widening the page.
- Player area: below 600 px the header puts its links on a second row with 44 px targets.

## Schedule timeline

`zh-schedule-timeline` (`shared/components/schedule-timeline`) shows one day of court bookings: a lane per court, the open windows lit and closed hours hatched like an unlit court, each match a button block with the round tone as a left stripe (`--zh-draw-zone-a..d`), a lock icon when locked and a warning outline when flagged. Below 720px it becomes an agenda list. Use it for any day-by-court view instead of a new grid.

## Draw animation

`zh-draw-shuffle` (`shared/components/draw-shuffle`) is the one orchestrated motion moment of the backoffice: after a
draw preview, folded papers shuffle in a small floodlit glass bowl (the public court hue) docked at the bottom right, then
fly one by one into their slots (FLIP with the Web Animations API, transforms and opacity only, at most 12 s). It answers
the organizer's action, offers "Saltar" and "Ver sorteo", never blocks the page and does not run under
`prefers-reduced-motion`. Slots are found by `data-draw-slot="<participantId>"`, else by the match-card name title or the
table row header. No animation library.

## Backoffice dashboard

The admin dashboard header reuses the public floodlit court (`--zh-public-hero-*`, court lines, lime ball for the
primary shortcut and "registration open", amber for "in progress"). It is the only dark surface of the backoffice;
the figures and lists under it stay on the regular light surfaces.
