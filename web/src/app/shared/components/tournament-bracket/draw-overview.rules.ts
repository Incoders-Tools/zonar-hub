/**
 * Pure rules of the draw overview mode (S1): the scale that fits a whole phase on one screen, the zoom steps, the
 * remembered view mode and the fullscreen fallback. No Angular dependencies.
 */

export type DrawViewMode = 'bracket' | 'list' | 'overview';

export const DRAW_VIEW_MODES: readonly DrawViewMode[] = ['bracket', 'list', 'overview'];

/** localStorage key of the view mode the visitor chose last (one per browser profile, signed in or not). */
export const DRAW_VIEW_MODE_STORAGE_KEY = 'zh.drawView.mode';

/** Below this scale the compact cards stop being legible: the stage scrolls instead of shrinking further. */
export const OVERVIEW_MIN_SCALE = 0.3;
/** The overview never enlarges the compact cards beyond their natural size when fitting. */
export const OVERVIEW_MAX_FIT_SCALE = 1;
export const OVERVIEW_MIN_ZOOM = 0.5;
export const OVERVIEW_MAX_ZOOM = 3;
export const OVERVIEW_ZOOM_STEP = 0.25;

export interface OverviewSize {
  width: number;
  height: number;
}

export interface OverviewLayout {
  /** Transform scale applied to the canvas. */
  scale: number;
  /** Size the scaled canvas occupies; the stage takes its height. */
  width: number;
  height: number;
  /** Horizontal offset that centres the canvas when it is narrower than the stage. */
  offsetX: number;
  /** The scaled canvas is larger than the stage: the stage scrolls. */
  overflows: boolean;
}

const NO_LAYOUT: OverviewLayout = { scale: 1, width: 0, height: 0, offsetX: 0, overflows: false };

/**
 * Scale that fits `content` (natural size of the canvas) inside `available` (stage width, height budget), times the
 * user zoom. The fit never enlarges (max 1) and never shrinks below `OVERVIEW_MIN_SCALE`; zoom applies after the fit.
 */
export function computeOverviewLayout(content: OverviewSize, available: OverviewSize, zoom = 1): OverviewLayout {
  if (content.width <= 0 || content.height <= 0 || available.width <= 0) {
    return NO_LAYOUT;
  }
  const byWidth = available.width / content.width;
  const byHeight = available.height > 0 ? available.height / content.height : byWidth;
  const fit = Math.max(OVERVIEW_MIN_SCALE, Math.min(OVERVIEW_MAX_FIT_SCALE, byWidth, byHeight));
  const scale = round(fit * clampZoom(zoom));
  const width = round(content.width * scale);
  const height = round(content.height * scale);
  return {
    scale,
    width,
    height,
    offsetX: round(Math.max(0, (available.width - width) / 2)),
    overflows: width > available.width + 0.5
  };
}

/** Share of the window height an in-page overview may take, so the page around it stays reachable. */
export const OVERVIEW_PAGE_HEIGHT_RATIO = 0.8;
/** Space kept under the stage in fullscreen (padding of the fullscreen container). */
export const OVERVIEW_FULLSCREEN_BOTTOM_GAP = 16;

export interface OverviewHeightContext {
  viewportHeight: number;
  fullscreen: boolean;
  /** Fullscreen container height (the screen) and the stage's top offset inside its scrolled content. */
  containerHeight?: number;
  offsetTop?: number;
}

/**
 * Height the stage may use: most of the window in the page; in fullscreen, the screen below the toolbar. A stage far
 * down a fullscreen container (a later phase) still gets at least half of the screen.
 */
export function overviewHeightBudget(context: OverviewHeightContext): number {
  if (!context.fullscreen) {
    return Math.max(0, Math.floor(context.viewportHeight * OVERVIEW_PAGE_HEIGHT_RATIO));
  }
  const screen = context.containerHeight ?? context.viewportHeight;
  const below = screen - Math.max(0, context.offsetTop ?? 0) - OVERVIEW_FULLSCREEN_BOTTOM_GAP;
  return Math.max(0, Math.floor(Math.max(below, screen / 2)));
}

export function clampZoom(zoom: number): number {
  if (!Number.isFinite(zoom)) return 1;
  return Math.min(OVERVIEW_MAX_ZOOM, Math.max(OVERVIEW_MIN_ZOOM, zoom));
}

/** Next zoom one step in or out, kept on the step grid and inside the limits. */
export function stepZoom(zoom: number, direction: -1 | 1): number {
  const steps = Math.round(clampZoom(zoom) / OVERVIEW_ZOOM_STEP) + direction;
  return clampZoom(steps * OVERVIEW_ZOOM_STEP);
}

export function isDrawViewMode(value: unknown): value is DrawViewMode {
  return typeof value === 'string' && (DRAW_VIEW_MODES as readonly string[]).includes(value);
}

export function readStoredDrawViewMode(storage: Pick<Storage, 'getItem'> | null): DrawViewMode | null {
  try {
    const value = storage?.getItem(DRAW_VIEW_MODE_STORAGE_KEY);
    return isDrawViewMode(value) ? value : null;
  } catch {
    // Storage disabled (private mode, blocked cookies): no remembered mode.
    return null;
  }
}

export function storeDrawViewMode(storage: Pick<Storage, 'setItem'> | null, mode: DrawViewMode): void {
  try {
    storage?.setItem(DRAW_VIEW_MODE_STORAGE_KEY, mode);
  } catch {
    // Storage disabled or full: the mode still applies for this visit.
  }
}

/** How the overview went fullscreen: the Fullscreen API, or the in-page overlay when the API is missing or refused. */
export type FullscreenKind = 'native' | 'overlay';

/**
 * Asks the browser to show `element` fullscreen. Resolves `native` when it did, `overlay` when the API is missing,
 * disabled (`document.fullscreenEnabled` false, iframes without permission, iOS Safari) or the request is refused.
 */
export async function requestDrawFullscreen(element: HTMLElement): Promise<FullscreenKind> {
  const doc = element.ownerDocument;
  if (typeof element.requestFullscreen !== 'function' || doc?.fullscreenEnabled === false) {
    return 'overlay';
  }
  try {
    await element.requestFullscreen();
    return 'native';
  } catch {
    return 'overlay';
  }
}

function round(value: number): number {
  return Math.round(value * 1000) / 1000;
}
