# FieldHintComponent

## Purpose

`app-field-hint`: the help text under a form field. A hint that fits on one line is shown inline. A longer one is cut
to one line with an ellipsis, and an "i" toggle opens it whole. Fields in one row then keep their controls and hints
aligned, whatever the length of each hint (production review round 3, S10).

## Inputs

| Input | Type | Default | Description |
| --- | --- | --- | --- |
| `text` | `string` | `''` | Translated hint. Nothing renders when it is empty. |
| `label` | `string` | `''` | Translated field label, added to the toggle's accessible name (`<action>: <label>`). |

## Outputs

None.

## Dependencies

`I18nService` (toggle labels), `MatIcon`.

## Variants and states

- Fits on one line: text only.
- Does not fit: one line with an ellipsis plus the toggle (`aria-expanded="false"`).
- Open: the whole text wraps under the field; the toggle shows `aria-expanded="true"` and closes it again.
- The component measures the text with a `ResizeObserver` (`scrollWidth > clientWidth` while collapsed), so a hint
  that fits a wide column but not a narrow one gets the toggle only when it needs it. Hidden hints, such as those
  inside a closed collapsible section, measure again when they appear.

## Accessibility notes

- The toggle is a native `button type="button"` with `aria-expanded`, `aria-controls` (the text id), a translated
  `aria-label` and `title` (`fieldHint.showMore` / `fieldHint.showLess`, plus the field label), and a focus ring. The icon is
  `aria-hidden`.
- The full text always stays in the page; only its visual height is cut, so screen readers read it whole.

## i18n considerations

`fieldHint.showMore`, `fieldHint.showLess` in es, en and pt. `text` and `label` arrive translated.

## Theming considerations

Only semantic tokens: `--zh-text-secondary` (text), `--zh-text-muted` / `--zh-primary` (toggle), `--zh-primary-soft`
(toggle hover), spacing and radius tokens.

## Reuse guidance

- Use it for every hint under a form field instead of a bare `<span class="…__hint">`. `zh-select` already renders its
  `hint` with it.
- Keep live notes (`role="status"`) and errors (`role="alert"`) outside this component.
- Put it right under the control, inside a field whose label, control and hint are spaced with `--zh-space-xs` (the
  `zh-select` rhythm), so the rows of a grid line up.

## Tests

`field-hint.component.spec.ts`: a short hint inline without a toggle; a long hint on one line with a closed toggle
(`aria-expanded`, `aria-controls`, accessible name), opened and closed; the toggle appears only when the width no longer
fits; generic accessible name without a label; nothing without text.
