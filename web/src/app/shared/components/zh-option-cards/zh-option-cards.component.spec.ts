import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  ZhOptionCard,
  ZhOptionCardsComponent,
  ZhOptionCardsMode,
  ZhOptionCardsRadius,
  ZhOptionCardsValue,
  ZhOptionCardsVariant
} from './zh-option-cards.component';

const SPORTS: ZhOptionCard[] = [
  { value: 'padel', label: 'Pádel', icon: 'padel', iconSource: 'svg' },
  { value: 'tennis', label: 'Tenis', icon: '🎾', description: 'Single y dobles' },
  { value: 'squash', label: 'Squash', initials: 'SQ', disabled: true }
];

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, ZhOptionCardsComponent],
  template: `<zh-option-cards [formControl]="control" [options]="options" [mode]="mode()" [variant]="variant()"
    [columns]="columns()" [radius]="radius()" ariaLabel="Deportes" />`
})
class FormHostComponent {
  control = new FormControl<ZhOptionCardsValue>([], Validators.required);
  readonly options = SPORTS;
  readonly mode = signal<ZhOptionCardsMode>('multiple');
  readonly variant = signal<ZhOptionCardsVariant>('card');
  readonly columns = signal<number | 'auto'>('auto');
  readonly radius = signal<ZhOptionCardsRadius>('default');
}

@Component({
  standalone: true,
  imports: [ZhOptionCardsComponent],
  template: `<zh-option-cards [options]="options" [value]="selected()" [disabled]="disabled()"
    (selectionChange)="onChange($event)" />`
})
class ControlledHostComponent {
  readonly options = SPORTS;
  readonly disabled = signal(false);
  readonly selected = signal<string[]>(['tennis']);
  readonly emitted: ZhOptionCardsValue[] = [];

  onChange(value: ZhOptionCardsValue): void {
    this.emitted.push(value);
    this.selected.set(value as string[]);
  }
}

function inputs(fixture: ComponentFixture<unknown>): HTMLInputElement[] {
  return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLInputElement>('.zh-option-card__input'));
}

function cards(fixture: ComponentFixture<unknown>): HTMLElement[] {
  return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('.zh-option-card'));
}

function click(fixture: ComponentFixture<unknown>, index: number): void {
  inputs(fixture)[index].click();
  fixture.detectChanges();
}

describe('ZhOptionCardsComponent with Reactive Forms', () => {
  let fixture: ComponentFixture<FormHostComponent>;
  let host: FormHostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [FormHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(FormHostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders one native checkbox per option inside a labelled group in multiple mode', () => {
    const group = fixture.nativeElement.querySelector('.zh-option-cards') as HTMLElement;
    expect(group.getAttribute('role')).toBe('group');
    expect(group.getAttribute('aria-label')).toBe('Deportes');
    expect(inputs(fixture).map(input => input.type)).toEqual(['checkbox', 'checkbox', 'checkbox']);
    expect(cards(fixture).map(card => card.querySelector('.zh-option-card__label')?.textContent?.trim()))
      .toEqual(['Pádel', 'Tenis', 'Squash']);
  });

  it('renders the svg icon, the emoji, the initials and the description of each option', () => {
    const [padel, tennis, squash] = cards(fixture);
    expect(padel.querySelector('img.sport-icon--svg')?.getAttribute('src')).toBe('uploads/sports-icons/padel.svg');
    expect(tennis.querySelector('.sport-icon--unicode')?.textContent?.trim()).toBe('🎾');
    expect(squash.querySelector('.zh-option-card__media--initials')?.textContent?.trim()).toBe('SQ');
    const description = tennis.querySelector('.zh-option-card__description') as HTMLElement;
    expect(description.textContent?.trim()).toBe('Single y dobles');
    expect(inputs(fixture)[1].getAttribute('aria-describedby')).toBe(description.id);
  });

  it('writes the form value into the checked state (CVA write)', () => {
    host.control.setValue(['tennis']);
    fixture.detectChanges();
    expect(inputs(fixture).map(input => input.checked)).toEqual([false, true, false]);
    expect(cards(fixture)[1].classList).toContain('zh-option-card--selected');
  });

  it('adds and removes values in selection order and marks the control dirty (CVA read)', () => {
    click(fixture, 1);
    click(fixture, 0);
    expect(host.control.value).toEqual(['tennis', 'padel']);
    expect(host.control.dirty).toBe(true);
    expect(host.control.valid).toBe(true);

    click(fixture, 1);
    expect(host.control.value).toEqual(['padel']);

    click(fixture, 0);
    expect(host.control.value).toEqual([]);
    expect(host.control.hasError('required')).toBe(true);
  });

  it('shows the round check badge on a selected card', () => {
    click(fixture, 0);
    const [padel, tennis] = cards(fixture);
    expect(padel.querySelector('.zh-option-card__check')).toBeTruthy();
    expect(padel.classList).toContain('zh-option-card--selected');
    expect(tennis.classList).not.toContain('zh-option-card--selected');
  });

  it('keeps a disabled option out of the value', () => {
    expect(inputs(fixture)[2].disabled).toBe(true);
    inputs(fixture)[2].dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(host.control.value).toEqual([]);
    expect(cards(fixture)[2].classList).toContain('zh-option-card--disabled');
  });

  it('disables every option when the form control is disabled and enables them again', () => {
    host.control.disable();
    fixture.detectChanges();
    expect(inputs(fixture).every(input => input.disabled)).toBe(true);
    expect(fixture.nativeElement.querySelector('.zh-option-cards').getAttribute('aria-disabled')).toBe('true');

    host.control.enable();
    fixture.detectChanges();
    expect(inputs(fixture).map(input => input.disabled)).toEqual([false, false, true]);
  });

  it('toggles an option with Enter, which native checkboxes ignore', () => {
    const event = new KeyboardEvent('keydown', { key: 'Enter', cancelable: true });
    inputs(fixture)[0].dispatchEvent(event);
    fixture.detectChanges();
    expect(event.defaultPrevented).toBe(true);
    expect(host.control.value).toEqual(['padel']);
    expect(inputs(fixture)[0].checked).toBe(true);

    inputs(fixture)[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(host.control.value).toEqual([]);
  });

  it('marks the control touched when focus leaves the group', () => {
    inputs(fixture)[0].dispatchEvent(new FocusEvent('focusout', { bubbles: true }));
    expect(host.control.touched).toBe(true);
  });

  it('selects exactly one value with radios in single mode', () => {
    host.control = new FormControl<ZhOptionCardsValue>(null);
    host.mode.set('single');
    fixture.detectChanges();

    const group = fixture.nativeElement.querySelector('.zh-option-cards') as HTMLElement;
    expect(group.getAttribute('role')).toBe('radiogroup');
    expect(inputs(fixture).map(input => input.type)).toEqual(['radio', 'radio', 'radio']);
    expect(new Set(inputs(fixture).map(input => input.name)).size).toBe(1);

    click(fixture, 0);
    expect(host.control.value).toBe('padel');
    click(fixture, 1);
    expect(host.control.value).toBe('tennis');
    expect(inputs(fixture).map(input => input.checked)).toEqual([false, true, false]);

    inputs(fixture)[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(host.control.value).toBe('padel');
  });

  it('writes a single value into the matching radio', () => {
    host.control = new FormControl<ZhOptionCardsValue>('tennis');
    host.mode.set('single');
    fixture.detectChanges();
    expect(inputs(fixture).map(input => input.checked)).toEqual([false, true, false]);
  });

  it('renders a checkbox indicator instead of the check badge in the subtle and chip variants', () => {
    for (const variant of ['subtle', 'chip'] as const) {
      host.variant.set(variant);
      fixture.detectChanges();
      const group = fixture.nativeElement.querySelector('.zh-option-cards') as HTMLElement;
      expect(group.classList).toContain(`zh-option-cards--${variant}`);
      expect(group.querySelectorAll('.zh-option-card__control').length).toBe(3);
      expect(group.querySelector('.zh-option-card__check')).toBeNull();
    }
  });

  it('hides the description in the chip variant', () => {
    host.variant.set('chip');
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.zh-option-card__description')).toBeNull();
    expect(inputs(fixture)[1].getAttribute('aria-describedby')).toBeNull();
  });

  it('keeps the default radius unless compact is asked, and never squares the chips', () => {
    const group = () => fixture.nativeElement.querySelector('.zh-option-cards') as HTMLElement;
    expect(group().classList).not.toContain('zh-option-cards--radius-compact');

    host.radius.set('compact');
    fixture.detectChanges();
    expect(group().classList).toContain('zh-option-cards--radius-compact');

    host.variant.set('chip');
    fixture.detectChanges();
    expect(group().classList).not.toContain('zh-option-cards--radius-compact');
  });

  it('uses a fixed column count when columns is a number', () => {
    host.columns.set(2);
    fixture.detectChanges();
    const group = fixture.nativeElement.querySelector('.zh-option-cards') as HTMLElement;
    expect(group.classList).toContain('zh-option-cards--columns');
    expect(group.style.getPropertyValue('--zh-option-cards-columns')).toBe('2');
  });
});

describe('ZhOptionCardsComponent controlled by [value]', () => {
  let fixture: ComponentFixture<ControlledHostComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [ControlledHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(ControlledHostComponent);
    fixture.detectChanges();
  });

  it('renders the bound value and emits selectionChange with the next value', () => {
    expect(inputs(fixture).map(input => input.checked)).toEqual([false, true, false]);

    click(fixture, 0);
    expect(fixture.componentInstance.emitted).toEqual([['tennis', 'padel']]);
    expect(inputs(fixture).map(input => input.checked)).toEqual([true, true, false]);
  });

  it('disables every option with the disabled input and emits nothing', () => {
    fixture.componentInstance.disabled.set(true);
    fixture.detectChanges();
    expect(inputs(fixture).every(input => input.disabled)).toBe(true);

    inputs(fixture)[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(fixture.componentInstance.emitted).toEqual([]);
  });

  it('follows a value changed by the parent', () => {
    fixture.componentInstance.selected.set(['padel']);
    fixture.detectChanges();
    expect(inputs(fixture).map(input => input.checked)).toEqual([true, false, false]);
  });
});
