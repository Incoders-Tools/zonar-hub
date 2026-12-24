import { Component, input, output } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { PublicPlayerMatch } from '../../../../core/models';
import {
  PUBLIC_SEARCH_DEBOUNCE_MS,
  PublicSearchCombobox,
  PublicSearchFn,
  PublicSearchMessages
} from '../public-search-combobox/public-search-combobox';

/** Wait after the last keystroke before searching. */
export const PLAYER_SEARCH_DEBOUNCE_MS = PUBLIC_SEARCH_DEBOUNCE_MS;

/** Looks up players for a trimmed query of at least 3 characters; rejects with a translation key. */
export type PublicPlayerSearchFn = PublicSearchFn<PublicPlayerMatch>;

let nextId = 0;

/** Up to two initials of a display name, for the avatar of a player. */
export function playerInitials(name: string): string {
  return name.trim().split(/\s+/).filter(Boolean).slice(0, 2).map(part => part[0].toLocaleUpperCase()).join('');
}

/**
 * Search box of the public registration wizard (registration-experience S2): finds the active players of the
 * tournament's organization by name and emits the chosen one. The combobox behavior is the shared
 * `PublicSearchCombobox`; data access is the `search` input, so the component never talks to HTTP.
 */
@Component({
  selector: 'app-public-player-search',
  standalone: true,
  imports: [MatIcon, TranslatePipe],
  templateUrl: './public-player-search.component.html',
  styleUrl: './public-player-search.component.scss'
})
export class PublicPlayerSearchComponent extends PublicSearchCombobox<PublicPlayerMatch> {
  readonly inputId = input(`public-player-search-${nextId++}`);
  /** Players already chosen in other slots or members: listed but not selectable, like those already registered. */
  readonly excludedIds = input<readonly string[]>([]);

  readonly selected = output<PublicPlayerMatch>();
  readonly manualRequested = output<void>();

  protected readonly messages: PublicSearchMessages = {
    searching: 'registration.public.player.searching',
    noResults: 'registration.public.player.noResults',
    resultsOne: 'registration.public.player.resultsOne',
    resultsMany: 'registration.public.player.resultsMany'
  };

  initials(name: string): string {
    return playerInitials(name);
  }

  isExcluded(player: PublicPlayerMatch): boolean {
    return this.excludedIds().includes(player.id);
  }

  /** Read-only rows: chosen in another slot, or already registered in this tournament (polish S2). */
  isUnavailable(player: PublicPlayerMatch): boolean {
    return player.alreadyRegistered === true || this.isExcluded(player);
  }

  protected emitSelected(player: PublicPlayerMatch): void {
    this.selected.emit(player);
  }
}
