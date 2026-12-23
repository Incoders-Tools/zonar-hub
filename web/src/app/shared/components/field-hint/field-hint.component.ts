import {
  Component,
  DestroyRef,
  ElementRef,
  afterRenderEffect,
  computed,
  inject,
  input,
  signal,
  viewChild
} from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { I18nService } from '../../../core/i18n/i18n.service';

let nextFieldHintId = 0;

/**
 * Help text under a form field. A hint that fits on one line is shown inline; a longer one is cut to one line with an
 * ellipsis and an "i" toggle (`aria-expanded`, `aria-controls`) shows it whole, so fields in one row keep their
 * controls and hints aligned whatever the hint length.
 */
@Component({
  selector: 'app-field-hint',
  standalone: true,
  imports: [MatIcon],
  templateUrl: './field-hint.component.html',
  styleUrl: './field-hint.component.scss'
})
export class FieldHintComponent {
  private readonly i18n = inject(I18nService);

  /** Translated help text; nothing renders when it is empty. */
  readonly text = input<string>('');
  /** Translated label of the field, added to the toggle's accessible name. */
  readonly label = input<string>('');

  readonly textId = `zh-field-hint-${nextFieldHintId++}`;
  /** The collapsed text does not fit on one line. */
  protected readonly overflowing = signal(false);
  protected readonly expanded = signal(false);
  /** The toggle stays while the hint is open, so it can be closed again. */
  protected readonly collapsible = computed(() => this.overflowing() || this.expanded());

  protected readonly toggleLabel = computed(() => {
    const action = this.i18n.translate(this.expanded() ? 'fieldHint.showLess' : 'fieldHint.showMore');
    return this.label() ? `${action}: ${this.label()}` : action;
  });

  private readonly textRef = viewChild<ElementRef<HTMLElement>>('textRef');

  constructor() {
    const destroyRef = inject(DestroyRef);
    let observer: ResizeObserver | null = null;
    let observed: HTMLElement | null = null;

    // Measures after every render that may change the text or its width (new text, open/close, resize)
    afterRenderEffect(() => {
      this.text();
      this.expanded();
      const element = this.textRef()?.nativeElement ?? null;
      if (element !== observed) {
        observer?.disconnect();
        observed = element;
        if (element && typeof ResizeObserver !== 'undefined') {
          observer = new ResizeObserver(() => this.measure());
          observer.observe(element);
        }
      }
      this.measure();
    });
    destroyRef.onDestroy(() => observer?.disconnect());
  }

  toggle(): void {
    this.expanded.update(open => !open);
  }

  private measure(): void {
    const element = this.textRef()?.nativeElement;
    // Only the collapsed one-line layout tells whether the text fits (the DOM may still show the open state)
    if (!element || this.expanded() || getComputedStyle(element).whiteSpace !== 'nowrap') return;
    const overflowing = element.scrollWidth > element.clientWidth + 1;
    if (overflowing !== this.overflowing()) this.overflowing.set(overflowing);
  }
}
