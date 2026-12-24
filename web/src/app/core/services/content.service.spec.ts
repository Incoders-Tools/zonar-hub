import { TestBed } from '@angular/core/testing';
import { ContentService } from './content.service';

/** Markup of a `data:image/svg+xml;base64,...` URL. */
const svgOf = (url: string): string => atob(url.slice(url.indexOf(',') + 1));

describe('ContentService flyer backgrounds', () => {
  let service: ContentService;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(ContentService);
  });

  it('draws the placeholder backgrounds without their name, which would show behind the share facts (S5)', () => {
    const backgrounds = service.flyerBackgrounds();
    expect(backgrounds.length).toBeGreaterThan(0);

    for (const background of backgrounds) {
      const image = svgOf(background.imageUrl);
      expect(image).withContext(background.name).toContain('linearGradient');
      expect(image).withContext(background.name).not.toContain('<text');
      expect(image).withContext(background.name).not.toContain(background.name);
    }
  });

  it('keeps a thumbnail of the same gradient for every background', () => {
    for (const background of service.flyerBackgrounds()) {
      expect(background.thumbnailUrl).withContext(background.name).toMatch(/^data:image\/svg\+xml;base64,/);
      expect(svgOf(background.thumbnailUrl)).withContext(background.name).toBe(svgOf(background.imageUrl));
    }
  });
});
