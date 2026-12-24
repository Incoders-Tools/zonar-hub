# DateInputComponent

## Purpose

Shared date field that shows and accepts dates in the user's preferred format (`DateFormatService`, default
`dd/MM/yyyy`) and stores ISO dates (`yyyy-MM-dd`). A button opens the browser calendar through a hidden native date input.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `min` | `string \| null` | `''` | ISO lower bound for the calendar |
| `max` | `string \| null` | `''` | ISO upper bound for the calendar |
| `hasError` | `boolean` | `false` | Invalid look and `aria-invalid` on the text field |
| `externalDisabled` | `boolean` | `false` | Disables the field in addition to the form control |

## Outputs

None. Implements `ControlValueAccessor`: the value is the ISO string, `''` when empty. A typed date is emitted once it is
complete and valid; clearing the text emits `''`.

## Dependencies

- `DateFormatService` — preferred display format
- `TranslatePipe` — calendar button label

## Variants and states

- Empty: placeholder is the format in lower case (`dd/mm/yyyy`)
- Filled, invalid (`hasError`), disabled (form control or `externalDisabled`)
- Hover, focus (brand ring with a soft glow) from the shared `form-control` mixin

## Accessibility notes

- The text field is named by the format placeholder; the consumer's `<label for>` is not linked (known gap).
- The calendar button is a pointer shortcut (`tabindex="-1"`) named by `controls.date.openCalendar`; keyboard users type
  the date. The hidden native input is `aria-hidden`.

## Translation notes

- `controls.date.openCalendar` — calendar button label and tooltip (es/en/pt)

## Theming notes

Uses the shared `form-control` and `form-control-invalid` mixins (`--zh-control-*` tokens), so it matches zh-select and
native inputs in height, radius, border, focus ring and invalid state. The calendar glyph is a CSS mask painted with
`currentColor` (`--zh-text-secondary`, brand on hover); no emoji.

## Test expectations

- Uses the shared control height, radius and font size
- Shows an ISO value in the preferred format and emits a typed date as ISO
- Calendar button has a translated label and no emoji
- `hasError` sets `aria-invalid`; disabling the control disables the field

## Reuse guidance

```html
<app-date-input formControlName="birthDate" [max]="today" [hasError]="isFieldInvalid('birthDate')" />
```
