# AppUpdateBannerComponent

## Purpose

Non-blocking notice that a newer version of the web app is deployed (S10): "Hay una versión nueva — Actualizar".
The button reloads the page now; if the user ignores it, `AppUpdateService` reloads on the next router navigation.
Behavior and loop guard: `docs/architecture/new-version-recovery.md`.

## Inputs / outputs

None. It reads `AppUpdateService.visible()` and calls `reloadNow()` and `dismiss()`.

## Dependencies

- `AppUpdateService` (`core/services/app-update.service.ts`).
- `TranslatePipe`, `MatIcon`.
- Hosted once by `AppComponent`, next to the toast container. Do not add it to layouts or pages.

## Variants and states

| State | Rendering |
| --- | --- |
| Current version (default, dev, tests) | Nothing. |
| New version found | Floating card at the bottom center: icon, message, "Actualizar" button, close button. |
| Dismissed | Nothing; the reload on the next navigation still happens. |

## Accessibility notes

- `role="status"` with `aria-live="polite"`: announced without moving focus; no backdrop, the page stays usable.
- The close button is labelled by `appUpdate.dismiss`; both buttons show the shared focus ring on keyboard focus.

## i18n considerations

Keys `appUpdate.message`, `appUpdate.action`, `appUpdate.dismiss` in es, en and pt.

## Theming considerations

Tokens only: elevated surface, subtle border, `--zh-elevation-lg`, primary button (`--zh-primary`, `--zh-on-primary`),
`--zh-z-popover`. The entrance motion is removed under `prefers-reduced-motion`.

## Reuse guidance

App-wide notices about the app itself (not about user actions) belong here; user feedback uses `NotificationService`
toasts.
