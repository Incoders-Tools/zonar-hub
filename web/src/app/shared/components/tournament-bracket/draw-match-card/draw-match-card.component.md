# DrawMatchCardComponent

## Purpose

One match of a draw: two participant rows with seed, name on one line (the team name for team draws, never its members; pair surnames uppercase joined by ` / `; long names truncate with a `title` tooltip) and winner check, then the set-per-row score block below the names (`app-draw-set-scores`, `odd/tasks/production-review-round-4.md` S9: `Set 1   7 – 6  (12–10)`, `Set 2   6 – 4`, tie-break in parentheses, no superscripts; the live set of a match in progress marked), `BYE` rows and translated placeholders for pending slots, plus a status / court line once a result exists and, when the match is scheduled, a slim schedule line on top (`Sáb 26/12 · 18:30 · Cancha 2`, `odd/tasks/match-scheduling.md` S5). Building block of `app-tournament-bracket`; the admin results screen (`admin-results-page`) also renders it, with views built by `buildDrawView`.

Goals draws (`odd/tasks/standings-statistics.md` S3) show one goals figure per side instead of set games (`match-card__goals`, bold for the winner), the shoot-out goals as a superscript (`match-card__penalties`) with `(4–3 pen.)` in the status line, and a level result as an outlined "Empate" tag (`match-card__draw`; in the compact overview card a small line under the rows) with no winner or loser row. A match in progress shows its live goals. Goals draws never show set or game cells (round 4 S1), even when a payload carries sets.

Rows stay tight (32px minimum each; the card button stays above a 40px touch target), a notch tighter on phones.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `match` | `DrawMatchView` | required | Prepared by `buildDrawView` (all text already translated). |
| `activatable` | `boolean` | `true` | Renders a `button`; bye matches always render as `article`. |
| `compact` | `boolean` | `false` | Overview card (S1): tighter rows and smaller text, no status / court line, the result entry reduced to its icon (the state stays in the `aria-label`). Seeds, the set-per-row block (compact), the winner check and the schedule line (without its icon, full text in a `title` tooltip) stay. |
| `resultEntry` | `boolean` | `false` | Admin result entry (S2): adds the entry line and state. `enter` (both participants known, status `scheduled`): "Cargar resultado", accent border (`match-card--awaiting-result`). `edit` (a non-scheduled result): "Editar resultado". `waiting` (a side is still a placeholder): "Esperando rivales", no hover lift, `cursor: help`. Byes get nothing. |

## Outputs

| Output | Payload | When |
|---|---|---|
| `activated` | `HTMLElement` (the card button) | The button is clicked or activated by keyboard. The parent uses the element to return focus. |

## Dependencies

`app-draw-set-scores`, `MatIcon` (`check`, `event`, Material Symbols), `TranslatePipe`, `NgTemplateOutlet`, `I18nService` (active locale of the schedule line), `formatMatchSchedule` / `spokenMatchSchedule` (`../match-schedule.format.ts`).

## States

Participant, bye and pending rows; winner / loser rows; highlighted participant (inline marker and card border); with or without result meta (status chip text, court); with or without a schedule (`match.schedule`, null when the payload has none: admin drafts, unscheduled matches, byes). The result court is shown only when it differs from the scheduled court; with `resultEntry`, the entry states above (`data-entry` on the button). The names of a participant side carry `data-draw-slot="<participantId>"`, the slot the draw animation (`zh-draw-shuffle`, round 4 S5) lands its paper on; bye and pending sides carry none.

## Accessibility notes

The card's `aria-label` carries round, match number, both pairs, status, score and winner, then the spoken schedule ("Programado para el Sábado, 26 de diciembre a las 18:30 en Cancha 2"; the visible line is `aria-hidden`); with `resultEntry` it ends with the entry action (". Cargar resultado"), and the visible entry line is `aria-hidden` so it is not read twice. A waiting card stays a button, so keyboard users get the same explanation as a click. The winner icon is `aria-hidden` and paired with visually hidden "Winner" text. Focus ring through the shared `focus-ring` mixin; hover and focus share the entry highlight; transitions are off under `prefers-reduced-motion`.

## i18n notes

Labels arrive translated in `DrawMatchView`; the keys used directly are `bracket.match.winner`, `bracket.match.draw` and, for result entry, `bracket.match.enterResult`, `bracket.match.editResult` and `bracket.match.awaitingParticipants`; the schedule speaks through `bracket.schedule.ariaLabel` (`{day}`, `{time}`) and `bracket.schedule.ariaCourt` (`{court}`). Weekday, day/month order and the clock come from `Intl.DateTimeFormat` for the active locale (`Sáb 26/12 · 18:30` in es, `Sat 12/26 · 06:30 PM` in en); the schedule is venue-local and never shifted by the browser time zone.

## Theming notes

Tokens only: `--zh-surface-card`, `--zh-surface-muted` (schedule strip), `--zh-border-*`, `--zh-primary-soft`, `--zh-primary`, `--zh-success`, `--zh-*-soft` status pairs.

## Reuse guidance

Render it through `app-tournament-bracket`. If another screen needs a single match card, build the view with `buildDrawView` instead of hand-made view objects.
