import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import {
  APP_UPDATE_ENVIRONMENT,
  APP_UPDATE_OPTIONS,
  APP_UPDATE_RELOAD_STORAGE_KEY,
  AppUpdateEnvironment,
  AppUpdateOptions,
  AppUpdateService,
  mainBundleOf
} from './app-update.service';

@Component({ standalone: true, template: '' })
class BlankComponent {}

const OLD = 'main-AAAA1111.js';
const NEW = 'main-BBBB2222.js';
const NEWER = 'main-CCCC3333.js';

function indexWith(bundle: string): string {
  return `<!doctype html><html><head><script src="runtime-config.js"></script></head>`
    + `<body><app-root></app-root><script src="polyfills-ZZZZ9999.js" type="module"></script>`
    + `<script src="${bundle}" type="module"></script></body></html>`;
}

class MemoryStorage {
  readonly items = new Map<string, string>();
  getItem(key: string): string | null {
    return this.items.get(key) ?? null;
  }
  setItem(key: string, value: string): void {
    this.items.set(key, value);
  }
  removeItem(key: string): void {
    this.items.delete(key);
  }
}

class FakeEnvironment implements AppUpdateEnvironment {
  scripts = [`https://zonar.test/polyfills-ZZZZ9999.js`, `https://zonar.test/${OLD}`];
  served = indexWith(OLD);
  fetches: string[] = [];
  intervals: { ms: number; run: () => void; stopped: boolean }[] = [];
  visibleListeners: (() => void)[] = [];
  assigned: string[] = [];
  reloads = 0;
  storage: MemoryStorage | null = new MemoryStorage();

  loadedScripts(): string[] {
    return this.scripts;
  }

  fetchIndex(url: string): Promise<string> {
    this.fetches.push(url);
    return Promise.resolve(this.served);
  }

  every(ms: number, run: () => void): () => void {
    const entry = { ms, run, stopped: false };
    this.intervals.push(entry);
    return () => (entry.stopped = true);
  }

  onVisible(run: () => void): () => void {
    this.visibleListeners.push(run);
    return () => (this.visibleListeners = this.visibleListeners.filter(listener => listener !== run));
  }

  assign(url: string): void {
    this.assigned.push(url);
  }

  reload(): void {
    this.reloads++;
  }

  tick(): void {
    this.intervals.filter(entry => !entry.stopped).forEach(entry => entry.run());
  }
}

describe('AppUpdateService', () => {
  let env: FakeEnvironment;

  function setup(options: AppUpdateOptions = { enabled: true }): AppUpdateService {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '', component: BlankComponent }, { path: 'torneos', component: BlankComponent }]),
        { provide: APP_UPDATE_ENVIRONMENT, useValue: env },
        { provide: APP_UPDATE_OPTIONS, useValue: options }
      ]
    });
    return TestBed.inject(AppUpdateService);
  }

  async function flush(): Promise<void> {
    for (let i = 0; i < 5; i++) await Promise.resolve();
  }

  beforeEach(() => {
    env = new FakeEnvironment();
  });

  it('reads the hashed main bundle of a script list or an index page', () => {
    expect(mainBundleOf(['https://zonar.test/polyfills-ZZZZ9999.js', `https://zonar.test/${OLD}`])).toBe(OLD);
    expect(mainBundleOf(indexWith(NEW))).toBe(NEW);
    expect(mainBundleOf(['http://localhost:4200/main.js'])).toBeNull();
    expect(mainBundleOf('<html></html>')).toBeNull();
  });

  it('checks every 5 minutes and when the tab becomes visible, fetching index.html', async () => {
    const service = setup();
    service.start();

    expect(env.intervals.map(entry => entry.ms)).toEqual([5 * 60 * 1000]);
    expect(env.visibleListeners.length).toBe(1);

    env.tick();
    await flush();
    env.visibleListeners[0]();
    await flush();

    expect(env.fetches.length).toBe(2);
    expect(env.fetches[0]).toMatch(/index\.html$/);
    expect(service.available()).toBeFalse();
  });

  it('detects a new main bundle once and stops checking', async () => {
    const service = setup();
    service.start();
    env.served = indexWith(NEW);

    env.tick();
    await flush();

    expect(service.available()).toBeTrue();
    expect(env.intervals.every(entry => entry.stopped)).toBeTrue();
    expect(env.visibleListeners.length).toBe(0);
    env.tick();
    await flush();
    expect(env.fetches.length).toBe(1);
  });

  it('reloads on the next router navigation, once, to the target URL', async () => {
    const service = setup();
    const router = TestBed.inject(Router);
    service.start();
    await router.navigateByUrl('/');
    expect(env.assigned).toEqual([]);

    env.served = indexWith(NEW);
    env.tick();
    await flush();

    await router.navigateByUrl('/torneos?tab=cuadros');
    expect(env.assigned.length).toBe(1);
    expect(env.assigned[0]).toMatch(/\/torneos\?tab=cuadros$/);
    expect(env.storage!.getItem(APP_UPDATE_RELOAD_STORAGE_KEY)).toBe(NEW);

    await router.navigateByUrl('/');
    expect(env.assigned.length).withContext('no second reload').toBe(1);
  });

  it('reloads the page from the banner action', async () => {
    const service = setup();
    service.start();
    env.served = indexWith(NEW);
    env.tick();
    await flush();

    service.reloadNow();
    expect(env.reloads).toBe(1);
    expect(env.storage!.getItem(APP_UPDATE_RELOAD_STORAGE_KEY)).toBe(NEW);
  });

  it('never loops when the reloaded page still runs the old bundle', async () => {
    // The tab already reloaded for NEW, but a stale cache served the old bundle again.
    env.storage!.setItem(APP_UPDATE_RELOAD_STORAGE_KEY, NEW);
    env.served = indexWith(NEW);
    const service = setup();
    const router = TestBed.inject(Router);
    service.start();

    env.tick();
    await flush();
    await router.navigateByUrl('/torneos');

    expect(service.available()).toBeFalse();
    expect(env.assigned).toEqual([]);

    // A later deploy is a different version, so it is announced again.
    env.served = indexWith(NEWER);
    env.tick();
    await flush();
    expect(service.available()).toBeTrue();
  });

  it('clears the reload mark once the new bundle runs', () => {
    env.storage!.setItem(APP_UPDATE_RELOAD_STORAGE_KEY, OLD);
    setup().start();
    expect(env.storage!.getItem(APP_UPDATE_RELOAD_STORAGE_KEY)).toBeNull();
  });

  it('only shows the banner without storage, so navigation never reloads', async () => {
    env.storage = null;
    const service = setup();
    const router = TestBed.inject(Router);
    service.start();
    env.served = indexWith(NEW);
    env.tick();
    await flush();

    await router.navigateByUrl('/torneos');
    expect(service.available()).toBeTrue();
    expect(env.assigned).toEqual([]);
  });

  it('stays disabled in dev mode and tests unless enabled', async () => {
    const service = setup({});
    service.start();
    env.served = indexWith(NEW);
    env.tick();
    await flush();

    expect(env.intervals.length).toBe(0);
    expect(env.visibleListeners.length).toBe(0);
    expect(env.fetches.length).toBe(0);
    expect(service.available()).toBeFalse();
  });

  it('stays disabled when the page runs an unhashed bundle (ng serve)', () => {
    env.scripts = ['http://localhost:4200/polyfills.js', 'http://localhost:4200/main.js'];
    setup().start();
    expect(env.intervals.length).toBe(0);
  });

  it('ignores a failed check and keeps checking', async () => {
    const service = setup();
    spyOn(env, 'fetchIndex').and.returnValue(Promise.reject(new Error('offline')));
    service.start();
    env.tick();
    await flush();

    expect(service.available()).toBeFalse();
    expect(env.intervals[0].stopped).toBeFalse();
  });

  it('starts only once', () => {
    const service = setup();
    service.start();
    service.start();
    expect(env.intervals.length).toBe(1);
  });

  it('hides the banner when dismissed but still reloads on navigation', async () => {
    const service = setup();
    const router = TestBed.inject(Router);
    service.start();
    env.served = indexWith(NEW);
    env.tick();
    await flush();

    service.dismiss();
    expect(service.visible()).toBeFalse();
    await router.navigateByUrl('/torneos');
    expect(env.assigned.length).toBe(1);
  });
});
