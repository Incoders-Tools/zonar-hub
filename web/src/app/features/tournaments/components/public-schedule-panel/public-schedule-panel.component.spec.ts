import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PublicScheduleItem } from '../../../../core/models/public-tournament.model';
import { PublicTournamentService } from '../../../../core/services/public-tournament.service';
import { PublicSchedulePanelComponent } from './public-schedule-panel.component';
import { scheduleRoundLabel } from './public-schedule.view';

@Component({
  standalone: true,
  imports: [PublicSchedulePanelComponent],
  template: `
    <app-public-schedule-panel [slug]="slug()" [refreshToken]="token()">
      <p class="host-empty">empty state of the host</p>
    </app-public-schedule-panel>
  `
})
class HostComponent {
  readonly slug = signal('open-norte');
  readonly token = signal<unknown>(1);
}

function item(overrides: Partial<PublicScheduleItem>): PublicScheduleItem {
  return {
    matchId: 'KO-R1-M1',
    roundName: 'quarterfinal',
    date: '2026-12-26',
    start: '18:30',
    courtName: 'Cancha 2',
    participants: ['Gómez / Pérez', 'Club Sur'],
    result: null,
    ...overrides
  };
}

const SCHEDULE: PublicScheduleItem[] = [
  item({
    matchId: 'KO-R1-M1', start: '09:00', courtName: 'Central',
    result: { status: 'completed', sets: [{ home: 6, away: 4 }, { home: 7, away: 6, tiebreak: { home: 7, away: 5 } }], winnerSide: 'away' }
  }),
  item({ matchId: 'KO-R1-M2', start: '18:30', courtName: 'Cancha 2', result: { status: 'inProgress', sets: [{ home: 3, away: 2 }], winnerSide: null } }),
  item({ matchId: 'KO-R2-M1', roundName: 'final', date: '2026-12-27', start: '10:00', courtName: null, participants: ['Gómez / Pérez'] })
];

describe('PublicSchedulePanelComponent (match scheduling S5)', () => {
  let fixture: ComponentFixture<HostComponent>;
  let element: HTMLElement;
  let getSchedule: jasmine.Spy<(slug: string) => Promise<PublicScheduleItem[]>>;

  const text = (node: Element | null | undefined) => (node?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const all = (selector: string) => Array.from(element.querySelectorAll(selector));

  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(HostComponent);
    element = fixture.nativeElement;
    fixture.detectChanges();
    await settle();
  }

  beforeEach(async () => {
    getSchedule = jasmine.createSpy('getSchedule');
    await TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [{ provide: PublicTournamentService, useValue: { getSchedule } }]
    }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
  });

  it('shows the loading state while the schedule is requested by slug', async () => {
    getSchedule.and.returnValue(new Promise(() => undefined));
    fixture = TestBed.createComponent(HostComponent);
    element = fixture.nativeElement;
    fixture.detectChanges();

    expect(getSchedule).toHaveBeenCalledOnceWith('open-norte');
    expect(element.querySelector('app-loading-state')).not.toBeNull();
  });

  it('groups the matches by day with the day header, time, court, round, participants and result', async () => {
    getSchedule.and.resolveTo(SCHEDULE);
    await render();

    const days = all('.schedule-day');
    expect(days.map(day => day.getAttribute('data-date'))).toEqual(['2026-12-26', '2026-12-27']);
    expect(text(days[0].querySelector('.schedule-day__label'))).toBe('Sábado, 26 de diciembre');
    expect(text(days[0].querySelector('.schedule-day__count'))).toBe('2 partidos');
    expect(text(days[1].querySelector('.schedule-day__count'))).toBe('1 partido');
    expect(text(element.querySelector('.public-schedule__total'))).toBe('3 partidos');

    const [played, live] = Array.from(days[0].querySelectorAll('.schedule-match'));
    expect(text(played.querySelector('.schedule-match__time'))).toBe('09:00');
    expect(played.querySelector('.schedule-match__time')?.getAttribute('datetime')).toBe('2026-12-26T09:00');
    expect(text(played.querySelector('.schedule-match__court-name'))).toBe('Central');
    expect(text(played.querySelector('.schedule-match__round'))).toBe('Cuartos de final');
    const sides = Array.from(played.querySelectorAll('.schedule-match__side'));
    expect(text(sides[0])).toBe('Gómez / Pérez');
    expect(sides[1].classList).toContain('schedule-match__side--winner');
    expect(text(sides[1].querySelector('.schedule-match__sr-only'))).toBe('(Ganador)');
    expect(sides[1].querySelector('.schedule-match__winner-icon')?.getAttribute('aria-hidden')).toBe('true');
    expect(text(played.querySelector('.schedule-match__status'))).toBe('Finalizado');
    expect(text(played.querySelector('.schedule-match__score'))).toBe('6-4, 7-6(7-5)');

    expect(live.getAttribute('data-status')).toBe('inProgress');
    expect(text(live.querySelector('.schedule-match__status'))).toBe('En juego');

    const final = days[1].querySelector('.schedule-match')!;
    expect(text(final.querySelector('.schedule-match__round'))).toBe('Final');
    expect(final.querySelector('.schedule-match__court')).toBeNull();
    expect(text(final.querySelector('.schedule-match__side--pending'))).toBe('Por definir');
    expect(text(final.querySelector('.schedule-match__pending'))).toBe('Por jugar');
  });

  it('shows goal results as goals, a level group match as a draw and a shoot-out as penalties (standings statistics S3)', async () => {
    getSchedule.and.resolveTo([
      item({ matchId: 'KO-R1-M1', start: '09:00', result: { status: 'completed', sets: [], winnerSide: 'home', goals: { home: 2, away: 1 } } }),
      item({ matchId: 'G-A-R1-M1', roundName: 'matchday', start: '10:00', result: { status: 'completed', sets: [], winnerSide: null, goals: { home: 1, away: 1 } } }),
      item({
        matchId: 'KO-R1-M2', start: '11:00',
        result: { status: 'completed', sets: [], winnerSide: 'away', goals: { home: 2, away: 2 }, penalties: { home: 3, away: 4 } }
      }),
      item({ matchId: 'KO-R1-M3', start: '12:00', result: { status: 'inProgress', sets: [], winnerSide: null, goals: { home: 0, away: 0 } } })
    ]);
    await render();

    const [won, drawn, shootOut, live] = all('.schedule-match');
    expect(text(won.querySelector('.schedule-match__score'))).toBe('2 – 1');
    expect(won.querySelector('.schedule-match__draw')).toBeNull();
    expect(won.querySelectorAll('.schedule-match__side')[0].classList).toContain('schedule-match__side--winner');

    expect(text(drawn.querySelector('.schedule-match__score'))).toBe('1 – 1');
    expect(text(drawn.querySelector('.schedule-match__draw'))).toBe('Empate');
    expect(drawn.querySelector('.schedule-match__side--winner')).toBeNull();

    expect(text(shootOut.querySelector('.schedule-match__score'))).toBe('2 – 2 (3–4 pen.)');
    expect(shootOut.querySelector('.schedule-match__draw')).toBeNull();
    expect(shootOut.querySelectorAll('.schedule-match__side')[1].classList).toContain('schedule-match__side--winner');

    expect(text(live.querySelector('.schedule-match__score'))).withContext('live score, not a draw yet').toBe('0 – 0');
    expect(live.querySelector('.schedule-match__draw')).toBeNull();
  });

  it('keeps set results as sets, without a draw label', async () => {
    getSchedule.and.resolveTo(SCHEDULE.slice(0, 2));
    await render();

    const [played, live] = all('.schedule-match');
    expect(text(played.querySelector('.schedule-match__score'))).toBe('6-4, 7-6(7-5)');
    expect(text(live.querySelector('.schedule-match__score'))).toBe('3-2');
    expect(element.querySelector('.schedule-match__draw')).toBeNull();
  });

  it('filters by day and goes back to every day', async () => {
    getSchedule.and.resolveTo(SCHEDULE);
    await render();

    const buttons = all('.public-schedule__day') as HTMLButtonElement[];
    expect(buttons.map(text)).toEqual(['Todos los días', 'Sáb 26/12 2', 'Dom 27/12 1']);
    expect(buttons[0].getAttribute('aria-pressed')).toBe('true');
    expect(buttons[2].getAttribute('aria-label')).toBe('Domingo, 27 de diciembre');
    expect(element.querySelector('.public-schedule__filter')?.getAttribute('aria-label')).toBe('Filtrar por día');

    buttons[2].click();
    fixture.detectChanges();
    expect(all('.schedule-day').map(day => day.getAttribute('data-date'))).toEqual(['2026-12-27']);
    expect(buttons[2].getAttribute('aria-pressed')).toBe('true');
    expect(buttons[0].getAttribute('aria-pressed')).toBe('false');

    buttons[0].click();
    fixture.detectChanges();
    expect(all('.schedule-day').length).toBe(2);
  });

  it('shows no day filter when the schedule fits in one day', async () => {
    getSchedule.and.resolveTo(SCHEDULE.slice(0, 2));
    await render();

    expect(element.querySelector('.public-schedule__filter')).toBeNull();
    expect(all('.schedule-match').length).toBe(2);
  });

  it('shows the host empty state while nothing is scheduled', async () => {
    getSchedule.and.resolveTo([]);
    await render();

    expect(text(element.querySelector('.host-empty'))).toBe('empty state of the host');
    expect(element.querySelector('.public-schedule')).toBeNull();
  });

  it('shows the error state with a retry that requests the schedule again', async () => {
    getSchedule.and.rejectWith(new Error('common.networkUnavailable'));
    await render();

    expect(element.querySelector('app-error-state')).not.toBeNull();
    getSchedule.and.resolveTo(SCHEDULE);
    (element.querySelector('app-error-state button') as HTMLButtonElement).click();
    await settle();

    expect(getSchedule).toHaveBeenCalledTimes(2);
    expect(all('.schedule-match').length).toBe(3);
  });

  it('reloads quietly when the refresh token changes and keeps the last schedule if that fails', async () => {
    getSchedule.and.resolveTo(SCHEDULE.slice(0, 1));
    await render();

    let resolve!: (items: PublicScheduleItem[]) => void;
    getSchedule.and.returnValue(new Promise(done => (resolve = done)));
    fixture.componentInstance.token.set(2);
    fixture.detectChanges();
    expect(element.querySelector('app-loading-state')).toBeNull();
    expect(all('.schedule-match').length).toBe(1);
    resolve(SCHEDULE);
    await settle();
    expect(all('.schedule-match').length).toBe(3);

    getSchedule.and.rejectWith(new Error('common.networkUnavailable'));
    fixture.componentInstance.token.set(3);
    fixture.detectChanges();
    await settle();
    expect(element.querySelector('app-error-state')).toBeNull();
    expect(all('.schedule-match').length).toBe(3);
    expect(getSchedule).toHaveBeenCalledTimes(3);
  });

  it('follows the active locale', async () => {
    getSchedule.and.resolveTo(SCHEDULE);
    TestBed.inject(I18nService).setLocale('en');
    await render();

    expect(text(element.querySelector('.schedule-day__label'))).toBe('Saturday, December 26');
    expect(text(element.querySelector('.schedule-match__time'))).toBe('09:00 AM');
    expect(text(all('.public-schedule__day')[1])).toBe('Sat 12/26 2');
  });

  describe('round labels', () => {
    const t = (key: string) => TestBed.inject(I18nService).translate(key);

    it('names group and round robin matches by their matchday, knockout matches by their round', () => {
      expect(scheduleRoundLabel({ matchId: 'G-A-R2-M1', roundName: 'matchday' }, t)).toBe('Grupo A · Fecha 2');
      expect(scheduleRoundLabel({ matchId: 'RR-R3-M2', roundName: 'matchday' }, t)).toBe('Fecha 3');
      expect(scheduleRoundLabel({ matchId: 'KO-R1-M1', roundName: 'round_of_16' }, t)).toBe('Ronda de 16');
      expect(scheduleRoundLabel({ matchId: 'KO-R3-M1', roundName: 'semifinal' }, t)).toBe('Semifinales');
      expect(scheduleRoundLabel({ matchId: 'KO-R4-M2', roundName: 'third_place' }, t)).toBe('Tercer puesto');
      expect(scheduleRoundLabel({ matchId: 'KO-R2-M1', roundName: '' }, t)).toBe('Ronda 2');
      expect(scheduleRoundLabel({ matchId: 'X', roundName: 'Repechaje' }, t)).toBe('Repechaje');
    });
  });
});
