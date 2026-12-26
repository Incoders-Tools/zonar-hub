import { Component, DestroyRef, ElementRef, ViewEncapsulation, computed, inject, output, signal, viewChild } from '@angular/core';
import { I18nService } from '../../../core/i18n/i18n.service';
import { TranslatePipe } from '../../pipes/translate.pipe';
import {
  DRAW_SHUFFLE_SETTLE_MS,
  DrawShufflePaper,
  drawShuffleMotionAllowed,
  drawShuffleRandom,
  drawShuffleTimeline
} from './draw-shuffle.sequence';

/** One run of the draw animation. */
export interface DrawShuffleRun {
  /** Draw seed (or any stable string): the shuffle moves the same way for the same draw. */
  seed: string;
  /** Papers in slot order (`drawShufflePapers`). */
  papers: DrawShufflePaper[];
  /** Slot element of a paper in the rendered grid, or null to skip it (bye, empty or not rendered). */
  target: (paper: DrawShufflePaper, used: ReadonlySet<Element>) => HTMLElement | null;
}

interface Placement {
  paper: DrawShufflePaper;
  target: HTMLElement;
}

/** Papers in the bowl at most; the rest are drawn from the same few. */
const POOL_MAX = 14;
const FADE_MS = 180;

function interpolate(template: string, params: Record<string, string | number>): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? String(params[name]) : match));
}

/**
 * Animated draw (round 4 S5): folded papers shuffle in a bowl, then one paper at a time is drawn, unfolds and flies to
 * its slot in the grid (FLIP with the Web Animations API). The host renders the final grid first and calls `play`;
 * the slots stay transparent until their paper lands. "Saltar" finishes at once; `prefers-reduced-motion` skips it.
 * Papers are created outside Angular's view and removed, with every animation and timer, when the run ends.
 */
@Component({
  selector: 'zh-draw-shuffle',
  standalone: true,
  imports: [TranslatePipe],
  // Papers are built imperatively, so the styles are global and every class is prefixed `zh-draw-shuffle`.
  encapsulation: ViewEncapsulation.None,
  templateUrl: './draw-shuffle.component.html',
  styleUrl: './draw-shuffle.component.scss'
})
export class DrawShuffleComponent {
  private readonly i18n = inject(I18nService);

  /** A paper reached its slot. */
  readonly placed = output<DrawShufflePaper>();
  /** The run ended: every paper landed, "Saltar", reduced motion or nothing to draw. */
  readonly finished = output<void>();

  private readonly runningState = signal(false);
  readonly running = this.runningState.asReadonly();
  protected readonly stage = signal<'shuffle' | 'draw'>('shuffle');
  protected readonly announcement = signal('');
  protected readonly placedCount = signal(0);
  protected readonly total = signal(0);
  protected readonly status = computed(() =>
    this.stage() === 'shuffle' ? this.i18n.translate('drawShuffle.shuffling') : this.announcement());
  protected readonly countText = computed(() =>
    interpolate(this.i18n.translate('drawShuffle.count'), { placed: this.placedCount(), total: this.total() }));

  private readonly bowl = viewChild.required<ElementRef<HTMLElement>>('bowl');
  private readonly pool = viewChild.required<ElementRef<HTMLElement>>('pool');
  private readonly layer = viewChild.required<ElementRef<HTMLElement>>('layer');
  private readonly panel = viewChild.required<ElementRef<HTMLElement>>('panel');

  private timers: ReturnType<typeof setTimeout>[] = [];
  private animations: Animation[] = [];
  private nodes: HTMLElement[] = [];
  private poolPapers: HTMLElement[] = [];
  /** Slots waiting for their paper, with the inline opacity to restore. */
  private readonly hiddenSlots = new Map<HTMLElement, string>();
  private random: () => number = () => 0.5;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.cleanup());
  }

  /**
   * Starts a run (a running one is dropped first). Returns false, after emitting `finished`, when nothing animates:
   * reduced motion, no Web Animations API or no paper with a slot.
   */
  play(run: DrawShuffleRun): boolean {
    this.cleanup();
    const placements = drawShuffleMotionAllowed() ? this.resolve(run) : [];
    if (placements.length === 0) {
      this.finished.emit();
      return false;
    }

    const timeline = drawShuffleTimeline(placements.length);
    this.random = drawShuffleRandom(run.seed || placements.map(placement => placement.paper.id).join('|'));
    for (const { target } of placements) {
      if (!this.hiddenSlots.has(target)) this.hiddenSlots.set(target, target.style.opacity);
      target.style.opacity = '0';
    }
    this.stage.set('shuffle');
    this.announcement.set('');
    this.placedCount.set(0);
    this.total.set(placements.length);
    this.runningState.set(true);

    this.fillPool(placements, timeline.shuffleMs);
    placements.forEach((placement, index) =>
      this.later(timeline.shuffleMs + index * timeline.gapMs, () => this.draw(placement, index, placements.length, timeline.flightMs)));
    this.later(timeline.totalMs, () => this.finish());
    return true;
  }

  /** "Saltar": the grid is final at once. */
  skip(): void {
    if (this.runningState()) this.finish();
  }

  private finish(): void {
    this.cleanup();
    this.finished.emit();
  }

  private resolve(run: DrawShuffleRun): Placement[] {
    const used = new Set<Element>();
    const placements: Placement[] = [];
    for (const paper of run.papers) {
      const target = run.target(paper, used);
      if (!target) continue;
      used.add(target);
      placements.push({ paper, target });
    }
    return placements;
  }

  /** Folded papers scattered in the bowl, tumbling for the shuffle (seeded offsets and turns). */
  private fillPool(placements: Placement[], shuffleMs: number): void {
    const pool = this.pool().nativeElement;
    const count = Math.min(POOL_MAX, placements.length);
    for (let index = 0; index < count; index++) {
      const paper = this.paper(placements[index].paper.label, 'zh-draw-shuffle__paper--folded');
      const turn = Math.round((this.random() * 2 - 1) * 35);
      paper.style.left = `${Math.round(8 + this.random() * 64)}%`;
      paper.style.top = `${Math.round(18 + this.random() * 52)}%`;
      paper.style.transform = `rotate(${turn}deg)`;
      pool.append(paper);
      this.poolPapers.push(paper);

      const steps = 5;
      const keyframes: Keyframe[] = [{ transform: `translate(0px, 0px) rotate(${turn}deg)` }];
      for (let step = 1; step < steps; step++) {
        const x = Math.round((this.random() * 2 - 1) * 26);
        const y = Math.round((this.random() * 2 - 1) * 18);
        const spin = Math.round(turn + (this.random() * 2 - 1) * 70);
        keyframes.push({ transform: `translate(${x}px, ${y}px) rotate(${spin}deg)` });
      }
      keyframes.push({ transform: `translate(0px, 0px) rotate(${turn}deg)` });
      this.track(paper.animate(keyframes, {
        duration: shuffleMs,
        delay: Math.round(this.random() * 80),
        easing: 'ease-in-out'
      }));
    }
  }

  /** Draws a paper: it rises out of the bowl unfolding, then flies into its slot (FLIP: placed at the slot, inverted). */
  private draw(placement: Placement, index: number, count: number, flightMs: number): void {
    this.stage.set('draw');
    if (count - index <= this.poolPapers.length) this.poolPapers.pop()?.remove();

    const { target, paper: drawn } = placement;
    // A slot off screen or under the docked bowl is brought into view before the paper flies to it.
    const before = target.getBoundingClientRect();
    const dock = this.panel().nativeElement.getBoundingClientRect();
    const underDock = before.bottom > dock.top && before.top < dock.bottom && before.right > dock.left && before.left < dock.right;
    if (before.bottom < 0 || before.top > window.innerHeight || underDock) target.scrollIntoView?.({ block: 'center' });
    const last = target.getBoundingClientRect();
    const first = this.bowl().nativeElement.getBoundingClientRect();

    const paper = this.paper(drawn.label, 'zh-draw-shuffle__paper--flying');
    paper.style.left = `${last.left}px`;
    paper.style.top = `${last.top}px`;
    paper.style.width = `${last.width}px`;
    paper.style.height = `${last.height}px`;
    paper.style.willChange = 'transform, opacity';
    this.layer().nativeElement.append(paper);

    const dx = Math.round(first.left + first.width / 2 - (last.left + last.width / 2));
    const dy = Math.round(first.top + first.height * 0.4 - (last.top + last.height / 2));
    const scale = Math.min(2, Math.max(0.3, 128 / Math.max(last.width, 1))).toFixed(3);
    const turn = Math.round((this.random() * 2 - 1) * 14);
    this.track(paper.animate([
      { transform: `translate(${dx}px, ${dy}px) rotate(${turn}deg) scale(${scale}, ${(Number(scale) * 0.3).toFixed(3)})`, opacity: 0 },
      { transform: `translate(${dx}px, ${dy - 24}px) rotate(${turn}deg) scale(${scale}, ${(Number(scale) * 0.6).toFixed(3)})`, opacity: 1, offset: 0.14 },
      { transform: `translate(${dx}px, ${dy - 72}px) rotate(${Math.round(turn / 3)}deg) scale(${scale})`, opacity: 1, offset: 0.36 },
      { transform: 'none', opacity: 1 }
    ], { duration: flightMs, easing: 'cubic-bezier(0.3, 0.7, 0.25, 1)', fill: 'both' }));

    this.later(flightMs, () => this.land(placement, paper));
  }

  /** The paper settles into its slot: the slot fades in under it and the placement is announced. */
  private land({ paper: drawn, target }: Placement, paper: HTMLElement): void {
    paper.style.willChange = '';
    this.restore(target);
    this.track(target.animate([{ opacity: 0 }, { opacity: 1 }], { duration: FADE_MS, easing: 'ease-out' }));
    this.track(paper.animate([{ opacity: 1 }, { opacity: 0 }], { duration: FADE_MS, easing: 'ease-in', fill: 'forwards' }));
    this.later(Math.min(FADE_MS, DRAW_SHUFFLE_SETTLE_MS), () => paper.remove());
    this.placedCount.update(value => value + 1);
    this.announcement.set(drawn.announcement);
    this.placed.emit(drawn);
  }

  private restore(target: HTMLElement): void {
    const opacity = this.hiddenSlots.get(target);
    if (opacity === undefined) return;
    target.style.opacity = opacity;
    this.hiddenSlots.delete(target);
  }

  private paper(label: string, modifier: string): HTMLElement {
    const paper = document.createElement('span');
    paper.className = `zh-draw-shuffle__paper ${modifier}`;
    paper.setAttribute('aria-hidden', 'true');
    const text = document.createElement('span');
    text.className = 'zh-draw-shuffle__paper-label';
    text.textContent = label;
    paper.append(text);
    this.nodes.push(paper);
    return paper;
  }

  private later(ms: number, work: () => void): void {
    this.timers.push(setTimeout(work, ms));
  }

  private track(animation: Animation | undefined): void {
    if (animation) this.animations.push(animation);
  }

  /** Stops timers and animations, removes every paper and shows every slot again. */
  private cleanup(): void {
    this.timers.forEach(timer => clearTimeout(timer));
    this.timers = [];
    this.animations.forEach(animation => animation.cancel());
    this.animations = [];
    this.nodes.forEach(node => node.remove());
    this.nodes = [];
    this.poolPapers = [];
    [...this.hiddenSlots.keys()].forEach(target => this.restore(target));
    this.runningState.set(false);
  }
}
