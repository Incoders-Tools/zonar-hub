/**
 * Layout and rendering of the shareable social image.
 *
 * One layout feeds both the on-screen preview and the downloaded PNG: the dialog draws
 * the layout on a canvas at full resolution and scales the canvas with CSS, and the
 * download exports that same canvas. Every text block is measured and wrapped before it
 * is placed, so blocks never overlap.
 */

export type ShareFormat = 'story' | 'post' | 'square';

export interface ShareFormatSpec {
  id: ShareFormat;
  width: number;
  height: number;
  labelKey: string;
  ratioLabel: string;
  hintKey: string;
  /** Space kept free of text: stories reserve room for the platform UI drawn over the image. */
  safe: { top: number; bottom: number; side: number };
  /** Base size of the title before the fit step shrinks it. */
  titleSize: number;
}

export const SHARE_FORMATS: readonly ShareFormatSpec[] = [
  {
    id: 'story', width: 1080, height: 1920, labelKey: 'share.format.story', ratioLabel: '9:16',
    hintKey: 'share.formatHint.story', safe: { top: 250, bottom: 250, side: 96 }, titleSize: 104
  },
  {
    id: 'post', width: 1080, height: 1350, labelKey: 'share.format.post', ratioLabel: '4:5',
    hintKey: 'share.formatHint.post', safe: { top: 104, bottom: 96, side: 96 }, titleSize: 88
  },
  {
    id: 'square', width: 1080, height: 1080, labelKey: 'share.format.square', ratioLabel: '1:1',
    hintKey: 'share.formatHint.square', safe: { top: 88, bottom: 80, side: 88 }, titleSize: 76
  }
];

export const DEFAULT_SHARE_FORMAT: ShareFormat = 'story';

export function shareFormatSpec(format: ShareFormat): ShareFormatSpec {
  return SHARE_FORMATS.find(spec => spec.id === format) ?? SHARE_FORMATS[0];
}

/**
 * Fixed Zonar Hub brand colors. The exported image carries the brand identity, so it must
 * look the same whatever theme the operator uses; that is why these are not theme tokens.
 */
export const ZONAR_BRAND = {
  deep: '#082417',
  primary: '#165d3c',
  glow: '#2f9e62',
  accent: '#a6e3b8',
  onAccent: '#082417',
  text: '#ffffff',
  textSoft: 'rgba(255, 255, 255, 0.86)',
  textMuted: 'rgba(255, 255, 255, 0.64)',
  line: 'rgba(255, 255, 255, 0.07)'
} as const;

/** CSS gradient of the brand background, for the selector swatch. */
export const ZONAR_BRAND_SWATCH = `linear-gradient(160deg, ${ZONAR_BRAND.glow} 0%, ${ZONAR_BRAND.primary} 45%, ${ZONAR_BRAND.deep} 100%)`;

export const ZONAR_LOGO_URL = '/uploads/zonar-hub/zonar-hub-logos/logo_horizontal_white.png';

const FONT_STACK = `system-ui, -apple-system, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif`;

export interface ShareDetail {
  label: string;
  value: string | null | undefined;
}

export interface ShareContent {
  eyebrow?: string | null;
  title: string;
  subtitle?: string | null;
  details: readonly ShareDetail[];
}

/** Width of `text` drawn with the canvas `font`; injected so the layout is testable without a canvas. */
export type MeasureText = (text: string, font: string) => number;

export type ShareBlockRole = 'eyebrow' | 'title' | 'subtitle' | 'divider' | 'detailLabel' | 'detailValue';

export interface ShareBlock {
  role: ShareBlockRole;
  /** Canvas font shorthand; empty for the divider. */
  font: string;
  color: string;
  lines: string[];
  x: number;
  /** Top edge of the block; text is drawn with `textBaseline = 'top'`. */
  top: number;
  lineHeight: number;
  /** Total height, including the eyebrow pill padding. */
  height: number;
  /** Width of the drawn shape (divider bar, eyebrow pill). */
  width: number;
  /** Inner padding of the eyebrow pill. */
  padding: { x: number; y: number };
}

export interface ShareLayout {
  format: ShareFormat;
  width: number;
  height: number;
  blocks: ShareBlock[];
  footer: { x: number; top: number; height: number; maxWidth: number };
}

interface Style {
  size: number;
  weight: number;
  lineHeight: number;
  maxLines: number;
  color: string;
}

/** Builds the layout of `content` for `format`. Empty values produce no block. */
export function layoutShareImage(content: ShareContent, format: ShareFormat, measure: MeasureText): ShareLayout {
  const spec = shareFormatSpec(format);
  const left = spec.safe.side;
  const maxWidth = spec.width - spec.safe.side * 2;
  const footerHeight = Math.round(spec.width * 0.042);
  const footerTop = spec.height - spec.safe.bottom - footerHeight;
  const regionTop = spec.safe.top;
  const regionBottom = footerTop - Math.round(footerHeight * 1.2);
  const available = regionBottom - regionTop;

  // Shrink the type step by step until the content fits; at the smallest size, drop the last details.
  const minScale = 0.5;
  let blocks: ShareBlock[] = [];
  for (let scale = 1; scale >= minScale; scale = Math.round((scale - 0.06) * 100) / 100) {
    blocks = buildBlocks(content, spec, scale, left, maxWidth, measure);
    if (contentHeight(blocks) <= available) break;
  }
  for (let kept = content.details.length - 1; contentHeight(blocks) > available && kept >= 0; kept--) {
    blocks = buildBlocks({ ...content, details: content.details.slice(0, kept) }, spec, minScale, left, maxWidth, measure);
  }

  const height = contentHeight(blocks);
  const offset = regionTop + Math.max(0, Math.round((available - height) / 2));
  blocks = blocks.map(block => ({ ...block, top: block.top + offset }));

  return {
    format: spec.id,
    width: spec.width,
    height: spec.height,
    blocks,
    footer: { x: left, top: footerTop, height: footerHeight, maxWidth }
  };
}

function contentHeight(blocks: ShareBlock[]): number {
  const last = blocks[blocks.length - 1];
  return last ? last.top + last.height : 0;
}

function buildBlocks(
  content: ShareContent,
  spec: ShareFormatSpec,
  scale: number,
  left: number,
  maxWidth: number,
  measure: MeasureText
): ShareBlock[] {
  const blocks: ShareBlock[] = [];
  const s = (value: number) => Math.round(value * scale);
  let y = 0;

  const add = (role: ShareBlockRole, text: string, style: Style, gapBefore: number): void => {
    const font = fontOf(style);
    const lines = wrapText(text, font, maxWidth, style.maxLines, measure);
    if (lines.length === 0) return;
    if (blocks.length > 0) y += gapBefore;
    const lineHeight = Math.round(style.size * style.lineHeight);
    const block: ShareBlock = {
      role, font, color: style.color, lines, x: left, top: y, lineHeight,
      height: lineHeight * lines.length, width: 0, padding: { x: 0, y: 0 }
    };
    blocks.push(block);
    y += block.height;
  };

  const eyebrow = clean(content.eyebrow);
  if (eyebrow) {
    const style: Style = { size: s(28), weight: 700, lineHeight: 1.2, maxLines: 1, color: ZONAR_BRAND.onAccent };
    const font = fontOf(style);
    const padding = { x: s(22), y: s(12) };
    const [line] = wrapText(eyebrow.toLocaleUpperCase(), font, maxWidth - padding.x * 2, 1, measure);
    const lineHeight = Math.round(style.size * style.lineHeight);
    blocks.push({
      role: 'eyebrow', font, color: style.color, lines: [line], x: left, top: y, lineHeight,
      height: lineHeight + padding.y * 2, width: Math.ceil(measure(line, font)) + padding.x * 2, padding
    });
    y += blocks[0].height;
  }

  add('title', clean(content.title), {
    size: s(spec.titleSize), weight: 800, lineHeight: 1.08, maxLines: 4, color: ZONAR_BRAND.text
  }, s(36));
  add('subtitle', clean(content.subtitle), {
    size: s(44), weight: 500, lineHeight: 1.25, maxLines: 2, color: ZONAR_BRAND.textSoft
  }, s(24));

  const details = content.details
    .map(detail => ({ label: clean(detail.label), value: clean(detail.value) }))
    .filter(detail => detail.value !== '');

  if (details.length > 0 && blocks.length > 0) {
    y += s(48);
    const barHeight = Math.max(4, s(8));
    blocks.push({
      role: 'divider', font: '', color: ZONAR_BRAND.accent, lines: [], x: left, top: y, lineHeight: 0,
      height: barHeight, width: s(112), padding: { x: 0, y: 0 }
    });
    y += barHeight;
  }

  details.forEach((detail, index) => {
    const gap = index === 0 ? s(48) : s(36);
    if (detail.label) {
      add('detailLabel', detail.label.toLocaleUpperCase(), {
        size: s(26), weight: 700, lineHeight: 1.3, maxLines: 1, color: ZONAR_BRAND.textMuted
      }, gap);
    }
    add('detailValue', detail.value, {
      size: s(42), weight: 500, lineHeight: 1.25, maxLines: 2, color: ZONAR_BRAND.text
    }, detail.label ? s(8) : gap);
  });

  return blocks;
}

function fontOf(style: Style): string {
  return `${style.weight} ${style.size}px ${FONT_STACK}`;
}

function clean(value: string | null | undefined): string {
  return (value ?? '').replace(/\s+/g, ' ').trim();
}

/**
 * Wraps `text` into lines no wider than `maxWidth`. A word wider than the line is split by
 * characters; text beyond `maxLines` is cut and the last line ends with an ellipsis.
 */
export function wrapText(text: string, font: string, maxWidth: number, maxLines: number, measure: MeasureText): string[] {
  const words = clean(text).split(' ').filter(word => word !== '');
  const fits = (candidate: string) => measure(candidate, font) <= maxWidth;
  const lines: string[] = [];
  let line = '';

  for (const word of words) {
    const candidate = line ? `${line} ${word}` : word;
    if (fits(candidate)) {
      line = candidate;
      continue;
    }
    if (line) lines.push(line);
    line = '';
    let rest = word;
    while (!fits(rest)) {
      let cut = rest.length - 1;
      while (cut > 1 && !fits(rest.slice(0, cut))) cut--;
      lines.push(rest.slice(0, cut));
      rest = rest.slice(cut);
    }
    line = rest;
  }
  if (line) lines.push(line);

  if (lines.length <= maxLines) return lines;

  const kept = lines.slice(0, maxLines);
  let last = `${kept[maxLines - 1]}…`;
  while (!fits(last) && last.length > 1) {
    last = `${last.slice(0, -2).trimEnd()}…`;
  }
  kept[maxLines - 1] = last;
  return kept;
}

/** "25/12/2026 – 15/01/2027", or a single date when both ends are the same or one is missing. */
export function formatDateRange(start: string, end: string): string {
  const from = clean(start);
  const to = clean(end);
  if (!from || !to || from === to) return from || to;
  return `${from} – ${to}`;
}

/** Download name such as `zonar-hub-tournament-torneo-comercial-2026-story.png`. */
export function shareFileName(type: string, title: string, format: ShareFormat): string {
  const slug = clean(title)
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 60)
    .replace(/-+$/g, '');
  return ['zonar-hub', type, slug, format].filter(part => part !== '').join('-') + '.png';
}

/** Background drawn behind the layout: the Zonar Hub brand background or a loaded image. */
export type ShareBackground = { kind: 'brand' } | { kind: 'image'; image: CanvasImageSource; width: number; height: number };

/** Sport key whose tournaments get the court-lines overlay on every background. */
export const PADEL_SPORT_KEY = 'padel';

/**
 * Whether the image draws the faint padel court over the background: always for padel, whatever the
 * background; never for another sport, which must not show a court that is not theirs; and, when
 * nothing names a sport, only on the brand background, where the court is part of the Zonar Hub look.
 */
export function shareShowsCourtLines(background: ShareBackground['kind'], sportKey: string | null | undefined): boolean {
  const sport = (sportKey ?? '').trim().toLowerCase();
  return sport === '' ? background === 'brand' : sport === PADEL_SPORT_KEY;
}

export interface ShareRenderOptions {
  /** Sport of what is shared (`padel`, `tennis`...); null when it has none. */
  sportKey?: string | null;
}

export interface ShareLogo {
  image: CanvasImageSource;
  /** Visible part of the image: the logo files carry wide transparent margins. */
  crop: { x: number; y: number; width: number; height: number };
}

/** Bounds of the non-transparent pixels of `image`, or the whole image when they cannot be read. */
export function opaqueBounds(image: HTMLImageElement, doc: Document = document): ShareLogo['crop'] {
  const width = image.naturalWidth;
  const height = image.naturalHeight;
  const whole = { x: 0, y: 0, width, height };
  const ctx = Object.assign(doc.createElement('canvas'), { width, height }).getContext('2d', { willReadFrequently: true });
  if (!ctx || width === 0 || height === 0) return whole;
  try {
    ctx.drawImage(image, 0, 0);
    const alpha = ctx.getImageData(0, 0, width, height).data;
    let [left, top, right, bottom] = [width, height, -1, -1];
    for (let y = 0; y < height; y++) {
      for (let x = 0; x < width; x++) {
        if (alpha[(y * width + x) * 4 + 3] > 8) {
          left = Math.min(left, x);
          right = Math.max(right, x);
          top = Math.min(top, y);
          bottom = Math.max(bottom, y);
        }
      }
    }
    return right < 0 ? whole : { x: left, y: top, width: right - left + 1, height: bottom - top + 1 };
  } catch {
    return whole;
  }
}

/** Draws `layout` on `ctx`. The canvas must already be `layout.width` × `layout.height`. */
export function renderShareImage(
  ctx: CanvasRenderingContext2D,
  layout: ShareLayout,
  background: ShareBackground,
  logo: ShareLogo | null,
  options: ShareRenderOptions = {}
): void {
  const { width, height } = layout;
  ctx.clearRect(0, 0, width, height);

  if (background.kind === 'image') {
    drawCover(ctx, background, width, height);
    const scrim = ctx.createLinearGradient(0, 0, 0, height);
    scrim.addColorStop(0, 'rgba(4, 18, 11, 0.45)');
    scrim.addColorStop(0.5, 'rgba(4, 18, 11, 0.55)');
    scrim.addColorStop(1, 'rgba(4, 18, 11, 0.8)');
    ctx.fillStyle = scrim;
    ctx.fillRect(0, 0, width, height);
  } else {
    drawBrandBackground(ctx, width, height);
  }
  if (shareShowsCourtLines(background.kind, options.sportKey)) {
    drawCourtLines(ctx, width, height);
  }

  ctx.textAlign = 'left';
  ctx.textBaseline = 'top';
  for (const block of layout.blocks) {
    if (block.role === 'divider') {
      ctx.fillStyle = block.color;
      fillRounded(ctx, block.x, block.top, block.width, block.height, block.height / 2);
      continue;
    }
    if (block.role === 'eyebrow') {
      ctx.fillStyle = ZONAR_BRAND.accent;
      fillRounded(ctx, block.x, block.top, block.width, block.height, block.height / 2);
    }
    ctx.font = block.font;
    ctx.fillStyle = block.color;
    block.lines.forEach((line, index) => {
      ctx.fillText(line, block.x + block.padding.x, block.top + block.padding.y + index * block.lineHeight);
    });
  }

  drawFooter(ctx, layout, logo);
}

function drawCover(ctx: CanvasRenderingContext2D, bg: { image: CanvasImageSource; width: number; height: number }, width: number, height: number): void {
  const scale = Math.max(width / bg.width, height / bg.height);
  const drawWidth = bg.width * scale;
  const drawHeight = bg.height * scale;
  ctx.drawImage(bg.image, (width - drawWidth) / 2, (height - drawHeight) / 2, drawWidth, drawHeight);
}

function drawBrandBackground(ctx: CanvasRenderingContext2D, width: number, height: number): void {
  const base = ctx.createLinearGradient(0, 0, width * 0.4, height);
  base.addColorStop(0, ZONAR_BRAND.primary);
  base.addColorStop(1, ZONAR_BRAND.deep);
  ctx.fillStyle = base;
  ctx.fillRect(0, 0, width, height);

  const glow = ctx.createRadialGradient(width, 0, 0, width, 0, width * 1.1);
  glow.addColorStop(0, 'rgba(47, 158, 98, 0.55)');
  glow.addColorStop(1, 'rgba(47, 158, 98, 0)');
  ctx.fillStyle = glow;
  ctx.fillRect(0, 0, width, height);
}

/** A faint outline of a padel court seen from above, cut by the right edge; drawn under the text. */
function drawCourtLines(ctx: CanvasRenderingContext2D, width: number, height: number): void {
  ctx.strokeStyle = ZONAR_BRAND.line;
  ctx.lineWidth = Math.max(2, Math.round(width / 270));
  const courtWidth = width * 0.62;
  const courtHeight = courtWidth * 2;
  const courtLeft = width * 0.58;
  const courtTop = height - courtHeight * 0.72;
  ctx.strokeRect(courtLeft, courtTop, courtWidth, courtHeight);
  ctx.beginPath();
  ctx.moveTo(courtLeft, courtTop + courtHeight / 2);
  ctx.lineTo(courtLeft + courtWidth, courtTop + courtHeight / 2);
  ctx.moveTo(courtLeft + courtWidth / 2, courtTop + courtHeight * 0.15);
  ctx.lineTo(courtLeft + courtWidth / 2, courtTop + courtHeight * 0.85);
  ctx.moveTo(courtLeft, courtTop + courtHeight * 0.15);
  ctx.lineTo(courtLeft + courtWidth, courtTop + courtHeight * 0.15);
  ctx.moveTo(courtLeft, courtTop + courtHeight * 0.85);
  ctx.lineTo(courtLeft + courtWidth, courtTop + courtHeight * 0.85);
  ctx.stroke();
}

function drawFooter(ctx: CanvasRenderingContext2D, layout: ShareLayout, logo: ShareLogo | null): void {
  const { x, top, height, maxWidth } = layout.footer;
  if (logo && logo.crop.width > 0 && logo.crop.height > 0) {
    const { crop } = logo;
    const logoWidth = Math.min(maxWidth, (crop.width / crop.height) * height);
    const logoHeight = (logoWidth / crop.width) * crop.height;
    ctx.drawImage(logo.image, crop.x, crop.y, crop.width, crop.height, x, top + (height - logoHeight) / 2, logoWidth, logoHeight);
    return;
  }
  ctx.font = `800 ${Math.round(height * 0.6)}px ${FONT_STACK}`;
  ctx.fillStyle = ZONAR_BRAND.text;
  ctx.textBaseline = 'middle';
  ctx.fillText('ZONAR HUB', x, top + height / 2);
  ctx.textBaseline = 'top';
}

function fillRounded(ctx: CanvasRenderingContext2D, x: number, y: number, width: number, height: number, radius: number): void {
  if (typeof ctx.roundRect === 'function') {
    ctx.beginPath();
    ctx.roundRect(x, y, width, height, radius);
    ctx.fill();
  } else {
    ctx.fillRect(x, y, width, height);
  }
}
