import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { NotificationService } from './notification.service';

/** Route segment of the public tournament showcase; the detail route is `tournaments/:slug`. */
export const PUBLIC_TOURNAMENTS_ROUTE = 'tournaments';

/** Query parameter of the public tournament page that selects its initial tab (`?tab=bracket`). */
export const PUBLIC_TOURNAMENT_TAB_PARAM = 'tab';

/** App-relative path of a public tournament detail page. Single source for share links and router links. */
export function publicTournamentPath(slug: string): string {
  return `/${PUBLIC_TOURNAMENTS_ROUTE}/${encodeURIComponent(slug)}`;
}

/** App-relative path of the public registration form of a tournament (`tournaments/:slug/register`). */
export function publicRegistrationPath(slug: string): string {
  return `${publicTournamentPath(slug)}/register`;
}

/** App-relative path of the public confirmed pairs of a tournament (`tournaments/:slug/confirmed-pairs`). */
export function publicConfirmedPairsPath(slug: string): string {
  return `${publicTournamentPath(slug)}/confirmed-pairs`;
}

/** App-relative path of a public tournament detail page opened on one of its tabs. */
export function publicTournamentTabPath(slug: string, tab: string): string {
  return `${publicTournamentPath(slug)}?${PUBLIC_TOURNAMENT_TAB_PARAM}=${encodeURIComponent(tab)}`;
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

  /** Share link opened on one tab of the tournament page, e.g. the published draw on `bracket`. */
  tabUrl(slug: string, tab: string): string {
    return `${this.document.location.origin}${publicTournamentTabPath(slug, tab)}`;
  }

  /** Absolute link of the public registration form: players open it to sign up themselves (S1). */
  registrationUrl(slug: string): string {
    return `${this.document.location.origin}${publicRegistrationPath(slug)}`;
  }

  /** Copies the share link and reports the outcome through the shared toast. */
  copyShareUrl(slug: string): Promise<boolean> {
    return this.copy(this.shareUrl(slug));
  }

  /** Copies the public registration link and reports the outcome through the shared toast. */
  copyRegistrationUrl(slug: string): Promise<boolean> {
    return this.copy(this.registrationUrl(slug));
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
