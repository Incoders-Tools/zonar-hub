# DrawSchedulePanelComponent (`app-draw-schedule-panel`)

## Purpose

"Cronograma" step of the draw planner (match scheduling, S2 and S5 of `odd/tasks/match-scheduling.md`): schedules the matches of the saved draw on the tournament's courts and time slots, and lets the admin adjust it by hand before (or while) the draw is published.

## Inputs and outputs

| Input | Notes |
| --- | --- |
| `tournament` (required) | Dates (the days), id and `matchDurationMinutes`. |
| `draw` (required) | The saved draw (`DrawPlannerService.draw`), never an unsaved preview. |
| `courts`, `courtsStatus` | Tournament courts from `GET draw/courts` (`DrawPlannerService.loadCourts`). |

| Output | Payload |
| --- | --- |
| `courtsRetried` | The courts failed to load and the admin asked to retry. |

## Dependencies

- `DrawScheduleService` (provided by the step, `core/services/draw-schedule.service.ts`): slots, schedule and last-move warnings; calls `ApiTournamentScheduleRepository` (`schedule/slots`, `schedule`, `schedule/generate`, `schedule/matches/{matchId}`) and `ApiTournamentAdminRepository.update` for the duration.
- `draw-schedule-rules.ts` (pure): schedulable matches with labels (`scheduleMatches`, byes left out), conflicts (`scheduleConflicts`), matches without an entry (`openScheduleMatches`), days (`scheduleDays`).
- Shared: `zh-court-slots-editor`, `zh-schedule-timeline`, `zh-option-cards` (day chips), `zh-switch`, `app-async-button`, loading / error / empty states. `ScheduleMatchDialogComponent` (`../schedule-match-dialog/`).

## Sections and actions

| Section | Action | Rules |
| --- | --- | --- |
| Match duration | "Guardar duración" | Integer 15–300 (`adminSchedule.duration.invalid` otherwise); enabled when it differs from the saved value. Saved on the tournament (`matchDurationMinutes`). |
| Court slots | "Guardar franjas" (editor) | `PUT schedule/slots` with the whole set; a refusal (`schedule.errors.invalid_slots`) shows inside the editor. |
| Generate | "Generar cronograma" + "Mantener los partidos fijados" (on by default) | `POST schedule/generate { keepLocked }`. Disabled without matches or without saved slots, with the reason. The toast counts scheduled and unplaced matches (warning when some have no place). |
| Schedule | Day chips (badge = matches that day), timeline, agenda on small screens | A block opens the edit dialog. Conflicts found in the schedule (same court, or a participant, at the same time) and the warnings of the last manual moves outline the block, with a count above the timeline. |
| Edit dialog | Save / "Quitar del cronograma" | `PUT schedule/matches/{matchId}`: the dialog closes, the timeline shows the day of the move, and the returned warnings (`court_busy`, `outside_slot`, `participant_unavailable`, `participant_busy`, `before_previous_round`) are listed above the timeline and on reopening the match; they never block. `DELETE` unschedules. Failures keep the dialog open with the translated error. |
| Unplaced matches | "Programar" per match | Every schedulable match without an entry, with its translated reason (`no_slot`, `participant_unavailable`, `waiting_for_previous_round`, or "Sin programar" after a manual removal). |

Drag and drop is not offered: every move has a keyboard path through the dialog.

## States

Loading (`app-loading-state`), load error with retry (`app-error-state`), courts loading / error with retry, no slots, no matches, nothing scheduled yet (`app-empty-state`), schedule with conflicts, unplaced list, last-move warnings.

## Business help

The intro says the schedule is published with the draw (or, when published, that changes show on the public page). The page help has a "Cronograma" section (duration, slots, generate, edit, publication).

## Accessibility

Sections are labelled by their headings; the summary and hints are `status` regions; errors are `alert`s; see the timeline and dialog docs for the blocks and the dialog.

## i18n

`adminSchedule.*`, `courtSlotsEditor.*`, `scheduleTimeline.*`, `schedule.errors.*` and `bracket.round.*` / `bracket.tbd` for the match labels, in es, en and pt.

## Theming

`--zh-*` tokens only; warnings use `--zh-warning` / `--zh-warning-soft`.

## Tests

`draw-schedule-panel.component.spec.ts`: load and empty state, load error and retry, duration validation and save, slots save and refusal, generate disabled without slots, generate with `keepLocked` and the unplaced reasons, regenerate everything, clash highlighting, move with warnings (not blocking, flagged, shown again in the dialog), failed move, place an unplaced match and unschedule.
