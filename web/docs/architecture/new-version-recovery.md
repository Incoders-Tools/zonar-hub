# New version recovery

A deploy replaces the hashed lazy chunks (`chunk-XXXX.js`). A tab opened before the deploy still runs the old bundle
and asks for chunk files that no longer exist, so a lazy route or component fails to load. The tab then does a full
navigation, which loads the new `index.html` (served `no-cache`) and the new bundle.
Code: `src/app/core/services/chunk-load-recovery.ts`, wired in `src/main.ts` and `src/app/app.config.ts`.

## What counts as a failed chunk

`isChunkLoadError` matches the lazy-module errors of every browser and webpack's chunk error:

| Source | Message or name |
| --- | --- |
| Chromium | `Failed to fetch dynamically imported module` |
| Firefox | `error loading dynamically imported module` |
| Safari | `Importing a module script failed` |
| webpack | `ChunkLoadError`, `Loading chunk N failed` |

Any other error (HTTP failures, `Failed to fetch` from `fetch`) is left alone.

## Where it recovers

- **Router**: `withNavigationErrorHandler(handleChunkLoadNavigationError)` opens the navigation target (with its query
  string, through the base href) as a full page.
- **Everything else**: the `unhandledrejection` listener installed in `main.ts` before bootstrap reloads the current URL
  for lazy imports outside the router.

## Loop guard

`ChunkReloadGuard` stores the last attempt in `sessionStorage` (`zh_chunk_reload`, `{ url, at }`):

- A page load starts at most one full navigation, even when the router and the global listener both see the failure.
- The same URL is not retried within 60 seconds: if the new version fails too, the error surfaces instead of looping.
- Every successful navigation (`NavigationEnd`) clears the guard, so the next deploy in the same tab recovers again.
  It also removes the old `zh_chunk_reload_once` flag, which was never cleared and blocked every later recovery.
- When the attempt cannot be stored (blocked storage), it does not reload, because nothing would stop a loop.

## Why it matters

A tab left on the old bundle also lacks later fixes, such as session renewal ([session-renewal.md](session-renewal.md)):
in production it showed screens that did not open and `401` errors on every admin call until a manual reload.

## New-version notice (S10)

Chunk recovery only helps once a lazy chunk fails. A tab that never loads a new chunk keeps the old bundle (and its
bugs) indefinitely, so the app also checks for a newer deploy.
Code: `src/app/core/services/app-update.service.ts` (`AppUpdateService`), banner
`src/app/shared/components/app-update-banner`, started and hosted by `AppComponent`.

- **Version**: the content-hashed `main-XXXXXXXX.js` (`outputHashing: all`). The running one comes from the page's
  `<script>` tags; the deployed one from `index.html` (under the base href) fetched with `cache: 'no-store'` (nginx
  also serves it `no-cache`). No build step or `version.json` is needed.
- **When**: every 5 minutes and when the tab becomes visible (`visibilitychange`). Checks stop once a newer version is
  found. A failed request is ignored until the next check.
- **Notice**: a non-blocking banner at the bottom, "Hay una versión nueva — Actualizar" (`appUpdate.*`, es/en/pt,
  `role="status"`). The button reloads now; the close button hides the banner.
- **Reload on navigation**: the next router navigation (`NavigationStart`) becomes a full navigation to its target URL
  (`location.assign`, through the base href), so the destination opens on the new bundle.
- **Loop guard**: the version the tab reloads for is stored in `sessionStorage` (`zh_app_update_reload`). A page that
  still runs another bundle after that reload (a stale cache) never announces or reloads for that version again; a
  later deploy (another hash) is announced normally. When the new bundle runs, the mark is cleared. Without storage the
  banner is shown but navigation never reloads.
- **Off in development and tests**: enabled only in production builds (`!isDevMode()`) and when the page runs a hashed
  `main-*.js`, so `ng serve` (`main.js`) and Karma never check. Tests enable it with `APP_UPDATE_OPTIONS`
  (`{ enabled: true }`) and replace the browser side effects with `APP_UPDATE_ENVIRONMENT`.
