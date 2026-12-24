import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RegistrationAvailabilityComponent, emptyAvailability } from './registration-availability.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { AVAILABILITY_MAX_WINDOWS, ParticipantAvailability } from '../../../../core/models';

const es = (key: string) => ES_TRANSLATIONS[key];

@Component({
  standalone: true,
  imports: [RegistrationAvailabilityComponent],
  template: `<app-registration-availability [startDate]="start()" [endDate]="end()" [(value)]="value" />`
})
class HostComponent {
  start = signal('2099-11-20');
  end = signal('2099-11-22');
  value = signal<ParticipantAvailability>(emptyAvailability());
}

describe('RegistrationAvailabilityComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let element: HTMLElement;

  const text = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const click = (selector: string) => {
    element.querySelector<HTMLElement>(selector)!.click();
    fixture.detectChanges();
  };
  const day = (date: string) => click(`.ra__days .zh-option-card[data-value="${date}"] input`);
  const time = (id: 'ra-start' | 'ra-end', value: string) => {
    const input = element.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  };
  const windows = () => Array.from(element.querySelectorAll('.ra__window-range')).map(w => w.textContent?.trim());
  const problem = () => element.querySelector('.ra__problem')?.getAttribute('data-problem') ?? null;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  });

  it('offers both meanings, one chip per tournament day, the presets and an empty list', () => {
    expect(Array.from(element.querySelectorAll('.ra__kind .zh-option-card')).map(c => c.getAttribute('data-value')))
      .toEqual(['available', 'unavailable']);
    expect(text('.ra__kind')).toContain('Indicar cuándo podemos jugar');
    expect(text('.ra__kind')).toContain('Indicar cuándo NO podemos jugar');
    expect(element.querySelector<HTMLInputElement>('.ra__kind [data-value="available"] input')!.checked).toBeTrue();
    expect(element.querySelectorAll('.ra__days .zh-option-card').length).toBe(3);
    expect(Array.from(element.querySelectorAll('[data-preset]')).map(p => p.getAttribute('data-preset')))
      .toEqual(['morning', 'afternoon', 'night']);
    expect(text('[data-state="empty"] span')).toBe(es('registration.public.availability.empty'));
    expect(text('.ra__count')).toBe(`0 de ${AVAILABILITY_MAX_WINDOWS} horarios`);
  });

  it('adds a preset to every chosen day, sorted, and announces it', () => {
    day('2099-11-22');
    day('2099-11-20');
    click('[data-preset="afternoon"]');

    expect(host.value().windows).toEqual([
      { date: '2099-11-20', start: '12:00', end: '18:00' },
      { date: '2099-11-22', start: '12:00', end: '18:00' }
    ]);
    expect(element.querySelectorAll('.ra__day').length).toBe(2);
    expect(text('.ra__status')).toBe('Horarios agregados: 2');
    expect(text('.ra__count')).toBe(`2 de ${AVAILABILITY_MAX_WINDOWS} horarios`);
  });

  it('adds a custom range and lets touching ranges live together on the same day', () => {
    day('2099-11-21');
    time('ra-start', '09:30');
    time('ra-end', '11:00');
    click('.ra__add');
    time('ra-start', '11:00');
    time('ra-end', '12:15');
    click('.ra__add');

    expect(windows()).toEqual(['09:30 – 11:00', '11:00 – 12:15']);
    expect(problem()).toBeNull();
  });

  it('asks for a day before adding', () => {
    click('[data-preset="morning"]');

    expect(problem()).toBe('noDay');
    expect(element.querySelector('.ra__problem')?.getAttribute('role')).toBe('alert');
    expect(text('.ra__problem span')).toBe(es('registration.public.availability.problem.noDay'));
    expect(host.value().windows).toEqual([]);
  });

  it('refuses a start that is not before the end, and missing times', () => {
    day('2099-11-20');
    click('.ra__add');
    expect(problem()).toBe('invalidTime');

    time('ra-start', '20:00');
    time('ra-end', '19:00');
    click('.ra__add');
    expect(problem()).toBe('startNotBeforeEnd');
    expect(text('.ra__problem span')).toBe(es('registration.public.availability.problem.startNotBeforeEnd'));
    expect(host.value().windows).toEqual([]);
  });

  it('refuses an overlap on the same day and adds nothing of that attempt', () => {
    day('2099-11-20');
    click('[data-preset="morning"]');
    day('2099-11-21');
    time('ra-start', '10:00');
    time('ra-end', '13:00');
    click('.ra__add');

    expect(problem()).toBe('overlap');
    expect(host.value().windows).toEqual([{ date: '2099-11-20', start: '08:00', end: '12:00' }]);
  });

  it('stops at the API limit and disables adding', () => {
    host.value.set({
      kind: 'available',
      windows: Array.from({ length: AVAILABILITY_MAX_WINDOWS }, (_, i) =>
        ({ date: '2099-11-20', start: `${String(i).padStart(2, '0')}:00`, end: `${String(i).padStart(2, '0')}:30` }))
    });
    fixture.detectChanges();

    expect(element.querySelector<HTMLButtonElement>('[data-preset="morning"]')!.disabled).toBeTrue();
    expect(element.querySelector<HTMLButtonElement>('.ra__add')!.disabled).toBeTrue();
    expect(text('[data-state="full"]')).toBe(`Podés indicar hasta ${AVAILABILITY_MAX_WINDOWS} horarios.`);
  });

  it('removes a window by its named button', () => {
    day('2099-11-20');
    click('[data-preset="morning"]');
    click('[data-preset="night"]');
    const remove = element.querySelectorAll<HTMLButtonElement>('.ra__remove')[0];
    expect(remove.getAttribute('aria-label')).toContain('08:00 – 12:00');

    remove.click();
    fixture.detectChanges();
    expect(host.value().windows).toEqual([{ date: '2099-11-20', start: '18:00', end: '23:00' }]);
    expect(text('.ra__status')).toBe(es('registration.public.availability.removed'));
  });

  it('switches the meaning of the windows and the list title', () => {
    day('2099-11-20');
    click('[data-preset="morning"]');
    click('.ra__kind [data-value="unavailable"] input');

    expect(host.value()).toEqual({ kind: 'unavailable', windows: [{ date: '2099-11-20', start: '08:00', end: '12:00' }] });
    expect(text('#ra-list-title')).toBe(es('registration.public.availability.listUnavailable'));
    expect(element.querySelector('.ra__window')?.classList).toContain('ra__window--busy');
  });

  it('preselects the only day of a one-day tournament', () => {
    host.end.set('2099-11-20');
    fixture.detectChanges();
    click('[data-preset="morning"]');

    expect(host.value().windows).toEqual([{ date: '2099-11-20', start: '08:00', end: '12:00' }]);
  });
});
