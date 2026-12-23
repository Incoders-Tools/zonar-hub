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
