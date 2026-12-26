# TournamentBracketComponent (shared draw view)

## Purpose

The single, presentational view of a tournament draw (design decision D8 in `odd/tasks/tournament-draws.md`). It renders the D7 draw JSON (`TournamentDraw` in `core/models/tournament-draw.model.ts`):

- **Knockout**: round columns under a header bar (`R64`, `R32`, `R16`, quarterfinals, semifinals, final) with previous / next paging, round labels in the bar that select a round, match cards, connector lines and the third-place match under the final column.
- **Group stage**: one card per group with its standings table and its matches by matchday, followed by the knockout phase.
- **Round robin**: standings table plus the matchday list (with the resting pair of each matchday).
- **View-mode switch** (S1 of `odd/tasks/registration-and-admin-polish.md`): **Cuadro** (paged bracket), **Lista** (rounds stacked, knockout phases only, rendered by the shared `app-draw-match-list`) and **Completo** (overview: the whole phase on one screen in miniature, see below). The chosen mode is remembered in this browser (`localStorage` key `zh.drawView.mode`) for every draw view, public and admin.
- **Match detail panel** (modal) with status badge, round, court, date and time, sets (or goals and penalties) and duration.
- **Goals draws** (`odd/tasks/standings-statistics.md` S3): when `options.scoring.kind` is `goals`, cards show one goals figure per side (`2 – 1`), a level group or round-robin result as "Empate" with no winner, a knockout shoot-out as superscripts plus `(4–3 pen.)`, and the live goals of a match in progress. Standings switch to PJ, PG, PE, PP, GF, GC, DG, Pts. Sets draws (and stored draws without `kind`) render exactly as before.
- **Teams, goals and set scores** (`odd/tasks/production-review-round-4.md` S1, S9): a team draw (`participationFormat: 'team'`) shows the team name on every card, list row, overview cell and detail, never its members; goals draws never show set or game cells; set sports show one row per set below the names (`app-draw-set-scores`).
- **Tournament statistics** (S2): with `showStatistics`, `app-draw-statistics-table` ("Estadísticas del torneo") renders below every phase, in every mode.
- **Schedule** (`odd/tasks/match-scheduling.md`, S5): when a match of the payload carries `schedule: { date, start, courtName }` (the public draw does once the admin scheduled it), `buildDrawView` maps it to `DrawMatchView.schedule` (validated by `matchScheduleOf`, null otherwise and for byes) and every card, in every mode (Cuadro, Lista, Completo), shows a compact locale-aware line `Sáb 26/12 · 18:30 · Cancha 2`; the detail panel shows the planned day and time. Admin views render it too when their payload has it; without the field nothing changes. Formatting lives in `match-schedule.format.ts` (also used by the public "Programación" tab).

It replaces the previous `TournamentBracket` rendering of this folder (old `BracketRound/BracketMatch` input). There is only one bracket component in the app.

## Feature context

- Public tournament page (F4): read-only grid, `interactive` false; activating a card opens the detail panel.
- Admin draw page (F2) and result entry (F3): `interactive` true; activating a card emits `matchSelected` so the page opens its own result dialog. Interactive cards also show their result entry state (S2, `resultEntry` of `app-draw-match-card`): "Cargar resultado" (both participants known, nothing played; accent border), "Editar resultado" (a result is recorded) or "Esperando rivales" (a participant is pending).

### Where draws are rendered (S1 audit)

| Place | Renderer |
|---|---|
| Admin draw planner, preview and saved draw (`features/admin/pages/admin-draw-planner-page`) | `app-tournament-bracket` (`interactive` on a saved draw) |
| Admin results (`features/admin/pages/admin-results-page`) | `app-draw-match-list` (the list mode renderer), with its status and participant filters |
| Public tournament detail, Cuadros and Resultados tabs (`features/tournaments/pages/tournament-detail-page`) | `app-public-draw-panel` → `app-tournament-bracket` (Resultados shows the list mode) |
| Public draw page `/tournaments/:slug/draw` (`features/tournaments/pages/public-draw-page`) | `app-public-draw-panel` → `app-tournament-bracket` |

Group stages and round robins render inside `app-tournament-bracket` only; there is no other draw, group or fixture renderer.

The component never calls HTTP. Parents load the draw through a service and should pass it through `normalizeTournamentDraw` (the component also normalises its input; the call is idempotent).

## Usage

```html
<app-tournament-bracket
  [draw]="draw()"
  [interactive]="false"
  [highlightParticipantId]="myPairId()"
  (matchSelected)="openResultDialog($event)" />
```

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `draw` | `TournamentDraw \| null` | `null` | The draw (D7). `null` or a draw without matches shows the empty state. |
| `interactive` | `boolean` | `false` | When true, activating a match emits `matchSelected` instead of opening the detail panel, and every card shows its result entry state (`data-entry` = `enter` / `edit` / `waiting`). |
| `highlightParticipantId` | `string \| null` | `null` | Draw-local participant id emphasised in cards (inline marker) and standings (row background). |
| `showStatistics` | `boolean` | `false` | Shows "Estadísticas del torneo" below the draw (S2). The public Resultados tab turns it on; admin result views turn it on with `[showStatistics]="true"` (or render `app-draw-statistics-table [draw]` directly next to their own list). |

## Outputs

| Output | Payload | When |
|---|---|---|
| `matchSelected` | `DrawMatch` (the D7 match as received) | A non-bye match card is activated while `interactive` is true. |

## Dependencies

- Subcomponents in this folder: `app-draw-match-card`, `app-draw-set-scores`, `app-draw-match-list`, `app-draw-overview-stage`, `app-draw-standings-table`, `app-draw-statistics-table`, `app-draw-match-detail`.
- `draw-overview.rules.ts`: pure overview rules (fit scale `computeOverviewLayout`, height budget, zoom steps, remembered mode, `requestDrawFullscreen` with the overlay fallback), spec `draw-overview.rules.spec.ts`.
- `draw-view.model.ts`: pure `buildDrawView(draw, translate, highlightId)` that resolves names, placeholders, labels, scores and ARIA text. Covered through the component specs.
- Shared: `app-empty-state`, `app-status-badge` (in the detail panel), `TranslatePipe`, `FormatDatePipe`, `MatIcon` (Material Symbols), CDK `BreakpointObserver` and `CdkTrapFocus`.

## Rendering rules

- **Participant rows** (round 4 S1): one line per side. Teams show their display name (the team name), never the members. Pairs show the member surnames (last word of each member name) in uppercase joined by ` / `; the display name when there are no members. Long names truncate with the full name in a `title` tooltip. Seed rank shown when present.
- **Goals scores** (goals draws): one figure per side, the winner's bold; `scoreText` is `2 – 1` (en dash), with a shoot-out `2 – 2 (4–3 pen.)`; the spoken label says "Resultado 2 – 2. Penales 4 a 3" and, for a draw, "Empate". A draw is a `completed` result with level goals, no `winnerSide` and no penalties (`DrawMatchView.isDraw`).
- **Standings differences**: computed here from the totals (`setsFor - setsAgainst`, `gamesFor - gamesAgainst`, `goalsFor - goalsAgainst`; the API does not send them) and signed `+3`, `0`, `−2` (U+2212 minus).
- **Scores** (round 4 S9, decision L2): below the two names, one row per set, home – away: `Set 1   7 – 6  (12–10)`, `Set 2   6 – 4`, `Super tie-break   10 – 8` (`DrawMatchView.scoreRows`, rendered by `app-draw-set-scores` in the cards of every mode and in the detail). Tie-break points (`DrawSetScore.tiebreak = { home, away }`, L7) sit in parentheses at the same size, never as a superscript; the set winner's games are bold and the match winner is marked on the names (bold row, check). The third set is a super tie-break when the draw plays one (`options.scoring.thirdSetSuperTiebreak`) or scores 10 or more. The last set of a match in progress is marked live. The card's accessible score is unchanged (`Resultado 7-6(12-10), 6-4`); each row also speaks "Set 1: 7-6, tie-break 12-10". Goals draws have no rows.
- **Winner**: check icon plus visually hidden "Winner" text, only for `completed`, `walkover` and `retired` results with a `winnerSide`.
- **BYE**: a bye side shows `BYE`; bye matches are rendered as `article` (not activatable).
- **Pending slots**: `winnerOf` / `loserOf` show "Winner of R1 M3" / "Loser of R2 M1" (round number and match number of the source match); `groupPosition` shows "1st of Group A". Resolved slots (`resolvedParticipantId`) show the participant.
- **Third place**: the knockout final round's match whose two slots are `loserOf` (API engine convention) is taken out of the final column and shown under it, labelled "Third place".
- **Group matches**: a group-stage matchday lists, per group, the matches whose participants belong to that group.
- **Round-robin standings**: taken from `phase.groups[0].standings` when present (assumed shape, see Open points); otherwise only the matchday list is shown.

## Variants and states

| State | Behaviour |
|---|---|
| Empty | `draw` null, or every phase without matches/groups: shared empty state with `bracket.empty`. |
| Partial | Unresolved slots show placeholders; matches without a result show no score or status chip; detail shows "To be confirmed" for court and schedule. |
| In progress | Status chip "In progress" on the card; the sets played so far, the last one marked live; no winner check. |
| Match layout (round 4 S2) | Matchdays (round robin and each group) flow in a grid of columns that fills the width (`repeat(auto-fill, minmax(min(100%, var(--draw-card-min)), 1fr))`, `--draw-card-min` = 17rem): one column per matchday with its cards stacked, one column on a phone. List-mode rounds use the same minimum card width. |
| Decided | Winner row emphasised, check icon, status chip (Completed / Walkover / Retired). |
| Bracket mode | Columns paged by the number of visible columns: 3 at ≥ 960px (`desktop` mixin breakpoint), 1 below. Arrows move one page from the first visible round and disable at the ends. |
| Header bar selector (S2) | Only when the rounds do not fit (more rounds than visible columns); there is no separate row of round buttons. The visible round labels of the green bar become buttons shown as lit segments (`aria-current="true"`); activating one keeps the view. The hidden rounds appear as compact outlined jump buttons with their short label (`R32`, `Cuartos`, `Semis`, `Final`) at the end of the bar where they lie: before the first visible label and after the last one. Wide screens list every hidden round; narrow screens (one column) list only the nearest one on each side, so every round stays reachable step by step besides the arrows. Activating a jump shows that round as the first column, or with the last rounds when it is near the end (the page stays full). When every round fits, the labels are plain headings. |
| List mode | Rounds stacked as headed card grids through `app-draw-match-list`; third place last. Offered only when the draw has a knockout phase; a remembered `list` shows the bracket for a draw without one. |
| Overview mode (S1) | Every round of a knockout phase side by side (no paging) with compact cards (`compact` of `app-draw-match-card`: seeds, names truncated with a `title` tooltip, set scores, winner check; no status / court line), connectors kept, third place under the final. Group stages show their groups in one row (standings and compact matchday cards); a round robin shows the standings and one column per matchday. The standings there take the width they need (`scroll` false on `app-draw-standings-table`), never a squeezed scroll box; the stage scales the whole phase. Each phase sits in an `app-draw-overview-stage` that scales it with a CSS transform to fit the width and 80% of the window height (never enlarging, never below 0.3; it scrolls instead). Tools: zoom out / in by 25% steps (50%–300% of the fit), fit again, and fullscreen. |
| Fullscreen (S1) | The view root (`data-draw-fullscreen-root`) goes fullscreen with the Fullscreen API; when the API is missing, disabled (iframes, iOS Safari) or refused, an in-page fixed overlay (`draw-view--overlay`) covers the window instead. Escape leaves both (the browser handles native fullscreen; the overlay listens on the document). Leaving the overview mode leaves fullscreen. In interactive mode activating a card leaves native fullscreen first, so the host's result dialog is visible. The match detail panel renders inside the root, so it also shows in fullscreen. |
| Interactive | Cards emit `matchSelected`; no detail panel. |

Loading and error states belong to the parent page (the component is purely presentational).

## Accessibility notes

- Phase titles are `h2`; round headers, group titles and list-mode round titles are `h3`; matchday titles and the third-place title are `h4`.
- Each bracket column is an `ol` labelled by its round heading (`aria-labelledby`). `R16`-style labels carry a visually hidden spoken label ("Round of 16").
- Match cards are `button`s when activatable, with an `aria-label` containing the round, match number, both pairs, status, score and winner, for example: "Quarterfinals, match 1: Gómez / Pérez versus Club Sur. Completed. Score 6-4, 6-3. Winner: Gómez / Pérez".
- Status is always written (chip text, badge text, hidden "Winner" text), never conveyed by colour alone.
- Paging: labelled previous / next buttons; ArrowLeft / ArrowRight on the bracket move a page and move focus to the bracket viewport; a polite live region announces the visible rounds.
- Header bar selector: the bracket viewport is a `role="group"` labelled "Draw rounds" (`bracket.rounds.label`). The round headings (`h3`) wrap a native button when the rounds do not fit; visible rounds carry `aria-current="true"` besides the lit style and are named by their label (`R16`-style labels by the hidden spoken label). Jump buttons are named "Show {round}" (`bracket.rounds.show`, with the long round name) and carry it as `title`. Selecting a hidden round announces the visible rounds through the same live region and moves the focus to the label of the selected round, since its jump button disappears. ArrowLeft / ArrowRight keep paging from any of these buttons.
- The view-mode toggle is a `role="group"` with `aria-pressed` buttons and visible text.
- Overview: the tools are a labelled `role="group"` (`bracket.overview.tools`); the zoom buttons have `aria-label` and `title`, the zoom level is a polite live region, the fullscreen toggle has visible text and `aria-pressed`, and the focus returns to it when fullscreen ends. Keys inside the view: `+` / `=` zoom in, `-` zoom out, `0` fits again. Each stage is a `role="group"` named by the phase title and becomes focusable (`tabindex="0"`) only when zoomed past its width, so the keyboard can scroll it. Every column is still an `ol` labelled by its round heading, and every card keeps its full `aria-label`. The zoom transition is disabled under `prefers-reduced-motion`.
- The detail panel is `role="dialog"` with `aria-modal`, labelled by its title, traps focus, closes with Escape, the close button or the backdrop, and returns focus to the activating card.

## i18n notes

All copy uses `bracket.*` keys in `core/i18n/i18n.translations.ts` (es, en, pt): round labels (`bracket.round.*`), phases, group title, placeholders (`bracket.placeholder.*` with `bracket.ordinal.*`), statuses (`bracket.status.*`), ARIA templates (`bracket.match.*`), view toggle (`bracket.view.*`, including `bracket.view.overview`), overview tools (`bracket.overview.*`), paging, header bar selector (`bracket.rounds.label`, `bracket.rounds.show`, short labels `bracket.round.quarterfinalsShort` / `bracket.round.semifinalsShort`), standings headers (short and full), matchday resting text, detail panel and duration. Templates use `{name}` tokens replaced in code. Labels follow locale changes.

## Theming notes

Semantic tokens only; no literal colours. Header bars use `--zh-primary` / `--zh-on-primary`; the selected labels and the jump outlines are `--zh-on-primary` mixed with transparency (`color-mix`), so they follow every theme; connectors use `--zh-draw-bracket-line`; cards use `--zh-surface-card`, `--zh-border-subtle`, winner rows `--zh-primary-soft`, highlight `--zh-primary`; status chips use the `--zh-*-soft` / `--zh-*` pairs. Every colour token used is overridden by `night-arena`; `court-energy` and `clay-match` use the light defaults. Local custom properties `--draw-gap` (column gap = `--zh-space-xl`), `--draw-line` (connector width) and `--draw-card-min` (narrowest card of the match grids, 17rem) can be overridden by a parent.

## Reuse guidance

- Use this component for any draw, bracket, group table or fixture view; do not create another bracket component.
- Keep business rules (standings order, progression, validation) in the API; this component only renders what it receives.
- For new phase kinds extend `TournamentDraw` normalisation and `buildDrawView`, then add a template branch.

## Open points

- Enum serialisation: the contract assumes camelCase strings (`groupStage`, `knockout`, `roundRobin`; `scheduled`, `inProgress`, `completed`, `walkover`, `retired`). `normalizeTournamentDraw` also accepts PascalCase, snake_case and the numeric API enum values for phase kind and format.
- Round-robin standings location in D7 is not fixed yet; the view reads `phase.groups[0].standings`.
- The public "Programación" tab (`public-schedule-panel`) still renders its own results text from sets only; goals results there are not covered by standings statistics T3.
