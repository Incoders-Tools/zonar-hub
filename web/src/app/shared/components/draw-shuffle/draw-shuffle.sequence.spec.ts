import { TestBed } from '@angular/core/testing';
import { TRANSLATIONS } from '../../../core/i18n/i18n.translations';
import { I18nService } from '../../../core/i18n/i18n.service';
import { DrawMatchCardComponent } from '../tournament-bracket/draw-match-card/draw-match-card.component';
import { DrawStandingsTableComponent } from '../tournament-bracket/draw-standings-table/draw-standings-table.component';
import { DrawKnockoutPhaseView, DrawRoundRobinPhaseView, buildDrawView } from '../tournament-bracket/draw-view.model';
import { DrawParticipant, TournamentDraw } from '../../../core/models';
import {
  buildDraw,
  buildEightPairKnockoutDraw,
  buildFivePairRoundRobinDraw,
  buildGroupsThenKnockoutDraw,
  buildKnockoutDraw,
  buildKnockoutPhase,
  buildSixPairByeKnockoutDraw,
  participantSlot
} from '../../../core/models/tournament-draw.testing';
import {
  DrawShufflePaper,
  drawShufflePapers,
  drawShuffleRandom,
  drawShuffleTimeline,
  findDrawSlotTarget
} from './draw-shuffle.sequence';

const t = (key: string) => TRANSLATIONS.es[key] ?? key;

function knockoutOf(participants: DrawParticipant[], participationFormat: TournamentDraw['participationFormat']): TournamentDraw {
  return buildDraw({
    participationFormat,
    participants,
    phases: [buildKnockoutPhase(participants.map(participant => participantSlot(participant.id)))]
  });
}

describe('drawShufflePapers', () => {
  it('orders a knockout by first-round slot (home then away) and skips the byes', () => {
    // 6 pairs in an 8 bracket: standard order 1v8(bye), 4v5, 2v7(bye), 3v6
    const papers = drawShufflePapers(buildSixPairByeKnockoutDraw(), t);

    expect(papers.map(paper => paper.id)).toEqual(['p1', 'p4', 'p5', 'p2', 'p3', 'p6']);
    expect(papers[1].announcement).toBe('Torres / Molina al partido 2');
  });

  it('orders the groups zone by zone, each in the order of its table', () => {
    const papers = drawShufflePapers(buildGroupsThenKnockoutDraw(), t);

    expect(papers.map(paper => paper.id)).toEqual(['p5', 'p1', 'p8', 'p4', 'p2', 'p3', 'p6', 'p7']);
    expect(papers[0].announcement).toBe('Castro / Rojas al grupo A');
    expect(papers[4].announcement).toBe(`${papers[4].label} al grupo B`);
  });

  it('orders a round robin by its table and announces the place', () => {
    const papers = drawShufflePapers(buildFivePairRoundRobinDraw(), t);

    expect(papers.map(paper => paper.id)).toEqual(['p2', 'p3', 'p1', 'p4', 'p5']);
    expect(papers[0].announcement).toBe(`${papers[0].label} a la tabla, puesto 1`);
  });

  it('labels pairs, teams and players as the draw shows them', () => {
    const pairs = drawShufflePapers(buildKnockoutDraw(2), t);
    const teams = drawShufflePapers(knockoutOf([
      { id: 't1', displayName: 'Los Halcones', members: ['Ana Pérez', 'Luz Gómez', 'Sol Díaz'], seedRank: null },
      { id: 't2', displayName: 'Las Águilas', members: ['Eva Ruiz'], seedRank: null }
    ], 'team'), t);
    const players = drawShufflePapers(knockoutOf([
      { id: 'i1', displayName: 'Juan Pérez', members: ['Juan Pérez'], seedRank: null },
      { id: 'i2', displayName: 'Pedro Sosa', members: [], seedRank: null }
    ], 'individual'), t);

    expect(pairs.map(paper => paper.label)).toEqual(['Gómez / Pérez', 'Fernández / Ruiz']);
    expect(teams.map(paper => paper.label)).toEqual(['Los Halcones', 'Las Águilas']);
    expect(players.map(paper => paper.label)).toEqual(['Juan Pérez', 'Pedro Sosa']);
  });

  it('falls back to the members when a participant has no display name', () => {
    const papers = drawShufflePapers(knockoutOf([
      { id: 'x1', displayName: '', members: ['Ana Pérez', 'Luz Gómez'], seedRank: null },
      { id: 'x2', displayName: 'Club Sur', members: [], seedRank: null }
    ], 'pair'), t);

    expect(papers[0].label).toBe('Ana Pérez / Luz Gómez');
  });

  it('places each participant once', () => {
    const papers = drawShufflePapers(buildKnockoutDraw(8), t);

    expect(new Set(papers.map(paper => paper.id)).size).toBe(8);
    expect(papers.length).toBe(8);
  });
});

describe('drawShuffleTimeline', () => {
  it('shuffles for 1.5 s and lands the papers 400-700 ms apart for ordinary draws', () => {
    for (const count of [2, 4, 8, 12, 16, 20, 24]) {
      const timeline = drawShuffleTimeline(count);
      expect(timeline.shuffleMs).withContext(`count ${count}`).toBe(1500);
      expect(timeline.gapMs).withContext(`count ${count}`).toBeGreaterThanOrEqual(400);
      expect(timeline.gapMs).withContext(`count ${count}`).toBeLessThanOrEqual(700);
    }
  });

  it('speeds up with the count and never runs longer than 12 s', () => {
    expect(drawShuffleTimeline(32).gapMs).toBeLessThan(drawShuffleTimeline(8).gapMs);
    for (const count of [1, 2, 8, 16, 32, 64, 128, 256]) {
      expect(drawShuffleTimeline(count).totalMs).withContext(`count ${count}`).toBeLessThanOrEqual(12000);
    }
  });
});

describe('drawShuffleRandom', () => {
  it('is deterministic per seed', () => {
    const a = drawShuffleRandom('20261031');
    const b = drawShuffleRandom('20261031');
    const c = drawShuffleRandom('42');
    const first = [a(), a(), a()];

    expect([b(), b(), b()]).toEqual(first);
    expect([c(), c(), c()]).not.toEqual(first);
    expect(first.every(value => value >= 0 && value < 1)).toBeTrue();
  });
});

describe('findDrawSlotTarget', () => {
  const paper: DrawShufflePaper = { id: 'p1', label: 'Gómez / Pérez', announcement: '' };
  let root: HTMLElement;

  beforeEach(() => {
    root = document.createElement('div');
  });

  it('prefers the earliest slot in the grid: a data-draw-slot, a titled name or a table row', () => {
    root.innerHTML = `
      <table><tr><th scope="row">Gómez / Pérez</th></tr></table>
      <span title="Gómez / Pérez">GÓMEZ PÉREZ</span>
      <span data-draw-slot="p1">late</span>`;

    expect(findDrawSlotTarget(root, paper, new Set())?.tagName).toBe('TH');
  });

  it('finds a match-card name by its title and a slot by its data attribute', () => {
    root.innerHTML = '<span id="card" title="Gómez / Pérez">GÓMEZ</span>';
    expect(findDrawSlotTarget(root, paper, new Set())?.id).toBe('card');

    root.innerHTML = '<span id="slot" data-draw-slot="p1">x</span>';
    expect(findDrawSlotTarget(root, paper, new Set())?.id).toBe('slot');
  });

  it('skips slots already used and returns null without a slot', () => {
    root.innerHTML = '<span id="a" title="Gómez / Pérez"></span><span id="b" title="Gómez / Pérez"></span>';
    const first = findDrawSlotTarget(root, paper, new Set())!;

    expect(findDrawSlotTarget(root, paper, new Set([first]))?.id).toBe('b');
    expect(findDrawSlotTarget(document.createElement('div'), paper, new Set())).toBeNull();
  });
});

describe('findDrawSlotTarget on the rendered bracket (round 4 S5)', () => {
  const translate = (key: string) => TestBed.inject(I18nService).translate(key);

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [DrawMatchCardComponent, DrawStandingsTableComponent] }).compileComponents();
  });

  it('finds a match-card participant by its data-draw-slot, whatever its label', () => {
    const match = (buildDrawView(buildEightPairKnockoutDraw(), translate).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[0];
    const fixture = TestBed.createComponent(DrawMatchCardComponent);
    fixture.componentRef.setInput('match', match);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;

    const away = findDrawSlotTarget(root, { id: match.away.participantId!, label: 'label not in the grid', announcement: '' }, new Set());
    expect(away).not.toBeNull();
    expect(away!.classList).toContain('match-card__names');
    expect(away!.closest('.match-card__row')).toBe(root.querySelectorAll('.match-card__row')[1]);
  });

  it('finds a standings row header by its data-draw-slot, whatever its label', () => {
    const view = buildDrawView(buildFivePairRoundRobinDraw(), translate).phases[0] as DrawRoundRobinPhaseView;
    const rows = view.standings;
    const fixture = TestBed.createComponent(DrawStandingsTableComponent);
    fixture.componentRef.setInput('caption', 'Posiciones');
    fixture.componentRef.setInput('rows', rows);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;

    const last = rows[rows.length - 1];
    const target = findDrawSlotTarget(root, { id: last.participantId, label: 'label not in the grid', announcement: '' }, new Set());
    expect(target?.tagName).toBe('TH');
    expect(target?.textContent?.trim()).toBe(last.name);
  });
});
