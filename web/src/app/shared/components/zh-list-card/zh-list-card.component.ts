import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ZhListCardFactComponent } from './zh-list-card-fact.component';

/** Pill variants shared with `app-data-table` pills; unknown values fall back to the neutral pill. */
export type ZhListCardStatusVariant =
  | 'active'
  | 'success'
  | 'inactive'
  | 'neutral'
  | 'info'
  | 'warning'
  | 'danger'
  | (string & {});

let nextId = 0;

/**
 * Body of every card rendered by `<zh-collection-view>` in cards mode: header
 * (eyebrow, title, subtitle, status pill), optional description and a compact
 * grid of `<zh-list-card-fact>` items. The surrounding frame (padding, radius,
 * shadow, hover) and the row actions belong to `zh-collection-view`.
 *
 * All text inputs are already-translated strings, so pages keep their own
 * i18n keys and formatting (`| t`, `| formatDate`).
 */
@Component({
  selector: 'zh-list-card',
  standalone: true,
  templateUrl: './zh-list-card.component.html',
  styleUrl: './zh-list-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ZhListCardComponent {
  readonly title = input.required<string>();
  readonly eyebrow = input<string | null | undefined>(null);
  readonly subtitle = input<string | null | undefined>(null);
  readonly description = input<string | null | undefined>(null);
  /** Translated status label; the pill is omitted when empty. */
  readonly status = input<string | null | undefined>(null);
  readonly statusVariant = input<ZhListCardStatusVariant | null | undefined>('neutral');
  /** Optional secondary pill shown before the status (e.g. "Primary"). */
  readonly badge = input<string | null | undefined>(null);
  readonly badgeVariant = input<ZhListCardStatusVariant | null | undefined>('info');

  protected readonly titleId = `zh-list-card-title-${nextId++}`;
}

/** Import both pieces at once in a page: `imports: [...ZH_LIST_CARD]`. */
export const ZH_LIST_CARD = [ZhListCardComponent, ZhListCardFactComponent] as const;
