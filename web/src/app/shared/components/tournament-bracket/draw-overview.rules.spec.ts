import {
  DRAW_VIEW_MODE_STORAGE_KEY,
  OVERVIEW_MAX_ZOOM,
  OVERVIEW_MIN_SCALE,
  OVERVIEW_MIN_ZOOM,
  computeOverviewLayout,
  overviewHeightBudget,
  readStoredDrawViewMode,
  requestDrawFullscreen,
  stepZoom,
  storeDrawViewMode
} from './draw-overview.rules';

describe('draw overview rules (S1)', () => {
  describe('computeOverviewLayout', () => {
    it('shrinks a wide bracket to the stage width and centres nothing when it fills it', () => {
      const layout = computeOverviewLayout({ width: 2000, height: 800 }, { width: 1000, height: 900 });

      expect(layout).toEqual({ scale: 0.5, width: 1000, height: 400, offsetX: 0, overflows: false });
    });

    it('shrinks a tall bracket to the height budget and centres it horizontally', () => {
      const layout = computeOverviewLayout({ width: 800, height: 1600 }, { width: 1000, height: 800 });

      expect(layout.scale).toBe(0.5);
      expect(layout.width).toBe(400);
      expect(layout.height).toBe(800);
      expect(layout.offsetX).toBe(300);
      expect(layout.overflows).toBeFalse();
    });

    it('never enlarges a bracket that already fits', () => {
      const layout = computeOverviewLayout({ width: 600, height: 300 }, { width: 1200, height: 900 });

      expect(layout.scale).toBe(1);
      expect(layout.offsetX).toBe(300);
    });

    it('stops at the legibility floor and lets the stage scroll', () => {
      const layout = computeOverviewLayout({ width: 10000, height: 4000 }, { width: 1000, height: 800 });

      expect(layout.scale).toBe(OVERVIEW_MIN_SCALE);
      expect(layout.width).toBe(3000);
      expect(layout.overflows).toBeTrue();
    });

    it('fits by width alone when there is no height budget', () => {
      expect(computeOverviewLayout({ width: 2000, height: 5000 }, { width: 1000, height: 0 }).scale).toBe(0.5);
    });

    it('applies the zoom after the fit, so zooming in past the stage overflows', () => {
      const layout = computeOverviewLayout({ width: 2000, height: 800 }, { width: 1000, height: 900 }, 2);

      expect(layout.scale).toBe(1);
      expect(layout.width).toBe(2000);
      expect(layout.overflows).toBeTrue();
    });

    it('returns a neutral layout before anything is measured', () => {
      expect(computeOverviewLayout({ width: 0, height: 0 }, { width: 1000, height: 800 }))
        .toEqual({ scale: 1, width: 0, height: 0, offsetX: 0, overflows: false });
      expect(computeOverviewLayout({ width: 500, height: 500 }, { width: 0, height: 800 }).width).toBe(0);
    });
  });

  describe('overviewHeightBudget', () => {
    it('takes most of the window in the page', () => {
      expect(overviewHeightBudget({ viewportHeight: 1000, fullscreen: false })).toBe(800);
    });

    it('takes the screen below the toolbar in fullscreen, at least half of it for later phases', () => {
      expect(overviewHeightBudget({ viewportHeight: 1000, fullscreen: true, containerHeight: 1000, offsetTop: 84 })).toBe(900);
      expect(overviewHeightBudget({ viewportHeight: 1000, fullscreen: true, containerHeight: 1000, offsetTop: 2400 })).toBe(500);
    });
  });

  describe('stepZoom', () => {
    it('moves one step in or out and stays inside the limits', () => {
      expect(stepZoom(1, 1)).toBe(1.25);
      expect(stepZoom(1, -1)).toBe(0.75);
      expect(stepZoom(OVERVIEW_MAX_ZOOM, 1)).toBe(OVERVIEW_MAX_ZOOM);
      expect(stepZoom(OVERVIEW_MIN_ZOOM, -1)).toBe(OVERVIEW_MIN_ZOOM);
      expect(stepZoom(Number.NaN, 1)).toBe(1.25);
    });
  });

  describe('remembered mode', () => {
    it('reads a stored mode and ignores unknown values or a failing storage', () => {
      expect(readStoredDrawViewMode({ getItem: () => 'overview' })).toBe('overview');
      expect(readStoredDrawViewMode({ getItem: () => 'grid' })).toBeNull();
      expect(readStoredDrawViewMode({ getItem: () => { throw new Error('denied'); } })).toBeNull();
      expect(readStoredDrawViewMode(null)).toBeNull();
    });

    it('stores the mode under its key and swallows storage errors', () => {
      const setItem = jasmine.createSpy('setItem');
      storeDrawViewMode({ setItem }, 'list');
      expect(setItem).toHaveBeenCalledOnceWith(DRAW_VIEW_MODE_STORAGE_KEY, 'list');

      expect(() => storeDrawViewMode({ setItem: () => { throw new Error('quota'); } }, 'list')).not.toThrow();
    });
  });

  describe('requestDrawFullscreen', () => {
    function element(requestFullscreen: (() => Promise<void>) | undefined, fullscreenEnabled = true): HTMLElement {
      return { requestFullscreen, ownerDocument: { fullscreenEnabled } } as unknown as HTMLElement;
    }

    it('uses the Fullscreen API when the browser grants it', async () => {
      const request = jasmine.createSpy('requestFullscreen').and.resolveTo();

      expect(await requestDrawFullscreen(element(request))).toBe('native');
      expect(request).toHaveBeenCalled();
    });

    it('falls back to the overlay when the API is missing, disabled or refused', async () => {
      const request = jasmine.createSpy('requestFullscreen').and.resolveTo();

      expect(await requestDrawFullscreen(element(undefined))).toBe('overlay');
      expect(await requestDrawFullscreen(element(request, false))).toBe('overlay');
      expect(request).not.toHaveBeenCalled();
      expect(await requestDrawFullscreen(element(() => Promise.reject(new TypeError('denied'))))).toBe('overlay');
    });
  });
});
