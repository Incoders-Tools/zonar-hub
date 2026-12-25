# Admin match schedule API

Court slots and the day, time and court of each draw match (S2, S3 and S5 of `zonar-hub/odd/tasks/match-scheduling.md`): the admin gives each court its days and hours, the API places the matches, and the admin can move them by hand before publishing.
Code: `ZonarHub.ApiService/Endpoints/Admin/Circuit/Tournaments/MapAdminTournamentScheduleEndpoints.cs`, `ZonarHub.Application/Features/TournamentSchedules/`, `ZonarHub.Domain/Scheduling/`.
Persistence: tables `tournament_court_slots` and `tournament_match_schedules`, column `tournaments.match_duration_minutes` (migration `AddMatchScheduling`).

## Access

Every route requires the `AdminOrAbove` policy and applies the same tournament rule as the draw endpoints: an unknown tournament returns `404 tournaments.not_found`, a tournament outside the caller's tenant `403 tournaments.forbidden`, before anything else. Errors are RFC 7807 problems with `code` and `detail` (`schedule.errors.*`).

## Routes

All routes are under `/api/admin/tournaments/{tournamentId}/schedule`.

| Route | Result |
| --- | --- |
| `GET …/slots` | `200 { items: [CourtSlot] }` |
| `PUT …/slots` | `200 { items: [CourtSlot] }`, `400 schedule.invalid_slots` |
| `GET …/` | `200 Schedule`, `404 draws.not_found` |
| `POST …/generate` | `200 Schedule`, `404 draws.not_found` |
| `PUT …/matches/{matchId}` | `200 ScheduleEntryUpdate`, `400 schedule.invalid_entry`, `404 schedule.unknown_match`, `404 draws.not_found` |
| `DELETE …/matches/{matchId}` | `204`, `404 schedule.unknown_match`, `404 draws.not_found` |

Dates are `YYYY-MM-DD` and times `HH:mm` (24 h), the tournament's local wall-clock times; they are parsed exactly. The slot routes do not need a draw.

## Match duration

Every match lasts the tournament's `matchDurationMinutes`: 15 to 300 minutes, 90 by default. It is part of the admin tournament (`GET`, `POST` and `PUT /api/admin/tournaments`); a create without it stores 90, an update without it keeps the stored value, and a value outside 15..300 returns `400 tournaments.invalid_match_duration`. Migration `AddMatchScheduling` set existing tournaments to 90.

## Court slots

```json
{ "items": [ { "courtId": "…", "date": "2026-06-01", "start": "09:00", "end": "13:00" } ] }
```

- `PUT` replaces the whole set with the body (an empty `items` clears it) and returns it as `GET` does.
- Each `courtId` must be one of the tournament's courts, the list of `GET /api/admin/tournaments/{id}/draw/courts`: its selected courts, else the active courts of its complex.
- Each `date` must be inside the tournament's start and end dates, and `start` before `end`. At most 500 slots. Two slots of one court and date may touch but not overlap.
- Any failure, a missing `items` list or a malformed value is `400 schedule.invalid_slots` and writes nothing.
- `GET` lists the slots ordered by date, start, then court name. Stored slots of courts the tournament no longer uses, or outside its dates, are not listed and the scheduler ignores them.

## Schedule

```json
{
  "items": [ { "matchId": "KO-R1-M1", "courtId": "…", "date": "2026-06-01", "start": "09:00", "end": "10:30", "locked": false } ],
  "unplaced": [ { "matchId": "KO-R2-M1", "reason": "no_slot | participant_unavailable | waiting_for_previous_round" } ]
}
```

- `items` are the stored entries, ordered by date, start, then match order. `end` is `start` plus the match duration the entry was placed with.
- `unplaced` lists, in match order, the playable matches without an entry that the scheduler cannot place around every stored entry, with the reason. A match unscheduled by hand that still fits is not listed: generating places it.
- Entries of matches the draw no longer has are ignored. Byes are never scheduled.

### Generate

`POST …/generate` with the optional body `{ "keepLocked": true }` (the default) places the draw's playable matches with the deterministic scheduler and replaces the stored entries with the result. With `keepLocked` the locked entries stay where they are; with `false` every match is placed again, unlocked. The same draw, slots, duration, availability and locked entries always give the same schedule.

The scheduler places the matches one at a time in playing order (phase, round, match number):

1. **Round order.** A match is placed only after every match feeding it ends: a knockout match after the matches whose winner or loser it receives, the first knockout round of groups-then-knockout after every match of its groups, and a round robin or group match after each participant's previous matchday. When a feeder has no entry, the match is `waiting_for_previous_round`.
2. **Earliest free court slot.** The whole match (start plus the duration) must fit one court slot on a free court. The earliest start wins; between equal starts, the court that comes first by name.
3. **One match at a time.** A participant never plays two matches at overlapping times.
4. **Availability.** A participant imported from a registration (draw participant `registrationId`, set by `GET …/registrations/draw-participants`) plays inside one of its `available` windows, or outside every `unavailable` window. A registration without availability (or `available` without windows) does not restrict, and neither do draws saved without registration ids. Participants not known yet (a knockout slot waiting for its previous round) are not checked.
5. **Rest (soft).** When a later start of the same day leaves every known participant one match duration away from its other matches, the earliest such start is taken. Otherwise the earliest start is kept: in a zone of three one pair plays twice in a row. Rest never moves a match to another day.
6. **Locked entries** are kept and block their court and participants, even outside every slot.

A match that cannot be placed is `participant_unavailable` when some free court time would fit it but for availability, otherwise `no_slot`.

### Manual moves

`PUT …/matches/{matchId}` with `{ "courtId": "…", "date": "2026-06-01", "start": "10:00", "locked": false }` stores the match there and returns:

```json
{ "matchId": "KO-R1-M2", "courtId": "…", "date": "2026-06-01", "start": "10:00", "end": "11:30", "locked": false, "warnings": ["court_busy"] }
```

- The move is stored even when it breaks a rule. `warnings` lists, in this order: `court_busy` (another entry on the court overlaps), `outside_slot` (not inside a slot of that court and date), `participant_unavailable` (outside a known participant's availability), `participant_busy` (a known participant plays another overlapping entry) and `before_previous_round` (a match feeding it ends after it starts). It is `[]` when nothing is broken.
- `locked: true` keeps the entry when the schedule is generated again with `keepLocked`.
- `400 schedule.invalid_entry` for a missing or ineligible court, a date outside the tournament, a malformed date or time, or an end past midnight; `404 schedule.unknown_match` for a match the draw does not have or a bye.

`DELETE …/matches/{matchId}` removes the match's entry (`204`, also when it had none).

## Consistency with the draw

- Saving the draft draw again deletes, in the same transaction, the entries of matches the new structure does not have or that became byes; entries of matches it keeps stay. Deleting the draft deletes every entry; the slots stay.
- Recording a match result never changes the schedule. The result's own `courtName` and `scheduledAt` stay separate from the schedule.
- Deleting a court deletes its slots and entries; deleting the tournament deletes all of them.
- Writes are last-write-wins: two admins editing the schedule at once do not get a concurrency error.

## Public

When the draw is published, `GET /api/public/tournaments/{slug}/schedule` lists the scheduled matches and the public draw carries each match's `schedule`; see [public tournaments](public-tournaments.md).
