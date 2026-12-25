# Admin draw scoring, results, standings and statistics

How a draw scores its matches, which results the API accepts, and how standings and the whole-draw statistics are counted (S1, S2 and S3 of `zonar-hub/odd/tasks/standings-statistics.md`).
Code: `ZonarHub.ApiService/Endpoints/Admin/Circuit/Tournaments/MapAdminTournamentDrawEndpoints.cs`, `ZonarHub.Application/Features/TournamentDraws/`, `ZonarHub.Domain/Draws/Results/`.
Persistence: column `sports.scoring_kind`, columns `home_goals`, `away_goals`, `home_penalties` and `away_penalties` of `tournament_draw_match_results`, and the `scoring.kind` of the stored draw documents (migration `AddGoalScoring`).

The draw JSON is the same for the admin endpoints and the [public draw](public-tournaments.md#publicdraw); the admin draw adds separation keys, conflicts, registration ids and result court ids.

## Scoring kind

A draw scores its matches in `sets` (padel, tennis) or in `goals` (football, rugby).

Request (`POST …/draw/preview`, `PUT …/draw`):

```json
{ "options": { "scoring": { "kind": "goals", "thirdSetSuperTiebreak": true } } }
```

- `kind` is optional. When it is absent, or there is no `scoring` section, the draw takes the tournament sport's [`scoringKind`](admin-sports.md); a sport missing from the catalog scores in sets.
- Any other value than `sets` or `goals` (exact, lowercase) is `400 draws.invalid_scoring_kind`, and nothing is saved.
- `thirdSetSuperTiebreak` (default `true`) only matters for sets.

Response: `options.scoring` is `{ "kind": "sets | goals", "bestOf": 3, "thirdSetSuperTiebreak": true }`. `bestOf` and `thirdSetSuperTiebreak` mean nothing for goals. A draw stored before the kind existed reads as `sets`; its stored documents are not rewritten.

## Results

`PUT /api/admin/tournaments/{tournamentId}/draw/matches/{matchId}/result` (and the [integration API](integrations.md#recording-a-result)) take the result body. A goals result carries `goals` and, for a level knockout match, `penalties`, both `{ "home": 0, "away": 0 }` with integers from 0 to 99:

```json
{ "status": "completed", "goals": { "home": 1, "away": 1 }, "penalties": { "home": 4, "away": 3 } }
```

### Sets draws

The set rules are unchanged. `goals` is `400 draws.results.goals_not_allowed` and `penalties` is `400 draws.results.penalties_not_allowed`.

### Goals draws

`sets` must be empty (`400 draws.results.invalid_set`; `sets_not_allowed_for_scheduled` and `sets_not_allowed_for_walkover` for those statuses). Goals or penalties outside 0..99 are `400 draws.results.invalid_goals`.

| Status | Rule |
| --- | --- |
| `completed` | `goals` required (`draws.results.goals_required`). The side with more goals wins, and `penalties` are not allowed (`penalties_not_allowed`). Level goals in a group or round-robin match are a draw: no `penalties`, no winner. Level goals in a knockout match need `penalties` (`penalties_required`) that are not level (`invalid_goals`); the side ahead on penalties wins. |
| `walkover` | `winnerSide` required (`winner_required`); no goals (`goals_not_allowed`) and no penalties. Counts as 3-0. |
| `retired` (abandoned) | `winnerSide` required; `goals` optional (the score when the match stopped); no penalties. |
| `scheduled`, `inProgress` | `goals` optional (the live score); no penalties; no winner (`winner_not_allowed`). |

- `winnerSide` may be omitted when `completed`: the API takes it from the goals, then the penalties. A sent `winnerSide` must be that side, and a draw has none (`400 draws.results.winner_mismatch`).
- A draw is stored as `status: "completed"` with `winnerSide: null`. It counts as decided: the group is complete when all its matches are decided, the integration API lists it as `played`, and the public views show it as played. A knockout match always has a winner, so its progression is unchanged.
- Changing the goals or penalties of a match is a change of outcome: it is locked once the next match has started (`409 draws.results.locked_by_next_match`), like a change of sets or winner. A change of court or times only is never locked.

The result response adds `goals` and `penalties`, each omitted when null, so a sets result keeps its shape:

```json
{ "status": "completed", "sets": [], "winnerSide": "home", "courtName": null, "scheduledAt": null, "startedAt": null,
  "finishedAt": null, "goals": { "home": 1, "away": 1 }, "penalties": { "home": 4, "away": 3 } }
```

## Standings

Each group, and a round robin (the single group `RR`), carries `standings` in position order.

| Kind | Row | Order |
| --- | --- | --- |
| `sets` | `participantId, played, won, lost, setsFor, setsAgainst, gamesFor, gamesAgainst, position` (unchanged) | matches won, set difference, game difference |
| `goals` | the sets row plus `drawn, goalsFor, goalsAgainst, points`; `lost = played - won - drawn`, set and game fields are 0 | points (win 3, draw 1, loss 0), goal difference, goals for |

- Then, when exactly two participants are still tied, the one that won their match goes first; then the group order (round robin: seed order).
- Sets: a walkover counts as won in straight sets at 6-0; a super tie-break deciding set counts as one set and one game. Goals: a walkover counts 3-0; an abandoned match counts its recorded goals.
- Differences are not sent; clients compute them (`setsFor - setsAgainst`, `gamesFor - gamesAgainst`, `goalsFor - goalsAgainst`).

## Statistics

The draw response carries `statistics`: one row per draw participant with at least one decided match, over every decided match of every phase (groups, round robin and knockout).

```json
"statistics": [
  { "participantId": "p2", "played": 3, "won": 2, "lost": 1, "setsFor": 0, "setsAgainst": 0, "gamesFor": 0,
    "gamesAgainst": 0, "drawn": 0, "goalsFor": 6, "goalsAgainst": 5, "points": 6 }
]
```

- A row has the standing row shape of the draw's scoring kind, without `position`; the list order is the rank.
- Order: as the standings of the kind (sets: won, set difference, game difference; goals: points, goal difference, goals for), then the draw's participant order. There is no head-to-head step.
- A knockout match decided on penalties is a win for its winner, with the goals as played.
- `[]` while nothing was played (a preview always has `[]`).
