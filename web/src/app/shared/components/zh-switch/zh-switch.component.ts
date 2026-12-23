import { Component, computed, forwardRef, input, output, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

let nextSwitchId = 0;

/**
 * Boolean on/off switch for forms. A native checkbox with `role="switch"` keeps Space, focus and
 * screen-reader semantics; implements ControlValueAccessor (`formControlName`, `ngModel`).
 * Use `app-active-toggle` for the Activo/Inactivo status pill, and this switch for any other flag.
 */
@Component({
  selector: 'zh-switch',
  standalone: true,
  templateUrl: './zh-switch.component.html',
  styleUrl: './zh-switch.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => ZhSwitchComponent),
      multi: true
    }
  ]
})
export class ZhSwitchComponent implements ControlValueAccessor {
  /** Visible label, already translated by the consumer. */
  readonly label = input<string>('');
  /** Muted helper line under the label, already translated by the consumer. */
  readonly hint = input<string>('');
  readonly disabledInput = input<boolean>(false, { alias: 'disabled' });
  readonly inputId = input<string>('');

  readonly checkedChange = output<boolean>();

  private readonly generatedId = `zh-switch-${nextSwitchId++}`;
  protected readonly id = computed(() => this.inputId() || this.generatedId);
  protected readonly checked = signal(false);
  private readonly disabledByFormControl = signal(false);
  protected readonly isDisabled = computed(() => this.disabledInput() || this.disabledByFormControl());

  private onChange: (value: boolean) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  writeValue(value: boolean | null | undefined): void {
    this.checked.set(!!value);
  }

  registerOnChange(fn: (value: boolean) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabledByFormControl.set(isDisabled);
  }

  protected handleChange(event: Event): void {
    this.update((event.target as HTMLInputElement).checked);
  }

  /** Native checkboxes only react to Space; Enter toggles the switch as well. */
  protected handleEnter(event: Event): void {
    event.preventDefault();
    if (this.isDisabled()) return;
    this.update(!this.checked());
  }

  protected handleBlur(): void {
    this.onTouched();
  }

  private update(value: boolean): void {
    this.checked.set(value);
    this.onChange(value);
    this.checkedChange.emit(value);
  }
}
