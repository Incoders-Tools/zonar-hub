import { Component, viewChild } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DrawShuffleComponent, DrawShuffleRun } from './draw-shuffle.component';
import { DrawShufflePaper, drawShuffleTimeline } from './draw-shuffle.sequence';

@Component({
  standalone: true,
  imports: [DrawShuffleComponent],
  template: `
    <div class="grid">
      <span class="slot" data-draw-slot="p1" style="display:inline-block;width:160px;height:32px">Halcones</span>
      <span class="slot" data-draw-slot="p2" style="display:inline-block;width:160px;height:32px;opacity:0.8">Águilas</span>
      <span class="slot" data-draw-slot="p3" style="display:inline-block;width:160px;height:32px">Pumas</span>
    </div>
    <zh-draw-shuffle (placed)="placed.push($event.id)" (finished)="finished = finished + 1" />
  `
})
class HostComponent {
  readonly shuffle = viewChild.required(DrawShuffleComponent);
  placed: string[] = [];
  finished = 0;
}

const PAPERS: DrawShufflePaper[] = [
  { id: 'p1', label: 'Los Halcones', announcement: 'Los Halcones al grupo A' },
  { id: 'p2', label: 'Las Águilas', announcement: 'Las Águilas al grupo A' },
  { id: 'p3', label: 'Los Pumas', announcement: 'Los Pumas al grupo B' }
];

interface FakeAnimation {
  element: Element;
  keyframes: Keyframe[];
  cancel: jasmine.Spy;
}

describe('DrawShuffleComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let element: HTMLElement;
  let animations: FakeAnimation[];

  beforeEach(async () => {
    animations = [];
    spyOn(Element.prototype, 'animate').and.callFake(function (this: Element, keyframes: Keyframe[] | PropertyIndexedKeyframes | null) {
      const animation = { element: this, keyframes: (keyframes ?? []) as Keyframe[], cancel: jasmine.createSpy('cancel') };
      animations.push(animation);
      return animation as unknown as Animation;
    });
    jasmine.clock().install();
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    element = fixture.nativeElement;
    fixture.detectChanges();
  });

  afterEach(() => {
    jasmine.clock().uninstall();
  });

  function slot(id: string): HTMLElement {
    return element.querySelector(`[data-draw-slot="${id}"]`) as HTMLElement;
  }

  function run(papers = PAPERS, target: (paper: DrawShufflePaper) => HTMLElement | null = paper => slot(paper.id)): DrawShuffleRun {
    return { seed: '20261226', papers, target };
  }

  function overlay(): HTMLElement {
    return element.querySelector('[data-draw-shuffle]') as HTMLElement;
  }

  function papersInDom(): Element[] {
    return Array.from(document.querySelectorAll('.zh-draw-shuffle__paper'));
  }

  function tick(ms: number): void {
    jasmine.clock().tick(ms);
    fixture.detectChanges();
  }

  function flights(): FakeAnimation[] {
    // The trip itself; the same paper later fades out (opacity only) when it lands.
    return animations.filter(animation =>
      animation.element.classList.contains('zh-draw-shuffle__paper--flying') && animation.keyframes[0]?.['transform'] != null);
  }

  it('shuffles the papers in the bowl, then draws them one by one into their slots in slot order', () => {
    const timeline = drawShuffleTimeline(3);
    expect(host.shuffle().play(run())).toBeTrue();
    fixture.detectChanges();

    expect(overlay().hidden).toBeFalse();
    expect(element.querySelector('.zh-draw-shuffle__status')?.textContent?.trim()).toBe('Mezclando…');
    expect(element.querySelectorAll('.zh-draw-shuffle__pool .zh-draw-shuffle__paper').length).toBe(3);
    expect(flights().length).toBe(0);

    tick(timeline.shuffleMs);
    expect(flights().map(flight => flight.element.textContent?.trim())).toEqual(['Los Halcones']);

    tick(timeline.totalMs);
    expect(flights().map(flight => flight.element.textContent?.trim())).toEqual(['Los Halcones', 'Las Águilas', 'Los Pumas']);
    expect(host.placed).toEqual(['p1', 'p2', 'p3']);
  });

  it('flies each paper from the bowl to its slot with a FLIP transform', () => {
    host.shuffle().play(run());
    fixture.detectChanges();
    tick(drawShuffleTimeline(3).shuffleMs);

    const [flight] = flights();
    const paper = flight.element as HTMLElement;
    const rect = slot('p1').getBoundingClientRect();
    expect(paper.style.left).toBe(`${rect.left}px`);
    expect(paper.style.top).toBe(`${rect.top}px`);
    expect(flight.keyframes[0]['transform']).toContain('translate(');
    expect(flight.keyframes[flight.keyframes.length - 1]['transform']).toBe('none');
    expect(paper.style.willChange).toBe('transform, opacity');
  });

  it('hides the slots until their paper lands and announces each placement', () => {
    const timeline = drawShuffleTimeline(3);
    host.shuffle().play(run());
    fixture.detectChanges();

    expect(['p1', 'p2', 'p3'].map(id => slot(id).style.opacity)).toEqual(['0', '0', '0']);

    tick(timeline.shuffleMs + timeline.flightMs);
    expect(slot('p1').style.opacity).toBe('');
    expect(slot('p2').style.opacity).toBe('0');
    expect(element.querySelector('[aria-live="polite"]')?.textContent?.trim()).toBe('Los Halcones al grupo A');
    expect(element.querySelector('.zh-draw-shuffle__count')?.textContent?.trim()).toBe('1 de 3');
  });

  it('"Saltar" finishes at once with the final grid', () => {
    host.shuffle().play(run());
    fixture.detectChanges();
    tick(drawShuffleTimeline(3).shuffleMs + 10);

    const skip = element.querySelector<HTMLButtonElement>('[data-action="skip-draw"]')!;
    expect(skip.textContent?.trim()).toBe('Saltar');
    skip.click();
    fixture.detectChanges();

    expect(host.finished).toBe(1);
    expect(host.shuffle().running()).toBeFalse();
    expect(overlay().hidden).toBeTrue();
    expect(papersInDom().length).toBe(0);
    expect(slot('p1').style.opacity).toBe('');
    expect(slot('p2').style.opacity).toBe('0.8');
    expect(slot('p3').style.opacity).toBe('');

    tick(20000);
    expect(host.placed).toEqual([]);
    expect(host.finished).toBe(1);
  });

  it('shows the final grid immediately under reduced motion', () => {
    spyOn(window, 'matchMedia').and.returnValue({ matches: true } as MediaQueryList);

    expect(host.shuffle().play(run())).toBeFalse();
    fixture.detectChanges();

    expect(Element.prototype.animate).not.toHaveBeenCalled();
    expect(host.finished).toBe(1);
    expect(overlay().hidden).toBeTrue();
    expect(papersInDom().length).toBe(0);
    expect(slot('p1').style.opacity).toBe('');
  });

  it('skips papers without a slot (byes, empty slots)', () => {
    host.shuffle().play(run(PAPERS, paper => (paper.id === 'p2' ? null : slot(paper.id))));
    fixture.detectChanges();
    tick(20000);

    expect(host.placed).toEqual(['p1', 'p3']);
    expect(host.finished).toBe(1);
  });

  it('cleans up after the run: no papers left, animations cancelled, slots restored', () => {
    host.shuffle().play(run());
    fixture.detectChanges();
    tick(drawShuffleTimeline(3).totalMs);

    expect(host.finished).toBe(1);
    expect(host.shuffle().running()).toBeFalse();
    expect(papersInDom().length).toBe(0);
    expect(animations.length).toBeGreaterThan(0);
    expect(animations.every(animation => animation.cancel.calls.count() > 0)).toBeTrue();
    expect(['p1', 'p2', 'p3'].map(id => slot(id).style.opacity)).toEqual(['', '0.8', '']);
  });

  it('cleans up when destroyed in the middle of a run', () => {
    host.shuffle().play(run());
    fixture.detectChanges();
    tick(drawShuffleTimeline(3).shuffleMs + 10);
    const grid = element.querySelector('.grid') as HTMLElement;

    fixture.destroy();

    expect(papersInDom().length).toBe(0);
    expect(Array.from(grid.querySelectorAll<HTMLElement>('.slot')).map(span => span.style.opacity)).toEqual(['', '0.8', '']);
  });

  it('replays: a new run starts over from the shuffle', () => {
    host.shuffle().play(run());
    fixture.detectChanges();
    tick(20000);
    expect(host.placed).toEqual(['p1', 'p2', 'p3']);

    expect(host.shuffle().play(run())).toBeTrue();
    fixture.detectChanges();
    expect(host.shuffle().running()).toBeTrue();
    expect(slot('p1').style.opacity).toBe('0');
    tick(20000);

    expect(host.placed).toEqual(['p1', 'p2', 'p3', 'p1', 'p2', 'p3']);
    expect(host.finished).toBe(2);
  });

  it('places the shuffling papers deterministically per draw seed', () => {
    host.shuffle().play(run());
    fixture.detectChanges();
    const first = animations.map(animation => JSON.stringify(animation.keyframes));
    host.shuffle().skip();
    animations.length = 0;

    host.shuffle().play(run());
    fixture.detectChanges();

    expect(animations.map(animation => JSON.stringify(animation.keyframes))).toEqual(first);
  });
});
