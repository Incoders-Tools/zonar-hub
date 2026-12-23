import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AsyncButtonComponent } from './async-button.component';

describe('AsyncButtonComponent', () => {
  let component: AsyncButtonComponent;
  let fixture: ComponentFixture<AsyncButtonComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AsyncButtonComponent]
    }).compileComponents();
    fixture = TestBed.createComponent(AsyncButtonComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('should emit clicked when not disabled or loading', () => {
    const spy = spyOn(component.clicked, 'emit');
    component.handleClick();
    expect(spy).toHaveBeenCalled();
  });

  it('renders inline by default and full width when block is set', () => {
    const button = () => fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    expect(button().classList).not.toContain('async-btn--block');
    expect(fixture.nativeElement.classList).not.toContain('async-btn-host--block');

    fixture.componentRef.setInput('block', true);
    fixture.detectChanges();

    expect(button().classList).toContain('async-btn--block');
    expect(fixture.nativeElement.classList).toContain('async-btn-host--block');
  });

  it('renders each variant as its own class, primary by default', () => {
    const button = () => fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    expect(button().classList).toContain('async-btn--primary');

    for (const variant of ['secondary', 'outline', 'danger']) {
      fixture.componentRef.setInput('variant', variant);
      fixture.detectChanges();
      expect(button().classList).toContain(`async-btn--${variant}`);
      expect(button().classList).not.toContain('async-btn--primary');
    }
  });

  it('emits from an outline button like any other variant', () => {
    const spy = spyOn(component.clicked, 'emit');
    fixture.componentRef.setInput('variant', 'outline');
    fixture.detectChanges();

    (fixture.nativeElement.querySelector('button') as HTMLButtonElement).click();

    expect(spy).toHaveBeenCalledTimes(1);
  });

  it('renders disabled with the muted disabled look instead of fading the variant', () => {
    const button = () => fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    fixture.componentRef.setInput('disabled', true);
    fixture.detectChanges();

    expect(button().disabled).toBeTrue();
    expect(button().classList).not.toContain('async-btn--loading');
    expect(getComputedStyle(button()).opacity).toBe('1');
    expect(getComputedStyle(button()).cursor).toBe('not-allowed');
  });

  it('marks loading as busy, keeps it blocked, and does not style it as disabled', () => {
    const button = () => fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    fixture.componentRef.setInput('loading', true);
    fixture.detectChanges();

    expect(button().disabled).toBeTrue();
    expect(button().classList).toContain('async-btn--loading');
    expect(button().getAttribute('aria-busy')).toBe('true');
    expect(getComputedStyle(button()).cursor).toBe('progress');

    fixture.componentRef.setInput('loading', false);
    fixture.detectChanges();
    expect(button().classList).not.toContain('async-btn--loading');
    expect(button().hasAttribute('aria-busy')).toBeFalse();
  });

  it('does not emit while disabled or loading', () => {
    const spy = spyOn(component.clicked, 'emit');
    fixture.componentRef.setInput('disabled', true);
    component.handleClick();
    fixture.componentRef.setInput('disabled', false);
    fixture.componentRef.setInput('loading', true);
    component.handleClick();
    expect(spy).not.toHaveBeenCalled();
  });
});
