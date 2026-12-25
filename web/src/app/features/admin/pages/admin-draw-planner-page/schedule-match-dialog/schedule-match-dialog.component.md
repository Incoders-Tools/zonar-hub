# ScheduleMatchDialogComponent (`app-schedule-match-dialog`)

## Purpose

Places or moves one match of the draw schedule by hand (match scheduling, S5): court, day, start time and lock. Opened from a timeline block or from the "Programar" button of an unplaced match in the "Cronograma" step.

## Inputs and outputs

| Input | Notes |
| --- | --- |
| `match` (required) | `ScheduleMatchInfo`: round label and participant names. |
| `entry` | The current entry, or `null` when the match is not scheduled. |
| `courts` | Tournament courts (`zh-select`). |
| `days` | Labelled day options (`zh-select`). |
| `defaultDate` | Day preselected for a match that is not scheduled (the day shown in the timeline). |
| `durationMinutes` | Match duration: the end shown under the start time. |
| `saving`, `errorKey` | Save in progress and the translated API failure. |
| `warnings` | Warnings of the match's last saved move, translated with `adminSchedule.warnings.*`. |

| Output | Payload |
| --- | --- |
| `submitted` | `ScheduleMatchUpdate` (`{ courtId, date, start, locked }`), the body of `PUT .../schedule/matches/{matchId}`. |
| `unscheduled` | Take the match off the schedule (`DELETE`); only when it has an entry. |
| `cancelled` | Close without changes. |

## Behaviour

- Defaults: the stored court, day, start and lock; a match without an entry starts on `defaultDate`, locked (a manual placement is meant to stay when the schedule is generated again).
- Save is enabled once court, day and a valid start are set ("Elegí cancha, día y hora de inicio para guardar." explains it otherwise).
- Rules are not enforced here: a move that clashes with another match, a slot or the availability is saved by the API and its warnings are shown by the step and, on reopening, in this dialog. The hint `adminSchedule.dialog.rulesHint` says so.

## Accessibility

`role="dialog"`, `aria-modal`, labelled by the match; Escape and the backdrop cancel (not while saving); every field has a visible label; the lock is the shared `zh-switch`.

## i18n

`adminSchedule.dialog.*` and `adminSchedule.warnings.*`, plus `adminDraw.resultDialog.versus` and `common.cancel`, in es, en and pt.

## Theming

Same panel and overlay tokens as the result dialog; warnings use `--zh-warning` / `--zh-warning-soft`.

## Tests

`schedule-match-dialog.component.spec.ts`: stored values and computed end, court and day options, emitted move, unscheduled match defaults and disabled save, translated warnings and API error, unschedule and cancel guarded while saving.
