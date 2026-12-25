# Standings statistics

Group and round-robin standings show totals for, against and difference, a whole-tournament statistics table per
participant counts every match, and goal-scored sports record goals with draws, 3-1-0 points and penalties.
Origin: `teams.md` S5. Owner decisions in L2.

## Specs

- **S1** Statistics recorded per participant: "debemos poder registrar partidos jugados, partidos perdidos, partidos ganados, sets (acumulado de games) de diferencias es decir totales, a favor y en contra y para el caso de futbol goles".
- **S2** Where: "Tabla de zonas + resumen del torneo" — "Se suman las diferencias a la tabla de zonas y aparece una tabla de estadísticas del torneo completo por pareja/equipo, que incluye también los partidos de eliminación."
- **S3** Goal-scored sports: "Goles, con empate y puntos 3-1-0" — "Se cargan los goles de cada lado. En zonas se permite el empate y la tabla ordena por puntos, diferencia de gol y goles a favor. En eliminación un empate se define por penales."

## Tasks

- [x] T1 (S1, S2, S3) API: sport scoring kind, draw scoring kind, goal results with draws and penalties, standings with points and goals, tournament statistics, integration API, migration, docs — worker STATS-API — commit: c6a9711
- [x] T2 (S3) Web admin: sport scoring kind in the sports ABM, planner scoring kind, result dialog in goals mode (draws in groups, penalties in knockout) — worker STATS-ADMIN — commit: 08f0a6b, 74c994c
- [x] T3 (S1, S2, S3) Web shared/public: goal scores on match cards/list/overview/detail, standings table with for/against/difference columns (sets and goals variants), tournament statistics table in admin results and the public Resultados tab — worker STATS-VIEW — commit: 1a2f6ed, ecf914e
- [x] T4 (S3) Demo: the multisport futbol demo gets a published round-robin draw with goal results (one draw included) so the owner can see the goals standings — after T1 — commit: 72b070e, 54aa3bc

## Contracts (decision L2)

### Sport scoring kind (T1 ↔ T2)
- Sport DTO (admin sports endpoints and the catalog lists the web reads) gains `scoringKind: "sets" | "goals"`; create/update accept it (optional; default `"sets"`; other values → 400 `sports.invalid_scoring_kind`). Migration seeds `futbol` and `rugby` as `"goals"`, every other sport `"sets"`.

### Draw scoring (T1 ↔ T2, T3)
- Draw request `scoring` body: `{ kind?: "sets" | "goals", thirdSetSuperTiebreak?: boolean }`. When `kind` is absent the API uses the tournament sport's `scoringKind`. Stored draws without `kind` read as `"sets"` (tolerant read; no data rewrite).
- Draw responses (admin and public) `scoring`: `{ kind, bestOf, thirdSetSuperTiebreak }` (`bestOf`/`thirdSetSuperTiebreak` stay as today; meaningless for goals).

### Goal results (T1 ↔ T2, T3)
- Result body (admin `PUT .../draw/matches/{matchId}/result` and the integration record-result body) gains optional `goals: { home, away }` and `penalties: { home, away }` (non-negative integers ≤ 99). For a `"goals"` draw:
  - `completed`: `goals` required, `sets` must be empty. Home > away → `winnerSide: "home"` (and vice versa); the sent `winnerSide` must agree or be omitted. Equal goals: in a group or round-robin match → a draw, `winnerSide: null`, `penalties` must be absent; in a knockout match → `penalties` required, not equal, and decide `winnerSide`.
  - `walkover`: `winnerSide` required, no goals/penalties (counts as 3-0 in goals).
  - `retired` (abandoned): `winnerSide` required, `goals` optional (the score at the stop).
  - `scheduled` / `in_progress`: `goals` optional (live score), no winner.
- For a `"sets"` draw `goals`/`penalties` must be absent. Codes (400): `draws.results.goals_required`, `draws.results.goals_not_allowed`, `draws.results.invalid_goals`, `draws.results.penalties_required`, `draws.results.penalties_not_allowed`, `draws.results.winner_mismatch` (existing code reused if one exists).
- Result response gains `goals` and `penalties` (`{ home, away }`), **omitted when null** (JsonIgnore WhenWritingNull) so set-sport results keep their shape. A draw is `status: "completed"` with no `winnerSide` (null/omitted as today for undecided).
- A draw counts as decided: group completeness, the integration `played` status and the public views treat it as played. Knockout progression still needs a winner (penalties give it).
- Storage: four nullable integer columns on `tournament_draw_match_results` (`home_goals`, `away_goals`, `home_penalties`, `away_penalties`); one EF migration with the sport `scoring_kind` column (default `'sets'`).

### Standings and statistics (T1 ↔ T3)
- Standing rows (`groups[].standings[]`): unchanged for `"sets"` draws (`participantId, played, won, lost, setsFor, setsAgainst, gamesFor, gamesAgainst, position`). For `"goals"` draws they add `drawn`, `goalsFor`, `goalsAgainst`, `points` (win 3, draw 1, loss 0; omitted for sets draws). `lost = played - won - drawn`. Goals order: points, goal difference, goals for, head-to-head for exactly two tied, original order. A walkover counts 3-0 goals.
- Draw responses (admin and public) gain `statistics: [ row ]`: one row per draw participant with at least one decided match, over every decided match of every phase (groups, round robin and knockout), same row shape as the standings of that scoring kind minus `position`, ordered like standings (sets: won, set difference, game difference; goals: points, goal difference, goals for), then display order. Empty array when nothing was played.
- Differences are not sent; the web computes them (`setsFor - setsAgainst`, ...), as the standings table already does.

### Web display (T3)
- Standings table columns, sets: Pos, Pareja/Equipo, PJ, PG, PP, Sets (a favor, en contra, dif.), Games (a favor, en contra, dif.). Goals: Pos, Equipo, PJ, PG, PE, PP, GF, GC, DG, Pts. Abbreviations with `abbr` titles; horizontal scroll on phones, first two columns sticky.
- Match score for goals: `2 – 1`, draws highlighted as "Empate", penalties as `(4–3 pen.)`.
- "Estadísticas del torneo" table (same columns minus Pos, plus rank number) below the draw in the admin results view and in the public Resultados tab.

## Log

- **L1** (user, `teams.md` S5) "debemos dejar anotado que debemos poder registrar partidos jugados, partidos perdidos, partidos ganados, sets (acumulado de games) de diferencias es decir totales, a favor y en contra y para el caso de futbol goles".
- **L2** (user, 2026-12-25) "Arranca ahora pruebo todo junto al finalizar la ronda"; answers: scope "Tabla de zonas + resumen del torneo (Recomendado)", football "Goles, con empate y puntos 3-1-0 (Recomendado)". Hockey is not in the sport catalog; it can be marked `"goals"` when added.
- **L3** (evidence) Integrated on `feature/standings-statistics`: API `c6a9711` (migration `20261225075544_AddGoalScoring`: `sports.scoring_kind` default `'sets'`, futbol and rugby `'goals'`; four nullable goal/penalty columns on results), web `08f0a6b` (sports, planner, result dialog), `1a2f6ed` (scores, standings columns, statistics table), `74c994c` (one goal score type after the parallel merge), `ecf914e` (statistics in admin views, goals in the public schedule, whose parser dropped them), demo `72b070e` (published round-robin goals draw for the futbol demo with 3-1 and 1-1). Independent API verification PASS WITH NOTES: 458 filtered tests and 7 probes; set-sport responses and the integration idempotency hash byte-identical to dev; notes: a missing goal side reads as 0 (as sets already do), level penalties use `draws.results.invalid_goals`, a sport update without `scoringKind` keeps it. Intermittent demo test failures (1 of 6 runs, 0 of 6 on dev) traced to unpooled test databases exhausting local ports (socket error 10048); fixed in the demo tests, pack failures now log the whole exception chain. Checks: API 3800 tests, no pending model changes; web 2502 tests and build. Follow-up: pool the other test databases in `PostgreSqlFixture` too.
