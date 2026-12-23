import { TestBed } from '@angular/core/testing';
import { PublicCourtBackdropComponent } from './public-court-backdrop.component';

describe('PublicCourtBackdropComponent', () => {
  it('draws the padel court lines and stays hidden from assistive technology', () => {
    const fixture = TestBed.createComponent(PublicCourtBackdropComponent);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;

    expect(host.getAttribute('aria-hidden')).toBe('true');
    expect(host.querySelector('svg')?.getAttribute('focusable')).toBe('false');
    expect(host.querySelectorAll('.court-backdrop__line').length).toBe(5);
    expect(host.querySelectorAll('.court-backdrop__net').length).toBe(1);
    expect(host.textContent?.trim()).toBe('');
  });
});
