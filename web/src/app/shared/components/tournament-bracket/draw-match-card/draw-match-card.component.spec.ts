import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DrawMatchCardComponent } from './draw-match-card.component';
import { DrawKnockoutPhaseView, DrawMatchView, DrawRoundRobinPhaseView, buildDrawView } from '../draw-view.model';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { MatchSchedule } from '../../../../core/models/public-tournament.model';
import {
  buildEightPairKnockoutDraw,
  buildFivePairRoundRobinDraw,
  buildGoalsKnockoutDraw,
  buildGoalsRoundRobinDraw,
  buildMatchResult,
  buildSixPairByeKnockoutDraw,
  buildTeamRoundRobinDraw,
  buildTiebreakFinalDraw,
  withResults
} from '../../../../core/models/tournament-draw.testing';

describe('DrawMatchCardComponent', () => {
  let fixture: ComponentFixture<DrawMatchCardComponent>;
  let element: HTMLElement;
  let t: (key: string) => string;

  const text = (node: Element | null) => (node?.textContent ?? '').replace(/\s+/g, ' ').trim();

  function knockoutMatch(roundIndex: number, matchIndex: number): DrawMatchView {
    const phase = buildDrawView(buildEightPairKnockoutDraw(), t).phases[0] as DrawKnockoutPhaseView;
    return phase.rounds[roundIndex].matches[matchIndex];
  }

  function render(match: DrawMatchView, activatable = true): void {
    fixture = TestBed.createComponent(DrawMatchCardComponent);
    fixture.componentRef.setInput('match', match);
    fixture.componentRef.setInput('activatable', activatable);
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [DrawMatchCardComponent] }).compileComponents();
    const i18n = TestBed.inject(I18nService);
    t = key => i18n.translate(key);
  });

  it('renders an activatable card as a labelled button that emits its element', () => {
    render(knockoutMatch(0, 0));
    const emitted: HTMLElement[] = [];
    fixture.componentInstance.activated.subscribe(target => emitted.push(target));

    const button = element.querySelector('button.match-card') as HTMLButtonElement;
    button.click();

    expect(button.getAttribute('aria-label')).toContain('Gómez / Pérez contra Club Sur');
    expect(emitted).toEqual([button]);
  });

  it('renders a non-activatable card as an article without emitting', () => {
    render(knockoutMatch(0, 0), false);
    const emitted: HTMLElement[] = [];
    fixture.componentInstance.activated.subscribe(target => emitted.push(target));

    const article = element.querySelector('article.match-card') as HTMLElement;
    article.click();

    expect(element.querySelector('button')).toBeNull();
    expect(emitted).toEqual([]);
  });

  it('shows the seed rank and a spoken winner mark on the winning row', () => {
    render(knockoutMatch(0, 0));

    const [home, away] = Array.from(element.querySelectorAll('.match-card__row'));
    expect(text(home.querySelector('.match-card__seed'))).toBe('1');
    expect(text(home.querySelector('.match-card__sr-only'))).toBe('Ganador');
    expect(away.querySelector('.match-card__sr-only')).toBeNull();
    expect(home.querySelector('.match-card__winner-icon')?.getAttribute('aria-hidden')).toBe('true');
  });

  describe('draw animation slots (production review round 4 S5)', () => {
    const slots = () => Array.from(element.querySelectorAll<HTMLElement>('[data-draw-slot]'));

    it('marks the name of each participant side with its participant id', () => {
      const match = knockoutMatch(0, 0);
      render(match);

      expect(match.home.participantId).toBeTruthy();
      expect(match.away.participantId).toBeTruthy();
      expect(slots().map(slot => slot.getAttribute('data-draw-slot'))).toEqual([match.home.participantId!, match.away.participantId!]);
      expect(slots().every(slot => slot.classList.contains('match-card__names'))).toBeTrue();
    });

    it('marks no slot on a bye side', () => {
      const match = (buildDrawView(buildSixPairByeKnockoutDraw(), t).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[0];
      render(match);

      const participants = [match.home, match.away].filter(side => side.state === 'participant');
      expect(participants.length).toBe(1);
      expect(slots().map(slot => slot.getAttribute('data-draw-slot'))).toEqual([participants[0].participantId!]);
      expect(element.querySelector('.match-card__bye')?.hasAttribute('data-draw-slot')).toBeFalse();
    });
  });

  describe('set-per-row score block (production review round 4 S9)', () => {
    const visual = () => Array.from(element.querySelectorAll('.set-scores__row')).map(row => text(row.querySelector('.set-scores__visual')));
    const spoken = () => Array.from(element.querySelectorAll('.set-scores__row')).map(row => text(row.querySelector('.set-scores__sr-only')));

    it('shows one row per set below the names, the tie-break in parentheses and no superscript', () => {
      const match = (buildDrawView(buildTiebreakFinalDraw(), t).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[0];
      render(match);

      expect(visual()).toEqual(['Set 1 7 – 6 (12–10)', 'Set 2 6 – 4']);
      expect(element.querySelector('sup')).toBeNull();
      expect(element.querySelector('.match-card__row .set-scores')).toBeNull();
      const rows = Array.from(element.querySelectorAll('.match-card__row'));
      expect(rows[rows.length - 1].compareDocumentPosition(element.querySelector('.set-scores') as Element) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    });

    it('marks the winner on the names, not on the games, and speaks each set', () => {
      const match = (buildDrawView(buildTiebreakFinalDraw(), t).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[0];
      render(match);

      const [home, away] = Array.from(element.querySelectorAll('.match-card__row'));
      expect(home.classList).toContain('match-card__row--winner');
      expect(home.querySelector('.match-card__winner-icon')).not.toBeNull();
      expect(away.classList).toContain('match-card__row--loser');
      expect(spoken()).toEqual(['Set 1: 7-6, tie-break 12-10', 'Set 2: 6-4']);
      expect(element.querySelector('.set-scores__visual')?.getAttribute('aria-hidden')).toBe('true');
      expect(element.querySelector('button')?.getAttribute('aria-label')).toBe(
        'Final, partido 1: Fernández / Romero contra Fernández / Ruiz. Finalizado. Resultado 7-6(12-10), 6-4. Ganador: Fernández / Romero');
    });

    it('names a deciding super tie-break and keeps the home – away order of a lost tie-break', () => {
      const phase = buildDrawView(buildFivePairRoundRobinDraw(), t).phases[0] as DrawRoundRobinPhaseView;
      render(phase.matchdays[0].matches[1]);

      expect(visual()).toEqual(['Set 1 6 – 7 (5–7)', 'Set 2 6 – 4', 'Super tie-break 10 – 7']);
      expect(spoken()[2]).toBe('Super tie-break: 10-7');
    });

    it('shows the live sets of a match in progress, the last one marked as being played', () => {
      render(knockoutMatch(0, 2));

      expect(visual()).toEqual(['Set 1 6 – 2', 'Set 2 3 – 1']);
      const rows = Array.from(element.querySelectorAll('.set-scores__row'));
      expect(rows.map(row => row.classList.contains('set-scores__row--live'))).toEqual([false, true]);
    });

    it('keeps the block in the compact overview card', () => {
      render(knockoutMatch(0, 0));
      fixture.componentRef.setInput('compact', true);
      fixture.detectChanges();

      expect(element.querySelector('.set-scores--compact')).not.toBeNull();
      expect(visual()).toEqual(['Set 1 6 – 4', 'Set 2 6 – 3']);
    });

    it('shows no score block before a match has sets', () => {
      render(knockoutMatch(1, 0));

      expect(element.querySelector('.set-scores')).toBeNull();
    });
  });

  describe('teams (production review round 4 S1)', () => {
    const teamMatch = (matchdayIndex: number, matchIndex: number, draw = buildTeamRoundRobinDraw()) =>
      (buildDrawView(draw, t).phases[0] as DrawRoundRobinPhaseView).matchdays[matchdayIndex].matches[matchIndex];

    it('shows the team name on one line, never its members', () => {
      render(teamMatch(0, 0));

      const [home, away] = Array.from(element.querySelectorAll('.match-card__row'));
      expect(Array.from(home.querySelectorAll('.match-card__name')).map(text)).toEqual(['Los Halcones']);
      expect(Array.from(away.querySelectorAll('.match-card__name')).map(text)).toEqual(['Deportivo Esquina']);
      expect(text(element)).not.toMatch(/demo/i);
      expect(element.querySelector('.match-card__names')?.getAttribute('title')).toBe('Los Halcones');
    });

    it('takes the surname before a trailing note in parentheses', () => {
      const draw = buildEightPairKnockoutDraw();
      const demo = { ...draw, participants: draw.participants.map(p => ({ ...p, members: (p.members ?? []).map(m => `${m} (Demo)`) })) };
      render((buildDrawView(demo, t).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[0]);

      const names = element.querySelector('.match-card__names') as HTMLElement;
      expect(Array.from(names.querySelectorAll('.match-card__name')).map(text)).toEqual(['GÓMEZ', 'PÉREZ']);
    });

    it('keeps the pair surnames on one line', () => {
      render(knockoutMatch(0, 0));

      const names = element.querySelector('.match-card__names') as HTMLElement;
      expect(Array.from(names.querySelectorAll('.match-card__name')).map(text)).toEqual(['GÓMEZ', 'PÉREZ']);
      const [first, second] = Array.from(names.querySelectorAll<HTMLElement>('.match-card__name'));
      expect(getComputedStyle(names).whiteSpace).toBe('nowrap');
      expect(second.getBoundingClientRect().top).toBe(first.getBoundingClientRect().top);
    });

    it('never shows set or game cells in a goals draw, even when a payload carries sets', () => {
      const draw = withResults(buildTeamRoundRobinDraw(), {
        'RR-R3-M1': buildMatchResult({ status: 'scheduled', sets: [{ home: 6, away: 4 }] })
      });
      for (const match of [teamMatch(0, 0, draw), teamMatch(1, 0, draw), teamMatch(2, 0, draw)]) {
        render(match);

        expect(element.querySelector('.match-card__set, .set-scores')).toBeNull();
      }
      expect(text(element.querySelector('.match-card__row'))).not.toContain('6');
    });
  });

  it('shows the status and court only once the match has a result', () => {
    render(knockoutMatch(1, 0));
    expect(text(element.querySelector('.match-card__status'))).toBe('Programado');
    expect(text(element.querySelector('.match-card__court'))).toBe('Central');

    render(knockoutMatch(2, 0));
    expect(element.querySelector('.match-card__meta')).toBeNull();
  });

  describe('schedule line (match scheduling S5)', () => {
    const saturday: MatchSchedule = { date: '2026-12-26', start: '18:30', courtName: 'Cancha 2' };

    /** Match `KO-R{round + 1}-M{index + 1}` of the eight-pair draw with the given `schedule` in the payload. */
    function scheduledMatch(roundIndex: number, matchIndex: number, schedule: unknown): DrawMatchView {
      const draw = buildEightPairKnockoutDraw();
      const round = draw.phases[0].rounds[roundIndex];
      round.matches[matchIndex] = { ...round.matches[matchIndex], schedule } as typeof round.matches[number];
      return (buildDrawView(draw, t).phases[0] as DrawKnockoutPhaseView).rounds[roundIndex].matches[matchIndex];
    }

    it('maps the payload schedule into the match view, and none for a bye or a malformed value', () => {
      expect(scheduledMatch(0, 0, saturday).schedule).toEqual(saturday);
      expect(scheduledMatch(0, 0, { date: '2026-12-26' }).schedule).toBeNull();
      expect(knockoutMatch(0, 0).schedule).toBeNull();

      const byeDraw = buildSixPairByeKnockoutDraw();
      const byeRound = byeDraw.phases[0].rounds[0];
      byeRound.matches[0] = { ...byeRound.matches[0], schedule: saturday } as typeof byeRound.matches[number];
      expect((buildDrawView(byeDraw, t).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[0].schedule).toBeNull();
    });

    it('shows the day, time and court in one compact line and speaks it in the card label', () => {
      render(scheduledMatch(0, 0, saturday));

      const line = element.querySelector('.match-card__schedule');
      expect(text(line?.querySelector('.match-card__schedule-text') ?? null)).toBe('Sáb 26/12 · 18:30 · Cancha 2');
      expect(line?.getAttribute('aria-hidden')).toBe('true');
      expect(element.querySelector('button.match-card')?.getAttribute('aria-label'))
        .toContain('Programado para el Sábado, 26 de diciembre a las 18:30 en Cancha 2');
    });

    it('follows the active locale', async () => {
      await TestBed.inject(I18nService).setLocale('en');
      render(scheduledMatch(0, 0, saturday));

      expect(text(element.querySelector('.match-card__schedule-text'))).toBe('Sat 12/26 · 06:30 PM · Cancha 2');
      await TestBed.inject(I18nService).setLocale('es');
    });

    it('omits the court when the schedule has none and keeps the line in the compact overview card', () => {
      render(scheduledMatch(0, 0, { ...saturday, courtName: null }));
      fixture.componentRef.setInput('compact', true);
      fixture.detectChanges();

      expect(text(element.querySelector('.match-card__schedule-text'))).toBe('Sáb 26/12 · 18:30');
      expect(element.querySelector('.match-card__schedule')?.getAttribute('title')).toBe('Programado para el Sábado, 26 de diciembre a las 18:30');
    });

    it('shows no schedule line without a schedule', () => {
      render(knockoutMatch(1, 0));

      expect(element.querySelector('.match-card__schedule')).toBeNull();
    });

    it('names the result court only when it differs from the scheduled court', () => {
      render(scheduledMatch(1, 0, { ...saturday, courtName: 'Central' }));
      expect(element.querySelector('.match-card__court')).toBeNull();
      expect(text(element.querySelector('.match-card__status'))).toBe('Programado');

      render(scheduledMatch(1, 0, saturday));
      expect(text(element.querySelector('.match-card__court'))).toBe('Central');
    });

    it('keeps the result entry label last in the spoken label of an admin card', () => {
      render(scheduledMatch(1, 0, saturday));
      fixture.componentRef.setInput('resultEntry', true);
      fixture.detectChanges();

      const label = element.querySelector('button.match-card')?.getAttribute('aria-label') ?? '';
      expect(label).toContain('a las 18:30 en Cancha 2. Cargar resultado');
      expect(label).toMatch(/\. Cargar resultado$/);
    });
  });

  describe('result entry affordance (S2)', () => {
    function renderEntry(match: DrawMatchView, resultEntry = true): HTMLButtonElement | null {
      render(match);
      fixture.componentRef.setInput('resultEntry', resultEntry);
      fixture.detectChanges();
      return element.querySelector('button.match-card');
    }

    it('invites to enter the result of a match whose two participants are known and not played yet', () => {
      const button = renderEntry(knockoutMatch(1, 0))!;

      expect(button.getAttribute('data-entry')).toBe('enter');
      expect(button.classList).toContain('match-card--awaiting-result');
      expect(text(element.querySelector('.match-card__entry-label'))).toBe('Cargar resultado');
      expect(button.getAttribute('aria-label')).toMatch(/\. Cargar resultado$/);
    });

    it('offers to edit a recorded result, also for a match in progress', () => {
      for (const match of [knockoutMatch(0, 0), knockoutMatch(0, 2)]) {
        const button = renderEntry(match)!;

        expect(button.getAttribute('data-entry')).toBe('edit');
        expect(button.classList).not.toContain('match-card--awaiting-result');
        expect(text(element.querySelector('.match-card__entry-label'))).toBe('Editar resultado');
      }
    });

    it('explains that a match waits for its participants, still as a keyboard reachable button', () => {
      const button = renderEntry(knockoutMatch(1, 1))!;

      expect(button.tagName).toBe('BUTTON');
      expect(button.getAttribute('data-entry')).toBe('waiting');
      expect(button.classList).toContain('match-card--waiting');
      expect(text(element.querySelector('.match-card__entry-label'))).toBe('Esperando rivales');
    });

    it('shows no entry line outside result entry, nor on a bye match', () => {
      const button = renderEntry(knockoutMatch(1, 0), false)!;
      expect(button.getAttribute('data-entry')).toBeNull();
      expect(button.getAttribute('aria-label')).not.toContain('Cargar resultado');
      expect(element.querySelector('.match-card__entry')).toBeNull();

      const phase = buildDrawView(buildSixPairByeKnockoutDraw(), t).phases[0] as DrawKnockoutPhaseView;
      renderEntry(phase.rounds[0].matches[0]);
      expect(element.querySelector('button')).toBeNull();
      expect(element.querySelector('.match-card__entry')).toBeNull();
    });
  });

  describe('goals scores (standings statistics S3)', () => {
    const goalsMatch = (matchdayIndex: number, matchIndex: number) =>
      (buildDrawView(buildGoalsRoundRobinDraw(), t).phases[0] as DrawRoundRobinPhaseView).matchdays[matchdayIndex].matches[matchIndex];
    const goalsKnockoutMatch = (matchIndex: number) =>
      (buildDrawView(buildGoalsKnockoutDraw(), t).phases[0] as DrawKnockoutPhaseView).rounds[0].matches[matchIndex];
    const goals = () => Array.from(element.querySelectorAll('.match-card__row')).map(row => text(row.querySelector('.match-card__goals')));

    it('shows one goals figure per side instead of sets, the winner marked, and speaks the score', () => {
      const match = goalsMatch(0, 0);
      render(match);

      expect(match.scoreText).toBe('2 – 1');
      expect(goals()).toEqual(['2', '1']);
      expect(element.querySelector('.match-card__set')).toBeNull();
      const [home, away] = Array.from(element.querySelectorAll('.match-card__row'));
      expect(home.classList).toContain('match-card__row--winner');
      expect(away.classList).toContain('match-card__row--loser');
      expect(element.querySelector('.match-card__goals--won')?.closest('.match-card__row')).toBe(home);
      expect(element.querySelector('button')?.getAttribute('aria-label')).toBe(
        'Fecha 1, partido 1: Club Norte contra Unión Oeste. Finalizado. Resultado 2 – 1. Ganador: Club Norte');
    });

    it('shows a draw as "Empate" with no winner or loser on either side', () => {
      const match = goalsMatch(0, 1);
      render(match);

      expect(match.isDraw).toBeTrue();
      expect(goals()).toEqual(['1', '1']);
      expect(element.querySelector('.match-card__row--winner, .match-card__row--loser, .match-card__goals--won')).toBeNull();
      expect(element.querySelector('.match-card__winner-icon')).toBeNull();
      expect(text(element.querySelector('.match-card__draw'))).toBe('Empate');
      expect(element.querySelector('button')?.getAttribute('aria-label')).toBe(
        'Fecha 1, partido 2: Atlético Sur contra Deportivo Este. Finalizado. Resultado 1 – 1. Empate');
    });

    it('shows the penalty shoot-out of a level knockout match and the winner it gives', () => {
      const match = goalsKnockoutMatch(0);
      render(match);

      expect(match.scoreText).toBe('2 – 2 (4–3 pen.)');
      expect(match.isDraw).toBeFalse();
      expect(goals()).toEqual(['24', '23']);
      expect(Array.from(element.querySelectorAll('.match-card__penalties')).map(text)).toEqual(['4', '3']);
      expect(text(element.querySelector('.match-card__penalty-note'))).toBe('(4–3 pen.)');
      expect(element.querySelector('.match-card__row--winner .match-card__name')?.textContent).toBe('Club Norte');
      expect(element.querySelector('button')?.getAttribute('aria-label')).toBe(
        'Semifinales, partido 1: Club Norte contra Unión Oeste. Finalizado. Resultado 2 – 2. Penales 4 a 3. Ganador: Club Norte');
    });

    it('shows the live goals of a match in progress without a winner', () => {
      const match = goalsMatch(1, 0);
      render(match);

      expect(match.status).toBe('inProgress');
      expect(goals()).toEqual(['0', '1']);
      expect(element.querySelector('.match-card__row--winner, .match-card__row--loser, .match-card__draw')).toBeNull();
      expect(element.querySelector('button')?.getAttribute('aria-label')).toBe(
        'Fecha 2, partido 1: Club Norte contra Deportivo Este. En juego. Resultado 0 – 1');
    });

    it('keeps the per-set games of a sets draw and no goals figure', () => {
      render(knockoutMatch(0, 0));

      expect(element.querySelector('.match-card__goals')).toBeNull();
      expect(Array.from(element.querySelectorAll('.set-scores__visual')).map(text)).toEqual(['Set 1 6 – 4', 'Set 2 6 – 3']);
      expect(knockoutMatch(0, 0).scoreText).toBe('6-4, 6-3');
      expect(knockoutMatch(0, 0).isDraw).toBeFalse();
    });
  });
});
