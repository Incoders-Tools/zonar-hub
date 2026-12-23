import { Component, input, output } from '@angular/core';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { AsyncButtonComponent } from '../async-button/async-button.component';
import { ZhFormActionsComponent } from '../zh-form-actions/zh-form-actions.component';

@Component({
  selector: 'app-confirm-dialog',
  standalone: true,
  imports: [TranslatePipe, AsyncButtonComponent, ZhFormActionsComponent],
  template: `
    <div class="confirm-overlay" (click)="onCancel()" role="dialog" [attr.aria-label]="titleKey() | t">
      <div class="confirm-dialog" (click)="$event.stopPropagation()">
        <h3 class="confirm-dialog__title">{{ titleKey() | t }}</h3>
        <p class="confirm-dialog__message">{{ messageKey() | t }}</p>
        @if (warningKey()) {
          <p class="confirm-dialog__warning">{{ warningKey() | t }}</p>
        }
        <zh-form-actions>
          <app-async-button class="confirm-dialog__cancel" variant="outline" [disabled]="loading()" (clicked)="onCancel()">
            {{ cancelLabelKey() | t }}
          </app-async-button>
          <app-async-button
            class="confirm-dialog__confirm"
            [variant]="confirmVariant()"
            [loading]="loading()"
            (clicked)="confirmed.emit()">
            {{ confirmLabelKey() | t }}
          </app-async-button>
        </zh-form-actions>
      </div>
    </div>
  `,
  styleUrl: './confirm-dialog.component.scss'
})
export class ConfirmDialogComponent {
  readonly titleKey = input('confirm.deleteTitle');
  readonly messageKey = input('confirm.deleteMessage');
  readonly warningKey = input('confirm.deleteWarning');
  readonly confirmLabelKey = input('common.confirm');
  readonly cancelLabelKey = input('common.cancel');
  readonly confirmVariant = input<'primary' | 'danger'>('danger');
  readonly loading = input(false);
  readonly dangerous = input(false);
  readonly confirmed = output<void>();
  readonly cancelled = output<void>();

  onCancel(): void {
    if (!this.loading()) {
      this.cancelled.emit();
    }
  }
}
