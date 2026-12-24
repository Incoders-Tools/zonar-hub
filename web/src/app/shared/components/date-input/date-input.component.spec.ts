import { TestBed } from '@angular/core/testing';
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
