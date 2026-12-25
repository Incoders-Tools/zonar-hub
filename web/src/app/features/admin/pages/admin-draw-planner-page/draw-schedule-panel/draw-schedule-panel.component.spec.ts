import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { DrawSchedulePanelComponent } from './draw-schedule-panel.component';
import { ApiTournamentScheduleRepository } from '../../../../../core/repositories/api/api-tournament-schedule.repository';
import { ApiTournamentAdminRepository } from '../../../../../core/repositories/api/api-tournament-admin.repository';
import { NotificationService } from '../../../../../core/services/notification.service';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { CourtSlot, ScheduleEntry, Tournament, TournamentSchedule } from '../../../../../core/models';
import { buildKnockoutDraw } from '../../../../../core/models/tournament-draw.testing';
import { chooseZhSelectOption, zhSelectTrigger } from '../../../../../shared/components/zh-select/zh-select.testing';

const tournament = {
  id: 't-1', name: 'Copa Verano', startDate: '2030-12-06', endDate: '2030-12-07', matchDurationMinutes: 90, isPublic: true
} as Tournament;
const COURTS = [{ id: 'court-1', name: 'Central' }, { id: 'court-2', name: 'Lateral' }];
const SLOT: CourtSlot = { courtId: 'court-1', date: '2030-12-06', start: '09:00', end: '13:00' };

function entry(matchId: string, overrides: Partial<ScheduleEntry> = {}): ScheduleEntry {
  return { matchId, courtId: 'court-1', date: '2030-12-06', start: '09:00', end: '10:30', locked: false, ...overrides };
}

const settle = async (fixture: ComponentFixture<unknown>) => {
  for (let i = 0; i < 4; i++) {
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }
};

describe('DrawSchedulePanelComponent', () => {
  let fixture: ComponentFixture<DrawSchedulePanelComponent>;
  let element: HTMLElement;
  let repository: jasmine.SpyObj<ApiTournamentScheduleRepository>;
  let tournaments: jasmine.SpyObj<ApiTournamentAdminRepository>;
  let notifications: jasmine.SpyObj<NotificationService>;

  beforeEach(async () => {
    repository = jasmine.createSpyObj<ApiTournamentScheduleRepository>('ApiTournamentScheduleRepository',
      ['getSlots', 'saveSlots', 'getSchedule', 'generate', 'updateMatch', 'unscheduleMatch']);
    repository.getSlots.and.resolveTo([SLOT]);
    repository.getSchedule.and.resolveTo({ items: [], unplaced: [] });
    tournaments = jasmine.createSpyObj<ApiTournamentAdminRepository>('ApiTournamentAdminRepository', ['update']);
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'warning', 'info']);
    await TestBed.configureTestingModule({
      imports: [DrawSchedulePanelComponent, NoopAnimationsModule],
      providers: [
        { provide: ApiTournamentScheduleRepository, useValue: repository },
        { provide: ApiTournamentAdminRepository, useValue: tournaments },
        { provide: NotificationService, useValue: notifications }
      ]
    }).compileComponents();
  });

  async function render(draw = buildKnockoutDraw(4)): Promise<void> {
    fixture = TestBed.createComponent(DrawSchedulePanelComponent);
    element = fixture.nativeElement;
    fixture.componentRef.setInput('tournament', tournament);
    fixture.componentRef.setInput('draw', { ...draw, status: 'draft' });
    fixture.componentRef.setInput('courts', COURTS);
    fixture.componentRef.setInput('courtsStatus', 'ready');
    fixture.detectChanges();
    await settle(fixture);
  }

  const t = (key: string) => TestBed.inject(I18nService).translate(key);
  const text = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const button = (action: string) => element.querySelector<HTMLButtonElement>(`[data-action="${action}"] button, button[data-action="${action}"]`);
  async function click(action: string): Promise<void> {
    const target = button(action);
    if (!target) throw new Error(`${action} not rendered`);
    target.click();
    await settle(fixture);
  }

  it('reads the slots and the schedule of the tournament and explains that nothing is scheduled yet', async () => {
    await render();
    expect(repository.getSlots).toHaveBeenCalledOnceWith('t-1');
    expect(repository.getSchedule).toHaveBeenCalledOnceWith('t-1');
    expect(text('[data-field="schedule-summary"]')).toBe(t('adminSchedule.schedule.summary').replace('{scheduled}', '0').replace('{total}', '3'));
    expect(text('app-empty-state')).toContain(t('adminSchedule.schedule.empty'));
    expect(text('[data-hint="schedule-publication"]')).toContain(t('adminSchedule.hints.draft'));
    expect(element.querySelector('zh-court-slots-editor [data-window]')).not.toBeNull();
  });

  it('shows the load error with a retry', async () => {
    repository.getSlots.and.rejectWith(new Error('tournaments.errors.forbidden'));
    await render();
    expect(text('app-error-state')).toContain(t('tournaments.errors.forbidden'));
    repository.getSlots.and.resolveTo([]);
    element.querySelector<HTMLButtonElement>('app-error-state button')!.click();
    await settle(fixture);
    expect(element.querySelector('app-error-state')).toBeNull();
  });

  it('saves the match duration on the tournament after validating 15–300', async () => {
    tournaments.update.and.resolveTo({ ...tournament, matchDurationMinutes: 75 });
    await render();
    const input = element.querySelector<HTMLInputElement>('#draw-schedule-duration')!;
    expect(input.value).toBe('90');
    expect(button('save-duration')!.disabled).toBeTrue();

    input.value = '301';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(text('[data-error="duration"]')).toBe(t('adminSchedule.duration.invalid'));
    expect(button('save-duration')!.disabled).toBeTrue();

    input.value = '75';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await click('save-duration');
    expect(tournaments.update).toHaveBeenCalledOnceWith('t-1', { matchDurationMinutes: 75 });
    expect(notifications.success).toHaveBeenCalledWith('adminSchedule.duration.saved');
  });

  it('saves the court slots with PUT and shows a refusal inside the editor', async () => {
    repository.saveSlots.and.rejectWith(new Error('schedule.errors.invalid_slots'));
    await render();
    element.querySelector<HTMLButtonElement>('[data-court="court-2"] [data-preset="night"]')!.click();
    fixture.detectChanges();
    await click('save-slots');
    expect(repository.saveSlots).toHaveBeenCalledOnceWith('t-1', [SLOT, { courtId: 'court-2', date: '2030-12-06', start: '19:00', end: '23:00' }]);
    expect(text('[data-state="save-error"]')).toBe(t('schedule.errors.invalid_slots'));

    repository.saveSlots.and.callFake(async (_id, slots) => slots);
    await click('save-slots');
    expect(notifications.success).toHaveBeenCalledWith('adminSchedule.slots.saved');
    expect(element.querySelector('[data-state="save-error"]')).toBeNull();
  });

  it('cannot generate without slots and explains why', async () => {
    repository.getSlots.and.resolveTo([]);
    await render();
    expect(button('generate-schedule')!.disabled).toBeTrue();
    expect(text('[data-hint="generate-blocked"]')).toBe(t('adminSchedule.generate.noSlots'));
  });

  it('generates keeping locked matches by default, draws the timeline and lists the unplaced matches with translated reasons', async () => {
    const generated: TournamentSchedule = {
      items: [entry('KO-R1-M1', { locked: true }), entry('KO-R1-M2', { courtId: 'court-2' })],
      unplaced: [{ matchId: 'KO-R2-M1', reason: 'waiting_for_previous_round' }]
    };
    repository.generate.and.resolveTo(generated);
    await render();

    await click('generate-schedule');

    expect(repository.generate).toHaveBeenCalledOnceWith('t-1', true);
    expect(notifications.warning).toHaveBeenCalledWith(t('adminSchedule.generate.done').replace('{scheduled}', '2').replace('{unplaced}', '1'));
    expect(text('[data-field="schedule-summary"]')).toBe(t('adminSchedule.schedule.summary').replace('{scheduled}', '2').replace('{total}', '3'));
    const block = element.querySelector<HTMLElement>('.zst__block[data-match="KO-R1-M1"]')!;
    expect(block.textContent).toContain('Gómez / Pérez');
    expect(block.textContent).toContain('Semifinales');
    expect(block.querySelector('[data-icon="locked"]')).not.toBeNull();
    expect(element.querySelector('.zst__lane[data-court="court-2"] [data-match="KO-R1-M2"]')).not.toBeNull();

    const unplaced = element.querySelector<HTMLElement>('[data-unplaced="KO-R2-M1"]')!;
    expect(unplaced.querySelector('[data-reason]')?.textContent?.trim()).toBe(t('adminSchedule.unplaced.reasons.waiting_for_previous_round'));
    expect(unplaced.textContent).toContain(t('bracket.round.final'));
  });

  it('regenerates every match when "Mantener los partidos fijados" is off', async () => {
    repository.generate.and.resolveTo({ items: [entry('KO-R1-M1'), entry('KO-R1-M2', { start: '10:30', end: '12:00' }), entry('KO-R2-M1', { start: '12:00', end: '13:30' })], unplaced: [] });
    await render();
    element.querySelector<HTMLInputElement>('#draw-schedule-keep-locked')!.click();
    fixture.detectChanges();
    await click('generate-schedule');
    expect(repository.generate).toHaveBeenCalledOnceWith('t-1', false);
    expect(notifications.success).toHaveBeenCalledWith(t('adminSchedule.generate.done').replace('{scheduled}', '3').replace('{unplaced}', '0'));
    expect(element.querySelector('[data-state="unplaced"]')).toBeNull();
  });

  it('highlights matches that clash on a court', async () => {
    repository.getSchedule.and.resolveTo({ items: [entry('KO-R1-M1'), entry('KO-R1-M2', { start: '10:00', end: '11:30' })], unplaced: [] });
    await render();
    expect(element.querySelector('.zst__block[data-match="KO-R1-M1"]')?.classList).toContain('zst__block--flagged');
    expect(text('[data-state="conflicts"]')).toContain(t('adminSchedule.schedule.conflicts').replace('{count}', '2'));
  });

  it('moves a match from the timeline, keeps it saved and shows the returned warnings without blocking', async () => {
    repository.getSchedule.and.resolveTo({ items: [entry('KO-R1-M1'), entry('KO-R1-M2', { courtId: 'court-2' })], unplaced: [] });
    repository.updateMatch.and.resolveTo({
      entry: entry('KO-R1-M1', { courtId: 'court-2', date: '2030-12-07', start: '19:00', end: '20:30', locked: true }),
      warnings: ['outside_slot', 'participant_unavailable']
    });
    await render();

    element.querySelector<HTMLButtonElement>('.zst__block[data-match="KO-R1-M1"]')!.click();
    fixture.detectChanges();
    const dialog = element.querySelector<HTMLElement>('app-schedule-match-dialog')!;
    expect(dialog).not.toBeNull();
    chooseZhSelectOption(fixture, zhSelectTrigger(dialog, '[id$="-court"]'), 'court-2');
    chooseZhSelectOption(fixture, zhSelectTrigger(dialog, '[id$="-date"]'), '2030-12-07');
    const start = dialog.querySelector<HTMLInputElement>('[data-field="start"]')!;
    start.value = '19:00';
    start.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await click('save-schedule-match');

    expect(repository.updateMatch).toHaveBeenCalledOnceWith('t-1', 'KO-R1-M1', { courtId: 'court-2', date: '2030-12-07', start: '19:00', locked: false });
    expect(element.querySelector('app-schedule-match-dialog')).toBeNull();
    expect(notifications.warning).toHaveBeenCalledWith('adminSchedule.dialog.savedWithWarnings');
    expect(Array.from(element.querySelectorAll('[data-state="last-warnings"] li')).map(li => li.textContent?.trim())).toEqual([
      t('adminSchedule.warnings.outside_slot'), t('adminSchedule.warnings.participant_unavailable')
    ]);
    // The day of the move is shown, with the match flagged on its new court
    const moved = element.querySelector<HTMLElement>('.zst__lane[data-court="court-2"] .zst__block[data-match="KO-R1-M1"]')!;
    expect(moved.classList).toContain('zst__block--flagged');
    expect(moved.querySelector('[data-icon="locked"]')).not.toBeNull();

    // Reopening the match shows its warnings in the dialog
    moved.click();
    fixture.detectChanges();
    expect(element.querySelectorAll('[data-state="match-warnings"] li').length).toBe(2);
  });

  it('keeps the dialog open with the translated error when the move fails', async () => {
    repository.getSchedule.and.resolveTo({ items: [entry('KO-R1-M1')], unplaced: [] });
    repository.updateMatch.and.rejectWith(new Error('schedule.errors.match_not_found'));
    await render();
    element.querySelector<HTMLButtonElement>('.zst__block[data-match="KO-R1-M1"]')!.click();
    fixture.detectChanges();
    await click('save-schedule-match');
    expect(element.querySelector('app-schedule-match-dialog [role="alert"]')?.textContent?.trim()).toBe(t('schedule.errors.match_not_found'));
  });

  it('places an unplaced match from its list and unschedules a scheduled one', async () => {
    repository.getSchedule.and.resolveTo({ items: [entry('KO-R1-M1')], unplaced: [{ matchId: 'KO-R1-M2', reason: 'participant_unavailable' }] });
    repository.updateMatch.and.resolveTo({ entry: entry('KO-R1-M2', { start: '10:30', end: '12:00', locked: true }), warnings: [] });
    repository.unscheduleMatch.and.resolveTo();
    await render();
    expect(text('[data-unplaced="KO-R1-M2"] [data-reason]')).toBe(t('adminSchedule.unplaced.reasons.participant_unavailable'));

    element.querySelector<HTMLButtonElement>('[data-unplaced="KO-R1-M2"] [data-action="place-match"]')!.click();
    fixture.detectChanges();
    const dialog = element.querySelector<HTMLElement>('app-schedule-match-dialog')!;
    chooseZhSelectOption(fixture, zhSelectTrigger(dialog, '[id$="-court"]'), 'court-1');
    const start = dialog.querySelector<HTMLInputElement>('[data-field="start"]')!;
    start.value = '10:30';
    start.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await click('save-schedule-match');
    expect(repository.updateMatch).toHaveBeenCalledOnceWith('t-1', 'KO-R1-M2', { courtId: 'court-1', date: '2030-12-06', start: '10:30', locked: true });
    expect(notifications.success).toHaveBeenCalledWith('adminSchedule.dialog.saved');
    expect(element.querySelector('[data-unplaced="KO-R1-M2"]')).toBeNull();

    element.querySelector<HTMLButtonElement>('.zst__block[data-match="KO-R1-M1"]')!.click();
    fixture.detectChanges();
    await click('unschedule-match');
    expect(repository.unscheduleMatch).toHaveBeenCalledOnceWith('t-1', 'KO-R1-M1');
    expect(element.querySelector('.zst__block[data-match="KO-R1-M1"]')).toBeNull();
    expect(text('[data-unplaced="KO-R1-M1"] [data-reason]')).toBe(t('adminSchedule.unplaced.reasons.not_scheduled'));
  });
});
