import { Component, DestroyRef, ElementRef, afterRenderEffect, computed, inject, input, signal, viewChild } from '@angular/core';
import { OverviewSize, computeOverviewLayout, overviewHeightBudget } from '../draw-overview.rules';

/** Marks the element that goes fullscreen; a stage inside it measures the screen height from it. */
export const DRAW_FULLSCREEN_ROOT_ATTRIBUTE = 'data-draw-fullscreen-root';

const NO_SIZE: OverviewSize = { width: 0, height: 0 };

/**
 * Fit-to-screen stage of the draw overview (S1): measures its projected canvas at natural size with a ResizeObserver
 * and scales it (CSS transform) so the whole phase fits the stage width and the height budget, times the zoom.
 */
@Component({
  selector: 'app-draw-overview-stage',
  standalone: true,
  templateUrl: './draw-overview-stage.component.html',
  styleUrl: './draw-overview-stage.component.scss'
})
export class DrawOverviewStageComponent {
  /** The overview is fullscreen (native or overlay): the height budget is the screen below the toolbar. */
  readonly fullscreen = input(false);
  /** User zoom applied after the fit (1 = fit). */
  readonly zoom = input(1);
  /** Accessible name of the stage (the phase title). */
  readonly label = input('');

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly stageRef = viewChild.required<ElementRef<HTMLElement>>('stage');
  private readonly canvasRef = viewChild.required<ElementRef<HTMLElement>>('canvas');

  private readonly content = signal<OverviewSize>(NO_SIZE);
  private readonly available = signal<OverviewSize>(NO_SIZE);

  readonly layout = computed(() => computeOverviewLayout(this.content(), this.available(), this.zoom()));
  readonly transform = computed(() => {
    const layout = this.layout();
    return `translateX(${layout.offsetX}px) scale(${layout.scale})`;
  });
  readonly maxHeight = computed(() => this.available().height || null);

  constructor() {
    const destroyRef = inject(DestroyRef);
    const view = this.host.nativeElement.ownerDocument.defaultView;
    let observer: ResizeObserver | null = null;
    const onResize = () => this.measure();

    afterRenderEffect(() => {
      this.fullscreen();
      if (!observer && typeof ResizeObserver !== 'undefined') {
        observer = new ResizeObserver(() => this.measure());
        observer.observe(this.stageRef().nativeElement);
        observer.observe(this.canvasRef().nativeElement);
      }
      this.measure();
    });
    view?.addEventListener('resize', onResize);
    destroyRef.onDestroy(() => {
      observer?.disconnect();
      view?.removeEventListener('resize', onResize);
    });
  }

  private measure(): void {
    const stage = this.stageRef().nativeElement;
    const canvas = this.canvasRef().nativeElement;
    // Transforms do not change the layout box: offsetWidth / offsetHeight stay the natural size of the canvas.
    const content = { width: canvas.offsetWidth, height: canvas.offsetHeight };
    const root = this.fullscreen() ? stage.closest<HTMLElement>(`[${DRAW_FULLSCREEN_ROOT_ATTRIBUTE}]`) : null;
    const height = overviewHeightBudget({
      viewportHeight: stage.ownerDocument.defaultView?.innerHeight ?? 0,
      fullscreen: this.fullscreen(),
      containerHeight: root?.clientHeight,
      offsetTop: root ? stage.getBoundingClientRect().top - root.getBoundingClientRect().top + root.scrollTop : 0
    });
    const available = { width: stage.clientWidth, height };
    if (!sameSize(content, this.content())) this.content.set(content);
    if (!sameSize(available, this.available())) this.available.set(available);
  }
}

function sameSize(left: OverviewSize, right: OverviewSize): boolean {
  return left.width === right.width && left.height === right.height;
}
