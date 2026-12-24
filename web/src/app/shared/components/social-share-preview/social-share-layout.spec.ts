import {
  SHARE_FORMATS,
  ShareBlock,
  ShareContent,
  ShareFormat,
  ShareLayout,
  formatDateRange,
  layoutShareImage,
  opaqueBounds,
  renderShareImage,
  shareFileName,
  shareFormatSpec,
  shareShowsCourtLines,
  wrapText
} from './social-share-layout';

/** Deterministic measure: every character is half the font size wide. */
const measure = (text: string, font: string): number => {
  const size = Number(/(\d+)px/.exec(font)?.[1] ?? 0);
  return text.length * size * 0.5;
};

const tournament: ShareContent = {
  eyebrow: 'Torneo',
  title: 'Torneo Comercial 2026 de Verano en el Club',
  subtitle: 'Club Atlético Norte',
  details: [
    { label: 'Sede', value: 'Court Sunset' },
    { label: 'Fechas', value: '25/12/2026 – 15/01/2027' },
    { label: 'Modalidad', value: '' },
    { label: 'Cupo', value: 'Sin límite' }
  ]
};

function textOf(layout: ShareLayout): string[] {
  return layout.blocks.flatMap(block => block.lines);
}

function bottom(block: ShareBlock): number {
  return block.top + block.height;
}

function expectNoOverlapInsideSafeArea(layout: ShareLayout): void {
  const spec = shareFormatSpec(layout.format);
  const maxWidth = spec.width - spec.safe.side * 2;
  layout.blocks.forEach((block, index) => {
    if (index > 0) {
      expect(block.top).withContext(`${block.role} starts below the previous block`).toBeGreaterThanOrEqual(bottom(layout.blocks[index - 1]));
    }
    for (const line of block.lines) {
      expect(measure(line, block.font) + block.padding.x * 2).withContext(`"${line}" fits the width`).toBeLessThanOrEqual(maxWidth);
    }
  });
  const first = layout.blocks[0];
  const last = layout.blocks[layout.blocks.length - 1];
  expect(first.top).withContext('first block below the top safe margin').toBeGreaterThanOrEqual(spec.safe.top);
  expect(bottom(last)).withContext('last block above the footer').toBeLessThanOrEqual(layout.footer.top);
  expect(layout.footer.top + layout.footer.height).toBeLessThanOrEqual(spec.height - spec.safe.bottom);
}

describe('social share layout', () => {
  it('offers story 9:16, post 4:5 and square 1:1, with story as the first format', () => {
    expect(SHARE_FORMATS.map(f => [f.id, f.width, f.height, f.ratioLabel])).toEqual([
      ['story', 1080, 1920, '9:16'],
      ['post', 1080, 1350, '4:5'],
      ['square', 1080, 1080, '1:1']
    ]);
  });

  for (const [format, height] of [['story', 1920], ['post', 1350], ['square', 1080]] as [ShareFormat, number][]) {
    it(`lays out ${format} at 1080×${height} without overlapping blocks`, () => {
      const layout = layoutShareImage(tournament, format, measure);

      expect([layout.width, layout.height]).toEqual([1080, height]);
      expectNoOverlapInsideSafeArea(layout);
    });
  }

  it('keeps the story text out of the top and bottom 250 px the platform UI covers', () => {
    const layout = layoutShareImage(tournament, 'story', measure);

    expect(layout.blocks[0].top).toBeGreaterThanOrEqual(250);
    expect(layout.footer.top + layout.footer.height).toBeLessThanOrEqual(1920 - 250);
  });

  it('orders the blocks eyebrow, title, subtitle, divider, then label and value per detail', () => {
    const layout = layoutShareImage({ ...tournament, title: 'Copa', details: [{ label: 'Sede', value: 'Arena' }] }, 'story', measure);

    expect(layout.blocks.map(b => b.role)).toEqual(['eyebrow', 'title', 'subtitle', 'divider', 'detailLabel', 'detailValue']);
    expect(textOf(layout)).toEqual(['TORNEO', 'Copa', 'Club Atlético Norte', 'SEDE', 'Arena']);
  });

  it('skips details whose value is empty, blank or missing, and their labels', () => {
    const layout = layoutShareImage({
      title: 'Copa',
      details: [
        { label: 'Modalidad', value: '' },
        { label: 'Tipo', value: '   ' },
        { label: 'Premio', value: null },
        { label: 'Cupo', value: undefined },
        { label: 'Sede', value: 'Arena' }
      ]
    }, 'post', measure);

    expect(textOf(layout)).toEqual(['Copa', 'SEDE', 'Arena']);
  });

  it('draws no divider and no eyebrow or subtitle when there is nothing to show', () => {
    const layout = layoutShareImage({ eyebrow: '', title: 'Copa', subtitle: ' ', details: [{ label: 'Sede', value: '' }] }, 'square', measure);

    expect(layout.blocks.map(b => b.role)).toEqual(['title']);
  });

  it('wraps a long title on several lines, keeping every word', () => {
    const layout = layoutShareImage(tournament, 'story', measure);
    const title = layout.blocks.find(b => b.role === 'title')!;

    expect(title.lines.length).toBeGreaterThan(1);
    expect(title.lines.join(' ')).toBe(tournament.title);
    expect(title.height).toBe(title.lineHeight * title.lines.length);
  });

  it('shrinks the text until very long content fits above the footer', () => {
    const crowded: ShareContent = {
      eyebrow: 'Torneo',
      title: 'Gran Torneo Internacional de Pádel de Verano Edición Aniversario Copa Ciudad',
      subtitle: 'Asociación Deportiva y Cultural de Jugadores Amateurs del Litoral Argentino',
      details: Array.from({ length: 5 }, (_, i) => ({ label: `Dato ${i}`, value: 'Un valor bastante largo que ocupa dos renglones completos' }))
    };

    for (const spec of SHARE_FORMATS) {
      expectNoOverlapInsideSafeArea(layoutShareImage(crowded, spec.id, measure));
    }
  });

  it('separates the eyebrow pill from the title', () => {
    const layout = layoutShareImage(tournament, 'story', measure);
    const [eyebrow, title] = layout.blocks;

    expect(eyebrow.width).toBe(measure('TORNEO', eyebrow.font) + eyebrow.padding.x * 2);
    expect(title.top).toBeGreaterThan(bottom(eyebrow));
  });
});

describe('wrapText', () => {
  const font = '500 10px sans-serif'; // 5 px per character

  it('breaks between words at the width limit', () => {
    expect(wrapText('uno dos tres cuatro', font, 40, 5, measure)).toEqual(['uno dos', 'tres', 'cuatro']);
  });

  it('splits a word wider than the line by characters', () => {
    expect(wrapText('abcdefghijkl', font, 25, 5, measure)).toEqual(['abcde', 'fghij', 'kl']);
  });

  it('cuts text beyond the line limit with an ellipsis that still fits', () => {
    const lines = wrapText('uno dos tres cuatro cinco', font, 40, 2, measure);

    expect(lines).toEqual(['uno dos', 'tres…']);
    expect(lines.every(line => measure(line, font) <= 40)).toBeTrue();
  });

  it('returns no lines for blank text', () => {
    expect(wrapText('   ', font, 40, 2, measure)).toEqual([]);
  });
});

describe('formatDateRange', () => {
  it('joins different dates with an en dash', () => {
    expect(formatDateRange('25/12/2026', '15/01/2027')).toBe('25/12/2026 – 15/01/2027');
  });

  it('shows a single date when both ends match or one is missing', () => {
    expect(formatDateRange('25/12/2026', '25/12/2026')).toBe('25/12/2026');
    expect(formatDateRange('25/12/2026', '')).toBe('25/12/2026');
    expect(formatDateRange('', '15/01/2027')).toBe('15/01/2027');
    expect(formatDateRange('', '')).toBe('');
  });
});

describe('shareFileName', () => {
  it('names the file after the type, a slug of the title and the format', () => {
    expect(shareFileName('tournament', 'Torneo Comercial 2026', 'story')).toBe('zonar-hub-tournament-torneo-comercial-2026-story.png');
    expect(shareFileName('registration', '  Pérez / Gómez ', 'square')).toBe('zonar-hub-registration-perez-gomez-square.png');
  });

  it('still names the file when the title has no usable characters', () => {
    expect(shareFileName('tournament', '🏆', 'post')).toBe('zonar-hub-tournament-post.png');
  });
});

describe('renderShareImage', () => {
  it('fits an image background with cover, keeping its proportions', () => {
    const canvas = document.createElement('canvas');
    canvas.width = 1080;
    canvas.height = 1920;
    const ctx = canvas.getContext('2d')!;
    const source = document.createElement('canvas');
    source.width = 100;
    source.height = 100;
    const drawImage = spyOn(ctx, 'drawImage').and.callThrough();
    const layout = layoutShareImage(tournament, 'story', measure);

    renderShareImage(ctx, layout, { kind: 'image', image: source, width: 100, height: 100 }, null);

    const [, x, y, width, height] = drawImage.calls.first().args as unknown as number[];
    expect(width).toBe(height);
    expect([x, y, width, height]).toEqual([-420, 0, 1920, 1920]);
  });

  it('draws every text line of the layout', () => {
    const canvas = document.createElement('canvas');
    canvas.width = 1080;
    canvas.height = 1350;
    const ctx = canvas.getContext('2d')!;
    const fillText = spyOn(ctx, 'fillText').and.callThrough();
    const layout = layoutShareImage(tournament, 'post', measure);

    renderShareImage(ctx, layout, { kind: 'brand' }, null);

    const drawn = fillText.calls.allArgs().map(args => args[0]);
    expect(drawn).toEqual([...textOf(layout), 'ZONAR HUB']);
  });

  describe('court lines (S5)', () => {
    function courtOutlines(background: 'brand' | 'image', sportKey?: string | null): number {
      const canvas = Object.assign(document.createElement('canvas'), { width: 1080, height: 1080 });
      const ctx = canvas.getContext('2d')!;
      const strokeRect = spyOn(ctx, 'strokeRect').and.callThrough();
      const source = Object.assign(document.createElement('canvas'), { width: 10, height: 10 });
      const layout = layoutShareImage(tournament, 'square', measure);
      const drawn = background === 'brand' ? { kind: 'brand' as const } : { kind: 'image' as const, image: source, width: 10, height: 10 };

      renderShareImage(ctx, layout, drawn, null, { sportKey });

      return strokeRect.calls.count();
    }

    it('draws the court over an image background when the sport is padel', () => {
      expect(courtOutlines('image', 'padel')).toBe(1);
      expect(courtOutlines('image', ' Padel ')).toBe(1);
    });

    it('draws no court over an image background for another sport or without a sport', () => {
      expect(courtOutlines('image', 'tennis')).toBe(0);
      expect(courtOutlines('image', null)).toBe(0);
      expect(courtOutlines('image')).toBe(0);
    });

    it('keeps the court of the brand background for padel and when no sport is named, not for another sport', () => {
      expect(courtOutlines('brand', 'padel')).toBe(1);
      expect(courtOutlines('brand')).toBe(1);
      expect(courtOutlines('brand', 'football')).toBe(0);
    });

    it('decides the overlay from the background kind and the sport key', () => {
      expect(shareShowsCourtLines('image', 'padel')).toBeTrue();
      expect(shareShowsCourtLines('image', 'pickleball')).toBeFalse();
      expect(shareShowsCourtLines('brand', '')).toBeTrue();
      expect(shareShowsCourtLines('brand', 'tennis')).toBeFalse();
    });
  });
});

describe('opaqueBounds', () => {
  it('finds the visible part of an image with transparent margins', async () => {
    const source = Object.assign(document.createElement('canvas'), { width: 40, height: 20 });
    const ctx = source.getContext('2d')!;
    ctx.fillStyle = '#fff';
    ctx.fillRect(5, 6, 20, 4);
    const image = new Image();
    await new Promise(resolve => {
      image.onload = resolve;
      image.src = source.toDataURL('image/png');
    });

    expect(opaqueBounds(image)).toEqual({ x: 5, y: 6, width: 20, height: 4 });
  });
});
