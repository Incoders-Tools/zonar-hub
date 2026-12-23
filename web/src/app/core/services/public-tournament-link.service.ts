import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { NotificationService } from './notification.service';

/** Route segment of the public tournament showcase; the detail route is `tournaments/:slug`. */
export const PUBLIC_TOURNAMENTS_ROUTE = 'tournaments';

/** App-relative path of a public tournament detail page. Single source for share links and router links. */
export function publicTournamentPath(slug: string): string {
  return `/${PUBLIC_TOURNAMENTS_ROUTE}/${encodeURIComponent(slug)}`;
}

/** App-relative path of a public tournament's draw page (`tournaments/:slug/draw`). */
export function publicTournamentDrawPath(slug: string): string {
  return `${publicTournamentPath(slug)}/draw`;
}

/**
 * Builds and copies the share link of a public tournament. The slug comes from the API
 * (`publicSlug`) and never changes, so the link stays valid when visibility is toggled.
 */
@Injectable({ providedIn: 'root' })
export class PublicTournamentLinkService {
  private readonly document = inject(DOCUMENT);
  private readonly notification = inject(NotificationService);

  shareUrl(slug: string): string {
    return `${this.document.location.origin}${publicTournamentPath(slug)}`;
  }

  /** Share link of the tournament's published draw. */
  drawShareUrl(slug: string): string {
    return `${this.document.location.origin}${publicTournamentDrawPath(slug)}`;
  }

  /** Copies the share link and reports the outcome through the shared toast. */
  copyShareUrl(slug: string): Promise<boolean> {
    return this.copy(this.shareUrl(slug));
  }

  /** Copies the draw share link and reports the outcome through the shared toast. */
  copyDrawShareUrl(slug: string): Promise<boolean> {
    return this.copy(this.drawShareUrl(slug));
  }

  private async copy(url: string): Promise<boolean> {
    try {
      await navigator.clipboard.writeText(url);
      this.notification.success('admin.tournaments.share.copySuccess');
      return true;
    } catch {
      this.notification.error('admin.tournaments.share.copyError');
      return false;
    }
  }
}
