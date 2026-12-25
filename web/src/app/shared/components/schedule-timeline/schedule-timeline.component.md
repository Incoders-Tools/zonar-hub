# ScheduleTimelineComponent (`zh-schedule-timeline`)

## Purpose

Day view of a match schedule (match scheduling, S5): one lane per court, time running left to right, the court's open windows lit and each match as a block at its start time with its length. Used by the draw planner "Cronograma" step; presentational, it receives translated texts.

## Inputs and outputs

| Input | Default | Notes |
| --- | --- | --- |
| `courts` | `[]` | `{ id, name }`, one lane each, in this order. |
| `blocks` | `[]` | `ScheduleTimelineBlock`: `id`, `courtId`, `start`, `end` (`HH:mm`), `title` (round), `detail` (participants), `locked`, `flagged` (+ `flagLabel`, the reason) and `tone` (round, 0–3). |
| `windows` | `[]` | Open windows of the day (`courtId`, `start`, `end`), drawn lit; the rest of a lane is hatched. |
| `selectedId` | `null` | Block shown as selected (`aria-pressed`). |
| `label` | `scheduleTimeline.label` | Accessible name of the timeline region and the agenda. |

| Output | Payload |
| --- | --- |
| `blockSelected` | The block id; the host opens its edit dialog. |

## Behaviour and states

- The time axis covers whole hours from the earliest window or block to the latest (`timelineRange`), 09:00–23:00 for an empty day. Blocks and windows are positioned in percent of that range, so the grid scales with the number of hours (`--zst-hour-width`) and scrolls sideways; court names stay sticky on the left.
- Blocks show start time, round and participants; a lock icon for locked matches; flagged blocks get a warning outline, a warning icon and their reason in the accessible name. The round tone is a left stripe (`--zh-draw-zone-a..d`), never the text color.
- Below 720px the grid is hidden and the same day is an agenda list ordered by time, then court order (`data-agenda-match`), with an empty message when the day has no matches.

## Accessibility

- Each block is a `button` whose accessible name is "start–end. court. round. participants. reason"; every action (edit, move, lock, unschedule) is reachable from it through the host's dialog, so no drag and drop is needed.
- The scroll region is focusable (`tabindex="0"`, labelled) so keyboard users can scroll it; each lane's block list is labelled by its court name. Decorative icons and the hour axis are `aria-hidden`.

## i18n

`scheduleTimeline.*` (label, court, empty) in es, en and pt; block texts come translated from the host.

## Theming

`--zh-*` tokens only: card and subtle surfaces, `--zh-primary-alpha-*` for the lit windows, `--zh-warning` / `--zh-warning-soft` for flagged blocks and the draw zone tokens for the round stripes. Motion is limited to hover and focus transitions (`control-transition`).

## Reuse guidance

Use it to show any day of court bookings; keep the domain mapping (which matches, labels, conflicts) in the host or in `core/services/draw-schedule-rules.ts`.

## Tests

`schedule-timeline.component.spec.ts`: lanes and hour axis, block position and length, lit windows, texts, lock, flag and accessible name, selection output from grid and agenda, agenda order, selected state, empty agenda.
