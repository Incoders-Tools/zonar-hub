import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { DateInputComponent } from './date-input.component';

describe('DateInputComponent', () => {
  it('uses the shared form-control height, radius and font size', () => {
    TestBed.configureTestingModule({ imports: [DateInputComponent] });
    const fixture = TestBed.createComponent(DateInputComponent);
    const host = fixture.nativeElement as HTMLElement;
    host.style.setProperty('--zh-control-height', '40px');
    host.style.setProperty('--zh-control-radius', '6px');
    host.style.setProperty('--zh-control-font-size', '14px');
    document.body.appendChild(host);
    fixture.detectChanges();

    const input = host.querySelector('.date-input__text') as HTMLElement;
    const style = getComputedStyle(input);

    expect(input.getBoundingClientRect().height).toBe(40);
    expect(style.borderTopLeftRadius).toBe('6px');
    expect(style.fontSize).toBe('14px');
    host.remove();
  });
});

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, DateInputComponent],
  template: `<app-date-input [formControl]="date" [hasError]="invalid" />`
})
class DateHostComponent {
  readonly date = new FormControl<string | null>('2026-03-09');
  invalid = false;
}

describe('DateInputComponent in a form', () => {
  function render() {
    TestBed.configureTestingModule({ imports: [DateHostComponent] });
    const fixture = TestBed.createComponent(DateHostComponent);
    fixture.detectChanges();
    const text = fixture.nativeElement.querySelector('.date-input__text') as HTMLInputElement;
    return { fixture, text };
  }

  it('shows the ISO value in the preferred format and emits a typed date as ISO', () => {
    const { fixture, text } = render();
    expect(text.value).toBe('09/03/2026');

    text.value = '21/11/2026';
    text.dispatchEvent(new Event('input'));
    expect(fixture.componentInstance.date.value).toBe('2026-11-21');
  });

  it('labels the calendar button with a translated text and no emoji', () => {
    const { fixture } = render();
    const button = fixture.nativeElement.querySelector('.date-input__calendar-btn') as HTMLButtonElement;
    expect(button.getAttribute('aria-label')).toBe('Abrir calendario');
    expect(button.textContent?.trim()).toBe('');
  });

  it('marks the text field invalid with the error input and disables it with the control', () => {
    const { fixture, text } = render();
    fixture.componentInstance.invalid = true;
    fixture.detectChanges();
    expect(text.getAttribute('aria-invalid')).toBe('true');

    fixture.componentInstance.date.disable();
    fixture.detectChanges();
    expect(text.disabled).toBe(true);
  });
});
