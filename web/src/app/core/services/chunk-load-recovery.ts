import { DestroyRef, EnvironmentProviders, inject, provideAppInitializer } from '@angular/core';
import { Location } from '@angular/common';
import { NavigationEnd, NavigationError, Router } from '@angular/router';
import { filter } from 'rxjs';

/**
 * Recovery when a deploy replaces the lazy chunks of an open tab: the old bundle asks for chunk files that no longer
 * exist, so the tab does a full navigation to load the new version. A guard keyed by target URL and a time window
 * prevents reload loops; a successful navigation clears it, so the next deploy in the same tab recovers again.
 */

/** Browser messages for a lazy module that failed to load (Chromium, Firefox, Safari) and webpack's chunk error. */
const CHUNK_LOAD_ERROR_PATTERNS: readonly RegExp[] = [
  /failed to fetch dynamically imported module/i,
  /error loading dynamically imported module/i,
  /importing a module script failed/i,
  /loading chunk [\w-]+ failed/i
];

export function isChunkLoadError(error: unknown): boolean {
  if (error === null || error === undefined) {
    return false;
  }

  const candidate = error as { name?: unknown; message?: unknown };
  if (candidate.name === 'ChunkLoadError') {
    return true;
  }

  const message = typeof error === 'string' ? error : String(candidate.message ?? '');
  return CHUNK_LOAD_ERROR_PATTERNS.some(pattern => pattern.test(message));
}

interface ReloadAttempt {
  url: string;
  at: number;
}

export const CHUNK_RELOAD_STORAGE_KEY = 'zh_chunk_reload';
/** Flag of the previous recovery, which was never cleared; removed so it cannot block anything. */
const LEGACY_STORAGE_KEY = 'zh_chunk_reload_once';
export const CHUNK_RELOAD_WINDOW_MS = 60_000;

export class ChunkReloadGuard {
  /** One full navigation per page load, even when the router and the global handler both see the failure. */
  private reloading = false;

  constructor(
    private readonly storage: Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>,
    private readonly now: () => number = () => Date.now(),
    private readonly windowMs = CHUNK_RELOAD_WINDOW_MS
  ) {}

  /**
   * Records an attempt and returns true when a full navigation to `url` should happen; false when this page is already
   * reloading or the same URL was retried within the window (the new version also fails, so stop instead of looping).
   */
  tryReload(url: string): boolean {
    if (this.reloading) {
      return false;
    }

    const last = this.read();
    if (last && last.url === url && this.now() - last.at < this.windowMs) {
      return false;
    }

    try {
      this.storage.setItem(CHUNK_RELOAD_STORAGE_KEY, JSON.stringify({ url, at: this.now() } satisfies ReloadAttempt));
    } catch {
      // Without storage the loop guard cannot survive the reload, so do not reload at all.
      return false;
    }

    this.reloading = true;
    return true;
  }

  /** Called after a successful navigation: the loaded version works, so a later deploy may reload again. */
  clear(): void {
    try {
      this.storage.removeItem(CHUNK_RELOAD_STORAGE_KEY);
      this.storage.removeItem(LEGACY_STORAGE_KEY);
    } catch {
      // storage unavailable
    }
  }

  private read(): ReloadAttempt | null {
    try {
      const raw = this.storage.getItem(CHUNK_RELOAD_STORAGE_KEY);
      if (!raw) {
        return null;
      }

      const parsed = JSON.parse(raw) as Partial<ReloadAttempt>;
      return typeof parsed.url === 'string' && typeof parsed.at === 'number' ? { url: parsed.url, at: parsed.at } : null;
    } catch {
      return null;
    }
  }
}

function createGuard(): ChunkReloadGuard {
  try {
    return new ChunkReloadGuard(window.sessionStorage);
  } catch {
    // sessionStorage can throw when storage is blocked; the guard then never reloads.
    return new ChunkReloadGuard({
      getItem: () => null,
      setItem: () => {
        throw new Error('storage unavailable');
      },
      removeItem: () => undefined
    });
  }
}

/** Shared by the global handler in `main.ts` and the router integration below. */
export const chunkReloadGuard = createGuard();

/** Navigation seam so tests do not leave the page. */
export const chunkReloadNavigator = {
  navigate(url: string): void {
    window.location.assign(url);
  }
};

/** Full navigation to `url` (absolute) once per guard rules. Returns whether a navigation started. */
export function recoverFromChunkLoadError(error: unknown, url: string, guard = chunkReloadGuard): boolean {
  if (!isChunkLoadError(error) || !guard.tryReload(url)) {
    return false;
  }

  chunkReloadNavigator.navigate(url);
  return true;
}

/** Global safety net for lazy imports outside the router (installed before bootstrap). */
export function installChunkLoadRecovery(target: Pick<Window, 'addEventListener'> = window): void {
  target.addEventListener('unhandledrejection', event => {
    if (recoverFromChunkLoadError((event as PromiseRejectionEvent).reason, window.location.href)) {
      (event as PromiseRejectionEvent).preventDefault();
    }
  });
}

/** `withNavigationErrorHandler` handler: a lazy route that failed to load reopens its target URL as a full page. */
export function handleChunkLoadNavigationError(navigationError: NavigationError): void {
  const external = inject(Location).prepareExternalUrl(navigationError.url);
  const target = new URL(external, window.location.origin).href;
  recoverFromChunkLoadError(navigationError.error, target);
}

/** Clears the loop guard after every successful navigation. */
export function provideChunkLoadRecovery(): EnvironmentProviders {
  return provideAppInitializer(() => {
    const router = inject(Router);
    const subscription = router.events
      .pipe(filter(event => event instanceof NavigationEnd))
      .subscribe(() => chunkReloadGuard.clear());
    inject(DestroyRef).onDestroy(() => subscription.unsubscribe());
  });
}
