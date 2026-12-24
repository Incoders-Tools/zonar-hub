import { Injectable } from '@angular/core';

const STORAGE_PREFIX = 'zh.admin.tournament-selection';

/**
 * Last tournament an organizer chose on each backoffice workspace (registrations-and-admin-polish S10), per screen and
 * per organization, kept in `localStorage` so the screen opens on it again. Only the id is stored; the screen checks
 * that the tournament still belongs to the organization before using it. Storage failures (private mode, quota) only
 * mean nothing is remembered.
 */
@Injectable({ providedIn: 'root' })
export class AdminTournamentSelectionService {
  remembered(scope: string, organizationId: string | null): string | null {
    try {
      return localStorage.getItem(storageKey(scope, organizationId)) || null;
    } catch {
      return null;
    }
  }

  remember(scope: string, organizationId: string | null, tournamentId: string | null): void {
    try {
      const key = storageKey(scope, organizationId);
      if (tournamentId) {
        localStorage.setItem(key, tournamentId);
      } else {
        localStorage.removeItem(key);
      }
    } catch {
      // Nothing is remembered
    }
  }
}

export function storageKey(scope: string, organizationId: string | null): string {
  return `${STORAGE_PREFIX}.${scope}.${organizationId || 'all'}`;
}
