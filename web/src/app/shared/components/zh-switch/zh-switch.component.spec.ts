import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ZhSwitchComponent } from './zh-switch.component';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, ZhSwitchComponent],
  template: `<zh-switch [formControl]="control" label="Cancha techada" [hint]="hint()"
    (checkedChange)="emitted.push($event)" />`
})
class SwitchHostComponent {
  readonly control = new FormControl(false);
  readonly hint = signal('');
  readonly emitted: boolean[] = [];
}

@Component({
  standalone: true,
  imports: [ZhSwitchComponent],
  template: `<zh-switch label="Cancha techada" [disabled]="true" (checkedChange)="emitted.push($event)" />`
})
class DisabledSwitchHostComponent {
  readonly emitted: boolean[] = [];
}

describe('ZhSwitchComponent', () => {
  let fixture: ComponentFixture<SwitchHostComponent>;
  let host: SwitchHostComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [SwitchHostComponent, DisabledSwitchHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(SwitchHostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function input(): HTMLInputElement {
    return fixture.nativeElement.querySelector('.zh-switch__input') as HTMLInputElement;
  }

  function root(): HTMLElement {
    return fixture.nativeElement.querySelector('.zh-switch') as HTMLElement;
  }

  it('renders a labelled native checkbox with switch semantics', () => {
    expect(input().type).toBe('checkbox');
    expect(input().getAttribute('role')).toBe('switch');
    expect(input().getAttribute('aria-checked')).toBe('false');
    expect(root().textContent).toContain('Cancha techada');
    expect(root().getAttribute('for')).toBe(input().id);
  });

  it('writes the form value into the switch (CVA write)', () => {
    host.control.setValue(true);
    fixture.detectChanges();
    expect(input().checked).toBe(true);
    expect(input().getAttribute('aria-checked')).toBe('true');
    expect(root().classList).toContain('zh-switch--on');
  });

  it('updates the form value, marks it dirty and emits checkedChange on click (CVA read)', () => {
    input().click();
    fixture.detectChanges();
    expect(host.control.value).toBe(true);
    expect(host.control.dirty).toBe(true);
    expect(host.emitted).toEqual([true]);

    input().click();
    fixture.detectChanges();
    expect(host.control.value).toBe(false);
    expect(host.emitted).toEqual([true, false]);
  });

  it('toggles with Enter, which native checkboxes ignore', () => {
    const event = new KeyboardEvent('keydown', { key: 'Enter', cancelable: true });
    input().dispatchEvent(event);
    fixture.detectChanges();
    expect(event.defaultPrevented).toBe(true);
    expect(host.control.value).toBe(true);
    expect(input().checked).toBe(true);
  });

  it('is disabled by the form control and ignores Enter then', () => {
    host.control.disable();
    fixture.detectChanges();
    expect(input().disabled).toBe(true);
    expect(root().classList).toContain('zh-switch--disabled');

    input().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    expect(host.control.value).toBe(false);
    expect(host.emitted).toEqual([]);

    host.control.enable();
    fixture.detectChanges();
    expect(input().disabled).toBe(false);
  });

  it('is disabled by the disabled input outside Angular Forms', () => {
    const disabledFixture = TestBed.createComponent(DisabledSwitchHostComponent);
    disabledFixture.detectChanges();
    const disabledInput = disabledFixture.nativeElement.querySelector('.zh-switch__input') as HTMLInputElement;
    expect(disabledInput.disabled).toBe(true);

    disabledInput.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    disabledFixture.detectChanges();
    expect(disabledInput.checked).toBe(false);
    expect(disabledFixture.componentInstance.emitted).toEqual([]);
  });

  it('links the hint to the input for screen readers', () => {
    host.hint.set('Se muestra en la grilla');
    fixture.detectChanges();
    const hint = fixture.nativeElement.querySelector('.zh-switch__hint') as HTMLElement;
    expect(hint.textContent?.trim()).toBe('Se muestra en la grilla');
    expect(input().getAttribute('aria-describedby')).toBe(hint.id);
  });

  it('marks the control touched on blur', () => {
    input().dispatchEvent(new FocusEvent('blur'));
    expect(host.control.touched).toBe(true);
  });
});
