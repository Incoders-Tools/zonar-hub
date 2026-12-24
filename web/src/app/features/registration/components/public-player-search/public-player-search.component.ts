import { Component, DestroyRef, ElementRef, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, Subject, catchError, filter, from, map, of, startWith, switchMap, timer } from 'rxjs';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PUBLIC_PLAYER_SEARCH_MIN_LENGTH, PublicPlayerMatch } from '../../../../core/models';

/** Wait after the last keystroke before searching. */
export const PLAYER_SEARCH_DEBOUNCE_MS = 300;

/** Looks up players for a trimmed query of at least 3 characters; rejects with a translation key. */
export type PublicPlayerSearchFn = (query: string) => Promise<PublicPlayerMatch[]>;

type SearchState =
  | { kind: 'idle' }
  | { kind: 'short' }
  | { kind: 'loading'; query: string }
  | { kind: 'results'; query: string; items: PublicPlayerMatch[] }
  | { kind: 'error'; query: string; errorKey: string };

let nextId = 0;

/** Up to two initials of a display name, for the avatar of a player. */
export function playerInitials(name: string): string {
  return name.trim().split(/\s+/).filter(Boolean).slice(0, 2).map(part => part[0].toLocaleUpperCase()).join('');
}

/**
 * Search box of the public registration wizard (registration-experience S2): finds the active players of the
 * tournament's organization by name and emits the chosen one. A WAI-ARIA combobox with a listbox popup: the focus
 * stays on the input and `aria-activedescendant` names the highlighted option. Data access is the `search` input,
 * so the component never talks to HTTP.
 */
@Component({
  selector: 'app-public-player-search',
  standalone: true,
  imports: [MatIcon, TranslatePipe],
  templateUrl: './public-player-search.component.html',
  styleUrl: './public-player-search.component.scss'
})
export class PublicPlayerSearchComponent {
  private readonly i18n = inject(I18nService);

  readonly search = input.required<PublicPlayerSearchFn>();
  /** Id of the text input, so an outer label or a focus call can reach it. */
  readonly inputId = input(`public-player-search-${nextId++}`);
  /** Players already chosen in other slots: listed but not selectable, like those already registered. */
  readonly excludedIds = input<readonly string[]>([]);
  readonly disabled = input(false);

  readonly selected = output<PublicPlayerMatch>();
  readonly manualRequested = output<void>();

  private readonly input = viewChild.required<ElementRef<HTMLInputElement>>('field');
  /** Trimmed queries; `now` skips the debounce (short queries and retries). */
  private readonly queries = new Subject<{ query: string; now: boolean }>();

  readonly query = signal('');
  readonly state = signal<SearchState>({ kind: 'idle' });
  readonly open = signal(false);
  readonly activeIndex = signal(-1);

  readonly listboxId = computed(() => `${this.inputId()}-listbox`);
  readonly statusId = computed(() => `${this.inputId()}-status`);
  readonly hintId = computed(() => `${this.inputId()}-hint`);
  readonly items = computed(() => {
    const state = this.state();
    return state.kind === 'results' ? state.items : [];
  });
  readonly expanded = computed(() => this.open() && this.items().length > 0);
  readonly activeDescendant = computed(() =>
    this.expanded() && this.activeIndex() >= 0 ? this.optionId(this.activeIndex()) : null);
  /** Polite announcement of the search outcome; empty while typing short queries. */
  readonly statusText = computed(() => {
    const state = this.state();
    const t = (key: string) => this.i18n.translate(key);
    switch (state.kind) {
      case 'loading': return t('registration.public.player.searching');
      case 'results':
        if (state.items.length === 0) return t('registration.public.player.noResults').replace('{query}', state.query);
        return state.items.length === 1 ? t('registration.public.player.resultsOne')
          : t('registration.public.player.resultsMany').replace('{count}', String(state.items.length));
      default: return '';
    }
  });

  constructor() {
    this.queries.pipe(
      // Every keystroke cancels the pending wait and the answer of an older query, so results never arrive out of order.
      switchMap(({ query, now }) => now ? this.run(query) : timer(PLAYER_SEARCH_DEBOUNCE_MS).pipe(
        // The query already shown or in flight sends nothing.
        filter(() => query !== this.currentQuery()),
        switchMap(() => this.run(query)))),
      takeUntilDestroyed(inject(DestroyRef))
    ).subscribe(state => {
      this.state.set(state);
      this.activeIndex.set(state.kind === 'results' ? this.firstSelectable(state.items) : -1);
      if (state.kind === 'results') this.open.set(true);
    });
  }

  optionId(index: number): string {
    return `${this.inputId()}-option-${index}`;
  }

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

  focus(): void {
    this.input().nativeElement.focus();
  }

  onInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.query.set(value);
    const trimmed = value.trim();
    // Short or empty queries settle at once; only real searches wait for the debounce.
    const short = trimmed.length < PUBLIC_PLAYER_SEARCH_MIN_LENGTH;
    if (short) this.open.set(false);
    this.queries.next({ query: trimmed, now: short });
  }

  retry(): void {
    this.queries.next({ query: this.query().trim(), now: true });
    this.focus();
  }

  onKeydown(event: KeyboardEvent): void {
    const items = this.items();
    switch (event.key) {
      case 'ArrowDown':
      case 'ArrowUp': {
        if (items.length === 0) return;
        event.preventDefault();
        if (!this.open()) {
          this.open.set(true);
          return;
        }
        this.activeIndex.set(this.step(event.key === 'ArrowDown' ? 1 : -1));
        return;
      }
      case 'Home':
      case 'End':
        if (!this.expanded()) return;
        event.preventDefault();
        this.activeIndex.set(event.key === 'Home' ? this.firstSelectable(items) : this.lastSelectable(items));
        return;
      case 'Enter': {
        if (!this.expanded()) return;
        event.preventDefault();
        const player = items[this.activeIndex()];
        if (player) this.choose(player);
        return;
      }
      case 'Escape':
        if (this.expanded()) {
          event.preventDefault();
          this.open.set(false);
        }
        return;
    }
  }

  onFocus(): void {
    if (this.items().length > 0) this.open.set(true);
  }

  onBlur(): void {
    this.open.set(false);
  }

  choose(player: PublicPlayerMatch): void {
    if (this.isUnavailable(player)) return;
    this.open.set(false);
    this.selected.emit(player);
  }

  hover(index: number): void {
    if (!this.isUnavailable(this.items()[index])) this.activeIndex.set(index);
  }

  /** Options take the pointer press without moving the focus off the input. */
  keepFocus(event: Event): void {
    event.preventDefault();
  }

  private run(query: string): Observable<SearchState> {
    if (query.length === 0) return of<SearchState>({ kind: 'idle' });
    if (query.length < PUBLIC_PLAYER_SEARCH_MIN_LENGTH) return of<SearchState>({ kind: 'short' });
    return from(this.search()(query)).pipe(
      map(items => ({ kind: 'results', query, items }) as SearchState),
      catchError((error: unknown) => of<SearchState>({
        kind: 'error', query, errorKey: error instanceof Error ? error.message : 'common.unexpectedError'
      })),
      startWith<SearchState>({ kind: 'loading', query }));
  }

  private currentQuery(): string | null {
    const state = this.state();
    return 'query' in state ? state.query : null;
  }

  private step(delta: 1 | -1): number {
    const items = this.items();
    const count = items.length;
    let index = this.activeIndex();
    for (let i = 0; i < count; i++) {
      index = (index + delta + count) % count;
      if (!this.isUnavailable(items[index])) return index;
    }
    return -1;
  }

  private firstSelectable(items: PublicPlayerMatch[]): number {
    return items.findIndex(p => !this.isUnavailable(p));
  }

  private lastSelectable(items: PublicPlayerMatch[]): number {
    for (let i = items.length - 1; i >= 0; i--) if (!this.isUnavailable(items[i])) return i;
    return -1;
  }
}
