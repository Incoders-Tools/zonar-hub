import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DrawOverviewStageComponent } from './draw-overview-stage.component';

@Component({
  standalone: true,
  imports: [DrawOverviewStageComponent],
  template: `
    <div [style.width.px]="hostWidth()">
      <app-draw-overview-stage [zoom]="zoom()" label="Llave">
        <div class="content" [style.width.px]="contentWidth()" style="height: 100px"></div>
      </app-draw-overview-stage>
    </div>`
})
class StageHostComponent {
  readonly hostWidth = signal(500);
  readonly contentWidth = signal(2000);
  readonly zoom = signal(1);
}

describe('DrawOverviewStageComponent (S1)', () => {
  let fixture: ComponentFixture<StageHostComponent>;
  let element: HTMLElement;

  const stage = () => element.querySelector('.overview-stage') as HTMLElement;
  const canvas = () => element.querySelector('.overview-stage__canvas') as HTMLElement;
  const nextFrame = () => new Promise<void>(resolve => requestAnimationFrame(() => setTimeout(resolve)));

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await nextFrame();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [StageHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(StageHostComponent);
    element = fixture.nativeElement;
    document.body.appendChild(element);
  });

  afterEach(() => element.remove());

  it('scales a canvas wider than the stage down to the stage width', async () => {
    await settle();

    expect(stage().getAttribute('data-scale')).toBe('0.3');
    // 2000 px wide at the legibility floor 0.3 = 600 px, wider than the 500 px stage: it scrolls instead.
    expect(stage().classList).toContain('overview-stage--scroll');
    expect(stage().getAttribute('tabindex')).toBe('0');

    fixture.componentInstance.contentWidth.set(1000);
    await settle();

    expect(stage().getAttribute('data-scale')).toBe('0.5');
    expect(canvas().style.transform).toContain('scale(0.5)');
    expect(stage().style.blockSize).toBe('50px');
    expect(stage().classList).not.toContain('overview-stage--scroll');
    expect(stage().hasAttribute('tabindex')).toBeFalse();
  });

  it('follows the stage width when the container resizes', async () => {
    fixture.componentInstance.contentWidth.set(1000);
    await settle();
    expect(stage().getAttribute('data-scale')).toBe('0.5');

    fixture.componentInstance.hostWidth.set(800);
    await settle();
    await settle();

    expect(stage().getAttribute('data-scale')).toBe('0.8');
  });

  it('keeps a canvas that fits at natural size and centres it', async () => {
    fixture.componentInstance.contentWidth.set(300);
    await settle();

    expect(stage().getAttribute('data-scale')).toBe('1');
    expect(canvas().style.transform).toBe('translateX(100px) scale(1)');
  });

  it('applies the zoom on top of the fit and names the stage', async () => {
    fixture.componentInstance.contentWidth.set(1000);
    fixture.componentInstance.zoom.set(2);
    await settle();

    expect(stage().getAttribute('data-scale')).toBe('1');
    expect(stage().classList).toContain('overview-stage--scroll');
    expect(stage().getAttribute('aria-label')).toBe('Llave');
  });
});
