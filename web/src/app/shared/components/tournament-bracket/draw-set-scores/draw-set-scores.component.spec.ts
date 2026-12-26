import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DrawSetScoresComponent } from './draw-set-scores.component';
import { DrawKnockoutPhaseView, DrawScoreRowView, buildDrawView } from '../draw-view.model';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { buildEightPairKnockoutDraw, buildTiebreakFinalDraw } from '../../../../core/models/tournament-draw.testing';

describe('DrawSetScoresComponent (production review round 4 S9)', () => {
  let fixture: ComponentFixture<DrawSetScoresComponent>;
  let element: HTMLElement;
  let i18n: I18nService;

  const text = (node: Element | null | undefined) => (node?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const rowsOf = (draw = buildTiebreakFinalDraw(), round = 0, match = 0): DrawScoreRowView[] =>
    (buildDrawView(draw, key => i18n.translate(key)).phases[0] as DrawKnockoutPhaseView).rounds[round].matches[match].scoreRows;

  function render(rows: DrawScoreRowView[], inputs: { compact?: boolean; label?: string } = {}): void {
    fixture = TestBed.createComponent(DrawSetScoresComponent);
    fixture.componentRef.setInput('rows', rows);
    if (inputs.compact != null) fixture.componentRef.setInput('compact', inputs.compact);
    if (inputs.label != null) fixture.componentRef.setInput('label', inputs.label);
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [DrawSetScoresComponent] }).compileComponents();
    i18n = TestBed.inject(I18nService);
  });

  it('renders one list item per set: label, games home – away, tie-break in parentheses', () => {
    render(rowsOf(), { label: 'Resultado por set' });

    const list = element.querySelector('.set-scores') as HTMLElement;
    expect(list.getAttribute('role')).toBe('list');
    expect(list.getAttribute('aria-label')).toBe('Resultado por set');
    const rows = Array.from(element.querySelectorAll('.set-scores__row'));
    expect(rows.map(row => row.getAttribute('role'))).toEqual(['listitem', 'listitem']);
    expect(rows.map(row => text(row.querySelector('.set-scores__label')))).toEqual(['Set 1', 'Set 2']);
    expect(rows.map(row => text(row.querySelector('.set-scores__games')))).toEqual(['7 – 6', '6 – 4']);
    expect(rows.map(row => text(row.querySelector('.set-scores__tiebreak')))).toEqual(['(12–10)', '']);
  });

  it('bolds the games of each set winner and speaks every set once', () => {
    render(rowsOf());

    const first = element.querySelectorAll('.set-scores__row')[0];
    expect(Array.from(first.querySelectorAll('.set-scores__game')).map(game => game.classList.contains('set-scores__game--won')))
      .toEqual([true, false]);
    expect(first.querySelector('.set-scores__visual')?.getAttribute('aria-hidden')).toBe('true');
    expect(text(first.querySelector('.set-scores__sr-only'))).toBe('Set 1: 7-6, tie-break 12-10');
  });

  it('lines the games of every row up in one column', () => {
    render(rowsOf());

    const games = Array.from(element.querySelectorAll<HTMLElement>('.set-scores__games'));
    expect(games[0].getBoundingClientRect().width).toBeGreaterThan(0);
    expect(games[0].getBoundingClientRect().left).toBe(games[1].getBoundingClientRect().left);
  });

  it('marks the live set of a match in progress and says it', () => {
    render(rowsOf(buildEightPairKnockoutDraw(), 0, 2));

    const rows = Array.from(element.querySelectorAll('.set-scores__row'));
    expect(rows[1].classList).toContain('set-scores__row--live');
    expect(text(rows[1].querySelector('.set-scores__live'))).toBe('En juego');
    expect(rows[0].querySelector('.set-scores__live')).toBeNull();
  });

  it('follows the active locale', () => {
    i18n.setLocale('en');
    render(rowsOf(buildEightPairKnockoutDraw(), 0, 1), { compact: true });

    expect(element.querySelector('.set-scores--compact')).not.toBeNull();
    expect(text(element.querySelectorAll('.set-scores__label')[2])).toBe('Super tie-break');
    expect(text(element.querySelectorAll('.set-scores__sr-only')[2])).toBe('Super tie-break: 8-10');
    i18n.setLocale('es');
  });

  it('renders nothing without sets', () => {
    render([]);

    expect(element.querySelector('.set-scores')).toBeNull();
  });
});
