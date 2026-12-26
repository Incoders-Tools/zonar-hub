import { DestroyRef, Injectable, InjectionToken, NgZone, computed, inject, isDevMode, signal } from '@angular/core';
import { Location } from '@angular/common';
import { NavigationStart, Router } from '@angular/router';
import { Subscription, filter } from 'rxjs';

/**
 * New-version notice (S10). A tab opened before a deploy keeps running the old bundle; this service notices that a
 * newer build is deployed, announces it ("Hay una versión nueva — Actualizar") and reloads on the next router
 * navigation, so open tabs pick up deploys without the user doing anything.
 *
 * The version is the content-hashed `main-XXXXXXXX.js` (`outputHashing: all`): the one the page runs against the one
 * `index.html` (served `no-cache`, fetched with `cache: 'no-store'`) references now. See
 * `docs/architecture/new-version-recovery.md`.
 */

/** Browser side effects, replaced in tests. */
export interface AppUpdateEnvironment {
  /** URLs of the scripts of the running page. */
  loadedScripts(): string[];
  /** Text of the deployed `index.html`, bypassing every cache. */
  fetchIndex(url: string): Promise<string>;
  /** Runs `run` every `ms`; returns a stop function. */
  every(ms: number, run: () => void): () => void;
  /** Runs `run` when the tab becomes visible; returns a stop function. */
  onVisible(run: () => void): () => void;
  /** Full navigation to an absolute URL. */
  assign(url: string): void;
  reload(): void;
  /** Tab storage that survives the reload (loop guard); `null` when the browser blocks it. */
  readonly storage: Pick<Storage, 'getItem' | 'setItem' | 'removeItem'> | null;
}

export interface AppUpdateOptions {
  /** Defaults to on in production builds only (off under `ng serve` and in tests). */
  enabled?: boolean;
  /** Defaults to 5 minutes. */
  intervalMs?: number;
  /** Defaults to `index.html` under the base href. */
  indexUrl?: string;
}

export const APP_UPDATE_CHECK_INTERVAL_MS = 5 * 60 * 1000;
/** Version this tab already reloaded for; a page still running another bundle never reloads for it again. */
export const APP_UPDATE_RELOAD_STORAGE_KEY = 'zh_app_update_reload';

export const APP_UPDATE_OPTIONS = new InjectionToken<AppUpdateOptions>('APP_UPDATE_OPTIONS', {
  providedIn: 'root',
  factory: () => ({})
});

export const APP_UPDATE_ENVIRONMENT = new InjectionToken<AppUpdateEnvironment>('APP_UPDATE_ENVIRONMENT', {
  providedIn: 'root',
  factory: browserAppUpdateEnvironment
});

const MAIN_BUNDLE = /(?:^|[/"'=\s])(main-[A-Za-z0-9]{8,}\.js)\b/;

/** The hashed main bundle file name in a script URL list or an HTML page; `null` when unhashed (`ng serve`). */
export function mainBundleOf(source: string | string[]): string | null {
  const texts = Array.isArray(source) ? source.map(url => url.split(/[?#]/)[0]) : [source];
  for (const text of texts) {
    const match = MAIN_BUNDLE.exec(text);
    if (match) return match[1];
  }
  return null;
}

export function browserAppUpdateEnvironment(): AppUpdateEnvironment {
  let storage: AppUpdateEnvironment['storage'] = null;
  try {
    storage = window.sessionStorage;
    storage.getItem(APP_UPDATE_RELOAD_STORAGE_KEY);
  } catch {
    storage = null;
  }

  return {
    loadedScripts: () => Array.from(document.scripts, script => script.src).filter(src => src.length > 0),
    fetchIndex: async url => {
      const response = await fetch(url, { cache: 'no-store', credentials: 'same-origin' });
      if (!response.ok) throw new Error(`index.html ${response.status}`);
      return response.text();
    },
    every: (ms, run) => {
      const id = setInterval(run, ms);
      return () => clearInterval(id);
    },
    onVisible: run => {
      const listener = () => {
        if (document.visibilityState === 'visible') run();
      };
      document.addEventListener('visibilitychange', listener);
      return () => document.removeEventListener('visibilitychange', listener);
    },
    assign: url => window.location.assign(url),
    reload: () => window.location.reload(),
    storage
  };
}

@Injectable({ providedIn: 'root' })
export class AppUpdateService {
  private readonly env = inject(APP_UPDATE_ENVIRONMENT);
  private readonly options = inject(APP_UPDATE_OPTIONS);
  private readonly router = inject(Router);
  private readonly location = inject(Location);
  private readonly zone = inject(NgZone);

  /** A newer build than the running one is deployed. */
  readonly available = signal(false);
  /** The user closed the notice; the reload on navigation still happens. */
  readonly dismissed = signal(false);
  readonly visible = computed(() => this.available() && !this.dismissed());

  private started = false;
  private running: string | null = null;
  private latest: string | null = null;
  private checking = false;
  private reloading = false;
  private stops: (() => void)[] = [];
  private navigation: Subscription | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stop());
  }

  /** Starts the periodic and on-visible checks; does nothing in dev, in tests or on an unhashed bundle. */
  start(): void {
    if (this.started) return;
    this.started = true;

    const enabled = this.options.enabled ?? !isDevMode();
    this.running = mainBundleOf(this.env.loadedScripts());
    if (!enabled || !this.running) return;

    // The reload for that version worked: the next deploy may reload again.
    if (this.readAttempt() === this.running) this.clearAttempt();

    const check = () => void this.check();
    this.zone.runOutsideAngular(() => {
      this.stops.push(this.env.every(this.options.intervalMs ?? APP_UPDATE_CHECK_INTERVAL_MS, check));
      this.stops.push(this.env.onVisible(check));
    });
    this.navigation = this.router.events
      .pipe(filter((event): event is NavigationStart => event instanceof NavigationStart))
      .subscribe(event => this.reloadOnNavigation(event.url));
  }

  /** Banner action: reload the current page now. */
  reloadNow(): void {
    if (this.reloading) return;
    this.reloading = true;
    this.markAttempt();
    this.env.reload();
  }

  dismiss(): void {
    this.dismissed.set(true);
  }

  private async check(): Promise<void> {
    if (this.checking || this.available()) return;
    this.checking = true;
    try {
      const latest = mainBundleOf(await this.env.fetchIndex(this.indexUrl()));
      // Compared once per detected version: a version this tab already reloaded for is not announced again.
      if (!latest || latest === this.running || latest === this.readAttempt()) return;
      this.latest = latest;
      this.zone.run(() => this.available.set(true));
      this.stopChecks();
    } catch {
      // Offline or a failed request: the next interval or visibility change tries again.
    } finally {
      this.checking = false;
    }
  }

  private reloadOnNavigation(url: string): void {
    // Without storage the guard cannot survive the reload, so only the banner is offered.
    if (!this.available() || this.reloading || !this.markAttempt()) return;
    this.reloading = true;
    this.env.assign(new URL(this.location.prepareExternalUrl(url), window.location.origin).href);
  }

  private indexUrl(): string {
    return this.options.indexUrl ?? new URL('index.html', document.baseURI).href;
  }

  private readAttempt(): string | null {
    try {
      return this.env.storage?.getItem(APP_UPDATE_RELOAD_STORAGE_KEY) ?? null;
    } catch {
      return null;
    }
  }

  /** Records the version this tab reloads for; false when it cannot be stored. */
  private markAttempt(): boolean {
    if (!this.latest || !this.env.storage) return false;
    try {
      this.env.storage.setItem(APP_UPDATE_RELOAD_STORAGE_KEY, this.latest);
      return true;
    } catch {
      return false;
    }
  }

  private clearAttempt(): void {
    try {
      this.env.storage?.removeItem(APP_UPDATE_RELOAD_STORAGE_KEY);
    } catch {
      // storage unavailable
    }
  }

  private stopChecks(): void {
    this.stops.forEach(stop => stop());
    this.stops = [];
  }

  private stop(): void {
    this.stopChecks();
    this.navigation?.unsubscribe();
    this.navigation = null;
  }
}
