# PublicSchedulePanelComponent

## Purpose

"Programación" view of the public tournament page (`odd/tasks/match-scheduling.md`, S5): the scheduled matches of the published draw grouped by day, each with its time, court, round, participants and, once played, its status and score. A day filter narrows the list when the schedule spans several days.

## Feature context and business intent

Players and their followers need to know when and where each match is played. The organizer schedules the draw in the admin "Cronograma" step and publishes it with the draw; this panel is the visitor's agenda of that schedule. Results appear in place as matches are played.

## Inputs

| Input | Type | Default | Description |
| --- | --- | --- | --- |
| `slug` | `string` | required | Public tournament slug. A new slug loads again with the loading state and clears the day filter. |
| `refreshToken` | `unknown` | `null` | Any value that changes when the schedule may have changed. The tournament page passes the live draw's `updatedAt`, so the schedule reloads with each 30 s draw refresh. |

Content projection: the host's empty state, shown when nothing is scheduled (the page projects its coming-soon block with "La programación todavía no fue publicada.").

## Outputs

None.

## Dependencies

- `PublicTournamentService.getSchedule` → `ApiPublicTournamentRepository.getSchedule` (`GET /api/public/tournaments/{slug}/schedule`, public request; 404 → empty list; rows sorted by date, time and court; malformed rows dropped).
- `buildScheduleDays` and `scheduleRoundLabel` (`public-schedule.view.ts`, pure).
- `formatScheduleDay` / `formatScheduleShortDay` / `formatScheduleTime` (`shared/components/tournament-bracket/match-schedule.format.ts`), shared with the match cards.
- `formatSetsScore` / `formatGoalsScore` / `formatPenalties` / `isGoalsDraw` (`shared/components/tournament-bracket/draw-view.model.ts`), the score rules of the match cards.
- Shared `app-loading-state`, `app-error-state`; `TranslatePipe`, `TranslatePluralPipe`, `MatIcon`.

## States

| State | Rendering |
| --- | --- |
| Loading | First request for the slug: `app-loading-state` (`publicTournaments.schedule.loading`) |
| Error | First request failed: `app-error-state` (`publicTournaments.schedule.errorTitle`) with Retry |
| Empty | No scheduled match (or API 404): projected host content |
| Loaded | Title with the total, day filter (two days or more), one section per day |
| Refresh | A new `refreshToken` reloads quietly: no loading state, the last schedule stays; a failed refresh keeps it. A token change during the first load is ignored (the running request already answers it) |

Rows:

- **Time** (`HH:mm` or the locale's clock, venue-local, in a `<time datetime>`), **court** (when known).
- **Round**: from the draw round key and the match id — `Cuartos de final`, `Final`, `Ronda de 16`, `Tercer puesto`; group matches `Grupo A · Fecha 2` and round robin `Fecha 3` (round number read from `G-{group}-R{n}-M{m}` / `RR-R{n}-M{m}`); an unknown key is shown as sent.
- **Participants**: home `vs` away; a missing name shows "Por definir" in italics.
- **Result**: none → "Por jugar"; otherwise the status (`En juego`, `Finalizado`, `W.O.`, `Abandono`) and the score from the home side (`6-4, 7-6(7-5)`), or the API's text; the winner is bold with a check. A goals result (standings statistics S3: the result carries `goals`) reads `2 – 1`, a shoot-out adds `(4–3 pen.)`, and a completed match level without a winner nor penalties (a group or round-robin draw) shows the "Empate" pill; a live goals score is never a draw.

Day filter: "Todos los días" plus one button per day (`Sáb 26/12` with its match count). Selecting a day shows only that day; a day that leaves the schedule after a refresh falls back to every day.

## Validation rules

None (read-only).

## Accessibility

- The panel is a `section` labelled by its `h2`; each day is a `section` labelled by its `h3`, matches an ordered list.
- The day filter is a `role="group"` labelled "Filtrar por día"; its buttons are toggle buttons (`aria-pressed`) whose accessible name is the long day ("Domingo, 27 de diciembre"); the count badge is `aria-hidden`.
- Icons are decorative; the court has a visually hidden "Cancha:" prefix and the winner a hidden "(Ganador)".
- Buttons are at least 40 px tall with the shared focus ring; transitions are off under `prefers-reduced-motion: reduce`.

## i18n

`publicTournaments.schedule.*` (`title`, `empty`, `loading`, `errorTitle`, `dayFilter`, `allDays`, `matches.one|other`, `versus`, `court`, `pending`), `bracket.round.*`, `bracket.group.title`, `bracket.status.*`, `bracket.tbd`, `bracket.match.winner`, `bracket.match.draw`, `bracket.match.penalties`, in es/en/pt. Day names, day/month order and the clock come from `Intl.DateTimeFormat` for the active locale and follow locale changes.

## Theming

Only `--zh-*` tokens: card surfaces and borders, a `--zh-primary` accent edge on matches still to be played (`--zh-warning` while in progress, `--zh-border-strong` once decided), status pills with the `--zh-*-soft` pairs, the filter track like the page tabs.

## Responsiveness

Phones: time and court in a left column, round, participants and result stacked to the right; the day filter scrolls sideways. From the tablet breakpoint the result moves to a right-aligned third column.

## Reuse guidance

Use it wherever a public surface lists a tournament's schedule; pass the live draw's `updatedAt` as `refreshToken` instead of adding a polling loop. Format schedule dates and times through `match-schedule.format.ts`.
