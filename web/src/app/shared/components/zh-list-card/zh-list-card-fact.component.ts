import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';
import { MatIcon } from '@angular/material/icon';

/**
 * One label/value pair inside `<zh-list-card>`. The value is projected so
 * pages keep their own pipes (`| t`, `| formatDate`) and markup.
 * Use `wide` for long values (messages, lists) that need the full row.
 */
@Component({
  selector: 'zh-list-card-fact',
  standalone: true,
  imports: [MatIcon],
  host: {
    role: 'listitem',
    class: 'zh-list-card-fact',
    '[class.zh-list-card-fact--wide]': 'wide()'
  },
  template: `
    @if (icon()) {
      <mat-icon class="zh-list-card-fact__icon" aria-hidden="true">{{ icon() }}</mat-icon>
    }
    <span class="zh-list-card-fact__body">
      <span class="zh-list-card-fact__label">{{ label() }}</span>
      <span class="zh-list-card-fact__value"><ng-content></ng-content></span>
    </span>
  `,
  styles: [`
    :host {
      display: flex;
      align-items: flex-start;
      gap: var(--zh-space-xs);
      min-width: 0;
    }

    :host(.zh-list-card-fact--wide) {
      grid-column: 1 / -1;
    }

    .zh-list-card-fact__icon {
      flex-shrink: 0;
      width: 18px;
      height: 18px;
      font-size: 18px;
      margin-top: 1px;
      color: var(--zh-text-muted);
    }

    .zh-list-card-fact__body {
      display: flex;
      flex-direction: column;
      min-width: 0;
    }

    .zh-list-card-fact__label {
      font-size: var(--zh-font-size-2xs);
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      color: var(--zh-text-muted);
    }

    .zh-list-card-fact__value {
      font-size: var(--zh-font-size-sm);
      font-weight: 500;
      line-height: 1.4;
      color: var(--zh-text-primary);
      overflow-wrap: anywhere;
      display: -webkit-box;
      -webkit-box-orient: vertical;
      -webkit-line-clamp: 3;
      line-clamp: 3;
      overflow: hidden;
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ZhListCardFactComponent {
  /** Translated label shown above the value. */
  readonly label = input.required<string>();
  /** Optional Material Symbols ligature, decorative only. */
  readonly icon = input<string | null | undefined>(null);
  readonly wide = input(false, { transform: booleanAttribute });
}
