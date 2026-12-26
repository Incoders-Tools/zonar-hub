# PublicDrawPanelComponent

## Purpose

Draw area of the public pages (D10, S1, S5): renders the live published draw of a tournament with the shared bracket view, the "updated at" time and a discreet refresh-error note.

## Feature context and business intent

Visitors follow a tournament's draw and results while it is played. The panel shows what the API last returned and never blanks it during the periodic refresh, so a slow or failed refresh does not hide the draw.

## Inputs

| Input | Type | Default | Description |
| --- | --- | --- | --- |
| `mode` | `'bracket' \| 'list' \| 'overview' \| null` | `null` | View the host imposes for its context (the results tab passes `list`), applied whenever it changes; `null` shows the mode the visitor picked during this visit, Cuadro (`bracket`) until they pick another one. A mode remembered in the browser (`zh.drawView.mode`) is never restored here (`odd/tasks/production-review-round-4.md` S4), so every visit opens in Cuadro and Completo and Pantalla completa only show on the visitor's click. The visitor can still switch inside the view. |
| `showStatistics` | `boolean` | `false` | Shows "Estadísticas del torneo" below the draw (`showStatistics` of `app-tournament-bracket`, `odd/tasks/standings-statistics.md` S2). The results tab passes `true`. |

Content projection: the host's empty state, shown when the tournament has no published draw.

## Outputs

None. Retry calls `PublicDrawLiveService.retry()`.

## Dependencies

- `PublicDrawLiveService` (`core/services/public-draw-live.service.ts`), which the host page must provide (`providers: [PublicDrawLiveService]`) so polling stops with the page. It reads the draw through `PublicTournamentService.getDraw` → `ApiPublicTournamentRepository.getDraw` (`GET /api/public/tournaments/{slug}/draw`, public request, 404 → `null`).
- Shared `app-tournament-bracket` (non-interactive), `app-loading-state`, `app-error-state`.

## States

| Live state | Rendering |
| --- | --- |
| `idle` / `loading` | `app-loading-state` (first request only) |
| `error` | `app-error-state` (`publicTournaments.draw.errorTitle`, the error key) with Retry |
| `loaded`, no draw | Projected host content |
| `loaded`, draw | Status row ("updated at HH:mm") and the bracket |
| `loaded`, refresh failed | Same, plus the note `publicTournaments.draw.refreshError` with Retry (disabled while a request runs) |

## Live behaviour (`PublicDrawLiveService`)

- `start(slug)`: first request (`loading`), then one request 30 s after each answer while `document.visibilityState` is not `hidden`.
- Hidden page: the pending timer is cleared. Visible again: request at once if the last request is 30 s old or more, otherwise wait for the rest of the interval.
- `stop()`, destroy or a new `start`: timers and the visibility listener are removed; answers still in flight are ignored.
- A failed refresh keeps the last draw; the next success clears the note.
- A failed first load keeps polling, so the panel recovers on its own when the API is back.

## Validation rules

None (read-only).

## Accessibility

- The refresh note has `role="status"`, so screen readers announce it once. The "updated at" label is not a live region, to avoid an announcement every 30 s.
- Retry is a real `button` with a visible focus ring.
- Icons are `aria-hidden`.
- Phones (below 600 px, round 4 S3): the status row aligns to the start, the bracket's view toggle spans the width with buttons at least 44 px tall, and the overview zoom controls are hidden (a phone pinches to zoom) unless the view is already fullscreen. Pantalla completa stays visible in Completo as a compact button (icon and label, at least 44 px tall) below the view toggle, so the visitor can choose it (round 4 S4); it is never entered automatically. These rules reach into `app-tournament-bracket` with `::ng-deep` under `.public-draw-panel`, so the backoffice keeps its toolbar.

## i18n

`publicTournaments.draw.loading`, `.errorTitle`, `.updatedAt` (`{time}` = `HH:mm`, local time), `.refreshError`, and `common.retry`, in es/en/pt. The label follows locale changes.

## Theming

Only `--zh-*` tokens (muted text, warning icon, link color).

## Reuse guidance

Use it for any public surface that shows a tournament's draw: provide `PublicDrawLiveService` in the page, call `start(slug)`, and project the page's own empty state. Do not add a second polling loop.
