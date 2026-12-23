import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AsyncButtonComponent } from '../async-button/async-button.component';
import { ZhFormActionsComponent } from './zh-form-actions.component';

@Component({
  standalone: true,
  imports: [ZhFormActionsComponent, AsyncButtonComponent],
  template: `
    <zh-form-actions>
      <app-async-button variant="outline" data-action="cancel" (clicked)="cancelled = cancelled + 1">Cancelar</app-async-button>
      <app-async-button type="submit" data-action="save" (clicked)="saved = saved + 1">Crear</app-async-button>
    </zh-form-actions>
  `
})
class EndOnlyHostComponent {
  cancelled = 0;
  saved = 0;
}

@Component({
  standalone: true,
  imports: [ZhFormActionsComponent, AsyncButtonComponent],
  template: `
    <zh-form-actions>
      <app-async-button actionsStart variant="outline" data-action="back">Volver</app-async-button>
      <app-async-button data-action="next">Siguiente</app-async-button>
    </zh-form-actions>
  `
})
class WithStartHostComponent {}

describe('ZhFormActionsComponent', () => {
  describe('with only end actions', () => {
    let fixture: ComponentFixture<EndOnlyHostComponent>;
    const actions = () => fixture.nativeElement.querySelector('zh-form-actions') as HTMLElement;

    beforeEach(async () => {
      await TestBed.configureTestingModule({ imports: [EndOnlyHostComponent] }).compileComponents();
      fixture = TestBed.createComponent(EndOnlyHostComponent);
      fixture.detectChanges();
    });

    it('lays the actions out as a right-aligned row separated from the form by a top border', () => {
      // Theme tokens live in the global stylesheet, which the unit tests do not load.
      (fixture.nativeElement as HTMLElement).style.setProperty('--zh-border-subtle', 'rgb(200, 200, 200)');
      (fixture.nativeElement as HTMLElement).style.width = '600px';
      const style = getComputedStyle(actions());
      expect(style.display).toBe('flex');
      expect(style.borderTopStyle).toBe('solid');
      expect(style.borderTopWidth).toBe('1px');

      const bar = actions().getBoundingClientRect();
      const cancel = actions().querySelector('[data-action="cancel"] button')!.getBoundingClientRect();
      const save = actions().querySelector('[data-action="save"] button')!.getBoundingClientRect();
      expect(Math.round(save.right)).toBe(Math.round(bar.right));
      expect(cancel.right).toBeLessThanOrEqual(save.left);
      expect(cancel.top).toBe(save.top);
      expect(cancel.left).toBeGreaterThan(bar.left);
    });

    it('keeps cancel first and the primary action last, in the projected order', () => {
      const labels = Array.from(actions().querySelectorAll('.zh-form-actions__end app-async-button'))
        .map(button => button.getAttribute('data-action'));
      expect(labels).toEqual(['cancel', 'save']);
    });

    it('hides the empty start group', () => {
      const start = actions().querySelector('.zh-form-actions__start') as HTMLElement;
      expect(start.children.length).toBe(0);
      expect(getComputedStyle(start).display).toBe('none');
    });

    it('does not intercept the projected buttons', () => {
      (actions().querySelector('[data-action="cancel"] button') as HTMLButtonElement).click();
      (actions().querySelector('[data-action="save"] button') as HTMLButtonElement).click();
      expect(fixture.componentInstance.cancelled).toBe(1);
      expect(fixture.componentInstance.saved).toBe(1);
    });
  });

  describe('with a start action', () => {
    it('places [actionsStart] content in its own leading group', async () => {
      await TestBed.configureTestingModule({ imports: [WithStartHostComponent] }).compileComponents();
      const fixture = TestBed.createComponent(WithStartHostComponent);
      fixture.detectChanges();
      const root = fixture.nativeElement as HTMLElement;

      const start = root.querySelector('.zh-form-actions__start') as HTMLElement;
      expect(start.querySelector('[data-action="back"]')).not.toBeNull();
      expect(getComputedStyle(start).display).toBe('flex');
      expect(root.querySelector('.zh-form-actions__end [data-action="next"]')).not.toBeNull();
      expect(root.querySelector('.zh-form-actions__end [data-action="back"]')).toBeNull();
    });
  });
});
