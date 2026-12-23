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
