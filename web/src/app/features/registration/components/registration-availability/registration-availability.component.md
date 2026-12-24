# RegistrationAvailabilityComponent

## Purpose

Captures when the pair, player or team being registered can, or cannot, play (`odd/tasks/registration-and-admin-polish.md`, S5; the availability capture of `odd/tasks/match-scheduling.md` T3 brought forward). The organizer uses it to schedule matches. It is optional: the copy says it helps the organizer, and the wizard offers "Seguir sin indicar".

## Why not the shared availability selector

`shared/components/availability-selector` models weekdays with morning/afternoon/evening flags and notes, and is not used by any screen. The API contract is a list of dated windows (`{ date, start, end }`) inside the tournament dates, with a kind. The shapes do not map, so this component lives in the registration feature. The admin registration screen (T5) can reuse the model helpers in `core/models/registration-availability.model.ts`.

## Contract

`ParticipantAvailability` (`core/models/registration-availability.model.ts`):

```ts
{ kind: 'available' | 'unavailable', windows: [{ date: 'YYYY-MM-DD', start: 'HH:mm', end: 'HH:mm' }] }
```

API rules, mirrored by `availabilityWindowProblem`: windows inside the tournament dates, `start < end`, at most `AVAILABILITY_MAX_WINDOWS` (20), no overlapping windows on the same date (touching windows are fine). The API answers `400 public_registrations.invalid_availability` otherwise; the wizard translates it.

## Inputs / outputs

| Name | Type | Use |
|---|---|---|
| `startDate` | `string` (required) | First tournament day, `YYYY-MM-DD` |
| `endDate` | `string` (required) | Last tournament day; an end before the start lists the start day only |
| `disabled` | `boolean` | Disables every control |
| `value` | `model<ParticipantAvailability>` | Two-way value; starts with `emptyAvailability()` (`available`, no windows) |

## Behaviour

- Kind: two `zh-option-cards` cards, "Indicar cuándo podemos jugar" and "Indicar cuándo NO podemos jugar". Switching keeps the windows and changes their meaning and the list title ("Pueden jugar" / "No pueden jugar"); unavailable windows show struck through.
- Days: one `zh-option-cards` chip per tournament day (`tournamentDays`), multiple choice, labelled with the short weekday, day and month in the active locale. A one-day tournament starts with its day chosen.
- Quick add: "Mañana" 08:00–12:00, "Tarde" 12:00–18:00, "Noche" 18:00–23:00 (`AVAILABILITY_PRESETS`) add that range to every chosen day at once.
- Custom: "Desde" / "Hasta" native time inputs (15-minute steps) and "Agregar horario".
- An add is all or nothing: the first broken rule over all chosen days shows as an alert (`noDay`, `invalidTime`, `outsideDates`, `startNotBeforeEnd`, `overlap`, `tooMany`) and nothing is added. At 20 windows every add control is disabled with the limit explained.
- List: windows grouped by day, sorted by date and start, each with a remove button named after the window. The counter reads "n de 20 horarios".

## States

| State | Description |
|---|---|
| Empty | Dashed note "Todavía no agregaste horarios." |
| With windows | Days with their window chips |
| Problem | Alert with the broken rule; the value is unchanged |
| Full | Add controls disabled with "Podés indicar hasta 20 horarios." |

## Accessibility

- The kind is a radiogroup and the days a group, both named by their visible labels; time inputs have bound labels.
- Presets carry an accessible name with the range and the target ("Agregar Mañana (08:00 a 12:00) a los días elegidos").
- Problems use `role="alert"`; adds and removals are announced in a visually hidden `role="status"`.
- Remove buttons are 32 px with a visible focus ring and an accessible name with day and range.

## i18n

`registration.public.availability.*` (`kindLabel`, `kind.*`, `addTitle`, `days`, `daysHint`, `presets`, `preset.*`, `presetLabel`, `from`, `to`, `add`, `listAvailable`, `listUnavailable`, `empty`, `count`, `remove`, `added`, `removed`, `problem.*`). Day labels use `Intl.DateTimeFormat` with the active locale.

## Theming

`--zh-*` tokens only: the builder sits on `--zh-surface-muted`, presets and the add button use `--zh-primary` accents, window chips `--zh-primary-soft`. Works on court-energy, clay-match and night-arena.

## Reuse guidance

Use it wherever a participant states availability for a dated event. For admin display or editing of the same contract, reuse the model helpers and this component's value shape.
