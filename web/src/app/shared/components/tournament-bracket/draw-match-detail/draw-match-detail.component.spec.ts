import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DrawMatchDetailComponent } from './draw-match-detail.component';
import { DrawKnockoutPhaseView, DrawMatchView, DrawRoundRobinPhaseView, buildDrawView } from '../draw-view.model';
import { I18nService } from '../../../../core/i18n/i18n.service';
import {
  buildEightPairKnockoutDraw,
  buildGoalsKnockoutDraw,
  buildGoalsRoundRobinDraw,
  buildTeamRoundRobinDraw,
  buildTiebreakFinalDraw
} from '../../../../core/models/tournament-draw.testing';

describe('DrawMatchDetailComponent', () => {
  let fixture: ComponentFixture<DrawMatchDetailComponent>;
  let element: HTMLElement;
  let i18n: I18nService;
  let closedCount: number;

  const text = (node: Element | null) => (node?.textContent ?? '').replace(/\s+/g, ' ').trim();

  function match(roundIndex: number, matchIndex: number): DrawMatchView {
    const phase = buildDrawView(buildEightPairKnockoutDraw(), key => i18n.translate(key)).phases[0] as DrawKnockoutPhaseView;
    return phase.rounds[roundIndex].matches[matchIndex];
  }

  function render(view: DrawMatchView): void {
    fixture = TestBed.createComponent(DrawMatchDetailComponent);
    fixture.componentRef.setInput('match', view);
    closedCount = 0;
    fixture.componentInstance.closed.subscribe(() => closedCount++);
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [DrawMatchDetailComponent] }).compileComponents();
    i18n = TestBed.inject(I18nService);
  });

  it('is a modal dialog labelled by its title', () => {
    render(match(0, 0));

    const dialog = element.querySelector('[role="dialog"]') as HTMLElement;
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(text(element.querySelector(`#${dialog.getAttribute('aria-labelledby')}`))).toBe('Detalle del partido');
  });

  it('shows both pairs with the winner marked in text, then one row per set (S9)', () => {
    render(match(0, 1));

    const sides = Array.from(element.querySelectorAll('.match-detail__side'));
    expect(sides.length).toBe(2);
    expect(sides[1].classList).toContain('match-detail__side--winner');
    expect(text(sides[1].querySelector('.match-detail__sr-only'))).toBe('Ganador');
    expect(Array.from(element.querySelectorAll('.set-scores__visual')).map(text))
      .toEqual(['Set 1 4 – 6', 'Set 2 6 – 3', 'Super tie-break 8 – 10']);
    expect(element.querySelector('.match-detail__score')).toBeNull();
    expect(text(element.querySelector('.match-detail__duration'))).toBe('1 h 50 min');
  });

  it('shows the tie-break of a 7-6 set in parentheses on its row, never as a superscript (S9)', () => {
    render((buildDrawView(buildTiebreakFinalDraw(), key => i18n.translate(key)).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[0]);

    expect(Array.from(element.querySelectorAll('.set-scores__visual')).map(text)).toEqual(['Set 1 7 – 6 (12–10)', 'Set 2 6 – 4']);
    expect(Array.from(element.querySelectorAll('.set-scores__sr-only')).map(text)).toEqual(['Set 1: 7-6, tie-break 12-10', 'Set 2: 6-4']);
    expect(element.querySelector('sup')).toBeNull();
  });

  it('names teams by their team name, never their members (S1)', () => {
    render((buildDrawView(buildTeamRoundRobinDraw(), key => i18n.translate(key)).phases[0] as DrawRoundRobinPhaseView).matchdays[0].matches[0]);

    expect(text(element)).toContain('Los Halcones');
    expect(text(element)).not.toMatch(/demo/i);
    expect(element.querySelector('.set-scores')).toBeNull();
  });

  it('shows pending data as translated placeholders and no duration without both timestamps', () => {
    render(match(2, 0));

    expect(text(element.querySelector('.match-detail__status'))).toBe('Programado');
    expect(text(element.querySelector('.match-detail__court'))).toBe('A confirmar');
    expect(text(element.querySelector('.match-detail__schedule'))).toBe('A confirmar');
    expect(element.querySelector('.match-detail__duration')).toBeNull();
    expect(text(element.querySelector('.match-detail__pairs'))).toBe('Ganador R2 P1 — Ganador R2 P2');
    expect(text(element.querySelector('.match-detail__empty'))).toBe('Todavía no hay resultado.');
  });

  it('shows the scheduled date and local time', () => {
    const view = match(1, 0);
    render(view);

    const scheduled = new Date(view.scheduledAt as string);
    const time = `${String(scheduled.getHours()).padStart(2, '0')}:${String(scheduled.getMinutes()).padStart(2, '0')}`;
    expect(text(element.querySelector('.match-detail__schedule'))).toContain(time);
    expect(text(element.querySelector('.match-detail__court'))).toBe('Central');
  });

  it('shows the planned day, time and court of a scheduled match (match scheduling S5)', () => {
    const schedule = { date: '2026-12-26', start: '18:30', courtName: 'Cancha 2' };
    render({ ...match(2, 0), schedule });

    expect(text(element.querySelector('.match-detail__schedule'))).toBe('Sábado, 26 de diciembre · 18:30');
    expect(text(element.querySelector('.match-detail__court'))).toBe('Cancha 2');

    // The court a result was recorded on wins over the planned one.
    render({ ...match(1, 0), schedule });
    expect(text(element.querySelector('.match-detail__court'))).toBe('Central');
    expect(text(element.querySelector('.match-detail__schedule'))).toBe('Sábado, 26 de diciembre · 18:30');
  });

  it('emits closed from the close button, Escape and the backdrop, but not from inside the panel', () => {
    render(match(0, 0));

    (element.querySelector('.match-detail__close') as HTMLButtonElement).click();
    element.querySelector('.match-detail')?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    (element.querySelector('.match-detail-overlay') as HTMLElement).click();
    (element.querySelector('.match-detail__facts') as HTMLElement).click();

    expect(closedCount).toBe(3);
  });

  it('follows the active locale', () => {
    i18n.setLocale('en');
    render(match(0, 0));

    expect(text(element.querySelector('.match-detail__title'))).toBe('Match details');
    expect(text(element.querySelector('.match-detail__duration'))).toBe('1 h 25 min');
    i18n.setLocale('es');
  });

  describe('goals scores (standings statistics S3)', () => {
    const translate = (key: string) => i18n.translate(key);
    const headers = () => Array.from(element.querySelectorAll('.match-detail__score thead th')).map(text);
    /** Cell texts without the decorative check icon (its ligature name is text). */
    const cells = () => Array.from(element.querySelectorAll('.match-detail__score tbody tr')).map(tr => Array.from(tr.children).map(cell => {
      const copy = cell.cloneNode(true) as Element;
      copy.querySelectorAll('mat-icon').forEach(icon => icon.remove());
      return text(copy);
    }));

    it('shows the goals of each team and the winner, without set columns', () => {
      render((buildDrawView(buildGoalsRoundRobinDraw(), translate).phases[0] as DrawRoundRobinPhaseView).matchdays[0].matches[0]);

      expect(headers()).toEqual(['Equipo', 'Goles']);
      expect(cells()).toEqual([['Club Norte Ganador', '2'], ['Unión Oeste', '1']]);
      expect(element.querySelector('.match-detail__draw')).toBeNull();
    });

    it('states a draw in text and marks no winner', () => {
      render((buildDrawView(buildGoalsRoundRobinDraw(), translate).phases[0] as DrawRoundRobinPhaseView).matchdays[0].matches[1]);

      expect(cells()).toEqual([['Atlético Sur', '1'], ['Deportivo Este', '1']]);
      expect(element.querySelector('.match-detail__row--winner')).toBeNull();
      expect(text(element.querySelector('.match-detail__draw'))).toBe('Empate');
    });

    it('adds the penalties column when a shoot-out decided the match', () => {
      render((buildDrawView(buildGoalsKnockoutDraw(), translate).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[0]);

      expect(headers()).toEqual(['Equipo', 'Goles', 'Penales']);
      expect(cells()).toEqual([['Club Norte Ganador', '2', '4'], ['Unión Oeste', '2', '3']]);
    });
  });
});
