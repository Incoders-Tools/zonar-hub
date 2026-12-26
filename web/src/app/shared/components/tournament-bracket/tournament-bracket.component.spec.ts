import { ComponentFixture, TestBed } from '@angular/core/testing';
import { BreakpointObserver, BreakpointState } from '@angular/cdk/layout';
import { BehaviorSubject } from 'rxjs';
import { TournamentBracketComponent } from './tournament-bracket.component';
import { DrawMatch, TournamentDraw } from '../../../core/models/tournament-draw.model';
import { I18nService } from '../../../core/i18n/i18n.service';
import {
  buildDraw,
  buildEightPairKnockoutDraw,
  buildFivePairRoundRobinDraw,
  buildGoalsKnockoutDraw,
  buildGoalsRoundRobinDraw,
  buildGroupsThenKnockoutDraw,
  buildKnockoutDraw,
  buildSixPairByeKnockoutDraw,
  buildTeamRoundRobinDraw
} from '../../../core/models/tournament-draw.testing';
import { DRAW_VIEW_MODE_STORAGE_KEY } from './draw-overview.rules';

describe('TournamentBracketComponent (draw view)', () => {
  let fixture: ComponentFixture<TournamentBracketComponent>;
  let element: HTMLElement;
  let wide$: BehaviorSubject<BreakpointState>;

  function render(
    draw: TournamentDraw | null,
    options: { wide?: boolean; interactive?: boolean; highlight?: string; showStatistics?: boolean } = {}
  ): void {
    wide$.next({ matches: options.wide ?? true, breakpoints: {} });
    fixture = TestBed.createComponent(TournamentBracketComponent);
    fixture.componentRef.setInput('draw', draw);
    if (options.showStatistics != null) fixture.componentRef.setInput('showStatistics', options.showStatistics);
    fixture.componentRef.setInput('interactive', options.interactive ?? false);
    fixture.componentRef.setInput('highlightParticipantId', options.highlight ?? null);
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  const text = (node: Element | null | undefined) => (node?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const texts = (selector: string, root: ParentNode = element) => Array.from(root.querySelectorAll(selector)).map(text);
  const card = (matchId: string) => element.querySelector(`[data-match-id="${matchId}"]`) as HTMLElement;
  const rows = (matchId: string) => Array.from(card(matchId).querySelectorAll('.match-card__row'));
  const nextButton = () => element.querySelector('.draw-ko__next') as HTMLButtonElement;
  const previousButton = () => element.querySelector('.draw-ko__prev') as HTMLButtonElement;
  const visibleRoundLabels = () => texts('.draw-ko__round-label');
  const bar = () => element.querySelector('.draw-ko__viewport') as HTMLElement;
  const roundButtons = () => Array.from(element.querySelectorAll<HTMLButtonElement>('.draw-ko__round-title button'));
  const currentRounds = () => roundButtons().filter(button => button.getAttribute('aria-current') === 'true')
    .map(button => text(button.querySelector('.draw-ko__round-label')));
  const jumps = () => Array.from(element.querySelectorAll<HTMLButtonElement>('.draw-ko__jump'));
  const modeButtons = () => Array.from(element.querySelectorAll<HTMLButtonElement>('.draw-view__mode-btn'));
  const modeButton = (mode: string) => element.querySelector(`.draw-view__mode-btn[data-mode="${mode}"]`) as HTMLButtonElement;
  const jump = (label: string) => jumps().find(button => text(button) === label) as HTMLButtonElement;
  /** Jump buttons before the first visible round label and after the last one, in bar order. */
  const jumpSides = () => {
    const titles = Array.from(element.querySelectorAll('.draw-ko__round-title'));
    const precedes = (a: Node, b: Node) => (a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0;
    return {
      before: jumps().filter(button => precedes(button, titles[0])).map(text),
      after: jumps().filter(button => precedes(titles[titles.length - 1], button)).map(text)
    };
  };

  afterEach(() => localStorage.removeItem(DRAW_VIEW_MODE_STORAGE_KEY));

  beforeEach(async () => {
    localStorage.removeItem(DRAW_VIEW_MODE_STORAGE_KEY);
    wide$ = new BehaviorSubject<BreakpointState>({ matches: true, breakpoints: {} });
    await TestBed.configureTestingModule({
      imports: [TournamentBracketComponent],
      providers: [{ provide: BreakpointObserver, useValue: { observe: () => wide$.asObservable() } }]
    }).compileComponents();
  });

  describe('knockout rendering', () => {
    it('renders the round headers as headings with translated labels', () => {
      render(buildEightPairKnockoutDraw());

      const headings = Array.from(element.querySelectorAll('.draw-ko__round-title'));
      expect(headings.map(heading => heading.tagName)).toEqual(['H3', 'H3', 'H3']);
      expect(visibleRoundLabels()).toEqual(['Cuartos de final', 'Semifinales', 'Final']);
    });

    it('labels round_of_N rounds R16 style with a spoken long name', () => {
      render(buildKnockoutDraw(16));

      expect(visibleRoundLabels()).toEqual(['R16', 'Cuartos de final', 'Semifinales']);
      expect(text(element.querySelector('.draw-ko__round-title .draw-view__sr-only'))).toBe('Ronda de 16');
    });

    it('renders one column per visible round with its matches', () => {
      render(buildEightPairKnockoutDraw());

      const columns = Array.from(element.querySelectorAll('.draw-ko__column'));
      expect(columns.map(column => column.querySelectorAll('app-draw-match-card').length)).toEqual([4, 2, 1]);
    });

    it('shows each pair as member surnames in uppercase, or the display name without members', () => {
      render(buildEightPairKnockoutDraw());

      const [home, away] = rows('KO-R1-M1');
      expect(texts('.match-card__name', home)).toEqual(['GÓMEZ', 'PÉREZ']);
      expect(texts('.match-card__name', away)).toEqual(['Club Sur']);
    });

    it('shows one row per set below the pairs, home – away (S9)', () => {
      render(buildEightPairKnockoutDraw());

      expect(texts('.set-scores__visual', card('KO-R1-M2'))).toEqual(['Set 1 4 – 6', 'Set 2 6 – 3', 'Super tie-break 8 – 10']);
      expect(card('KO-R1-M2').querySelector('.match-card__set')).toBeNull();
    });

    it('shows the winner check only on the winning side', () => {
      render(buildEightPairKnockoutDraw());

      const [m1Home, m1Away] = rows('KO-R1-M1');
      expect(m1Home.querySelector('.match-card__winner-icon')).not.toBeNull();
      expect(m1Away.querySelector('.match-card__winner-icon')).toBeNull();

      const [m2Home, m2Away] = rows('KO-R1-M2');
      expect(m2Home.querySelector('.match-card__winner-icon')).toBeNull();
      expect(m2Away.querySelector('.match-card__winner-icon')).not.toBeNull();

      expect(card('KO-R1-M3').querySelector('.match-card__winner-icon')).toBeNull();
    });

    it('states the match status in text, not by colour alone', () => {
      render(buildEightPairKnockoutDraw());

      expect(text(card('KO-R1-M3').querySelector('.match-card__status'))).toBe('En juego');
      expect(text(card('KO-R1-M4').querySelector('.match-card__status'))).toBe('W.O.');
    });

    it('renders BYE rows and keeps bye matches out of activation', () => {
      render(buildSixPairByeKnockoutDraw());

      const [, away] = rows('KO-R1-M1');
      expect(away.classList).toContain('match-card__row--bye');
      expect(text(away)).toBe('BYE');
      expect(card('KO-R1-M1').tagName).toBe('ARTICLE');
      expect(card('KO-R1-M2').tagName).toBe('BUTTON');
    });

    it('shows translated placeholders for pending slots', () => {
      render(buildEightPairKnockoutDraw());

      expect(texts('.match-card__placeholder', card('KO-R2-M2'))).toEqual(['Ganador R1 P3']);
      expect(texts('.match-card__placeholder', card('KO-R3-M1'))).toEqual(['Ganador R2 P1', 'Ganador R2 P2']);
    });

    it('shows the third-place match separately under the final column', () => {
      render(buildEightPairKnockoutDraw());

      const finalColumn = element.querySelectorAll('.draw-ko__column')[2] as HTMLElement;
      expect(finalColumn.querySelectorAll('app-draw-match-card').length).toBe(1);

      const thirdPlace = element.querySelector('.draw-ko__third-place') as HTMLElement;
      expect(text(thirdPlace.querySelector('h4'))).toBe('Tercer puesto');
      expect(texts('.match-card__placeholder', thirdPlace)).toEqual(['Perdedor R2 P1', 'Perdedor R2 P2']);
      expect(thirdPlace.style.gridColumn).toBe(finalColumn.style.gridColumn);
    });

    it('draws connectors only from matches that feed a visible next column', () => {
      render(buildEightPairKnockoutDraw());

      const columns = element.querySelectorAll('.draw-ko__column');
      expect(columns[0].querySelectorAll('.draw-ko__slot--feeds').length).toBe(4);
      expect(columns[1].querySelectorAll('.draw-ko__slot--feeds').length).toBe(2);
      expect(columns[2].querySelectorAll('.draw-ko__slot--feeds').length).toBe(0);
      expect(columns[1].querySelectorAll('.draw-ko__slot--fed').length).toBe(2);
    });

    it('marks the highlighted participant', () => {
      render(buildEightPairKnockoutDraw(), { highlight: 'p1' });

      const [home, away] = rows('KO-R1-M1');
      expect(home.classList).toContain('match-card__row--highlighted');
      expect(away.classList).not.toContain('match-card__row--highlighted');
    });
  });

  describe('paging', () => {
    it('disables both arrows when every round fits', () => {
      render(buildEightPairKnockoutDraw());

      expect(previousButton().disabled).toBeTrue();
      expect(nextButton().disabled).toBeTrue();
    });

    it('moves by three columns on wide screens and disables at the ends', () => {
      render(buildKnockoutDraw(32));

      expect(visibleRoundLabels()).toEqual(['R32', 'R16', 'Cuartos de final']);
      expect(previousButton().disabled).toBeTrue();

      nextButton().click();
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['Semifinales', 'Final']);
      expect(nextButton().disabled).toBeTrue();
      expect(previousButton().disabled).toBeFalse();

      previousButton().click();
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['R32', 'R16', 'Cuartos de final']);
    });

    it('moves by one column on narrow screens', () => {
      render(buildEightPairKnockoutDraw(), { wide: false });

      expect(visibleRoundLabels()).toEqual(['Cuartos de final']);
      nextButton().click();
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['Semifinales']);
      nextButton().click();
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['Final']);
      expect(nextButton().disabled).toBeTrue();
    });

    it('pages with the arrow keys and announces the visible rounds', () => {
      render(buildEightPairKnockoutDraw(), { wide: false });
      const region = element.querySelector('.draw-ko__viewport') as HTMLElement;

      region.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['Semifinales']);
      expect(text(element.querySelector('.draw-ko__live'))).toBe('Mostrando: Semifinales');

      region.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['Cuartos de final']);
    });

    it('labels the arrows', () => {
      render(buildKnockoutDraw(32));

      expect(previousButton().getAttribute('aria-label')).toBe('Rondas anteriores');
      expect(nextButton().getAttribute('aria-label')).toBe('Rondas siguientes');
    });
  });

  describe('header bar round selector (round 4 S2)', () => {
    it('adds no row of round buttons outside the header bar', () => {
      render(buildKnockoutDraw(32));

      expect(element.querySelector('.draw-ko__rounds')).toBeNull();
      expect(element.querySelector('.draw-ko nav')).toBeNull();
      const buttons = Array.from(element.querySelectorAll('.draw-ko button')).filter(button => !button.closest('app-draw-match-card'));
      expect(buttons.every(button => button.closest('.draw-ko__head') || button.classList.contains('draw-ko__nav'))).toBeTrue();
    });

    it('makes the visible round labels of the bar buttons marked as current', () => {
      render(buildKnockoutDraw(32));

      expect(bar().getAttribute('role')).toBe('group');
      expect(bar().getAttribute('aria-label')).toBe('Rondas del cuadro');
      expect(roundButtons().every(button => button.type === 'button')).toBeTrue();
      expect(currentRounds()).toEqual(['R32', 'R16', 'Cuartos de final']);
      expect(text(roundButtons()[0].querySelector('.draw-view__sr-only'))).toBe('Ronda de 32');
      expect(roundButtons().map(button => button.closest('h3')?.id ?? null)).toEqual(
        Array.from(element.querySelectorAll('.draw-ko__column')).map(column => column.getAttribute('aria-labelledby')));
    });

    it('offers the hidden rounds as compact jump buttons at the end of the bar where they lie', () => {
      render(buildKnockoutDraw(32));

      expect(jumpSides()).toEqual({ before: [], after: ['Semis', 'Final'] });
      expect(jump('Semis').getAttribute('aria-label')).toBe('Ver Semifinales');
      expect(jump('Semis').title).toBe('Semifinales');
      expect(jump('Semis').hasAttribute('aria-current')).toBeFalse();

      nextButton().click();
      fixture.detectChanges();
      expect(jumpSides()).toEqual({ before: ['R32', 'R16', 'Cuartos'], after: [] });
      expect(jump('R32').getAttribute('aria-label')).toBe('Ver Ronda de 32');
    });

    it('brings a hidden round into view from its jump button, announces it and focuses its label', async () => {
      render(buildKnockoutDraw(32));

      jump('Final').click();
      fixture.detectChanges();
      await fixture.whenStable();

      expect(visibleRoundLabels()).toEqual(['Cuartos de final', 'Semifinales', 'Final']);
      expect(currentRounds()).toEqual(['Cuartos de final', 'Semifinales', 'Final']);
      expect(nextButton().disabled).toBeTrue();
      expect(previousButton().disabled).toBeFalse();
      expect(text(element.querySelector('.draw-ko__live'))).toBe('Mostrando: Cuartos de final, Semifinales, Final');
      expect(document.activeElement).toBe(roundButtons()[2]);

      previousButton().click();
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['R32', 'R16', 'Cuartos de final']);
    });

    it('keeps the view when a visible round label is activated', () => {
      render(buildKnockoutDraw(32));

      roundButtons()[1].click();
      fixture.detectChanges();

      expect(visibleRoundLabels()).toEqual(['R32', 'R16', 'Cuartos de final']);
      expect(text(element.querySelector('.draw-ko__live'))).toBe('');
    });

    it('offers only the nearest hidden round on each side on narrow screens, reaching every round', () => {
      render(buildEightPairKnockoutDraw(), { wide: false });

      expect(currentRounds()).toEqual(['Cuartos de final']);
      expect(jumpSides()).toEqual({ before: [], after: ['Semis'] });

      jump('Semis').click();
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['Semifinales']);
      expect(jumpSides()).toEqual({ before: ['Cuartos'], after: ['Final'] });

      jump('Final').click();
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['Final']);
      expect(currentRounds()).toEqual(['Final']);

      previousButton().click();
      fixture.detectChanges();
      expect(visibleRoundLabels()).toEqual(['Semifinales']);
    });

    it('keeps plain round headings without buttons when every round fits', () => {
      render(buildEightPairKnockoutDraw());

      expect(roundButtons()).toEqual([]);
      expect(jumps()).toEqual([]);
      expect(visibleRoundLabels()).toEqual(['Cuartos de final', 'Semifinales', 'Final']);
    });

    it('follows the locale in the jump buttons', () => {
      render(buildKnockoutDraw(32));
      TestBed.inject(I18nService).setLocale('en');
      fixture.detectChanges();

      expect(jumps().map(text)).toEqual(['Semis', 'Final']);
      expect(jump('Semis').getAttribute('aria-label')).toBe('Show Semifinals');
    });
  });

  describe('list / bracket toggle', () => {
    it('starts in bracket mode and switches to stacked round lists', () => {
      render(buildEightPairKnockoutDraw());
      const toggle = element.querySelector('.draw-view__mode-toggle') as HTMLElement;
      const [bracketButton, listButton] = Array.from(toggle.querySelectorAll('button'));

      expect(toggle.getAttribute('role')).toBe('group');
      expect(toggle.getAttribute('aria-label')).toBe('Modo de vista del cuadro');
      expect(bracketButton.getAttribute('aria-pressed')).toBe('true');

      listButton.click();
      fixture.detectChanges();

      expect(listButton.getAttribute('aria-pressed')).toBe('true');
      expect(element.querySelector('.draw-ko__column')).toBeNull();
      expect(texts('.draw-list__round > h3')).toEqual(['Cuartos de final', 'Semifinales', 'Final', 'Tercer puesto']);
      expect(element.querySelectorAll('.draw-list app-draw-match-card').length).toBe(8);
    });

    it('offers no list mode when the draw has no knockout phase, only the bracket and the overview', () => {
      render(buildFivePairRoundRobinDraw());

      expect(modeButtons().map(button => button.getAttribute('data-mode'))).toEqual(['bracket', 'overview']);
    });
  });

  describe('overview mode (S1)', () => {
    const nextFrame = () => new Promise<void>(resolve => requestAnimationFrame(() => setTimeout(resolve)));

    async function settle(): Promise<void> {
      fixture.detectChanges();
      await nextFrame();
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    }

    function renderAttached(draw: TournamentDraw, options: { interactive?: boolean } = {}): void {
      render(draw, options);
      document.body.appendChild(element);
    }

    afterEach(() => element?.remove());

    it('offers Cuadro, Lista and Completo, and shows every round side by side with compact cards and connectors', () => {
      render(buildKnockoutDraw(32), { wide: true });
      expect(texts('.draw-view__mode-btn > span')).toEqual(['Cuadro', 'Lista', 'Completo']);

      modeButton('overview').click();
      fixture.detectChanges();

      expect(modeButton('overview').getAttribute('aria-pressed')).toBe('true');
      expect(element.querySelector('.draw-ko__viewport')).toBeNull();
      expect(element.querySelector('.draw-ko__next')).toBeNull();
      expect(texts('.draw-overview-ko__round-title .draw-ko__round-label')).toEqual(['R32', 'R16', 'Cuartos de final', 'Semifinales', 'Final']);
      expect(element.querySelectorAll('.draw-overview app-draw-match-card').length).toBe(31);
      expect(element.querySelectorAll('.match-card--compact').length).toBe(31);
      expect(element.querySelectorAll('.draw-ko__connector-in').length).toBe(15);
      expect(element.querySelector('.draw-overview .draw-ko__column:last-of-type .draw-ko__slot--feeds')).toBeNull();
      expect(element.querySelector('app-draw-overview-stage')).not.toBeNull();
    });

    it('links each overview column to its round heading and keeps seeds, scores and name tooltips', () => {
      render(buildEightPairKnockoutDraw());
      modeButton('overview').click();
      fixture.detectChanges();

      const column = element.querySelector('.draw-overview .draw-ko__column') as HTMLElement;
      expect(element.querySelector(`#${column.getAttribute('aria-labelledby')}`)?.classList).toContain('draw-overview-ko__round-title');
      const first = rows('KO-R1-M1');
      expect(texts('.set-scores__visual', card('KO-R1-M1'))).toEqual(['Set 1 6 – 4', 'Set 2 6 – 3']);
      expect(text(first[0].querySelector('.match-card__seed'))).toBe('1');
      expect(first[0].querySelector('.match-card__names')?.getAttribute('title')).toBe('Gómez / Pérez');
      expect(card('KO-R1-M1').querySelector('.match-card__meta')).toBeNull();
      expect(text(element.querySelector('.draw-overview .draw-ko__third-place-title'))).toBe('Tercer puesto');
    });

    it('remembers the chosen mode in this browser for the next draw view', () => {
      render(buildEightPairKnockoutDraw());
      modeButton('overview').click();
      fixture.detectChanges();
      expect(localStorage.getItem(DRAW_VIEW_MODE_STORAGE_KEY)).toBe('overview');

      render(buildEightPairKnockoutDraw());
      expect(modeButton('overview').getAttribute('aria-pressed')).toBe('true');

      modeButton('list').click();
      fixture.detectChanges();
      render(buildEightPairKnockoutDraw());
      expect(modeButton('list').getAttribute('aria-pressed')).toBe('true');
    });

    it('shows a remembered list as the bracket for a draw without knockout, and an unknown stored value as the bracket', () => {
      localStorage.setItem(DRAW_VIEW_MODE_STORAGE_KEY, 'list');
      render(buildFivePairRoundRobinDraw());
      expect(modeButton('bracket').getAttribute('aria-pressed')).toBe('true');

      localStorage.setItem(DRAW_VIEW_MODE_STORAGE_KEY, 'mosaic');
      render(buildEightPairKnockoutDraw());
      expect(modeButton('bracket').getAttribute('aria-pressed')).toBe('true');
    });

    it('lets the host show a mode without replacing the remembered one', () => {
      localStorage.setItem(DRAW_VIEW_MODE_STORAGE_KEY, 'overview');
      render(buildEightPairKnockoutDraw());

      fixture.componentInstance.showMode('list');
      fixture.detectChanges();
      expect(modeButton('list').getAttribute('aria-pressed')).toBe('true');
      expect(localStorage.getItem(DRAW_VIEW_MODE_STORAGE_KEY)).toBe('overview');

      fixture.componentInstance.restoreMode();
      fixture.detectChanges();
      expect(modeButton('overview').getAttribute('aria-pressed')).toBe('true');
    });

    it('shows the group stage and the round robin in the overview too', () => {
      render(buildGroupsThenKnockoutDraw());
      modeButton('overview').click();
      fixture.detectChanges();

      expect(element.querySelectorAll('app-draw-overview-stage').length).toBe(2);
      expect(element.querySelector('.draw-groups--overview')).not.toBeNull();
      expect(element.querySelectorAll('.draw-groups--overview app-draw-standings-table').length).toBe(2);
      expect(element.querySelector('.draw-groups--overview .match-card--compact')).not.toBeNull();

      render(buildFivePairRoundRobinDraw());
      expect(element.querySelector('.draw-rr--overview app-draw-standings-table')).not.toBeNull();
      expect(element.querySelector('.draw-rr--overview .draw-matchday__resting')).not.toBeNull();
    });

    it('gives the standings the width they need instead of a squeezed scroll box (round 4 S2)', () => {
      for (const draw of [buildFivePairRoundRobinDraw(), buildGroupsThenKnockoutDraw()]) {
        render(draw);
        modeButton('overview').click();
        fixture.detectChanges();

        const tables = Array.from(element.querySelectorAll<HTMLElement>('.draw-overview .standings'));
        expect(tables.length).toBeGreaterThan(0);
        for (const table of tables) {
          expect(table.classList).not.toContain('standings--scroll');
          expect(table.scrollWidth).toBeLessThanOrEqual(table.clientWidth);
        }
      }
    });

    it('keeps the result entry affordance in the overview when interactive', () => {
      render(buildEightPairKnockoutDraw(), { interactive: true });
      modeButton('overview').click();
      fixture.detectChanges();
      const selected: DrawMatch[] = [];
      fixture.componentInstance.matchSelected.subscribe(match => selected.push(match));

      expect(card('KO-R2-M1').getAttribute('data-entry')).toBe('enter');
      card('KO-R2-M1').click();

      expect(selected.map(match => match.id)).toEqual(['KO-R2-M1']);
    });

    it('zooms in and out in steps, by buttons and keys, and fits again', async () => {
      renderAttached(buildEightPairKnockoutDraw());
      modeButton('overview').click();
      await settle();

      const zoomLevel = () => text(element.querySelector('[data-zoom-level]'));
      const tool = (action: string) => element.querySelector(`[data-action="${action}"]`) as HTMLButtonElement;
      const scale = () => Number(element.querySelector('.overview-stage')?.getAttribute('data-scale'));
      const fitScale = scale();
      expect(zoomLevel()).toBe('100%');
      expect(tool('zoom-fit').disabled).toBeTrue();

      tool('zoom-in').click();
      await settle();
      expect(zoomLevel()).toBe('125%');
      expect(scale()).toBeCloseTo(Math.max(0.3, fitScale) * 1.25, 2);

      card('KO-R1-M1').dispatchEvent(new KeyboardEvent('keydown', { key: '-', bubbles: true }));
      card('KO-R1-M1').dispatchEvent(new KeyboardEvent('keydown', { key: '-', bubbles: true }));
      fixture.detectChanges();
      expect(zoomLevel()).toBe('75%');

      tool('zoom-fit').click();
      fixture.detectChanges();
      expect(zoomLevel()).toBe('100%');
      expect(tool('zoom-out').getAttribute('aria-label')).toBe('Alejar');
    });

    it('falls back to an in-page overlay when the Fullscreen API is refused, and leaves it with Escape', async () => {
      spyOn(HTMLElement.prototype, 'requestFullscreen').and.rejectWith(new TypeError('denied'));
      renderAttached(buildEightPairKnockoutDraw());
      modeButton('overview').click();
      await settle();

      const toggle = () => element.querySelector('[data-action="fullscreen"]') as HTMLButtonElement;
      const root = () => element.querySelector('.draw-view') as HTMLElement;
      expect(text(toggle().querySelector('span'))).toBe('Pantalla completa');

      toggle().click();
      await settle();

      expect(root().getAttribute('data-fullscreen')).toBe('overlay');
      expect(root().classList).toContain('draw-view--overlay');
      expect(getComputedStyle(root()).position).toBe('fixed');
      expect(toggle().getAttribute('aria-pressed')).toBe('true');
      expect(text(toggle().querySelector('span'))).toBe('Salir de pantalla completa');
      expect(document.activeElement).toBe(toggle());

      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await settle();

      expect(root().hasAttribute('data-fullscreen')).toBeFalse();
      expect(root().classList).not.toContain('draw-view--overlay');
      expect(document.activeElement).toBe(toggle());
    });

    it('uses the Fullscreen API when granted and leaves fullscreen when the mode changes', async () => {
      const request = spyOn(HTMLElement.prototype, 'requestFullscreen').and.resolveTo();
      const exit = spyOn(document, 'exitFullscreen').and.resolveTo();
      spyOnProperty(document, 'fullscreenEnabled').and.returnValue(true);
      const fullscreenElement = spyOnProperty(document, 'fullscreenElement').and.returnValue(null);
      renderAttached(buildEightPairKnockoutDraw());
      modeButton('overview').click();
      await settle();

      (element.querySelector('[data-action="fullscreen"]') as HTMLButtonElement).click();
      await settle();
      const root = element.querySelector('.draw-view') as HTMLElement;
      expect(request).toHaveBeenCalled();
      expect(root.getAttribute('data-fullscreen')).toBe('native');

      fullscreenElement.and.returnValue(root);
      modeButton('bracket').click();
      await settle();

      expect(exit).toHaveBeenCalled();
      expect(root.hasAttribute('data-fullscreen')).toBeFalse();
      expect(element.querySelector('[data-action="fullscreen"]')).toBeNull();
    });

    it('closes native fullscreen when the browser leaves it (Escape)', async () => {
      spyOn(HTMLElement.prototype, 'requestFullscreen').and.resolveTo();
      spyOnProperty(document, 'fullscreenEnabled').and.returnValue(true);
      spyOnProperty(document, 'fullscreenElement').and.returnValue(null);
      renderAttached(buildEightPairKnockoutDraw());
      modeButton('overview').click();
      await settle();
      (element.querySelector('[data-action="fullscreen"]') as HTMLButtonElement).click();
      await settle();

      document.dispatchEvent(new Event('fullscreenchange'));
      await settle();

      expect((element.querySelector('.draw-view') as HTMLElement).hasAttribute('data-fullscreen')).toBeFalse();
    });
  });

  describe('group stage', () => {
    it('renders one card per group with standings in the given order', () => {
      render(buildGroupsThenKnockoutDraw());

      expect(texts('.draw-group > h3')).toEqual(['Grupo A', 'Grupo B']);
      const groupA = element.querySelectorAll('.draw-group')[0];
      const standingRows = Array.from(groupA.querySelectorAll('tbody tr'));
      expect(standingRows.map(row => text(row.querySelector('.standings__pair')))).toEqual([
        'Castro / Rojas', 'Gómez / Pérez', 'Medina / Silva', 'Torres / Molina'
      ]);
      expect(Array.from(standingRows[0].querySelectorAll('td, th')).map(text)).toEqual(
        ['1', 'Castro / Rojas', '3', '3', '0', '6', '1', '+5', '40', '22', '+18']);
    });

    it('lists each group matches by matchday', () => {
      render(buildGroupsThenKnockoutDraw());

      const groupA = element.querySelectorAll('.draw-group')[0];
      const matchdays = Array.from(groupA.querySelectorAll('.draw-matchday'));
      expect(matchdays.map(day => text(day.querySelector('h4')))).toEqual(['Fecha 1', 'Fecha 2', 'Fecha 3']);
      expect(matchdays.map(day => day.querySelectorAll('app-draw-match-card').length)).toEqual([2, 2, 2]);
    });

    it('renders the knockout after the groups with group-position placeholders', () => {
      render(buildGroupsThenKnockoutDraw());

      const sections = Array.from(element.querySelectorAll('.draw-view__phase'));
      expect(sections.map(section => text(section.querySelector('h2')))).toEqual(['Fase de grupos', 'Eliminatorias']);
      expect(texts('.match-card__name', card('KO-R1-M1'))).toEqual(['CASTRO', 'ROJAS']);
      expect(texts('.match-card__placeholder', card('KO-R1-M1'))).toEqual(['2º del Grupo B']);
      expect(texts('.match-card__placeholder', card('KO-R1-M2'))).toEqual(['1º del Grupo B']);
    });
  });

  describe('round robin', () => {
    it('renders the standings table and the matchday list with resting pairs', () => {
      render(buildFivePairRoundRobinDraw());

      expect(texts('.draw-rr tbody .standings__pair')).toEqual([
        'Fernández / Ruiz', 'Sosa / Díaz', 'Gómez / Pérez', 'Torres / Molina', 'Castro / Rojas'
      ]);
      const matchdays = Array.from(element.querySelectorAll('.draw-rr .draw-matchday'));
      expect(matchdays.map(day => text(day.querySelector('h4')))).toEqual(['Fecha 1', 'Fecha 2', 'Fecha 3', 'Fecha 4', 'Fecha 5']);
      expect(matchdays.map(day => day.querySelectorAll('app-draw-match-card').length)).toEqual([2, 2, 2, 2, 2]);
      expect(text(matchdays[0].querySelector('.draw-matchday__resting'))).toBe('Descansa: Gómez / Pérez');
    });
  });

  describe('teams and layout (production review round 4 S1, S2)', () => {
    it('shows team names on every card and in the standings, never the members', () => {
      render(buildTeamRoundRobinDraw());

      expect(texts('.match-card__name', card('RR-R1-M1'))).toEqual(['Los Halcones', 'Deportivo Esquina']);
      expect(texts('.draw-rr tbody .standings__pair')).toEqual(['Los Halcones', 'Real Potrero', 'Atlético Barrio', 'Deportivo Esquina']);
      expect(text(element)).not.toMatch(/demo/i);
      expect(element.querySelector('.match-card__set, .set-scores')).toBeNull();
      expect(texts('.match-card__goals', card('RR-R1-M1'))).toEqual(['3', '1']);
    });

    it('names the standings participant column Equipo, Pareja or Jugador after the format', () => {
      render(buildTeamRoundRobinDraw());
      expect(text(element.querySelector('.draw-rr thead th:nth-child(2)'))).toBe('Equipo');

      render(buildFivePairRoundRobinDraw());
      expect(text(element.querySelector('.draw-rr thead th:nth-child(2)'))).toBe('Pareja');

      render({ ...buildFivePairRoundRobinDraw(), participationFormat: 'individual' });
      expect(text(element.querySelector('.draw-rr thead th:nth-child(2)'))).toBe('Jugador');
    });

    it('flows the matchdays in columns that fill the width, one column on a phone', () => {
      render(buildFivePairRoundRobinDraw());
      const matchdays = element.querySelector('.draw-rr .draw-matchdays') as HTMLElement;
      const tracks = () => getComputedStyle(matchdays).gridTemplateColumns.split(' ').filter(Boolean);

      // Widths stay inside the test window, so the page never overflows.
      element.style.display = 'block';
      element.style.width = '720px';
      expect(getComputedStyle(matchdays).display).toBe('grid');
      expect(tracks().length).toBe(2);
      expect(Array.from(matchdays.children).every(child => child.classList.contains('draw-matchday'))).toBeTrue();
      expect(parseFloat(tracks()[0])).toBeGreaterThanOrEqual(260);

      element.style.width = '360px';
      expect(tracks().length).toBe(1);
    });

    it('flows the group matchdays in columns inside each group', () => {
      render(buildGroupsThenKnockoutDraw());
      element.style.display = 'block';
      element.style.width = '760px';

      const matchdays = element.querySelector('.draw-group .draw-matchdays') as HTMLElement;
      expect(getComputedStyle(matchdays).display).toBe('grid');
      expect(getComputedStyle(matchdays).gridTemplateColumns.split(' ').length).toBeGreaterThan(1);
    });

    it('lays the knockout list rounds out in a multi-column card grid', () => {
      render(buildKnockoutDraw(16));
      modeButton('list').click();
      fixture.detectChanges();
      element.style.display = 'block';
      element.style.width = '720px';

      const cards = element.querySelector('.draw-list__cards') as HTMLElement;
      const tracks = getComputedStyle(cards).gridTemplateColumns.split(' ');
      expect(tracks.length).toBe(2);
      expect(parseFloat(tracks[0])).toBeGreaterThanOrEqual(260);
    });
  });

  describe('goals draws (standings statistics S3)', () => {
    it('shows the goals standings columns and goal scores in the round robin', () => {
      render(buildGoalsRoundRobinDraw());

      expect(texts('.draw-rr thead th')).toEqual(['#', 'Equipo', 'PJ', 'PG', 'PE', 'PP', 'GF', 'GC', 'DG', 'Pts']);
      expect(Array.from(element.querySelectorAll('.draw-rr tbody tr')[1].children).map(text)).toEqual(
        ['2', 'Atlético Sur', '1', '0', '1', '0', '1', '1', '0', '1']);
      expect(texts('.match-card__goals', card('RR-R1-M1'))).toEqual(['2', '1']);
      expect(text(card('RR-R1-M2').querySelector('.match-card__draw'))).toBe('Empate');
    });

    it('shows a shoot-out in the list mode of a goals knockout', () => {
      render(buildGoalsKnockoutDraw());
      modeButton('list').click();
      fixture.detectChanges();

      expect(text(card('KO-R1-M1').querySelector('.match-card__penalty-note'))).toBe('(4–3 pen.)');
    });
  });

  describe('tournament statistics (standings statistics S2)', () => {
    it('is not shown unless the host asks for it', () => {
      render(buildGoalsKnockoutDraw());

      expect(element.querySelector('app-draw-statistics-table')).toBeNull();
    });

    it('is shown below every phase when the host asks for it, in the list mode too', () => {
      render(buildGoalsKnockoutDraw(), { showStatistics: true });
      modeButton('list').click();
      fixture.detectChanges();

      const statistics = element.querySelector('app-draw-statistics-table') as HTMLElement;
      const lastPhase = Array.from(element.querySelectorAll('.draw-view__phase')).pop() as HTMLElement;
      expect(lastPhase.compareDocumentPosition(statistics) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
      expect(text(statistics.querySelector('h2'))).toBe('Estadísticas del torneo');
      expect(texts('tbody .standings__pair', statistics)).toEqual(['Deportivo Este', 'Club Norte', 'Unión Oeste', 'Atlético Sur']);
    });

    it('is not shown for an empty draw', () => {
      render(buildDraw(), { showStatistics: true });

      expect(element.querySelector('app-draw-statistics-table')).toBeNull();
    });
  });

  describe('match activation', () => {
    it('opens the detail panel with status, round, court, score and duration when not interactive', () => {
      render(buildEightPairKnockoutDraw());
      const selected: DrawMatch[] = [];
      fixture.componentInstance.matchSelected.subscribe(match => selected.push(match));

      card('KO-R1-M1').click();
      fixture.detectChanges();

      const dialog = element.querySelector('[role="dialog"]') as HTMLElement;
      expect(dialog).not.toBeNull();
      expect(dialog.getAttribute('aria-modal')).toBe('true');
      expect(text(dialog.querySelector('.match-detail__status'))).toBe('Finalizado');
      expect(text(dialog.querySelector('.match-detail__round'))).toBe('Cuartos de final');
      expect(text(dialog.querySelector('.match-detail__court'))).toBe('Cancha 1');
      expect(text(dialog.querySelector('.match-detail__duration'))).toBe('1 h 25 min');
      expect(texts('.set-scores__visual', dialog)).toEqual(['Set 1 6 – 4', 'Set 2 6 – 3']);
      expect(selected).toEqual([]);
    });

    it('closes the detail panel and returns focus to the card', () => {
      render(buildEightPairKnockoutDraw());
      const trigger = card('KO-R1-M1');
      trigger.focus();
      trigger.click();
      fixture.detectChanges();

      (element.querySelector('.match-detail__close') as HTMLButtonElement).click();
      fixture.detectChanges();

      expect(element.querySelector('[role="dialog"]')).toBeNull();
      expect(document.activeElement).toBe(trigger);
    });

    it('emits matchSelected instead of opening the panel when interactive', () => {
      render(buildEightPairKnockoutDraw(), { interactive: true });
      const selected: DrawMatch[] = [];
      fixture.componentInstance.matchSelected.subscribe(match => selected.push(match));

      card('KO-R1-M3').click();
      fixture.detectChanges();

      expect(selected.map(match => match.id)).toEqual(['KO-R1-M3']);
      expect(element.querySelector('[role="dialog"]')).toBeNull();
    });

    it('marks every card with its result entry state when interactive (S2)', () => {
      render(buildEightPairKnockoutDraw(), { interactive: true });

      expect(card('KO-R1-M1').getAttribute('data-entry')).toBe('edit');
      expect(card('KO-R2-M1').getAttribute('data-entry')).toBe('enter');
      expect(card('KO-R2-M2').getAttribute('data-entry')).toBe('waiting');
      expect(element.querySelectorAll('.match-card--awaiting-result').length).toBe(1);
    });

    it('keeps the read-only cards free of result entry hints', () => {
      render(buildEightPairKnockoutDraw());

      expect(element.querySelector('[data-entry]')).toBeNull();
      expect(element.querySelector('.match-card__entry')).toBeNull();
    });
  });

  describe('accessibility', () => {
    it('labels match cards with the round, both pairs, status, score and winner', () => {
      render(buildEightPairKnockoutDraw());

      expect(card('KO-R1-M1').getAttribute('aria-label')).toBe(
        'Cuartos de final, partido 1: Gómez / Pérez contra Club Sur. Finalizado. Resultado 6-4, 6-3. Ganador: Gómez / Pérez');
      expect(card('KO-R2-M2').getAttribute('aria-label')).toBe(
        'Semifinales, partido 2: Ganador R1 P3 contra Sosa / Díaz. Programado');
    });

    it('links each round column to its heading', () => {
      render(buildEightPairKnockoutDraw());

      const column = element.querySelector('.draw-ko__column') as HTMLElement;
      const heading = element.querySelector(`#${column.getAttribute('aria-labelledby')}`);
      expect(heading?.classList).toContain('draw-ko__round-title');
    });
  });

  describe('empty and partial data', () => {
    it('shows the empty state without a draw', () => {
      render(null);

      expect(text(element.querySelector('.draw-view__empty'))).toContain('El cuadro todavía no tiene partidos.');
    });

    it('shows the empty state for a draw without phases', () => {
      render(buildDraw());

      expect(element.querySelector('.draw-view__empty')).not.toBeNull();
      expect(element.querySelector('.draw-ko')).toBeNull();
    });

    it('renders a draw with missing optional collections and non-camelCase enums', () => {
      const raw = buildEightPairKnockoutDraw() as unknown as Record<string, unknown>;
      const phases = raw['phases'] as Array<Record<string, unknown>>;
      phases[0]['kind'] = 'Knockout';
      const firstRound = (phases[0]['rounds'] as Array<Record<string, unknown>>)[0];
      const firstMatch = (firstRound['matches'] as Array<Record<string, unknown>>)[2];
      (firstMatch['result'] as Record<string, unknown>)['status'] = 'in_progress';
      delete firstRound['restingParticipantIds'];

      render(raw as unknown as TournamentDraw);

      expect(text(card('KO-R1-M3').querySelector('.match-card__status'))).toBe('En juego');
    });
  });
});
