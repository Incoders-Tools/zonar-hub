# CourtSlotsEditorComponent (`zh-court-slots-editor`)

## Purpose

Editor of a tournament's court slots (match scheduling, S2 of `odd/tasks/match-scheduling.md`): for each tournament day and each court, the windows in which matches can be played. Used by the "Cronograma" step of the draw planner; the schedule engine places matches only inside these windows.

## Inputs and outputs

| Input | Default | Notes |
| --- | --- | --- |
| `days` | `[]` | Tournament days (`YYYY-MM-DD`) in order; the day chips. Without days the editor explains that the tournament needs dates. |
| `courts` | `[]` | `{ id, name }` of the tournament's courts, one lane each. Without courts the editor explains how to add them. |
| `slots` | `[]` | The stored set. A new value (first load, after a save) resets the editor. |
| `saving` | `false` | The host is saving: the save button spins and is disabled. |
| `errorKey` | `null` | Translation key of the last save failure, shown above the save button (`role="alert"`). |
| `inputId` | generated | Prefix of every field id. |

| Output | Payload |
| --- | --- |
| `saved` | The whole set (`CourtSlot[]`), sorted by day, court and start. The host sends it with `PUT .../schedule/slots`, which replaces the set. |

## Behaviour and states

- One day at a time: `zh-option-cards` single chips; each chip's badge is the number of windows of that day.
- Per court: its windows with "Desde" / "Hasta" (`<input type="time">`, 15-minute steps) and a remove button; **Agregar franja** adds four hours from the end of the court's last window (or from 09:00). Quick presets per court and for every court at once: Mañana 9–13, Tarde 14–19, Noche 19–23, Todo el día 9–23 (`COURT_SLOT_PRESETS`); an identical window is not added twice. "Vaciar el día" removes every window of the shown day.
- Copy: "Copiar las franjas del <día> a" (multiple chips of the other days) + **Copiar**: the chosen days get exactly the shown day's windows, replacing theirs.
- Validation (`courtSlotIssues`, mirror of `schedule.invalid_slots`): a court of the tournament, a tournament day, both times, start before end, no overlap on the same court and day (touching windows are fine). The issue shows under the window (`role="alert"`, `aria-invalid`, `aria-describedby`); the footer counts the windows to fix and names their days, so an issue on another day can be found.
- Stored windows of a court or a day the tournament no longer has cannot be shown in a lane: "Quitar las franjas que ya no corresponden" removes them.
- Save ("Guardar franjas") is enabled only with changes, no issues and no save running; without changes the footer says so.

## Dependencies

`ZhOptionCardsComponent`, `AsyncButtonComponent`, `I18nService`, `tournament-schedule.model.ts` (`courtSlotIssues`, `sortCourtSlots`, time helpers), `registration-availability.model.ts` (`availabilityWeekday` for the day labels). Reactive Forms `FormArray` of the whole set.

## Accessibility

Day and copy chips are a radiogroup / group labelled by their label; every time input has a visible label; preset groups and remove buttons name the court in their `aria-label`; hints and errors are text, not color only.

## i18n

`courtSlotsEditor.*` (title, hint, day, presets, add, remove, copy, issues, save, empty states) and `availability.weekday.short.*`, in es, en and pt. `{court}`, `{day}`, `{count}` and `{days}` placeholders are replaced in the template.

## Theming

`--zh-*` tokens only; each court is a lane with a brand rule on the left; time inputs use the shared `form-control` mixin.

## Reuse guidance

Use it for any per-day, per-court time windows of a tournament. The rules live in `core/models/tournament-schedule.model.ts`; keep them there so the API mirror stays in one place.

## Tests

`court-slots-editor.component.spec.ts`: first day and empty lanes, stored windows per day and badge, presets per court and for all courts without repeats, add after the last window and remove, invalid range and overlap block the save with translated messages, copy to other days replaces their windows, emitted set sorted, reset from a new stored set with the host's saving and error, removal of stale windows, no days or courts.
