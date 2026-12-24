import { Component, input, output, signal, inject, computed, effect, OnInit, OnDestroy, HostListener, ElementRef, viewChild } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { AsyncButtonComponent } from '../async-button/async-button.component';
import { ZhFormActionsComponent } from '../zh-form-actions/zh-form-actions.component';
import { ContentService } from '../../../core/services/content.service';
import { I18nService } from '../../../core/i18n/i18n.service';
import { NotificationService } from '../../../core/services/notification.service';
import {
  DEFAULT_SHARE_FORMAT,
  SHARE_FORMATS,
  ShareBackground,
  ShareContent,
  ShareDetail,
  ShareFormat,
  ShareLogo,
  ZONAR_BRAND_SWATCH,
  ZONAR_LOGO_URL,
  layoutShareImage,
  opaqueBounds,
  renderShareImage,
  shareFileName,
  shareFormatSpec
} from './social-share-layout';

/** One labelled fact of the image ("Fechas" → "25/12/2026 – 15/01/2027"); empty values are not drawn. */
export type SocialShareDetail = ShareDetail;

/**
 * Payload for social share preview. Labels and values arrive already translated and formatted.
 */
export interface SocialSharePayload {
  type: 'tournament' | 'registration' | 'general';
  title: string;
  subtitle?: string | null;
  details: SocialShareDetail[];
  /** Sport key of what is shared (`padel`...): padel draws the court lines on every background (S5). */
  sportKey?: string | null;
}

/** A selectable background: the Zonar Hub brand background or an active flyer background. */
export interface ShareBackgroundOption {
  id: string;
  name: string;
  /** CSS `background` of the selector swatch. */
  swatch: string;
  /** Image drawn with cover fit; null for the brand background. */
  imageUrl: string | null;
}

export const BRAND_BACKGROUND_ID = 'zonar-hub';

@Component({
  selector: 'app-social-share-preview',
  standalone: true,
  imports: [TranslatePipe, AsyncButtonComponent, ZhFormActionsComponent],
  templateUrl: './social-share-preview.component.html',
  styleUrl: './social-share-preview.component.scss'
})
export class SocialSharePreviewComponent implements OnInit, OnDestroy {
  private readonly content = inject(ContentService);
  private readonly i18n = inject(I18nService);
  private readonly notifications = inject(NotificationService);
  private readonly doc = inject(DOCUMENT);

  readonly payload = input.required<SocialSharePayload>();
  readonly close = output<void>();
  readonly shared = output<void>();

  readonly formats = SHARE_FORMATS;
  readonly format = signal<ShareFormat>(DEFAULT_SHARE_FORMAT);
  readonly formatSpec = computed(() => shareFormatSpec(this.format()));
  readonly selectedBackgroundId = signal(BRAND_BACKGROUND_ID);
  readonly downloading = signal(false);

  private readonly canvasRef = viewChild<ElementRef<HTMLCanvasElement>>('canvas');
  /** Bumped when web fonts finish loading so the preview is measured again with them. */
  private readonly fontsVersion = signal(0);
  private readonly images = new Map<string, Promise<HTMLImageElement | null>>();
  private renderToken = 0;
  private logoBounds: ShareLogo['crop'] | null = null;

  readonly backgroundOptions = computed<ShareBackgroundOption[]>(() => {
    const type = this.payload().type;
    const brand: ShareBackgroundOption = {
      id: BRAND_BACKGROUND_ID,
      name: this.i18n.translate('share.background.brand'),
      swatch: ZONAR_BRAND_SWATCH,
      imageUrl: null
    };
    const flyers = this.content.flyerBackgrounds()
      .filter(b => b.isActive && (b.category === type || b.category === 'general'))
      .sort((a, b) => a.sortOrder - b.sortOrder)
      .map(b => ({ id: b.id, name: b.name, swatch: `center / cover no-repeat url("${b.thumbnailUrl}")`, imageUrl: b.imageUrl }));
    return [brand, ...flyers];
  });

  readonly selectedBackground = computed(() =>
    this.backgroundOptions().find(option => option.id === this.selectedBackgroundId()) ?? this.backgroundOptions()[0]);

  /** What the image says, read by assistive technology in place of the canvas. */
  readonly shareContent = computed<ShareContent>(() => {
    const payload = this.payload();
    return {
      eyebrow: this.i18n.translate(`share.eyebrow.${payload.type}`),
      title: payload.title,
      subtitle: payload.subtitle,
      details: payload.details
    };
  });

  readonly previewLabel = computed(() => {
    const content = this.shareContent();
    return [content.eyebrow, content.title, content.subtitle,
      ...content.details.filter(d => (d.value ?? '').trim() !== '').map(d => `${d.label}: ${d.value}`)]
      .filter(part => (part ?? '').trim() !== '')
      .join('. ');
  });

  constructor() {
    effect(() => {
      const canvas = this.canvasRef()?.nativeElement;
      const content = this.shareContent();
      const format = this.format();
      const background = this.selectedBackground();
      const sportKey = this.payload().sportKey;
      this.fontsVersion();
      if (canvas) void this.render(canvas, content, format, background, sportKey);
    });
  }

  ngOnInit(): void {
    this.doc.body.style.overflow = 'hidden';
    this.doc.fonts?.ready.then(() => this.fontsVersion.update(v => v + 1));
  }

  ngOnDestroy(): void {
    this.doc.body.style.overflow = '';
    this.renderToken++;
  }

  @HostListener('document:keydown.escape')
  onEscKey(): void {
    this.close.emit();
  }

  onOverlayClick(event: MouseEvent): void {
    if ((event.target as HTMLElement).classList.contains('share-overlay')) {
      this.close.emit();
    }
  }

  /** Exports the preview canvas itself, so the file is exactly what the dialog shows. */
  async downloadImage(): Promise<void> {
    const canvas = this.canvasRef()?.nativeElement;
    if (!canvas) return;
    this.downloading.set(true);
    try {
      await this.render(canvas, this.shareContent(), this.format(), this.selectedBackground(), this.payload().sportKey);
      const blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, 'image/png'));
      if (!blob) throw new Error('empty image');
      const url = URL.createObjectURL(blob);
      const link = this.doc.createElement('a');
      link.download = shareFileName(this.payload().type, this.payload().title, this.format());
      link.href = url;
      link.click();
      setTimeout(() => URL.revokeObjectURL(url), 0);
      this.shared.emit();
    } catch {
      // A background served without CORS taints the canvas and blocks the export.
      this.notifications.error(this.i18n.translate('share.downloadError'));
    } finally {
      this.downloading.set(false);
    }
  }

  private async render(
    canvas: HTMLCanvasElement,
    content: ShareContent,
    format: ShareFormat,
    option: ShareBackgroundOption,
    sportKey: string | null | undefined
  ): Promise<void> {
    const token = ++this.renderToken;
    const [backgroundImage, logoImage] = await Promise.all([
      option.imageUrl ? this.loadImage(option.imageUrl) : Promise.resolve(null),
      this.loadImage(ZONAR_LOGO_URL)
    ]);
    if (token !== this.renderToken) return;

    const ctx = canvas.getContext('2d');
    if (!ctx) return;
    const measure = (text: string, font: string) => {
      ctx.font = font;
      return ctx.measureText(text).width;
    };
    const layout = layoutShareImage(content, format, measure);
    canvas.width = layout.width;
    canvas.height = layout.height;

    const background: ShareBackground = backgroundImage
      ? { kind: 'image', image: backgroundImage, width: backgroundImage.naturalWidth, height: backgroundImage.naturalHeight }
      : { kind: 'brand' };
    const logo: ShareLogo | null = logoImage ? { image: logoImage, crop: this.logoCrop(logoImage) } : null;
    renderShareImage(ctx, layout, background, logo, { sportKey });
  }

  private logoCrop(image: HTMLImageElement): ShareLogo['crop'] {
    this.logoBounds ??= opaqueBounds(image, this.doc);
    return this.logoBounds;
  }

  private loadImage(url: string): Promise<HTMLImageElement | null> {
    let load = this.images.get(url);
    if (!load) {
      load = new Promise(resolve => {
        const img = new Image();
        if (!url.startsWith('data:') && !url.startsWith('/')) img.crossOrigin = 'anonymous';
        img.onload = () => resolve(img.naturalWidth > 0 ? img : null);
        img.onerror = () => resolve(null);
        img.src = url;
      });
      this.images.set(url, load);
    }
    return load;
  }
}
