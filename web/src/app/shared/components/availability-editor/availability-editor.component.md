# AvailabilityEditorComponent (`zh-availability-editor`)

## Purpose

Admin editor of a registration's availability (S5 of `odd/tasks/registration-and-admin-polish.md`, contract "Availability"): the tournament days and hours the participants can play, or the ones they cannot. Used by the admin create of the registrations workspace. The public wizard has its own player-facing UI over the same model.

## Value

Reactive Forms control (`formControlName` / `[formControl]`). Value: `RegistrationAvailability` (`{ kind: 'available' | 'unavailable', windows: [{ date, start, end }] }`) or `null` when "Sin indicar" is chosen or no window was added.

## Inputs

| Input | Default | Notes |
| --- | --- | --- |
| `startDate`, `endDate` | `null` | Tournament dates; the day select offers every day between them (at most 31). Without dates the editor explains that windows need them. |
| `inputId` | generated | Prefix of every field id. |
| `legendKey` | `availabilityEditor.legend` | Translation key of the fieldset legend. |

## Validation

Also an `NG_VALIDATORS` provider: invalid values give `{ availability: RegistrationAvailabilityIssues }`, mirroring the API (`registrationAvailabilityIssues`): window inside the tournament dates, start before end, at most 20 windows, no overlap on the same day (touching windows are fine). The issue of a window shows under it once the person left or changed a field (`role="alert"`, `aria-invalid`, `aria-describedby`). New tournament dates validate again.

## Behaviour and states

- Kind: `zh-option-cards` single chips — Sin indicar, Pueden jugar, No pueden jugar.
- Windows: day (`zh-select`), from and to (`<input type="time">`, 15-minute steps), remove. **Agregar horario** adds the first unused day at 18:00–22:00; disabled at 20 windows with its reason.
- Hints: kind explanation, no windows yet (stays "not given"), no tournament dates, maximum reached.

## Dependencies

`ZhOptionCardsComponent`, `ZhSelectComponent`, `I18nService`, `registration-availability.model.ts`.

## Accessibility

A `fieldset` with a `legend`; the kind chips are a radiogroup labelled by it; every field has a visible label; the remove button has an `aria-label`.

## i18n

`availabilityEditor.*` (legend, `kind.*`, `hint.*`, day, from, to, add, remove, `noDates`, `noWindows`, `maxWindows`, `issues.*`) and `availability.weekday.short.*` for the day labels, in es, en and pt.

## Theming

`--zh-*` tokens; the time inputs use the shared `form-control` mixin, the rows the subtle surface and the invalid control token.

## Reuse guidance

Use it wherever an admin edits an availability (a future admin edit or the scheduler). Summaries and rules live in `core/models/registration-availability.model.ts` (`availabilityCompactText`, `registrationAvailabilityIssues`, `tournamentDays`).

## Tests

`availability-editor.component.spec.ts`: null by default, kind and windows, tournament days only with weekday labels, invalid range shown after leaving the field, overlap, stored value and removal, back to "not given", new tournament dates, no dates, 20-window limit.
