import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { MatchResultDialogComponent } from './match-result-dialog.component';
import { DrawCourt, DrawMatch, TournamentDraw, TournamentDrawMatchResultRequest } from '../../../../../core/models';
import { DrawCourtsStatus } from '../../../../../core/services/draw-planner.service';
import { OTHER_COURT } from '../../../../../core/services/match-result-rules';
import { chooseZhSelectOption, zhSelectOptions, zhSelectTrigger } from '../../../../../shared/components/zh-select/zh-select.testing';
import {
  buildEightPairKnockoutDraw,
  buildGroupsThenKnockoutDraw,
  buildKnockoutDraw,
  buildMatchResult,
  sets,
  withResults
} from '../../../../../core/models/tournament-draw.testing';

const COURTS: DrawCourt[] = [{ id: 'court-1', name: 'Central' }, { id: 'court-2', name: 'Lateral' }];

function matchOf(draw: TournamentDraw, id: string): DrawMatch {
  return draw.phases.flatMap(phase => phase.rounds.flatMap(round => round.matches)).find(match => match.id === id)!;
}

describe('MatchResultDialogComponent', () => {
  let fixture: ComponentFixture<MatchResultDialogComponent>;
  let element: HTMLElement;
  let submitted: TournamentDrawMatchResultRequest[];
  let cleared: TournamentDrawMatchResultRequest[];
  let cancelled: number;
  let courtRetries: number;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [MatchResultDialogComponent, NoopAnimationsModule] }).compileComponents();
  });

  function render(
    draw: TournamentDraw,
    matchId: string,
    inputs: { saving?: boolean; errorKey?: string | null; courts?: DrawCourt[]; courtsStatus?: DrawCourtsStatus } = {}
  ): void {
    fixture = TestBed.createComponent(MatchResultDialogComponent);
    element = fixture.nativeElement;
    fixture.componentRef.setInput('draw', draw);
    fixture.componentRef.setInput('match', matchOf(draw, matchId));
    fixture.componentRef.setInput('saving', inputs.saving ?? false);
    fixture.componentRef.setInput('errorKey', inputs.errorKey ?? null);
    fixture.componentRef.setInput('courts', inputs.courts ?? COURTS);
    fixture.componentRef.setInput('courtsStatus', inputs.courtsStatus ?? 'ready');
    submitted = [];
    courtRetries = 0;
    cleared = [];
    cancelled = 0;
    fixture.componentInstance.submitted.subscribe(body => submitted.push(body));
    fixture.componentInstance.cleared.subscribe(body => cleared.push(body));
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);
    fixture.componentInstance.courtsRetried.subscribe(() => courtRetries++);
    fixture.detectChanges();
  }

  /** The court zh-select trigger; its `value` is the selected court id. */
  function courtSelect(): HTMLButtonElement {
    return zhSelectTrigger(element, '#match-result-court-choice');
  }

  function chooseCourt(value: string): void {
    chooseZhSelectOption(fixture, courtSelect(), value);
  }

  function courtOptions(): string[] {
    return zhSelectOptions(fixture, courtSelect()).map(option => option.label);
  }

  function text(selector: string): string {
    return element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  function setStatus(status: string): void {
    const radio = element.querySelector<HTMLInputElement>(`[data-field="status"] input[value="${status}"]`);
    if (!radio) throw new Error(`status ${status} not rendered`);
    radio.click();
    fixture.detectChanges();
  }

  function setWinner(side: 'home' | 'away'): void {
    element.querySelector<HTMLInputElement>(`[data-field="winner"] input[value="${side}"]`)!.click();
    fixture.detectChanges();
  }

  function type(selector: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(selector);
    if (!input) throw new Error(`${selector} not rendered`);
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  function setGames(index: number, home: number | '', away: number | ''): void {
    type(`[data-set="${index}"] input[data-side="home"]`, String(home));
    type(`[data-set="${index}"] input[data-side="away"]`, String(away));
  }

  function saveButton(): HTMLButtonElement {
    return element.querySelector<HTMLButtonElement>('[data-action="save-result"] button')!;
  }

  it('renders both pairs and fills the form from the stored result', () => {
    render(buildEightPairKnockoutDraw(), 'KO-R1-M1');

    const draw = buildEightPairKnockoutDraw();
    expect(text('.match-result__versus')).toContain(draw.participants[0].displayName);
    expect(element.querySelector<HTMLInputElement>('[data-field="status"] input[value="completed"]')!.checked).toBeTrue();
    expect(element.querySelector<HTMLInputElement>('[data-field="winner"] input[value="home"]')!.checked).toBeTrue();
    expect(element.querySelector<HTMLInputElement>('[data-set="0"] input[data-side="home"]')!.value).toBe('6');
    expect(element.querySelector<HTMLInputElement>('[data-set="1"] input[data-side="away"]')!.value).toBe('3');
    expect(courtSelect().value).toBe(OTHER_COURT);
    expect(element.querySelector<HTMLInputElement>('#match-result-court')!.value).toBe('Cancha 1');
    expect(element.querySelector('[role="dialog"][aria-modal="true"]')).not.toBeNull();
  });

  it('toggles the winner and the sets with the status', () => {
    render(buildKnockoutDraw(4), 'KO-R1-M1');

    // New match: scheduled, no winner and no sets.
    expect(element.querySelector('[data-field="winner"]')).toBeNull();
    expect(element.querySelector('[data-field="sets"]')).toBeNull();
    expect(text('[data-hint="status"]')).toContain('cancha');

    setStatus('inProgress');
    expect(element.querySelector('[data-field="winner"]')).toBeNull();
    expect(element.querySelector('[data-field="sets"]')).not.toBeNull();

    setStatus('walkover');
    expect(element.querySelector('[data-field="winner"]')).not.toBeNull();
    expect(element.querySelector('[data-field="sets"]')).toBeNull();
    expect(saveButton().disabled).toBeTrue();
    expect(text('.match-result__issue')).toBe('Indicá el ganador del partido.');
    setWinner('away');
    expect(saveButton().disabled).toBeFalse();

    setStatus('completed');
    expect(element.querySelector('[data-field="sets"]')).not.toBeNull();
    expect(saveButton().disabled).toBeTrue();

    setStatus('retired');
    expect(element.querySelector('[data-field="winner"]')).not.toBeNull();
    expect(element.querySelector('[data-field="sets"]')).not.toBeNull();
  });

  it('labels the third set as a super tie-break only when the draw options say so', () => {
    const draw = buildKnockoutDraw(4);
    draw.options = { scoring: { bestOf: 3, thirdSetSuperTiebreak: true } };
    render(draw, 'KO-R1-M1');
    setStatus('completed');
    expect(text('[data-set="2"] .match-result__set-label')).toBe('Super tie-break');
    expect(text('[data-set="0"] .match-result__set-label')).toBe('Set 1');

    const regular = buildKnockoutDraw(4);
    regular.options = { scoring: { bestOf: 3, thirdSetSuperTiebreak: false } };
    render(regular, 'KO-R1-M1');
    setStatus('completed');
    expect(text('[data-set="2"] .match-result__set-label')).toBe('Set 3');
  });

  it('shows tie-break inputs for a 7-6 set only', () => {
    render(buildKnockoutDraw(4), 'KO-R1-M1');
    setStatus('completed');
    setGames(0, 6, 4);
    expect(element.querySelector('[data-set="0"] input[data-tiebreak="home"]')).toBeNull();
    setGames(0, 7, 6);
    expect(element.querySelector('[data-set="0"] input[data-tiebreak="home"]')).not.toBeNull();
  });

  it('keeps save disabled until the score is valid and explains the score rule', () => {
    render(buildKnockoutDraw(4), 'KO-R1-M1');
    setStatus('completed');
    setWinner('home');
    setGames(0, 6, 5);
    expect(saveButton().disabled).toBeTrue();
    expect(text('.match-result__issue')).toBe('Set 1: Un set tiene un resultado inválido.');

    setGames(0, 6, 4);
    expect(text('.match-result__issue')).toBe('El resultado está incompleto para un partido finalizado.');
    setGames(1, 4, 6);
    setGames(2, 12, 9);
    expect(text('.match-result__issue')).toBe('Super tie-break: El super tie-break se gana a 10 puntos con 2 de diferencia.');
    setGames(2, 11, 9);
    expect(text('.match-result__issue')).toBe('');
    expect(saveButton().disabled).toBeFalse();
  });

  it('flags a finish before the start', () => {
    render(buildKnockoutDraw(4), 'KO-R1-M1');
    setStatus('walkover');
    setWinner('home');
    type('#match-result-started', '2026-11-20T11:00');
    type('#match-result-finished', '2026-11-20T10:00');
    expect(saveButton().disabled).toBeTrue();
    expect(text('.match-result__issue')).toBe('Los horarios del partido no son coherentes.');
    expect(element.querySelector<HTMLInputElement>('#match-result-finished')!.min).toBe('2026-11-20T11:00');
  });

  it('submits the exact request body', () => {
    render(buildKnockoutDraw(4), 'KO-R1-M1');
    setStatus('completed');
    setWinner('away');
    setGames(0, 6, 7);
    type('[data-set="0"] input[data-tiebreak="home"]', '5');
    type('[data-set="0"] input[data-tiebreak="away"]', '7');
    setGames(1, 3, 6);
    chooseCourt(OTHER_COURT);
    type('#match-result-court', ' Central ');
    type('#match-result-started', '2026-11-20T10:00');
    type('#match-result-finished', '2026-11-20T11:30');

    saveButton().click();
    fixture.detectChanges();

    expect(submitted).toEqual([{
      status: 'completed',
      sets: [{ home: 6, away: 7, tiebreak: { home: 5, away: 7 } }, { home: 3, away: 6, tiebreak: null }],
      winnerSide: 'away',
      courtName: 'Central',
      scheduledAt: null,
      startedAt: new Date('2026-11-20T10:00').toISOString(),
      finishedAt: new Date('2026-11-20T11:30').toISOString()
    }]);
  });

  describe('court picker (D13)', () => {
    function walkoverFor(side: 'home' | 'away'): void {
      setStatus('walkover');
      setWinner(side);
    }

    it('lists the eligible courts between "no court" and "other court", with the free text hidden', () => {
      render(buildKnockoutDraw(4), 'KO-R1-M1');

      expect(courtOptions()).toEqual(['Sin cancha asignada', 'Central', 'Lateral', 'Otra cancha']);
      expect(courtSelect().value).toBe('');
      expect(element.querySelector('#match-result-court')).toBeNull();
      expect(element.querySelector('label[for="match-result-court-choice"]')?.textContent).toContain('Cancha');
    });

    it('submits the chosen court id without a court name', () => {
      render(buildKnockoutDraw(4), 'KO-R1-M1');
      walkoverFor('home');
      chooseCourt('court-2');

      saveButton().click();

      expect(submitted).toEqual([{
        status: 'walkover', sets: [], winnerSide: 'home', courtId: 'court-2', scheduledAt: null, startedAt: null, finishedAt: null
      }]);
    });

    it('reveals the free-text input for another court and submits its name', () => {
      render(buildKnockoutDraw(4), 'KO-R1-M1');
      walkoverFor('away');
      chooseCourt(OTHER_COURT);
      type('#match-result-court', ' Club vecino ');

      saveButton().click();

      expect(submitted).toEqual([{
        status: 'walkover', sets: [], winnerSide: 'away', courtName: 'Club vecino', scheduledAt: null, startedAt: null, finishedAt: null
      }]);
      chooseCourt('court-1');
      expect(element.querySelector('#match-result-court')).toBeNull();
    });

    it('preselects the stored court id', () => {
      const draw = withResults(buildKnockoutDraw(4), {
        'KO-R1-M1': buildMatchResult({ status: 'walkover', winnerSide: 'home', courtId: 'court-2', courtName: 'Lateral' })
      });
      render(draw, 'KO-R1-M1');

      expect(courtSelect().value).toBe('court-2');
      expect(element.querySelector('#match-result-court')).toBeNull();
    });

    it('keeps a stored court that is no longer listed as an option with its stored name', () => {
      const draw = withResults(buildKnockoutDraw(4), {
        'KO-R1-M1': buildMatchResult({ status: 'walkover', winnerSide: 'home', courtId: 'court-9', courtName: 'Vieja' })
      });
      render(draw, 'KO-R1-M1');

      expect(courtOptions()).toEqual(['Sin cancha asignada', 'Central', 'Lateral', 'Vieja', 'Otra cancha']);
      expect(courtSelect().value).toBe('court-9');
    });

    it('explains the loading, empty and error states of the court list and retries on demand', () => {
      render(buildKnockoutDraw(4), 'KO-R1-M1', { courts: [], courtsStatus: 'loading' });
      expect(text('[data-hint="courts-loading"]')).toBe('Cargando las canchas del torneo…');
      expect(courtOptions()).toEqual(['Sin cancha asignada', 'Otra cancha']);

      render(buildKnockoutDraw(4), 'KO-R1-M1', { courts: [], courtsStatus: 'ready' });
      expect(text('[data-hint="courts-empty"]')).toBe('El torneo no tiene canchas habilitadas: usá "Otra cancha" para escribir el nombre.');

      render(buildKnockoutDraw(4), 'KO-R1-M1', { courts: [], courtsStatus: 'error' });
      expect(text('[data-hint="courts-error"]')).toContain('No se pudieron cargar las canchas.');
      element.querySelector<HTMLButtonElement>('[data-action="retry-courts"]')!.click();
      expect(courtRetries).toBe(1);
      chooseCourt(OTHER_COURT);
      expect(element.querySelector('#match-result-court')).not.toBeNull();
    });

    it('shows the translated message when the API refuses the court', () => {
      render(buildEightPairKnockoutDraw(), 'KO-R1-M1', { errorKey: 'draws.errors.results.invalid_court' });
      expect(text('.match-result__api-error')).toBe('La cancha elegida no pertenece al complejo del torneo.');
    });
  });

  it('prevents a duplicate submission while saving', () => {
    render(buildEightPairKnockoutDraw(), 'KO-R1-M1', { saving: true });

    expect(saveButton().disabled).toBeTrue();
    fixture.componentInstance.submit();
    expect(submitted).toEqual([]);
  });

  it('shows the translated API error', () => {
    render(buildEightPairKnockoutDraw(), 'KO-R1-M1', { errorKey: 'draws.errors.results.locked_by_next_match' });

    expect(text('.match-result__api-error')).toBe('No se puede cambiar: el ganador ya jugó el partido siguiente.');
    expect(element.querySelector('.match-result__api-error')!.getAttribute('role')).toBe('alert');
  });

  it('clears the result only after confirmation, keeping court and planned time', () => {
    const draw = withResults(buildKnockoutDraw(4), {
      'KO-R1-M1': buildMatchResult({
        status: 'completed', sets: sets([6, 4], [6, 3]), winnerSide: 'home', courtName: 'Central',
        scheduledAt: '2026-11-20T09:30:00Z', startedAt: '2026-11-20T10:00:00Z', finishedAt: '2026-11-20T11:00:00Z'
      })
    });
    render(draw, 'KO-R1-M1');

    element.querySelector<HTMLButtonElement>('[data-action="clear-result"] button')!.click();
    fixture.detectChanges();
    expect(element.querySelector('app-confirm-dialog')).not.toBeNull();

    element.querySelector<HTMLButtonElement>('app-confirm-dialog .confirm-dialog__cancel button')!.click();
    fixture.detectChanges();
    expect(element.querySelector('app-confirm-dialog')).toBeNull();
    expect(cleared).toEqual([]);

    element.querySelector<HTMLButtonElement>('[data-action="clear-result"] button')!.click();
    fixture.detectChanges();
    element.querySelector<HTMLButtonElement>('app-confirm-dialog .confirm-dialog__confirm button')!.click();
    fixture.detectChanges();
    expect(cleared).toEqual([{
      status: 'scheduled', sets: [], winnerSide: null, courtName: 'Central',
      scheduledAt: '2026-11-20T09:30:00Z', startedAt: null, finishedAt: null
    }]);
  });

  it('offers no clear action for a match without a score', () => {
    render(buildKnockoutDraw(4), 'KO-R1-M1');
    expect(element.querySelector('[data-action="clear-result"]')).toBeNull();
  });

  it('explains the lock and only allows court and time changes once the winner played the next match', () => {
    const draw = withResults(buildEightPairKnockoutDraw(), {
      'KO-R2-M1': buildMatchResult({ status: 'inProgress', sets: sets([2, 1]) })
    });
    render(draw, 'KO-R1-M1');

    expect(element.querySelector('[data-hint="result-locked"]')).not.toBeNull();
    expect(element.querySelector<HTMLButtonElement>('[data-action="clear-result"] button')!.disabled).toBeTrue();
    type('#match-result-court', 'Central');
    expect(saveButton().disabled).toBeFalse();

    setGames(1, 6, 2);
    expect(saveButton().disabled).toBeTrue();
    expect(text('.match-result__issue')).toBe('No se puede cambiar: el ganador ya jugó el partido siguiente.');
  });

  it('keeps a sets draw on sets: no goals or penalties fields and the winner is chosen', () => {
    render(buildKnockoutDraw(4), 'KO-R1-M1');
    for (const status of ['scheduled', 'inProgress', 'completed', 'retired']) {
      setStatus(status);
      expect(element.querySelector('[data-field="goals"]')).withContext(status).toBeNull();
      expect(element.querySelector('[data-field="penalties"]')).withContext(status).toBeNull();
      expect(element.querySelector('[data-field="outcome"]')).withContext(status).toBeNull();
    }
    setStatus('completed');
    expect(element.querySelector('[data-field="winner"]')).not.toBeNull();
    expect(element.querySelector('[data-field="sets"]')).not.toBeNull();
    expect(text('[data-hint="status"]')).toBe('Indicá el ganador y un resultado completo que coincida con él.');
  });

  describe('goals draw (S3)', () => {
    function goalsDraw(draw: TournamentDraw): TournamentDraw {
      draw.options = { ...(draw.options ?? {}), scoring: { kind: 'goals', bestOf: 3, thirdSetSuperTiebreak: true } };
      return draw;
    }

    function setGoals(home: number | '', away: number | ''): void {
      type('[data-field="goals"] input[data-goals="home"]', String(home));
      type('[data-field="goals"] input[data-goals="away"]', String(away));
    }

    function setPenalties(home: number | '', away: number | ''): void {
      type('[data-field="penalties"] input[data-penalties="home"]', String(home));
      type('[data-field="penalties"] input[data-penalties="away"]', String(away));
    }

    const groupMatch = 'G-B-R1-M2';

    it('records goals per side instead of sets and derives the winner', () => {
      render(goalsDraw(buildKnockoutDraw(4)), 'KO-R1-M1');
      setStatus('completed');

      expect(element.querySelector('[data-field="sets"]')).toBeNull();
      expect(element.querySelector('[data-field="winner"]')).toBeNull();
      expect(element.querySelector('[data-field="goals"] legend')?.textContent).toContain('Goles');
      const homeName = fixture.componentInstance.homeName();
      expect(element.querySelector('[data-goals="home"]')!.getAttribute('aria-label')).toBe(`Goles de ${homeName}`);
      expect(saveButton().disabled).toBeTrue();
      expect(text('.match-result__issue')).toBe('Cargá los goles de los dos lados.');

      setGoals(2, '');
      expect(text('.match-result__issue')).toBe('Los goles y los penales son números enteros de 0 a 99.');
      setGoals(2, 1);
      expect(text('[data-field="outcome"]')).toBe(`Gana ${homeName}`);
      expect(element.querySelector('[data-field="penalties"]')).toBeNull();
      expect(saveButton().disabled).toBeFalse();

      saveButton().click();
      expect(submitted).toEqual([{
        status: 'completed', sets: [], goals: { home: 2, away: 1 }, winnerSide: 'home', courtName: null,
        scheduledAt: null, startedAt: null, finishedAt: null
      }]);
    });

    it('saves an equal score in a group match as a draw ("Empate") without penalties', () => {
      render(goalsDraw(buildGroupsThenKnockoutDraw()), groupMatch);
      setStatus('completed');
      setGoals(1, 1);

      expect(text('[data-field="outcome"]')).toBe('Empate');
      expect(element.querySelector('[data-field="penalties"]')).toBeNull();
      expect(saveButton().disabled).toBeFalse();

      saveButton().click();
      expect(submitted).toEqual([{
        status: 'completed', sets: [], goals: { home: 1, away: 1 }, winnerSide: null, courtName: null,
        scheduledAt: null, startedAt: null, finishedAt: null
      }]);
    });

    it('asks for penalties when a knockout match ends level and decides the winner with them', () => {
      render(goalsDraw(buildKnockoutDraw(4)), 'KO-R1-M1');
      setStatus('completed');
      setGoals(2, 2);

      expect(element.querySelector('[data-field="penalties"]')).not.toBeNull();
      expect(text('[data-field="outcome"]')).toBe('Cargá los penales para definir el ganador.');
      expect(saveButton().disabled).toBeTrue();
      expect(text('.match-result__issue')).toBe('Un empate en eliminación se define por penales: cargá los penales con un ganador.');

      setPenalties(4, 4);
      expect(saveButton().disabled).toBeTrue();
      setPenalties(3, 5);
      const awayName = fixture.componentInstance.awayName();
      expect(text('[data-field="outcome"]')).toBe(`Gana ${awayName} por penales`);
      expect(saveButton().disabled).toBeFalse();

      saveButton().click();
      expect(submitted).toEqual([{
        status: 'completed', sets: [], goals: { home: 2, away: 2 }, penalties: { home: 3, away: 5 }, winnerSide: 'away',
        courtName: null, scheduledAt: null, startedAt: null, finishedAt: null
      }]);

      setGoals(3, 2);
      expect(element.querySelector('[data-field="penalties"]')).toBeNull();
    });

    it('asks only for the winner of a walkover and sends no goals', () => {
      render(goalsDraw(buildKnockoutDraw(4)), 'KO-R1-M1');
      setStatus('walkover');

      expect(element.querySelector('[data-field="goals"]')).toBeNull();
      expect(text('[data-hint="status"]')).toBe('Indicá quién avanza; un W.O. no lleva goles.');
      expect(saveButton().disabled).toBeTrue();
      setWinner('away');
      saveButton().click();
      expect(submitted).toEqual([{
        status: 'walkover', sets: [], winnerSide: 'away', courtName: null, scheduledAt: null, startedAt: null, finishedAt: null
      }]);
    });

    it('keeps the chosen winner of a retired match with the score at the stop', () => {
      render(goalsDraw(buildKnockoutDraw(4)), 'KO-R1-M1');
      setStatus('retired');

      expect(element.querySelector('[data-field="winner"]')).not.toBeNull();
      setWinner('away');
      setGoals(1, 0);
      expect(saveButton().disabled).toBeFalse();
      saveButton().click();
      expect(submitted).toEqual([{
        status: 'retired', sets: [], goals: { home: 1, away: 0 }, winnerSide: 'away', courtName: null,
        scheduledAt: null, startedAt: null, finishedAt: null
      }]);
    });

    it('saves a live score without a winner while scheduled or in progress', () => {
      render(goalsDraw(buildKnockoutDraw(4)), 'KO-R1-M1');
      expect(element.querySelector('[data-field="goals"]')).not.toBeNull();
      expect(saveButton().disabled).toBeFalse();

      setStatus('inProgress');
      expect(element.querySelector('[data-field="winner"]')).toBeNull();
      expect(element.querySelector('[data-field="outcome"]')).toBeNull();
      setGoals(0, 1);
      saveButton().click();
      expect(submitted).toEqual([{
        status: 'inProgress', sets: [], goals: { home: 0, away: 1 }, winnerSide: null, courtName: null,
        scheduledAt: null, startedAt: null, finishedAt: null
      }]);
    });

    it('fills the goals and penalties of a stored result', () => {
      const draw = withResults(goalsDraw(buildKnockoutDraw(4)), {
        'KO-R1-M1': buildMatchResult({ status: 'completed', winnerSide: 'home', goals: { home: 1, away: 1 }, penalties: { home: 5, away: 4 } })
      });
      render(draw, 'KO-R1-M1');

      expect(element.querySelector<HTMLInputElement>('[data-goals="home"]')!.value).toBe('1');
      expect(element.querySelector<HTMLInputElement>('[data-penalties="away"]')!.value).toBe('4');
      expect(saveButton().disabled).toBeFalse();
    });

    it('shows the translated API error of a goal rule', () => {
      render(goalsDraw(buildKnockoutDraw(4)), 'KO-R1-M1', { errorKey: 'draws.errors.results.penalties_not_allowed' });
      expect(text('.match-result__api-error'))
        .toBe('Los penales solo se cargan cuando un partido de eliminación termina empatado.');
    });
  });

  describe('layout (S7, S8)', () => {
    // Karma loads no global stylesheet: the design tokens the layout uses (src/styles/_tokens.scss) are set here.
    let tokens: HTMLStyleElement;

    beforeEach(() => {
      tokens = document.createElement('style');
      tokens.textContent = `:root {
        --zh-space-2xs: 2px; --zh-space-xs: 4px; --zh-space-sm: 8px; --zh-space-md: 16px; --zh-space-lg: 24px;
        --zh-font-size-xs: 0.75rem; --zh-font-size-sm: 0.875rem;
        --zh-radius-sm: 6px; --zh-radius-md: 10px; --zh-radius-lg: 16px;
        --zh-border-subtle: #d4dece; --zh-border-strong: #b8c9b0; --zh-border-focus: #1b6b3a; --zh-primary: #1b6b3a;
        --zh-surface-selected: rgba(27, 107, 58, 0.1); --zh-surface-elevated: #ffffff; --zh-surface-bg: #f7f9f4;
        --zh-text-primary: #1a2e1a; --zh-text-secondary: #4a6349; --zh-text-muted: #7a957a;
      }`;
      document.head.appendChild(tokens);
    });

    afterEach(() => tokens.remove());

    function rect(el: Element): DOMRect {
      return el.getBoundingClientRect();
    }

    function overlaps(a: DOMRect, b: DOMRect): boolean {
      return a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom;
    }

    /** Narrows the dialog like a 360 px phone (overlay and panel padding leave about 280 px of content). */
    function narrow(width = '328px'): void {
      element.querySelector<HTMLElement>('.match-result__panel')!.style.maxWidth = width;
      fixture.detectChanges();
    }

    function statusCards(): HTMLElement[] {
      return Array.from(element.querySelectorAll<HTMLElement>('[data-field="status"] .match-result__choice'));
    }

    function rows(cards: HTMLElement[]): number[] {
      const tops = [...new Set(cards.map(card => Math.round(rect(card).top)))].sort((a, b) => a - b);
      return tops.map(top => cards.filter(card => Math.round(rect(card).top) === top).length);
    }

    function expectNoOverlap(cards: HTMLElement[]): void {
      for (let i = 0; i < cards.length; i++) {
        for (let j = i + 1; j < cards.length; j++) {
          expect(overlaps(rect(cards[i]), rect(cards[j]))).withContext(`cards ${i} and ${j}`).toBeFalse();
        }
      }
    }

    it('marks the selected status with an inset ring that never reaches the next option', () => {
      render(buildEightPairKnockoutDraw(), 'KO-R1-M1');
      const choices = element.querySelector<HTMLElement>('[data-field="status"] .match-result__choices')!;
      const active = element.querySelector<HTMLElement>('[data-field="status"] .match-result__choice--active')!;
      const gaps = getComputedStyle(choices);
      const rowGap = parseFloat(gaps.rowGap);
      const columnGap = parseFloat(gaps.columnGap);
      expect(rowGap).withContext('row gap').toBeGreaterThanOrEqual(8);
      expect(columnGap).withContext('consistent gap').toBe(rowGap);

      const style = getComputedStyle(active);
      expect(style.boxShadow).withContext('selected ring is inset').toContain('inset');
      expect(style.borderTopWidth).toBe('1px');
      expect([style.marginTop, style.marginRight, style.marginBottom, style.marginLeft]).toEqual(['0px', '0px', '0px', '0px']);

      // The keyboard focus ring stays inside half of the gap.
      active.querySelector<HTMLInputElement>('input')!.focus();
      const focused = getComputedStyle(active);
      expect(focused.outlineStyle).withContext('focus ring drawn').toBe('solid');
      expect(parseFloat(focused.outlineOffset) + parseFloat(focused.outlineWidth)).toBeLessThanOrEqual(columnGap / 2);
      expectNoOverlap(statusCards());
    });

    /** Grid columns: every card has the same width and the cards of later rows line up under the first row. */
    function expectEvenColumns(cards: HTMLElement[]): void {
      const widths = cards.map(card => Math.round(rect(card).width));
      expect(new Set(widths).size).withContext(`widths ${widths}`).toBe(1);
      const firstRow = cards.filter(card => Math.round(rect(card).top) === Math.round(rect(cards[0]).top));
      const columns = firstRow.map(card => Math.round(rect(card).left));
      for (const card of cards) expect(columns).toContain(Math.round(rect(card).left));
    }

    it('fits the five statuses in one row when wide and in even rows on a phone', () => {
      render(buildEightPairKnockoutDraw(), 'KO-R1-M1');
      expect(statusCards().length).toBe(5);
      expect(rows(statusCards())).toEqual([5]);
      expectEvenColumns(statusCards());
      expectNoOverlap(statusCards());

      narrow();
      const phone = rows(statusCards());
      expect([[3, 2], [2, 2, 1]]).toContain(phone);
      expectEvenColumns(statusCards());
      expectNoOverlap(statusCards());
      for (const card of statusCards()) {
        expect(card.scrollWidth).withContext(card.textContent!.trim()).toBeLessThanOrEqual(card.clientWidth + 1);
      }
    });

    describe('sets header', () => {
      const HOME = 'Martín Fernández / Nicolás Romero';
      const AWAY = 'Sebastián Gutiérrez / Maximiliano Domínguez';

      function longNamesDraw(): TournamentDraw {
        const draw = buildEightPairKnockoutDraw();
        draw.participants[0] = { ...draw.participants[0], displayName: HOME };
        draw.participants[7] = { ...draw.participants[7], displayName: AWAY };
        return draw;
      }

      function heads(): HTMLElement[] {
        return Array.from(element.querySelectorAll<HTMLElement>('[data-field="sets"] [data-head]'));
      }

      function expectFullNames(): void {
        const [home, away] = heads();
        expect(home.getAttribute('data-head')).toBe('home');
        expect(home.textContent!.replace(/\s+/g, ' ').trim()).toBe('Martín Fernández / Nicolás Romero');
        expect(away.textContent!.replace(/\s+/g, ' ').trim()).toBe('Sebastián Gutiérrez / Maximiliano Domínguez');
        for (const head of [home, away]) {
          const style = getComputedStyle(head);
          expect(style.textOverflow).not.toBe('ellipsis');
          expect(style.whiteSpace).not.toBe('nowrap');
          expect(head.scrollWidth).toBeLessThanOrEqual(head.clientWidth + 1);
          // One player per line.
          expect(head.querySelectorAll('.match-result__sets-player').length).toBe(2);
        }
      }

      function expectAligned(): void {
        const [home, away] = heads().map(rect);
        const column = (side: string) => Array.from(element.querySelectorAll<HTMLElement>(
          `[data-field="sets"] input[data-side="${side}"], [data-field="sets"] input[data-tiebreak="${side}"]`)).map(rect);
        for (const input of column('home')) expect(Math.round(input.left)).toBe(Math.round(home.left));
        for (const input of column('away')) expect(Math.round(input.left)).toBe(Math.round(away.left));
      }

      it('shows the full pair names, one player per line, above aligned set and tie-break inputs', () => {
        render(longNamesDraw(), 'KO-R1-M1');
        setStatus('completed');
        setGames(0, 7, 6);
        expect(element.querySelector('[data-set="0"] input[data-tiebreak="home"]')).not.toBeNull();
        expectFullNames();
        expectAligned();
      });

      it('stacks the set label above the inputs on a phone and keeps the full names', () => {
        render(longNamesDraw(), 'KO-R1-M1');
        narrow();
        setStatus('completed');
        setGames(0, 7, 6);
        expectFullNames();
        expectAligned();
        const label = rect(element.querySelector('[data-set="0"] .match-result__set-label')!);
        const input = rect(element.querySelector('[data-set="0"] input[data-side="home"]')!);
        expect(label.bottom).toBeLessThanOrEqual(input.top + 1);
      });
    });
  });

  it('emits cancelled from the cancel button and the Escape key', () => {
    render(buildEightPairKnockoutDraw(), 'KO-R1-M1');
    element.querySelector<HTMLButtonElement>('[data-action="cancel-result"] button')!.click();
    element.querySelector('.match-result__panel')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(cancelled).toBe(2);
  });
});
