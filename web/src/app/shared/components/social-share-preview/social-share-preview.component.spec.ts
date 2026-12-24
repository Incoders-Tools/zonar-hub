import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SocialSharePreviewComponent, SocialSharePayload, BRAND_BACKGROUND_ID } from './social-share-preview.component';
import { ContentService } from '../../../core/services/content.service';

const payload: SocialSharePayload = {
  type: 'tournament',
  title: 'Torneo Comercial 2026',
  subtitle: 'Club Atlético Norte',
  details: [
    { label: 'Sede', value: 'Court Sunset' },
    { label: 'Fechas', value: '25/12/2026 – 15/01/2027' },
    { label: 'Modalidad', value: '' },
    { label: 'Cupo', value: 'Sin límite' }
  ]
};

describe('SocialSharePreviewComponent', () => {
  let component: SocialSharePreviewComponent;
  let fixture: ComponentFixture<SocialSharePreviewComponent>;
  let element: HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SocialSharePreviewComponent]
    }).compileComponents();

    fixture = TestBed.createComponent(SocialSharePreviewComponent);
    component = fixture.componentInstance;
    element = fixture.nativeElement;
    fixture.componentRef.setInput('payload', payload);
    fixture.detectChanges();
  });

  afterEach(() => fixture.destroy());

  const canvas = () => element.querySelector<HTMLCanvasElement>('canvas.share-dialog__canvas')!;
  const formatButton = (id: string) => element.querySelector<HTMLButtonElement>(`[data-format="${id}"]`)!;

  /** The preview is drawn after its images load; wait until the canvas has the expected size. */
  async function canvasSize(width: number, height: number): Promise<[number, number]> {
    for (let attempt = 0; attempt < 100 && (canvas().width !== width || canvas().height !== height); attempt++) {
      await new Promise(resolve => setTimeout(resolve, 20));
    }
    return [canvas().width, canvas().height];
  }

  it('selects the vertical story format by default and draws the preview at 1080×1920', async () => {
    expect(formatButton('story').getAttribute('aria-pressed')).toBe('true');
    expect(formatButton('post').getAttribute('aria-pressed')).toBe('false');
    expect(await canvasSize(1080, 1920)).toEqual([1080, 1920]);
  });

  it('redraws the same preview canvas in the format the user picks', async () => {
    formatButton('post').click();
    fixture.detectChanges();

    expect(formatButton('post').getAttribute('aria-pressed')).toBe('true');
    expect(formatButton('story').getAttribute('aria-pressed')).toBe('false');
    expect(await canvasSize(1080, 1350)).toEqual([1080, 1350]);

    formatButton('square').click();
    fixture.detectChanges();

    expect(await canvasSize(1080, 1080)).toEqual([1080, 1080]);
  });

  it('describes each format with its name and ratio, and explains the selected one', () => {
    const labels = Array.from(element.querySelectorAll('.share-dialog__format')).map(button =>
      Array.from(button.querySelectorAll('span')).map(span => span.textContent!.trim()).filter(Boolean).join(' '));

    expect(labels).toEqual(['Historia / Reel 9:16', 'Publicación 4:5', 'Cuadrado 1:1']);
    expect(element.querySelector('.share-dialog__hint')!.textContent).toContain('1080 × 1920');

    formatButton('square').click();
    fixture.detectChanges();

    expect(element.querySelector('.share-dialog__hint')!.textContent).toContain('1080 × 1080');
  });

  it('offers the Zonar Hub background first and selected, followed by the active flyer backgrounds', () => {
    const content = TestBed.inject(ContentService);
    const expected = content.flyerBackgrounds()
      .filter(b => b.isActive && (b.category === 'tournament' || b.category === 'general'))
      .map(b => b.id);
    const thumbs = Array.from(element.querySelectorAll<HTMLButtonElement>('.share-dialog__bg-thumb'));

    expect(thumbs.map(t => t.dataset['background'])).toEqual([BRAND_BACKGROUND_ID, ...expected]);
    expect(thumbs[0].getAttribute('aria-pressed')).toBe('true');
    expect(thumbs[0].getAttribute('aria-label')).toBe('Zonar Hub');

    thumbs[1].click();
    fixture.detectChanges();

    expect(component.selectedBackground().id).toBe(expected[0]);
    expect(thumbs[1].getAttribute('aria-pressed')).toBe('true');
    expect(thumbs[0].getAttribute('aria-pressed')).toBe('false');
  });

  it('labels the preview with the image text, leaving out empty details', () => {
    expect(canvas().getAttribute('role')).toBe('img');
    expect(canvas().getAttribute('aria-label')).toBe(
      'Torneo. Torneo Comercial 2026. Club Atlético Norte. Sede: Court Sunset. Fechas: 25/12/2026 – 15/01/2027. Cupo: Sin límite'
    );
  });

  it('downloads the preview canvas as a PNG named after the tournament and format', async () => {
    await canvasSize(1080, 1920);
    let downloaded = '';
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function (this: HTMLAnchorElement) {
      downloaded = this.download;
    });
    const toBlob = spyOn(canvas(), 'toBlob').and.callThrough();
    let shared = false;
    component.shared.subscribe(() => (shared = true));

    await component.downloadImage();

    expect(toBlob).toHaveBeenCalled();
    expect(downloaded).toBe('zonar-hub-tournament-torneo-comercial-2026-story.png');
    expect(shared).toBeTrue();
    expect(component.downloading()).toBeFalse();
  });

  describe('court lines over a flyer background (S5)', () => {
    /** Selects the first flyer background and returns how many court outlines its render drew. */
    async function courtOutlinesOnFlyer(sportKey: string | null): Promise<number> {
      fixture.componentRef.setInput('payload', { ...payload, sportKey });
      fixture.detectChanges();
      const drawImage = spyOn(CanvasRenderingContext2D.prototype, 'drawImage').and.callThrough();
      const strokeRect = spyOn(CanvasRenderingContext2D.prototype, 'strokeRect').and.callThrough();
      element.querySelectorAll<HTMLButtonElement>('.share-dialog__bg-thumb')[1].click();
      fixture.detectChanges();
      // The flyer image is drawn first; the logo (when it loads) comes after the court lines
      for (let attempt = 0; attempt < 100 && drawImage.calls.count() === 0; attempt++) {
        await new Promise(resolve => setTimeout(resolve, 20));
      }
      expect(drawImage).toHaveBeenCalled();
      return strokeRect.calls.count();
    }

    it('draws the court over the flyer background of a padel tournament', async () => {
      expect(await courtOutlinesOnFlyer('padel')).toBe(1);
    });

    it('draws no court over the flyer background of another sport', async () => {
      expect(await courtOutlinesOnFlyer('tennis')).toBe(0);
    });
  });

  it('emits close from the close button', () => {
    let closed = 0;
    component.close.subscribe(() => closed++);

    element.querySelector<HTMLButtonElement>('.share-dialog__close')!.click();

    expect(closed).toBe(1);
  });
});
