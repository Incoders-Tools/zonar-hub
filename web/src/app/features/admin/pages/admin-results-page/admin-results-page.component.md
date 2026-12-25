# AdminResultsPageComponent

## Purpose

Admin results screen (S2): one place to enter and correct the match results of a tournament without opening the draw planner. It lists the matches of the tournament's saved draw grouped by round, filters them by status and participant, and opens the same result dialog with the same API call as the draw page, so every result updates the draw, the next match and, for a published draw of a public tournament, the public page.

## Routes

| Route | Behaviour |
| --- | --- |
| `/admin/results` | Loads the tournaments and moves (`replaceUrl`) to the default one: `defaultResultsTournamentId`. Without tournaments it shows the empty picker. |
| `/admin/results/:tournamentId` | The results of that tournament. The picker navigates between tournaments. |

Both routes use `data: { toolKey: 'draw-planner' }` with `toolGuard`: entering results is part of the draw tool, so whoever can use the planner can use this screen (no new permission key). The menu entry "Resultados" sits under CIRCUITO right after "Planificador de cuadros".

## Inputs / outputs

None (route-level container). The tournament id comes from the `tournamentId` route parameter.

## Dependencies

- `DrawPlannerService` (provided by the page, same service as the draw page): `load` (tournament + stored draw), `loadCourts` (courts of the dialog, cached), `saveMatchResult` (`PUT /api/admin/tournaments/{id}/draw/matches/{matchId}/result`; the stored draw becomes the re-resolved response, so the list refreshes itself).
- `MatchResultDialogComponent` (`../admin-draw-planner-page/match-result-dialog/`): the result dialog, reused unchanged.
- `DrawMatchListComponent` with `resultEntry` and `showCount` (`shared/components/tournament-bracket/draw-match-list/`, S1): the same list renderer as the list mode of the shared bracket, with the match cards (names, scores and the "Cargar / Editar resultado" affordance) and the match count of each round; `buildDrawView` (`draw-view.model.ts`) prepares the matches.
- `DrawStatisticsTableComponent` (`shared/components/tournament-bracket/draw-statistics-table/`, standings statistics S2): "Estadísticas del torneo" of the same draw below the match list, with its own empty state.
- `results-page.rules.ts` (pure, spec `results-page.rules.spec.ts`): default tournament, round groups, status and participant filters, counts.
- `matchResultAvailability` (`core/services/match-result-rules.ts`): a match with a pending participant or a bye cannot take a result.
- `TournamentService` (picker list), `PublicTournamentLinkService` (`tabUrl(slug, 'bracket')`), `NotificationService`, `I18nService`.
- Shared: `ZhSelectComponent` (tournament picker), `ZhOptionCardsComponent` (`variant="chip"`, single: the status filter), `AsyncButtonComponent`, `HelpButtonComponent`, `StatusBadgeComponent`, `LoadingStateComponent`, `ErrorStateComponent`, `EmptyStateComponent`.

## Rules

- Default tournament: the most recent one being played today (started, not ended, status not cancelled / finished), else the next one to start, else the most recent of all.
- Groups: knockout rounds in order and then the third-place match; for a group stage one group per group and matchday ("Grupo A · Fecha 1"); round robin matchdays. Bye matches are left out (they never take a result). Empty groups are hidden once filtered.
- Status filter: Pendientes (scheduled and in progress, the default), Jugados (completed, walkover, retired), Todos. Each chip shows its count for the current search.
- Participant search: display names and member surnames, ignoring case and accents (same rule as the integration API `participant` filter); placeholders ("Ganador R1 P3") never match.
- Result entry: activating a card opens the dialog when both participants are known; otherwise a warning toast (`draws.errors.results.participants_pending`). Saving or clearing refreshes the list from the response; an API error stays in the dialog; a concurrent change (`draws.errors.concurrent_modification`) closes it, warns and reloads the draw.
- Tournament statistics (standings statistics S2): "Estadísticas del torneo" sits below the list whenever a saved draw is shown, over every decided match of every phase; the status filter and the search narrow the list only, never the statistics.
- Refresh ("Actualizar") reads the draw again, for example after results recorded by the integration API, while the list stays on screen.
- Links: "Abrir planificador de cuadros" always; "Ver página pública" only for a published draw of a public tournament with a share slug, otherwise a hint explains when the public page shows the draw.

## States

Picker loading / no tournaments / select; draw loading (only the first load of a tournament), error with retry, tournament not found, no saved draw (empty state with a link to the planner, `data-state="no-draw"`), draw without matches, no match for the filters (with "Limpiar búsqueda" when a search is active), list. A draft draw shows its status badge and a hint that the public sees results only once it is published.

## Business help

Inline hints: how to enter a result and what the highlighted cards mean, the draft notice and the public visibility rule. The help button explains the purpose, the steps (pick, filter, enter, refresh), the "no draw" case and that integrations can record results with an organization API key.

## Accessibility notes

- Picker and toolbar are labelled sections (visually hidden headings); each round is a `section` labelled by its heading; matches are a list.
- The status filter is a native radio group (`zh-option-cards` single mode) with an accessible name; the search input has a visible label.
- Match cards are buttons whose accessible name ends with the entry action; waiting cards stay focusable and explain themselves on activation.
- The external public link has an explicit `aria-label` saying it opens a new tab.

## i18n notes

Keys under `adminResults.*` (page, picker, filters, actions, hints, empty states, help), `admin.results` (menu), `bracket.match.enterResult` / `editResult` / `awaitingParticipants` (cards), and reused `adminDraw.status.*`, `adminDraw.resultDialog.*` and `draws.errors.*`, in es, en and pt.

## Theming notes

Only `--zh-*` semantic tokens; the cards bring their own token-based styles. No hardcoded colors.

## Reuse guidance

- Do not copy the result dialog or the save logic: both come from the draw page (`MatchResultDialogComponent`, `DrawPlannerService`).
- Keep filtering rules in `results-page.rules.ts` and HTTP in `ApiTournamentDrawRepository`.
