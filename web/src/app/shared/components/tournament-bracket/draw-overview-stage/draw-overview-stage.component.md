# DrawOverviewStageComponent (`app-draw-overview-stage`)

## Purpose

Fit-to-screen stage of the draw overview mode (S1 of `odd/tasks/registration-and-admin-polish.md`): it shows a whole draw phase at once in miniature. It measures its projected canvas at natural size and scales it with a CSS transform so the phase fits the stage width and the height budget, times the user zoom.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `fullscreen` | `boolean` | `false` | The overview is fullscreen: the height budget is the screen below the toolbar (measured inside the closest `[data-draw-fullscreen-root]`), at least half the screen. Otherwise 80% of the window height. |
| `zoom` | `number` | `1` | User zoom applied after the fit (`1` = fit). |
| `label` | `string` | `''` | Accessible name of the stage (`role="group"`), the phase title. |

Content: the canvas to scale (projected).

## Outputs

None.

## How the scale is computed

`computeOverviewLayout(content, available, zoom)` in `../draw-overview.rules.ts` (pure, tested):

- fit = `min(1, availableWidth / contentWidth, availableHeight / contentHeight)`, never below `0.3` (below it the compact cards stop being legible: the stage scrolls instead);
- scale = fit \u00d7 zoom (zoom clamped to 0.5\u20133);
- the stage takes the scaled height (capped by the budget), centres a narrower canvas, and becomes scrollable when the scaled canvas is wider than it.

The canvas is absolutely positioned at `inline-size: max-content`, so its layout size (`offsetWidth` / `offsetHeight`, unaffected by transforms) is its natural size and never depends on the stage. A `ResizeObserver` on the stage and on the canvas, plus the window `resize` event, re-measure when the container, the content or the window changes.

## Dependencies

`../draw-overview.rules.ts`. No services.

## Accessibility notes

- `role="group"` named by `label`.
- Focusable (`tabindex="0"`) only while the scaled canvas overflows, so the keyboard can scroll it; otherwise it stays out of the tab order.
- The transform transition is disabled under `prefers-reduced-motion: reduce`.

## Theming considerations

No colours of its own; the focus ring uses the shared `focus-ring` mixin.

## Reuse guidance

Use it to fit any wide draw content on one screen. Keep the content's own layout at natural size (no percentage widths), or the measurement depends on the scale.
