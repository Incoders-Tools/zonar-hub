# DrawStandingsTableComponent

## Purpose

Read-only standings of a group or a round robin, in the order the API resolver returns (D4), with the totals for, against and difference (standings statistics S1, S3). Internal building block of `app-tournament-bracket` and of `app-draw-statistics-table`.

It is a plain semantic table instead of `app-data-table` on purpose: standings must keep the API order (no user sorting), have no selection, actions or pagination, and must stay compact inside a group card.

## Variants (columns)

| Scoring kind | Columns |
|---|---|
| `sets` | #, Pareja / Equipo / Jugador, PJ, PG, PP, Sets (AF, EC, Dif.), Games (AF, EC, Dif.) |
| `goals` | #, Equipo, PJ, PG, PE, PP, GF, GC, DG, Pts |

Sets and Games are column groups (`scope="colgroup"`) over two header rows. In goals tables the points column carries a soft brand tint, since points decide the order.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `rows` | `DrawStandingRowView[]` | required | Prepared by `buildDrawView` / `buildDrawStatistics`: totals as sent by the API, differences computed and signed (`+3`, `0`, `−2` with a minus sign). |
| `caption` | `string` | required | Translated caption, for example "Posiciones del Grupo A" (visually hidden). |
| `scoringKind` | `'sets' \| 'goals'` | `'sets'` | Column set (the draw's `options.scoring.kind`). |
| `participationFormat` | `'individual' \| 'pair' \| 'team'` | `'pair'` | Participant column name: Jugador, Pareja or Equipo. Goals tables always say Equipo. |
| `numbering` | `'position' \| 'rank'` | `'position'` | Title of the `#` column: the standings position, or the place in the tournament statistics. |
| `scroll` | `boolean` | `true` | `true`: scrolls sideways inside its container (`standings--scroll`). `false`: the table takes the width it needs (`standings--fit`); the Completo overview uses it, since its stage scales the whole phase (`odd/tasks/production-review-round-4.md` S2). |

## Outputs

None.

## Dependencies

`TranslatePipe`.

## States

Normal rows and a highlighted row (`highlightParticipantId` of the parent). Each row header carries `data-draw-slot="<participantId>"`, the slot of the draw animation (`zh-draw-shuffle`, round 4 S5). An empty `rows` array renders headers only; the parents hide the table (round robin) or show an empty state (statistics) instead.

## Accessibility notes

`caption` names the table; column headers use `scope="col"` (`colgroup` for Sets and Games) and `abbr` with the full name in `title` ("Sets a favor", "Diferencia de gol"); the participant cell is the row header (`scope="row"`). Differences keep their sign in text, never by colour alone.

## Responsive behaviour

By default the table scrolls sideways inside its container; with `scroll` false it takes its natural width instead. The `#` and participant columns are sticky (`position: sticky`) over an opaque `--standings-bg` (default `--zh-surface-elevated`, the card surface), so the figures pass under them. On phones the participant name wraps (8–12rem) instead of widening the table.

## i18n notes

`bracket.standings.*` (short and full header names, `team`, `player`, `setsGroup`, `forShort`, `goalsFor`, `points`, ...) and `bracket.statistics.rank`, in es, en and pt.

## Theming notes

Tokens only: `--zh-border-*`, `--zh-text-*`, `--zh-surface-selected` for the highlighted row (laid over the opaque surface), `--zh-primary-soft` for the points column. A host on another surface sets `--standings-bg`.

## Reuse guidance

Use through `app-tournament-bracket` or `app-draw-statistics-table`. Do not sort or recompute standings here; the differences come from `draw-view.model.ts`.
