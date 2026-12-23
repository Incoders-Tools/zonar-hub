import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-async-button',
  standalone: true,
  imports: [],
  host: { '[class.async-btn-host--block]': 'block()' },
  template: `
    <button
      [type]="type()"
      [disabled]="disabled() || loading()"
      [class]="'async-btn async-btn--' + variant() + (block() ? ' async-btn--block' : '') + (loading() ? ' async-btn--loading' : '')"
      [attr.aria-busy]="loading() ? 'true' : null"
      (click)="handleClick()">
      @if (loading()) {
        <span class="async-btn__spinner" role="status" aria-label="loading"></span>
      }
      <span class="async-btn__label" [class.async-btn__text--hidden]="loading()">
        <ng-content></ng-content>
      </span>
    </button>
  `,
  styleUrl: './async-button.component.scss'
})
export class AsyncButtonComponent {
  readonly type = input<'button' | 'submit'>('button');
  /** `outline` is the light, subtly bordered style for cancel and other low-emphasis actions. */
  readonly variant = input<'primary' | 'secondary' | 'outline' | 'danger'>('primary');
  readonly disabled = input(false);
  readonly loading = input(false);
  /** Stretches the button to the full width of its container (card actions, mobile layouts). */
  readonly block = input(false);
  readonly clicked = output<void>();

  handleClick(): void {
    if (!this.disabled() && !this.loading()) {
      this.clicked.emit();
    }
  }
}
