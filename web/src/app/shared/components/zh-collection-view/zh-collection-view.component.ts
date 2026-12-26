import {
  Component,
  ContentChild,
  TemplateRef,
  inject,
  input,
  output,
  signal,
  computed,
  effect
} from '@angular/core';
import { CommonModule, NgTemplateOutlet } from '@angular/common';
import { MatIcon } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltip } from '@angular/material/tooltip';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { DataTableComponent, DataTableColumn, DataTableSort } from '../data-table/data-table.component';
import { DataTablePaginatorComponent } from '../data-table-paginator/data-table-paginator.component';
import { LoadingStateComponent } from '../loading-state/loading-state.component';
import { EmptyStateComponent } from '../empty-state/empty-state.component';
import { ErrorStateComponent } from '../error-state/error-state.component';

export type ZhCollectionViewMode = 'table' | 'cards';

export interface ZhCollectionRowAction {
  icon: string;
  labelKey: string;
  action: string;
  variant?: 'default' | 'primary' | 'warn' | 'danger';
}

/** How a card lays out its actions: labelled buttons, the "more" menu, and destructive buttons at the end. */
export interface ZhCardActionGroups {
  inline: ZhCollectionRowAction[];
  overflow: ZhCollectionRowAction[];
  danger: ZhCollectionRowAction[];
}

const STORAGE_PREFIX = 'zh.collection-view.mode';
/** Same breakpoint as the `mobile` SCSS mixin: a table's columns do not fit, so a list opens as cards. */
const PHONE_QUERY = '(max-width: 599px)';

/**
 * Generic collection renderer that hosts both a table and a card grid for the
 * same dataset. Pages provide the table column definition plus a card
 * template (`<ng-template #cardTpl let-row>...</ng-template>`); the user toggle
 * choice is persisted in localStorage per `viewKey`.
 *
 * Default mode rule (per product spec):
 *  - On a phone (below 600px) → default to cards (round 4 S3: a table's columns do not fit).
 *  - Otherwise, if the listing is paginated → default to table.
 *  - If it is not paginated → default to cards.
 *  - The user's last choice for this page (saved by `viewKey`) overrides the
 *    default on subsequent visits.
 */
@Component({
  selector: 'zh-collection-view',
  standalone: true,
  imports: [
    CommonModule,
    NgTemplateOutlet,
    MatIcon,
    MatMenuModule,
    MatTooltip,
    TranslatePipe,
    DataTableComponent,
    DataTablePaginatorComponent,
    LoadingStateComponent,
    EmptyStateComponent,
    ErrorStateComponent
  ],
  templateUrl: './zh-collection-view.component.html',
  styleUrl: './zh-collection-view.component.scss'
})
export class ZhCollectionViewComponent<T extends Record<string, unknown>> {
  /** Stable key used to persist the chosen mode in localStorage. */
  readonly viewKey = input.required<string>();
  readonly items = input.required<T[]>();
  readonly columns = input<DataTableColumn[]>([]);
  readonly loading = input(false);
  readonly error = input(false);
  readonly emptyMessageKey = input('table.noData');
  readonly paginated = input(false);
  readonly pageSize = input(10);
  readonly selectable = input(false);
  readonly reorderable = input(false);
  readonly trackByKey = input('id');
  readonly rowActions = input<ZhCollectionRowAction[]>([]);
  readonly rowActionsFilter = input<((row: T) => ZhCollectionRowAction[]) | null>(null);
  /** Controlled server pagination: `items` is the current page and is rendered as-is in both modes. */
  readonly serverSide = input(false);
  readonly page = input(1);
  readonly totalCount = input<number | null>(null);
  /** Non-destructive actions shown as labelled buttons on each card; the rest go to the "more" menu. */
  readonly cardInlineActions = input(2);
  /** Sort the host applies to `items`, shown on the table headers (see `app-data-table` `sortState`). */
  readonly sortState = input<DataTableSort | null | undefined>(undefined);

  readonly rowAction = output<{ action: string; row: T }>();
  readonly selectionChanged = output<T[]>();
  readonly sorted = output<{ key: string; direction: 'asc' | 'desc' }>();
  readonly retried = output<void>();
  /** Emits the requested page in `serverSide` mode (table and card pager). */
  readonly pageChange = output<number>();

  /** Card layout template provided by the parent. */
  @ContentChild('cardTpl', { read: TemplateRef })
  readonly cardTemplate: TemplateRef<{ $implicit: T; row: T }> | null = null;

  protected readonly mode = signal<ZhCollectionViewMode>('table');

  readonly currentMode = this.mode.asReadonly();

  constructor() {
    // Initial mode = stored choice, fallback to cards on a phone, else (paginated ? table : cards).
    effect(() => {
      const key = this.viewKey();
      if (!key) return;
      const stored = this.readStoredMode(key);
      if (stored) {
        this.mode.set(stored);
      } else {
        this.mode.set(!this.isPhone() && (this.paginated() || this.serverSide()) ? 'table' : 'cards');
      }
    }, { allowSignalWrites: true });
  }

  protected readonly hasItems = computed(() => this.items().length > 0);
  protected readonly showLoading = computed(() => this.loading() && !this.hasItems());
  protected readonly showError = computed(() => this.error() && !this.loading());
  protected readonly serverTotal = computed(() => this.totalCount() ?? this.items().length);

  setMode(mode: ZhCollectionViewMode): void {
    const previousMode = this.mode();
    this.mode.set(mode);
    const key = this.viewKey();
    if (key) {
      try {
        localStorage.setItem(`${STORAGE_PREFIX}.${key}`, mode);
      } catch {
        // ignore (private mode / unsupported)
      }
    }
    if (previousMode !== mode && this.selectable() && this.currentSelection.length > 0) {
      this.currentSelection = [];
      this.selectionChanged.emit([]);
    }
  }

  protected onRowAction(event: { action: string; row: T }): void {
    this.rowAction.emit(event);
  }

  private currentSelection: T[] = [];

  protected onSelectionChanged(rows: T[]): void {
    this.currentSelection = rows;
    this.selectionChanged.emit(rows);
  }

  protected onSorted(event: { key: string; direction: 'asc' | 'desc' }): void {
    this.sorted.emit(event);
  }

  protected onPageChange(page: number): void {
    this.pageChange.emit(page);
  }

  protected onRetried(): void {
    this.retried.emit();
  }

  /** Same per-row rule as `app-data-table`: the filter, when provided, replaces `rowActions`. */
  protected actionsForRow(row: T): ZhCollectionRowAction[] {
    const filter = this.rowActionsFilter();
    return filter ? filter(row) : this.rowActions();
  }

  /**
   * Splits a card's actions, keeping their order: the first `cardInlineActions`
   * non-destructive ones inline, the remaining ones in the overflow menu, and
   * `danger` actions apart at the end so they are never next to a routine action.
   */
  protected cardActionGroups(row: T): ZhCardActionGroups {
    const actions = this.actionsForRow(row);
    const regular = actions.filter(action => action.variant !== 'danger');
    const limit = Math.max(0, this.cardInlineActions());
    return {
      inline: regular.slice(0, limit),
      overflow: regular.slice(limit),
      danger: actions.filter(action => action.variant === 'danger')
    };
  }

  protected onCardAction(action: string, row: T): void {
    this.rowAction.emit({ action, row });
  }

  private isPhone(): boolean {
    return typeof window !== 'undefined' && typeof window.matchMedia === 'function' && window.matchMedia(PHONE_QUERY).matches;
  }

  private readStoredMode(key: string): ZhCollectionViewMode | null {
    try {
      const raw = localStorage.getItem(`${STORAGE_PREFIX}.${key}`);
      if (raw === 'table' || raw === 'cards') return raw;
    } catch {
      // ignore
    }
    return null;
  }
}
