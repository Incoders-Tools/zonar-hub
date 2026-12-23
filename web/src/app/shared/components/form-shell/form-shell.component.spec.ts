import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormShellComponent } from './form-shell.component';
import { ZhFormActionsComponent } from '../zh-form-actions/zh-form-actions.component';

@Component({
  standalone: true,
  imports: [FormShellComponent, ZhFormActionsComponent],
  template: `
    <app-form-shell>
      <p class="field">Field</p>
      <zh-form-actions formActions><button type="button">Save</button></zh-form-actions>
    </app-form-shell>
  `
})
class ShellWithActionsHostComponent {}

describe('FormShellComponent', () => {
  let fixture: ComponentFixture<FormShellComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [FormShellComponent, ShellWithActionsHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(FormShellComponent);
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('collapses the actions slot when nothing is projected into it', () => {
    const slot = fixture.nativeElement.querySelector('.form-shell__actions') as HTMLElement;
    expect(slot.childNodes.length).toBe(0);
    expect(getComputedStyle(slot).display).toBe('none');
  });

  it('projects a top-level [formActions] action bar into the actions slot', () => {
    const host = TestBed.createComponent(ShellWithActionsHostComponent);
    host.detectChanges();
    const root = host.nativeElement as HTMLElement;

    const slot = root.querySelector('.form-shell__actions') as HTMLElement;
    expect(slot.querySelector('zh-form-actions')).not.toBeNull();
    expect(getComputedStyle(slot).display).not.toBe('none');
    expect(root.querySelector('.form-shell__content zh-form-actions')).toBeNull();
    expect(root.querySelector('.form-shell__content .field')).not.toBeNull();
  });
});
