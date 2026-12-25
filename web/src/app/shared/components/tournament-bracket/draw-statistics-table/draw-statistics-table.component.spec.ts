import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DrawStatisticsTableComponent } from './draw-statistics-table.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TournamentDraw } from '../../../../core/models/tournament-draw.model';
import {
  buildFivePairRoundRobinDraw,
  buildGoalsKnockoutDraw,
  buildKnockoutDraw
} from '../../../../core/models/tournament-draw.testing';

describe('DrawStatisticsTableComponent (standings statistics S1, S2)', () => {
  let fixture: ComponentFixture<DrawStatisticsTableComponent>;
  let element: HTMLElement;

  const text = (node: Element | null) => (node?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const bodyRows = () => Array.from(element.querySelectorAll('tbody tr')).map(tr => Array.from(tr.children).map(text));

  function render(draw: TournamentDraw | null, highlight: string | null = null): void {
    fixture = TestBed.createComponent(DrawStatisticsTableComponent);
    fixture.componentRef.setInput('draw', draw);
    fixture.componentRef.setInput('highlightParticipantId', highlight);
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  /** Sets round robin with whole-tournament rows (one pair also played a knockout match, so the totals differ). */
  function setsDrawWithStatistics(): TournamentDraw {
    return {
      ...buildFivePairRoundRobinDraw(),
      statistics: [
        { participantId: 'p3', played: 2, won: 2, lost: 0, setsFor: 4, setsAgainst: 1, gamesFor: 28, gamesAgainst: 20 },
        { participantId: 'p2', played: 1, won: 1, lost: 0, setsFor: 2, setsAgainst: 0, gamesFor: 12, gamesAgainst: 4 },
        { participantId: 'p5', played: 1, won: 0, lost: 1, setsFor: 0, setsAgainst: 2, gamesFor: 4, gamesAgainst: 12 }
      ]
    };
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [DrawStatisticsTableComponent] }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
  });

  it('titles the section "Estadísticas del torneo" and says knockout matches count too', () => {
    render(buildGoalsKnockoutDraw());

    const section = element.querySelector('section') as HTMLElement;
    const heading = element.querySelector('h2') as HTMLElement;
    expect(text(heading)).toBe('Estadísticas del torneo');
    expect(section.getAttribute('aria-labelledby')).toBe(heading.id);
    expect(text(element.querySelector('.draw-statistics__description'))).toBe(
      'Todos los partidos jugados en el torneo, incluidos los de eliminación.');
    expect(text(element.querySelector('caption'))).toBe('Estadísticas del torneo');
  });

  it('lists goals rows in the order given with a rank number, the goals columns and points', () => {
    render(buildGoalsKnockoutDraw());

    expect(Array.from(element.querySelectorAll('thead th')).map(text)).toEqual(
      ['#', 'Equipo', 'PJ', 'PG', 'PE', 'PP', 'GF', 'GC', 'DG', 'Pts']);
    expect(bodyRows()).toEqual([
      ['1', 'Deportivo Este', '1', '1', '0', '0', '3', '0', '+3', '3'],
      ['2', 'Club Norte', '1', '0', '1', '0', '2', '2', '0', '1'],
      ['3', 'Unión Oeste', '1', '0', '1', '0', '2', '2', '0', '1'],
      ['4', 'Atlético Sur', '1', '0', '0', '1', '0', '3', '−3', '0']
    ]);
  });

  it('lists sets rows with sets and games for, against and difference', () => {
    render(setsDrawWithStatistics(), 'p2');

    expect(Array.from(element.querySelectorAll('thead tr:first-child th')).map(text)).toEqual(
      ['#', 'Pareja', 'PJ', 'PG', 'PP', 'Sets', 'Games']);
    expect(bodyRows()).toEqual([
      ['1', 'Sosa / Díaz', '2', '2', '0', '4', '1', '+3', '28', '20', '+8'],
      ['2', 'Fernández / Ruiz', '1', '1', '0', '2', '0', '+2', '12', '4', '+8'],
      ['3', 'Castro / Rojas', '1', '0', '1', '0', '2', '−2', '4', '12', '−8']
    ]);
    expect(element.querySelectorAll('tbody tr')[1].classList).toContain('standings__row--highlighted');
  });

  it('shows the empty state when nothing was played, also for an old payload without statistics', () => {
    const old = buildKnockoutDraw(4);
    delete old.statistics;
    render(old);

    expect(text(element.querySelector('h2'))).toBe('Estadísticas del torneo');
    expect(element.querySelector('table')).toBeNull();
    expect(text(element.querySelector('app-empty-state'))).toContain(
      'Las estadísticas aparecen cuando se juegue el primer partido.');
  });

  it('renders nothing without a draw', () => {
    render(null);

    expect(element.querySelector('section')).toBeNull();
  });

  it('follows the active locale', () => {
    TestBed.inject(I18nService).setLocale('en');
    render(buildGoalsKnockoutDraw());

    expect(text(element.querySelector('h2'))).toBe('Tournament statistics');
    expect(Array.from(element.querySelectorAll('thead th')).map(text)).toEqual(
      ['#', 'Team', 'P', 'W', 'D', 'L', 'GF', 'GA', 'GD', 'Pts']);
    TestBed.inject(I18nService).setLocale('es');
  });
});
