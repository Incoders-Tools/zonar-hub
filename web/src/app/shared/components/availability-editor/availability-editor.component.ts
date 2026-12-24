import { Component, DestroyRef, computed, effect, forwardRef, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  ControlValueAccessor,
  FormArray,
  FormControl,
  FormGroup,
  NG_VALIDATORS,
  NG_VALUE_ACCESSOR,
  ReactiveFormsModule,
  ValidationErrors,
  Validator
} from '@angular/forms';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { ZhOptionCard, ZhOptionCardsComponent } from '../zh-option-cards/zh-option-cards.component';
import { ZhSelectComponent, ZhSelectOption } from '../zh-select/zh-select.component';
import { I18nService } from '../../../core/i18n/i18n.service';
import {
  REGISTRATION_AVAILABILITY_MAX_WINDOWS,
  RegistrationAvailability,
  RegistrationAvailabilityIssues,
  RegistrationAvailabilityKind,
  availabilityWeekday,
  hasRegistrationAvailabilityIssues,
  registrationAvailabilityIssues,
  registrationTournamentDays
} from '../../../core/models/registration-availability.model';

/** "Not given" or one of the contract kinds. */
export type AvailabilityEditorKind = 'none' | RegistrationAvailabilityKind;

type WindowGroup = FormGroup<{ date: FormControl<string>; start: FormControl<string>; end: FormControl<string> }>;

const KINDS: AvailabilityEditorKind[] = ['none', 'available', 'unavailable'];

/** A new window starts on the first tournament day not used yet, in the evening. */
const DEFAULT_START = '18:00';
const DEFAULT_END = '22:00';

let nextId = 0;

/**
 * Admin editor of a registration's availability (S5 of `odd/tasks/registration-and-admin-polish.md`, contract
 * "Availability"): not given, the windows the participants can play, or the ones they cannot. Each window is a
 * tournament day with a start and an end time. Reactive Forms control (`formControlName`) whose value is a
 * `RegistrationAvailability` or null ("not given", also when no window was added), with a validator that mirrors the
 * API rules (`registrationAvailabilityIssues`) and returns `{ availability: issues }`.
 */
@Component({
  selector: 'zh-availability-editor',
  standalone: true,
  imports: [ReactiveFormsModule, MatIcon, TranslatePipe, ZhOptionCardsComponent, ZhSelectComponent],
  templateUrl: './availability-editor.component.html',
  styleUrl: './availability-editor.component.scss',
  providers: [
    { provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => AvailabilityEditorComponent), multi: true },
    { provide: NG_VALIDATORS, useExisting: forwardRef(() => AvailabilityEditorComponent), multi: true }
  ]
})
export class AvailabilityEditorComponent implements ControlValueAccessor, Validator {
  private readonly i18n = inject(I18nService);
  private readonly destroyRef = inject(DestroyRef);

  /** Tournament dates: the days a window may use. */
  readonly startDate = input<string | null | undefined>(null);
  readonly endDate = input<string | null | undefined>(null);
  readonly inputId = input(`zh-availability-${nextId++}`);
  readonly legendKey = input('availabilityEditor.legend');

  readonly maxWindows = REGISTRATION_AVAILABILITY_MAX_WINDOWS;

  readonly form = new FormGroup({
    kind: new FormControl<AvailabilityEditorKind>('none', { nonNullable: true }),
    windows: new FormArray<WindowGroup>([])
  });

  /** Value of the form as signals, for the template and the validator. */
  readonly kind = signal<AvailabilityEditorKind>('none');
  readonly value = signal<RegistrationAvailability | null>(null);
  /** The person left or changed a window: its issue is shown. */
  readonly touched = signal(false);

  readonly days = computed(() => registrationTournamentDays(this.startDate(), this.endDate()));

  readonly dayOptions = computed<ZhSelectOption[]>(() => {
    this.i18n.locale();
    return this.days().map(day => ({
      value: day,
      label: `${this.i18n.translate(`availability.weekday.short.${availabilityWeekday(day)}`)} ${day.slice(8, 10)}/${day.slice(5, 7)}`
    }));
  });

  readonly kindOptions = computed<ZhOptionCard[]>(() => {
    this.i18n.locale();
    return KINDS.map(kind => ({ value: kind, label: this.i18n.translate(`availabilityEditor.kind.${kind}`) }));
  });

  readonly issues = computed<RegistrationAvailabilityIssues>(() =>
    registrationAvailabilityIssues(this.value(), { startDate: this.startDate(), endDate: this.endDate() }));

  readonly canAdd = computed(() => this.days().length > 0 && this.windowCount() < REGISTRATION_AVAILABILITY_MAX_WINDOWS);

  private readonly windowCount = signal(0);
  private onChange: (value: RegistrationAvailability | null) => void = () => undefined;
  private onTouched: () => void = () => undefined;
  private onValidatorChange: () => void = () => undefined;

  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.sync();
      this.onChange(this.value());
    });
    // New tournament dates may make a window valid or invalid: the parent control validates again
    effect(() => {
      this.issues();
      untracked(() => this.onValidatorChange());
    });
  }

  get windows(): FormArray<WindowGroup> {
    return this.form.controls.windows;
  }

  windowId(index: number, field: string): string {
    return `${this.inputId()}-${field}-${index}`;
  }

  issueKey(index: number): string | null {
    const issue = this.issues().windows[index];
    return issue && this.touched() ? `availabilityEditor.issues.${issue}` : null;
  }

  addWindow(): void {
    if (!this.canAdd()) return;
    const used = new Set(this.windows.getRawValue().map(w => w.date));
    const date = this.days().find(day => !used.has(day)) ?? this.days()[0];
    this.windows.push(windowGroup({ date, start: DEFAULT_START, end: DEFAULT_END }));
  }

  removeWindow(index: number): void {
    this.windows.removeAt(index);
    this.markTouched();
  }

  markTouched(): void {
    this.touched.set(true);
    this.onTouched();
  }

  // ---- ControlValueAccessor ----

  writeValue(value: RegistrationAvailability | null | undefined): void {
    this.windows.clear({ emitEvent: false });
    (value?.windows ?? []).forEach(window => this.windows.push(windowGroup(window), { emitEvent: false }));
    this.form.controls.kind.setValue(value?.kind ?? 'none', { emitEvent: false });
    this.touched.set(false);
    this.sync();
  }

  registerOnChange(fn: (value: RegistrationAvailability | null) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(disabled: boolean): void {
    if (disabled) {
      this.form.disable({ emitEvent: false });
    } else {
      this.form.enable({ emitEvent: false });
    }
  }

  // ---- Validator ----

  validate(_control: AbstractControl): ValidationErrors | null {
    const issues = this.issues();
    return hasRegistrationAvailabilityIssues(issues) ? { availability: issues } : null;
  }

  registerOnValidatorChange(fn: () => void): void {
    this.onValidatorChange = fn;
  }

  private sync(): void {
    const { kind, windows } = this.form.getRawValue();
    this.kind.set(kind);
    this.windowCount.set(windows.length);
    this.value.set(kind === 'none' || windows.length === 0 ? null : { kind, windows });
  }
}

function windowGroup(window: { date: string; start: string; end: string }): WindowGroup {
  return new FormGroup({
    date: new FormControl(window.date, { nonNullable: true }),
    start: new FormControl(window.start, { nonNullable: true }),
    end: new FormControl(window.end, { nonNullable: true })
  });
}
