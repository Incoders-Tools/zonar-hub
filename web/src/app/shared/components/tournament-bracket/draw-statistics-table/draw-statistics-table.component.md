# DrawStatisticsTableComponent

## Purpose

"Estadísticas del torneo" (`odd/tasks/standings-statistics.md` S1, S2): one row per participant with every decided match of every phase counted, knockout matches included. Shown below the draw in the public Resultados tab and available to the admin result views.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `draw` | `TournamentDraw \| null` | `null` | The draw response (admin or public). Normalised here, so a raw payload works. `null` renders nothing. |
| `highlightParticipantId` | `string \| null` | `null` | Draw-local participant id whose row is emphasised. |

## Outputs

None.

## Data

Rows come from `draw.statistics` (API contract: rows already ordered like standings, without `position`; `[]` or absent when nothing was played). `buildDrawStatistics` (`draw-view.model.ts`) keeps that order, numbers the rows 1, 2, ... (rank), resolves names and computes the signed differences. The columns follow `options.scoring.kind`:

- sets: #, Pareja, PJ, PG, PP, Sets (AF, EC, Dif.), Games (AF, EC, Dif.);
- goals: #, Equipo, PJ, PG, PE, PP, GF, GC, DG, Pts.

## Dependencies

`app-draw-standings-table` (`numbering="rank"`), `app-empty-state`, `TranslatePipe`, `I18nService`.

## States

| State | Rendering |
|---|---|
| No draw | Nothing. |
| Nothing played (`statistics` empty or absent) | Title, description and the empty state "Las estadísticas aparecen cuando se juegue el primer partido." |
| Rows | Title, description and the table. |

Loading and error belong to the host (the draw panel or page).

## Accessibility notes

A `section` labelled by its `h2` title; the table caption repeats the title (visually hidden). The `#` column's `abbr` title says "Puesto en el torneo". Sticky first two columns and horizontal scroll on phones come from the standings table.

## i18n notes

`bracket.statistics.title`, `.description`, `.rank`, `.empty`, plus the `bracket.standings.*` headers, in es, en and pt.

## Theming notes

A `card` surface (`--zh-surface-elevated`, the standings table's sticky background), tokens only.

## Reuse guidance

Inside `app-tournament-bracket` turn it on with `[showStatistics]="true"`. A page that renders matches with `app-draw-match-list` (admin results) places `<app-draw-statistics-table [draw]="draw()" />` below its list. Never compute the statistics in the web: the API sends them.
