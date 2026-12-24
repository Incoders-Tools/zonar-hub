import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PhoneInputComponent } from './phone-input.component';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Component } from '@angular/core';
import { chooseZhSelectOption, openZhSelect, zhSelectTrigger } from '../zh-select/zh-select.testing';

describe('PhoneInputComponent', () => {
  let component: PhoneInputComponent;
  let fixture: ComponentFixture<PhoneInputComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PhoneInputComponent]
    }).compileComponents();

    fixture = TestBed.createComponent(PhoneInputComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('should render country selector and number input', () => {
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.phone-input__country')).toBeTruthy();
    expect(el.querySelector('.phone-input__number')).toBeTruthy();
  });

  it('should default to Argentina +54', () => {
    expect(component.selectedCountry()).toBe('+54');
  });

  it('should update selectedCountry on country change', () => {
    chooseZhSelectOption(fixture, zhSelectTrigger(fixture.nativeElement, '.phone-input__country'), '+55');
    expect(component.selectedCountry()).toBe('+55');
  });

  it('shows the country as "ISO +code" and lists every country by name with a search box', () => {
    const trigger = zhSelectTrigger(fixture.nativeElement, '.phone-input__country');
    expect(trigger.textContent?.trim()).toBe('AR +54');
    expect(trigger.getAttribute('aria-label')).toBe('Código de país');

    const listbox = openZhSelect(fixture, trigger);
    const rows = Array.from(listbox.querySelectorAll('[role="option"]'));
    expect(rows.length).toBe(12);
    expect(rows[1].querySelector('.zh-select__option-label')?.textContent?.trim()).toBe('Brasil');
    expect(rows[1].querySelector('.zh-select__option-meta')?.textContent?.trim()).toBe('+55');
    expect(document.querySelector('.zh-select__search-input')).not.toBeNull();
  });

  it('should update phoneNumber on input', () => {
    const input = fixture.nativeElement.querySelector('.phone-input__number') as HTMLInputElement;
    input.value = '1112345678';
    input.dispatchEvent(new Event('input'));
    expect(component.phoneNumber()).toBe('1112345678');
  });

  it('should compute full value with country code and number', () => {
    component.selectedCountry.set('+54');
    component.phoneNumber.set('1112345678');
    expect(component.fullValue()).toBe('+541112345678');
  });

  it('should return empty full value when no number', () => {
    component.phoneNumber.set('');
    expect(component.fullValue()).toBe('');
  });

  it('should parse phone value via writeValue', () => {
    component.writeValue('+551112345678');
    expect(component.selectedCountry()).toBe('+55');
    expect(component.phoneNumber()).toBe('1112345678');
  });

  it('should reset on null writeValue', () => {
    component.writeValue(null);
    expect(component.selectedCountry()).toBe('+54');
    expect(component.phoneNumber()).toBe('');
  });

  it('should show error for invalid phone format after touch', () => {
    component.touched.set(true);
    component.phoneNumber.set('12');
    expect(component.showError()).toBe(true);
  });

  it('should not show error for valid phone number', () => {
    component.touched.set(true);
    component.phoneNumber.set('1112345678');
    expect(component.showError()).toBe(false);
  });

  it('should not show error when not touched', () => {
    component.phoneNumber.set('12');
    expect(component.showError()).toBe(false);
  });

  it('should apply disabled state', () => {
    component.setDisabledState(true);
    expect(component.isDisabled()).toBe(true);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.phone-input--disabled')).toBeTruthy();
    expect(zhSelectTrigger(el, '.phone-input__country').disabled).toBe(true);
    expect((el.querySelector('.phone-input__number') as HTMLInputElement).disabled).toBe(true);
  });

  it('should call registered onChange on input', () => {
    const spy = jasmine.createSpy('onChange');
    component.registerOnChange(spy);
    component.selectedCountry.set('+54');
    component.phoneNumber.set('1112345678');
    component.onNumberInput({ target: { value: '1112345678' } } as unknown as Event);
    expect(spy).toHaveBeenCalledWith('+541112345678');
  });

  it('should call registered onTouched on blur', () => {
    const spy = jasmine.createSpy('onTouched');
    component.registerOnTouched(spy);
    component.onTouched();
    expect(spy).toHaveBeenCalled();
    expect(component.touched()).toBe(true);
  });
});

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, PhoneInputComponent],
  template: `<app-phone-input [formControl]="phone" />`
})
class PhoneFormHostComponent {
  readonly phone = new FormControl<string | null>('+541112345678');
}

describe('PhoneInputComponent in a form', () => {
  let fixture: ComponentFixture<PhoneFormHostComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [PhoneFormHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(PhoneFormHostComponent);
    fixture.detectChanges();
  });

  const trigger = () => zhSelectTrigger(fixture.nativeElement, '.phone-input__country');

  it('shows a written value without emitting it back', () => {
    const changes: (string | null)[] = [];
    fixture.componentInstance.phone.valueChanges.subscribe(value => changes.push(value));
    fixture.componentInstance.phone.setValue('+59899123456');
    fixture.detectChanges();

    expect(trigger().textContent?.trim()).toBe('UY +598');
    expect((fixture.nativeElement.querySelector('.phone-input__number') as HTMLInputElement).value).toBe('99123456');
    expect(changes).toEqual(['+59899123456']);
  });

  it('emits the full number with the country chosen in the listbox', () => {
    chooseZhSelectOption(fixture, trigger(), '+56');
    expect(fixture.componentInstance.phone.value).toBe('+561112345678');
  });

  it('disables the country listbox with the form control', () => {
    fixture.componentInstance.phone.disable();
    fixture.detectChanges();
    expect(trigger().disabled).toBe(true);
  });
});
