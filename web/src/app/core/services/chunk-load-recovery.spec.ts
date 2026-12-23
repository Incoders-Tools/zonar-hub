import { TestBed } from '@angular/core/testing';
import { Component } from '@angular/core';
import { NavigationError, Router, provideRouter } from '@angular/router';
import {
  CHUNK_RELOAD_STORAGE_KEY,
  CHUNK_RELOAD_WINDOW_MS,
  ChunkReloadGuard,
  chunkReloadGuard,
  chunkReloadNavigator,
  handleChunkLoadNavigationError,
  installChunkLoadRecovery,
  isChunkLoadError,
  provideChunkLoadRecovery
} from './chunk-load-recovery';

/** S3, S4, S9, S10: a tab with the pre-deploy bundle loads the new version once, on every deploy, without loops. */
describe('chunk load recovery', () => {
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

  describe('isChunkLoadError', () => {
    it('matches the lazy module failure of every browser and the webpack chunk error', () => {
      expect(isChunkLoadError(new TypeError('Failed to fetch dynamically imported module: https://zonar.hub/chunk-B3BUQWRG.js'))).toBeTrue();
      expect(isChunkLoadError(new TypeError('error loading dynamically imported module: https://zonar.hub/chunk-B3BUQWRG.js'))).toBeTrue();
      expect(isChunkLoadError(new TypeError('Importing a module script failed.'))).toBeTrue();
      expect(isChunkLoadError(Object.assign(new Error('boom'), { name: 'ChunkLoadError' }))).toBeTrue();
      expect(isChunkLoadError(new Error('Loading chunk 742 failed.'))).toBeTrue();
      expect(isChunkLoadError('Failed to fetch dynamically imported module: /chunk-A.js')).toBeTrue();
    });

    it('ignores any other failure', () => {
      expect(isChunkLoadError(new Error('Http failure response for /api/users: 401 Unauthorized'))).toBeFalse();
      expect(isChunkLoadError(new TypeError('Failed to fetch'))).toBeFalse();
      expect(isChunkLoadError({ status: 404 })).toBeFalse();
      expect(isChunkLoadError(null)).toBeFalse();
      expect(isChunkLoadError(undefined)).toBeFalse();
    });
  });

  describe('ChunkReloadGuard', () => {
    const url = 'https://zonar.hub/admin/users';
    let storage: MemoryStorage;
    let now: number;
    /** A new guard over the same storage is the page after a full navigation. */
    const pageLoad = () => new ChunkReloadGuard(storage, () => now);

    beforeEach(() => {
      storage = new MemoryStorage();
      now = 1_000_000;
    });

    it('reloads the first time a URL fails and records the attempt', () => {
      expect(pageLoad().tryReload(url)).toBeTrue();
      expect(JSON.parse(storage.getItem(CHUNK_RELOAD_STORAGE_KEY)!)).toEqual({ url, at: now });
    });

    it('starts only one navigation per page load', () => {
      const guard = pageLoad();

      expect(guard.tryReload(url)).toBeTrue();
      expect(guard.tryReload('https://zonar.hub/admin')).toBeFalse();
    });

    it('stops when the same URL fails again within the window after the reload', () => {
      pageLoad().tryReload(url);
      now += CHUNK_RELOAD_WINDOW_MS - 1;

      expect(pageLoad().tryReload(url)).toBeFalse();
    });

    it('allows another reload of the same URL once the window has passed', () => {
      pageLoad().tryReload(url);
      now += CHUNK_RELOAD_WINDOW_MS;

      expect(pageLoad().tryReload(url)).toBeTrue();
    });

    it('allows a reload for a different URL within the window', () => {
      pageLoad().tryReload(url);

      expect(pageLoad().tryReload('https://zonar.hub/admin/roles')).toBeTrue();
    });

    it('recovers again on the next deploy once a navigation succeeded and cleared the guard', () => {
      pageLoad().tryReload(url);
      const reloaded = pageLoad();
      reloaded.clear();

      expect(storage.getItem(CHUNK_RELOAD_STORAGE_KEY)).toBeNull();
      expect(pageLoad().tryReload(url)).toBeTrue();
    });

    it('removes the never-cleared flag of the previous recovery', () => {
      storage.setItem('zh_chunk_reload_once', '1');

      pageLoad().clear();

      expect(storage.getItem('zh_chunk_reload_once')).toBeNull();
    });

    it('does not reload when the attempt cannot be stored, since nothing would stop a loop', () => {
      spyOn(storage, 'setItem').and.throwError('QuotaExceededError');

      expect(pageLoad().tryReload(url)).toBeFalse();
    });
  });

  describe('router and global integration', () => {
    @Component({ template: '' })
    class BlankComponent {}

    let navigate: jasmine.Spy;

    beforeEach(() => {
      sessionStorage.removeItem(CHUNK_RELOAD_STORAGE_KEY);
      // The shared guard allows one navigation per page; reset it between cases.
      (chunkReloadGuard as unknown as { reloading: boolean }).reloading = false;
      navigate = spyOn(chunkReloadNavigator, 'navigate');
      TestBed.configureTestingModule({
        providers: [provideRouter([{ path: 'ok', component: BlankComponent }]), provideChunkLoadRecovery()]
      });
    });

    afterEach(() => {
      sessionStorage.removeItem(CHUNK_RELOAD_STORAGE_KEY);
      (chunkReloadGuard as unknown as { reloading: boolean }).reloading = false;
    });

    const navigationError = (url: string, error: unknown) => new NavigationError(1, url, error);

    it('opens the failed route target as a full page once', () => {
      const failure = new TypeError('Importing a module script failed.');

      TestBed.runInInjectionContext(() => handleChunkLoadNavigationError(navigationError('/admin/users?tab=2', failure)));
      TestBed.runInInjectionContext(() => handleChunkLoadNavigationError(navigationError('/admin/users?tab=2', failure)));

      expect(navigate).toHaveBeenCalledOnceWith(`${window.location.origin}/admin/users?tab=2`);
    });

    it('leaves other navigation errors to the router', () => {
      TestBed.runInInjectionContext(() =>
        handleChunkLoadNavigationError(navigationError('/admin/users', new Error('Cannot match any routes'))));

      expect(navigate).not.toHaveBeenCalled();
    });

    it('clears the guard after a successful navigation', async () => {
      sessionStorage.setItem(CHUNK_RELOAD_STORAGE_KEY, JSON.stringify({ url: 'x', at: Date.now() }));

      await TestBed.inject(Router).navigateByUrl('/ok');

      expect(sessionStorage.getItem(CHUNK_RELOAD_STORAGE_KEY)).toBeNull();
    });

    it('reloads the current page for a lazy import that failed outside the router', () => {
      let listener: ((event: Event) => void) | undefined;
      installChunkLoadRecovery({ addEventListener: ((_: string, handler: (event: Event) => void) => (listener = handler)) as Window['addEventListener'] });
      const event = (reason: unknown) => ({ reason, preventDefault: jasmine.createSpy('preventDefault') }) as unknown as Event;

      const unrelated = event(new Error('Http failure response: 500'));
      listener!(unrelated);
      expect(navigate).not.toHaveBeenCalled();

      const chunkFailure = event(new TypeError('error loading dynamically imported module: /chunk-X.js'));
      listener!(chunkFailure);
      expect(navigate).toHaveBeenCalledOnceWith(window.location.href);
      expect((chunkFailure as unknown as { preventDefault: jasmine.Spy }).preventDefault).toHaveBeenCalled();
    });
  });
});
