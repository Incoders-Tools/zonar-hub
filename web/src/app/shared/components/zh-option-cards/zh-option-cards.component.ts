import {
  Component,
  computed,
  forwardRef,
  input,
  linkedSignal,
  output,
  signal
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { MatIcon } from '@angular/material/icon';
import { SportIconComponent } from '../sport-icon/sport-icon.component';

export interface ZhOptionCard {
  value: string;
  /** Visible title, already translated by the consumer. */
  label: string;
  /** Muted line under the title, already translated by the consumer. */
  description?: string;
  /** Emoji, Material Symbols ligature or SVG key, interpreted by `iconSource`. */
  icon?: string;
  /** How `icon` is rendered; defaults to `unicode` (emoji or text). */
  iconSource?: 'unicode' | 'svg' | 'material';
  /** Avatar initials, shown in a circle when there is no icon. */
  initials?: string;
  /** Short tag next to the title, for example "Principal". */
  badge?: string;
  disabled?: boolean;
}

export type ZhOptionCardsMode = 'multiple' | 'single';
export type ZhOptionCardsVariant = 'card' | 'subtle' | 'chip';
/** Corner radius of the `card` and `subtle` options; chips stay pills. */
export type ZhOptionCardsRadius = 'default' | 'compact';
export type ZhOptionCardsValue = string[] | string | null;

let nextGroupId = 0;

/**
 * Selectable cards, checkbox cards or pill chips over native checkboxes (multiple) or radios
 * (single). Implements ControlValueAccessor (`formControlName`, `ngModel`) and also accepts a
 * plain `[value]` + `(selectionChange)` pair for signal-driven forms.
 */
@Component({
  selector: 'zh-option-cards',
  standalone: true,
  imports: [MatIcon, SportIconComponent],
  templateUrl: './zh-option-cards.component.html',
  styleUrl: './zh-option-cards.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => ZhOptionCardsComponent),
      multi: true
    }
  ],
  host: {
    '(focusout)': 'handleBlur()'
  }
})
export class ZhOptionCardsComponent implements ControlValueAccessor {
  readonly options = input<ZhOptionCard[]>([]);
  readonly mode = input<ZhOptionCardsMode>('multiple');
  readonly variant = input<ZhOptionCardsVariant>('card');
  readonly radius = input<ZhOptionCardsRadius>('default');
  /** Maximum columns on wide screens; `auto` fills the row with as many as fit. */
  readonly columns = input<number | 'auto'>('auto');
  readonly ariaLabel = input<string>('');
  readonly ariaLabelledby = input<string>('');
  readonly invalid = input<boolean>(false);
  readonly disabledInput = input<boolean>(false, { alias: 'disabled' });
  /** Controlled value for consumers that do not use Angular Forms. */
  readonly valueInput = input<ZhOptionCardsValue | undefined>(undefined, { alias: 'value' });

  /** Emits the new value after every user change (string[] in multiple mode, string in single mode). */
  readonly selectionChange = output<ZhOptionCardsValue>();

  protected readonly groupName = `zh-option-cards-${nextGroupId++}`;

  private readonly selection = linkedSignal<string[]>(() => this.normalize(this.valueInput()));
  private readonly disabledByFormControl = signal(false);

  protected readonly isDisabled = computed(() => this.disabledInput() || this.disabledByFormControl());
  protected readonly selectedSet = computed(() => new Set(this.selection()));
  protected readonly isSingle = computed(() => this.mode() === 'single');
  protected readonly gridColumns = computed(() => {
    const columns = this.columns();
    return columns === 'auto' ? null : Math.max(1, Math.floor(columns));
  });

  private onChange: (value: ZhOptionCardsValue) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  writeValue(value: ZhOptionCardsValue | undefined): void {
    this.selection.set(this.normalize(value));
  }

  registerOnChange(fn: (value: ZhOptionCardsValue) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabledByFormControl.set(isDisabled);
  }

  protected isSelected(value: string): boolean {
    return this.selectedSet().has(value);
  }

  protected isOptionDisabled(option: ZhOptionCard): boolean {
    return this.isDisabled() || !!option.disabled;
  }

  protected handleChange(option: ZhOptionCard, event: Event): void {
    const input = event.target as HTMLInputElement;
    this.select(option, input.checked);
    // A controlled parent may reject the change; keep the native input in sync with the state.
    input.checked = this.isSelected(option.value);
  }

  /** Native checkboxes and radios only react to Space; Enter selects as well. */
  protected handleEnter(option: ZhOptionCard, event: Event): void {
    event.preventDefault();
    if (this.isOptionDisabled(option)) return;
    this.select(option, this.isSingle() ? true : !this.isSelected(option.value));
  }

  protected handleBlur(): void {
    this.onTouched();
  }

  private select(option: ZhOptionCard, checked: boolean): void {
    if (this.isOptionDisabled(option)) return;
    const current = this.selection();
    let next: string[];
    if (this.isSingle()) {
      if (!checked || current[0] === option.value) return;
      next = [option.value];
    } else if (checked) {
      // Appending keeps the selection order, so consumers can treat the first pick as primary.
      if (current.includes(option.value)) return;
      next = [...current, option.value];
    } else {
      if (!current.includes(option.value)) return;
      next = current.filter(value => value !== option.value);
    }
    this.selection.set(next);
    const value = this.isSingle() ? next[0] : next;
    this.onChange(value);
    this.selectionChange.emit(value);
  }

  private normalize(value: ZhOptionCardsValue | undefined): string[] {
    if (Array.isArray(value)) return [...value];
    return value ? [value] : [];
  }
}
