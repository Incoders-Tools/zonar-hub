import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DrawStandingsTableComponent } from './draw-standings-table.component';
import { DrawStandingRowView } from '../draw-view.model';

describe('DrawStandingsTableComponent', () => {
  let fixture: ComponentFixture<DrawStandingsTableComponent>;
  let element: HTMLElement;

  const text = (node: Element | null) => (node?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const row = (overrides: Partial<DrawStandingRowView>): DrawStandingRowView => ({
    participantId: 'p1', position: 1, name: 'Gómez / Pérez', played: 2, won: 2, drawn: 0, lost: 0,
    setsFor: 4, setsAgainst: 0, setsDiff: '+4', gamesFor: 24, gamesAgainst: 13, gamesDiff: '+11',
    goalsFor: 0, goalsAgainst: 0, goalsDiff: '0', points: 0, isHighlighted: false, ...overrides
  });
  const headerRows = () => Array.from(element.querySelectorAll('thead tr')).map(tr => Array.from(tr.querySelectorAll('th')));
  const bodyCells = (index: number) => Array.from(element.querySelectorAll('tbody tr')[index].children).map(text);

  function render(inputs: Record<string, unknown>): void {
    fixture = TestBed.createComponent(DrawStandingsTableComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  const setsRows = () => [
    row({}),
    row({
      participantId: 'p2', position: 2, name: 'Sosa / Díaz', won: 0, lost: 2, setsFor: 0, setsAgainst: 4, setsDiff: '−4',
      gamesFor: 13, gamesAgainst: 24, gamesDiff: '−11', isHighlighted: true
    })
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [DrawStandingsTableComponent] }).compileComponents();
  });

  describe('sets draws (unchanged sport rules)', () => {
    beforeEach(() => render({ caption: 'Posiciones del Grupo A', rows: setsRows() }));

    it('renders the caption and grouped Sets and Games headers with for, against and difference', () => {
      expect(text(element.querySelector('caption'))).toBe('Posiciones del Grupo A');
      const [top, sub] = headerRows();
      expect(top.map(text)).toEqual(['#', 'Pareja', 'PJ', 'PG', 'PP', 'Sets', 'Games']);
      expect(sub.map(text)).toEqual(['AF', 'EC', 'Dif.', 'AF', 'EC', 'Dif.']);
      expect(top[5].getAttribute('scope')).toBe('colgroup');
      expect(top[5].getAttribute('colspan')).toBe('3');
      expect(top[2].querySelector('abbr')?.getAttribute('title')).toBe('Partidos jugados');
      expect(sub.map(th => th.querySelector('abbr')?.getAttribute('title'))).toEqual([
        'Sets a favor', 'Sets en contra', 'Diferencia de sets', 'Games a favor', 'Games en contra', 'Diferencia de games'
      ]);
      expect(sub.every(th => th.getAttribute('scope') === 'col')).toBeTrue();
    });

    it('renders the rows in the given order with the totals and signed differences', () => {
      const rows = Array.from(element.querySelectorAll('tbody tr'));
      expect(rows.map(tr => text(tr.querySelector('th[scope="row"]')))).toEqual(['Gómez / Pérez', 'Sosa / Díaz']);
      expect(bodyCells(0)).toEqual(['1', 'Gómez / Pérez', '2', '2', '0', '4', '0', '+4', '24', '13', '+11']);
      expect(bodyCells(1)).toEqual(['2', 'Sosa / Díaz', '2', '0', '2', '0', '4', '−4', '13', '24', '−11']);
    });

    it('highlights the requested participant row', () => {
      const rows = element.querySelectorAll('tbody tr');
      expect(rows[0].classList).not.toContain('standings__row--highlighted');
      expect(rows[1].classList).toContain('standings__row--highlighted');
    });

    it('keeps the first two columns sticky inside a horizontally scrolling region', () => {
      expect(element.querySelector('.standings')?.classList).toContain('standings--scroll');
      const firstRow = element.querySelector('tbody tr') as HTMLElement;
      expect(getComputedStyle(firstRow.children[0]).position).toBe('sticky');
      expect(getComputedStyle(firstRow.children[1]).position).toBe('sticky');
      expect(getComputedStyle(firstRow.children[2]).position).not.toBe('sticky');
    });
  });

  it('marks each row header with its participant id as the draw animation slot (round 4 S5)', () => {
    render({ caption: 'Posiciones', rows: setsRows() });

    const headers = Array.from(element.querySelectorAll('tbody th[scope="row"]'));
    expect(headers.map(header => header.getAttribute('data-draw-slot'))).toEqual(['p1', 'p2']);
    expect(element.querySelectorAll('[data-draw-slot]').length).toBe(2);
  });

  it('names the participant column after the participation format', () => {
    render({ caption: 'Posiciones', rows: setsRows(), participationFormat: 'team' });
    expect(text(headerRows()[0][1])).toBe('Equipo');
    render({ caption: 'Posiciones', rows: setsRows(), participationFormat: 'individual' });
    expect(text(headerRows()[0][1])).toBe('Jugador');
  });

  describe('goals draws (S3)', () => {
    beforeEach(() => render({
      caption: 'Posiciones',
      scoringKind: 'goals',
      participationFormat: 'pair',
      rows: [
        row({ name: 'Club Norte', played: 2, won: 1, drawn: 1, lost: 0, goalsFor: 3, goalsAgainst: 1, goalsDiff: '+2', points: 4 }),
        row({ participantId: 'p2', position: 2, name: 'Unión Oeste', played: 2, won: 0, drawn: 1, lost: 1, goalsFor: 1, goalsAgainst: 3, goalsDiff: '−2', points: 1 })
      ]
    }));

    it('shows PJ, PG, PE, PP, GF, GC, DG and Pts with the team column', () => {
      const [top] = headerRows();
      expect(headerRows().length).toBe(1);
      expect(top.map(text)).toEqual(['#', 'Equipo', 'PJ', 'PG', 'PE', 'PP', 'GF', 'GC', 'DG', 'Pts']);
      expect(top.slice(4).map(th => th.querySelector('abbr')?.getAttribute('title'))).toEqual([
        'Partidos empatados', 'Partidos perdidos', 'Goles a favor', 'Goles en contra', 'Diferencia de gol', 'Puntos'
      ]);
    });

    it('renders the goals totals, the signed goal difference and the points', () => {
      expect(bodyCells(0)).toEqual(['1', 'Club Norte', '2', '1', '1', '0', '3', '1', '+2', '4']);
      expect(bodyCells(1)).toEqual(['2', 'Unión Oeste', '2', '0', '1', '1', '1', '3', '−2', '1']);
    });
  });

  it('titles the number column as a rank in the statistics variant', () => {
    render({ caption: 'Estadísticas del torneo', rows: setsRows(), numbering: 'rank' });
    expect(headerRows()[0][0].querySelector('abbr')?.getAttribute('title')).toBe('Puesto en el torneo');
  });
});
