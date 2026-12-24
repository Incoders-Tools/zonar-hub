import { DestroyRef, Directive, ElementRef, InputSignal, computed, inject, input, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, Subject, catchError, filter, from, map, of, startWith, switchMap, timer } from 'rxjs';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PUBLIC_PLAYER_SEARCH_MIN_LENGTH } from '../../../../core/models';

/** Wait after the last keystroke before searching. */
export const PUBLIC_SEARCH_DEBOUNCE_MS = 300;

/** Looks up items for a trimmed query of at least 3 characters; rejects with a translation key. */
export type PublicSearchFn<T> = (query: string) => Promise<T[]>;

export type PublicSearchState<T> =
  | { kind: 'idle' }
  | { kind: 'short' }
  | { kind: 'loading'; query: string }
  | { kind: 'results'; query: string; items: T[] }
  | { kind: 'error'; query: string; errorKey: string };

/** Translation keys of the polite announcement; `noResults` has `{query}`, `resultsMany` has `{count}`. */
export interface PublicSearchMessages {
  searching: string;
  noResults: string;
  resultsOne: string;
  resultsMany: string;
}

/**
 * Behavior of the search boxes of the public registration wizard (players, and teams for a teams tournament): a
 * WAI-ARIA combobox with a listbox popup whose focus stays on the input while `aria-activedescendant` names the
 * highlighted option. Queries wait for the debounce, short ones settle at once, and an older answer never replaces a
 * newer one. Each box supplies its template, its read-only rule and its messages; data access is the `search` input.
 */
@Directive()
export abstract class PublicSearchCombobox<T extends { id: string }> {
  protected readonly i18n = inject(I18nService);

  readonly search = input.required<PublicSearchFn<T>>();
  readonly disabled = input(false);
  /** Id of the text input, so an outer label or a focus call can reach it. */
  abstract readonly inputId: InputSignal<string>;
  protected abstract readonly messages: PublicSearchMessages;

  private readonly input = viewChild.required<ElementRef<HTMLInputElement>>('field');
  /** Trimmed queries; `now` skips the debounce (short queries and retries). */
  private readonly queries = new Subject<{ query: string; now: boolean }>();

  readonly query = signal('');
  readonly state = signal<PublicSearchState<T>>({ kind: 'idle' });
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
      case 'loading': return t(this.messages.searching);
      case 'results':
        if (state.items.length === 0) return t(this.messages.noResults).replace('{query}', state.query);
        return state.items.length === 1 ? t(this.messages.resultsOne)
          : t(this.messages.resultsMany).replace('{count}', String(state.items.length));
      default: return '';
    }
  });

  constructor() {
    this.queries.pipe(
      // Every keystroke cancels the pending wait and the answer of an older query, so results never arrive out of order.
      switchMap(({ query, now }) => now ? this.run(query) : timer(PUBLIC_SEARCH_DEBOUNCE_MS).pipe(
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

  /** Read-only rows are listed but cannot be chosen. */
  abstract isUnavailable(item: T): boolean;
  protected abstract emitSelected(item: T): void;

  optionId(index: number): string {
    return `${this.inputId()}-option-${index}`;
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
        const item = items[this.activeIndex()];
        if (item) this.choose(item);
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

  choose(item: T): void {
    if (this.isUnavailable(item)) return;
    this.open.set(false);
    this.emitSelected(item);
  }

  hover(index: number): void {
    if (!this.isUnavailable(this.items()[index])) this.activeIndex.set(index);
  }

  /** Options take the pointer press without moving the focus off the input. */
  keepFocus(event: Event): void {
    event.preventDefault();
  }

  private run(query: string): Observable<PublicSearchState<T>> {
    if (query.length === 0) return of<PublicSearchState<T>>({ kind: 'idle' });
    if (query.length < PUBLIC_PLAYER_SEARCH_MIN_LENGTH) return of<PublicSearchState<T>>({ kind: 'short' });
    return from(this.search()(query)).pipe(
      map(items => ({ kind: 'results', query, items }) as PublicSearchState<T>),
      catchError((error: unknown) => of<PublicSearchState<T>>({
        kind: 'error', query, errorKey: error instanceof Error ? error.message : 'common.unexpectedError'
      })),
      startWith<PublicSearchState<T>>({ kind: 'loading', query }));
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

  private firstSelectable(items: T[]): number {
    return items.findIndex(item => !this.isUnavailable(item));
  }

  private lastSelectable(items: T[]): number {
    for (let i = items.length - 1; i >= 0; i--) if (!this.isUnavailable(items[i])) return i;
    return -1;
  }
}
