import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { I18nService } from '../../../core/i18n/i18n.service';
import { RegistrationAvailability } from '../../../core/models/registration-availability.model';
import { chooseZhSelectOption, zhSelectOptions, zhSelectTrigger } from '../zh-select/zh-select.testing';
import { AvailabilityEditorComponent } from './availability-editor.component';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, AvailabilityEditorComponent],
  template: `<zh-availability-editor inputId="av" [formControl]="control" [startDate]="start()" [endDate]="end()" />`
})
class HostComponent {
  readonly control = new FormControl<RegistrationAvailability | null>(null);
  readonly start = signal<string | null>('2030-12-06');
  readonly end = signal<string | null>('2030-12-08');
}

describe('AvailabilityEditorComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let element: HTMLElement;
  let i18n: I18nService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent], providers: [provideNoopAnimations()] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    element = fixture.nativeElement;
    i18n = TestBed.inject(I18nService);
    fixture.detectChanges();
  });

  function chooseKind(kind: string): void {
    const radio = element.querySelector<HTMLInputElement>(`[data-field="availability-kind"] input[value="${kind}"]`)!;
    radio.click();
    fixture.detectChanges();
  }

  function addWindow(): void {
    element.querySelector<HTMLButtonElement>('[data-action="add-window"]')!.click();
    fixture.detectChanges();
  }

  function setTime(index: number, field: 'start' | 'end', value: string): void {
    const input = element.querySelector<HTMLInputElement>(`[data-window="${index}"] [data-field="${field}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    fixture.detectChanges();
  }

  it('starts as "not given" with null and no windows', () => {
    const kinds = Array.from(element.querySelectorAll('[data-field="availability-kind"] [data-value]')).map(o => o.getAttribute('data-value'));
    expect(kinds).toEqual(['none', 'available', 'unavailable']);
    expect(host.control.value).toBeNull();
    expect(host.control.valid).toBeTrue();
    expect(element.querySelector('[data-action="add-window"]')).toBeNull();
  });

  it('stays null until a window is added, then gives the kind and the windows', () => {
    chooseKind('available');
    expect(host.control.value).toBeNull();
    expect(element.querySelector('[data-hint="no-windows"]')).not.toBeNull();

    addWindow();
    expect(host.control.value).toEqual({ kind: 'available', windows: [{ date: '2030-12-06', start: '18:00', end: '22:00' }] });

    addWindow();
    expect(host.control.value?.windows.map(w => w.date)).toEqual(['2030-12-06', '2030-12-07']);
  });

  it('offers only the tournament days, named by weekday', () => {
    chooseKind('unavailable');
    addWindow();
    const options = zhSelectOptions(fixture, zhSelectTrigger(element, '#av-date-0'));
    expect(options.map(o => o.value)).toEqual(['2030-12-06', '2030-12-07', '2030-12-08']);
    expect(options[0].label).toBe(`${i18n.translate('availability.weekday.short.fri')} 06/12`);

    chooseZhSelectOption(fixture, zhSelectTrigger(element, '#av-date-0'), '2030-12-08');
    expect(host.control.value).toEqual({ kind: 'unavailable', windows: [{ date: '2030-12-08', start: '18:00', end: '22:00' }] });
  });

  it('refuses a start not before the end and explains it once the field is left', () => {
    chooseKind('available');
    addWindow();
    setTime(0, 'end', '17:00');

    expect(host.control.hasError('availability')).toBeTrue();
    expect(element.querySelector('[data-window="0"] [role="alert"]')?.textContent?.trim())
      .toBe(i18n.translate('availabilityEditor.issues.invalidRange'));
    expect(element.querySelector('[data-window="0"] [data-field="end"]')?.getAttribute('aria-invalid')).toBe('true');

    setTime(0, 'end', '23:00');
    expect(host.control.valid).toBeTrue();
    expect(element.querySelector('[data-window="0"] [role="alert"]')).toBeNull();
  });

  it('refuses overlapping windows of the same day', () => {
    host.control.setValue({ kind: 'available', windows: [
      { date: '2030-12-07', start: '09:00', end: '13:00' },
      { date: '2030-12-07', start: '12:00', end: '15:00' }
    ] });
    fixture.detectChanges();
    setTime(1, 'start', '12:30');

    expect(host.control.errors?.['availability'].windows).toEqual({ 0: 'overlap', 1: 'overlap' });
    expect(element.querySelector('[data-window="1"] [role="alert"]')?.textContent?.trim())
      .toBe(i18n.translate('availabilityEditor.issues.overlap'));
  });

  it('shows a stored availability and removes a window', () => {
    host.control.setValue({ kind: 'unavailable', windows: [
      { date: '2030-12-06', start: '18:00', end: '23:00' },
      { date: '2030-12-08', start: '00:00', end: '23:59' }
    ] });
    fixture.detectChanges();
    expect(element.querySelector<HTMLInputElement>('[data-field="availability-kind"] input[value="unavailable"]')!.checked).toBeTrue();
    expect(element.querySelectorAll('[data-window]').length).toBe(2);

    element.querySelector<HTMLButtonElement>('[data-window="0"] [data-action="remove-window"]')!.click();
    fixture.detectChanges();
    expect(host.control.value).toEqual({ kind: 'unavailable', windows: [{ date: '2030-12-08', start: '00:00', end: '23:59' }] });
  });

  it('gives null again when "not given" is chosen', () => {
    chooseKind('available');
    addWindow();
    chooseKind('none');
    expect(host.control.value).toBeNull();
    expect(host.control.valid).toBeTrue();
  });

  it('marks a window outside new tournament dates as invalid', () => {
    host.control.setValue({ kind: 'available', windows: [{ date: '2030-12-06', start: '18:00', end: '22:00' }] });
    fixture.detectChanges();
    host.start.set('2030-12-07');
    fixture.detectChanges();
    expect(host.control.errors?.['availability'].windows).toEqual({ 0: 'outsideTournament' });
  });

  it('explains that windows need tournament dates', () => {
    host.start.set(null);
    host.end.set(null);
    fixture.detectChanges();
    chooseKind('available');
    expect(element.querySelector('[data-hint="no-dates"]')?.textContent?.trim()).toBe(i18n.translate('availabilityEditor.noDates'));
    expect(element.querySelector('[data-action="add-window"]')).toBeNull();
  });

  it('stops adding at 20 windows and says why', () => {
    const windows = Array.from({ length: 20 }, (_, i) => ({ date: '2030-12-07', start: `${String(i).padStart(2, '0')}:00`, end: `${String(i).padStart(2, '0')}:30` }));
    host.control.setValue({ kind: 'available', windows });
    fixture.detectChanges();
    expect(element.querySelector<HTMLButtonElement>('[data-action="add-window"]')!.disabled).toBeTrue();
    expect(element.querySelector('[data-hint="max-windows"]')).not.toBeNull();
  });
});
