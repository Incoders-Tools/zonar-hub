import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { ScheduleMatchDialogComponent } from './schedule-match-dialog.component';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { ScheduleEntry, ScheduleMatchUpdate } from '../../../../../core/models';
import { ScheduleMatchInfo } from '../../../../../core/services/draw-schedule-rules';
import { chooseZhSelectOption, zhSelectOptions, zhSelectTrigger } from '../../../../../shared/components/zh-select/zh-select.testing';

const MATCH: ScheduleMatchInfo = {
  id: 'KO-R1-M1', roundLabel: 'Semifinales', homeName: 'Gil / Paz', awayName: 'Ruiz / Sosa', participantIds: ['p1', 'p2'], order: 0, roundIndex: 0
};
const COURTS = [{ id: 'court-1', name: 'Central' }, { id: 'court-2', name: 'Lateral' }];
const DAYS = [{ value: '2030-12-06', label: 'Sáb 06/12' }, { value: '2030-12-07', label: 'Dom 07/12' }];
const ENTRY: ScheduleEntry = { matchId: 'KO-R1-M1', courtId: 'court-1', date: '2030-12-06', start: '09:00', end: '10:30', locked: false };

describe('ScheduleMatchDialogComponent', () => {
  let fixture: ComponentFixture<ScheduleMatchDialogComponent>;
  let element: HTMLElement;
  let submitted: ScheduleMatchUpdate[];
  let unscheduled: number;
  let cancelled: number;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [ScheduleMatchDialogComponent, NoopAnimationsModule] }).compileComponents();
  });

  function render(inputs: Record<string, unknown> = {}): void {
    fixture = TestBed.createComponent(ScheduleMatchDialogComponent);
    element = fixture.nativeElement;
    submitted = [];
    unscheduled = 0;
    cancelled = 0;
    fixture.componentInstance.submitted.subscribe(value => submitted.push(value));
    fixture.componentInstance.unscheduled.subscribe(() => unscheduled++);
    fixture.componentInstance.cancelled.subscribe(() => cancelled++);
    fixture.componentRef.setInput('match', MATCH);
    fixture.componentRef.setInput('courts', COURTS);
    fixture.componentRef.setInput('days', DAYS);
    fixture.componentRef.setInput('durationMinutes', 90);
    Object.entries(inputs).forEach(([name, value]) => fixture.componentRef.setInput(name, value));
    fixture.detectChanges();
  }

  const t = (key: string) => TestBed.inject(I18nService).translate(key);
  const button = (action: string) => element.querySelector<HTMLButtonElement>(`[data-action="${action}"] button`);
  const startInput = () => element.querySelector<HTMLInputElement>('[data-field="start"]')!;
  function type(value: string): void {
    startInput().value = value;
    startInput().dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  it('shows the match, the stored court, day and start, the computed end and the lock', () => {
    render({ entry: ENTRY });
    expect(element.querySelector('.schedule-match__round')?.textContent?.trim()).toBe('Semifinales');
    expect(element.querySelector('.schedule-match__names')?.textContent).toContain('Gil / Paz');
    expect(zhSelectTrigger(element, '[id$="-court"]').textContent).toContain('Central');
    expect(zhSelectTrigger(element, '[id$="-date"]').textContent).toContain('Sáb 06/12');
    expect(startInput().value).toBe('09:00');
    expect(element.querySelector('[data-hint="end"]')?.textContent?.trim())
      .toBe(t('adminSchedule.dialog.ends').replace('{end}', '10:30').replace('{minutes}', '90'));
    expect(fixture.componentInstance.form.controls.locked.value).toBeFalse();
    expect(button('unschedule-match')).not.toBeNull();
  });

  it('lists the tournament courts and days', () => {
    render({ entry: ENTRY });
    expect(zhSelectOptions(fixture, zhSelectTrigger(element, '[id$="-court"]')).filter(o => o.value).map(o => o.label)).toEqual(['Central', 'Lateral']);
    expect(zhSelectOptions(fixture, zhSelectTrigger(element, '[id$="-date"]')).filter(o => o.value).map(o => o.label)).toEqual(['Sáb 06/12', 'Dom 07/12']);
  });

  it('emits the move with court, day, start and lock', () => {
    render({ entry: ENTRY });
    chooseZhSelectOption(fixture, zhSelectTrigger(element, '[id$="-court"]'), 'court-2');
    chooseZhSelectOption(fixture, zhSelectTrigger(element, '[id$="-date"]'), '2030-12-07');
    type('19:00');
    element.querySelector<HTMLInputElement>('zh-switch input')!.click();
    fixture.detectChanges();
    button('save-schedule-match')!.click();
    expect(submitted).toEqual([{ courtId: 'court-2', date: '2030-12-07', start: '19:00', locked: true }]);
  });

  it('places an unscheduled match on the shown day, locked, and saves only once court and start are set', () => {
    render({ defaultDate: '2030-12-07' });
    expect(zhSelectTrigger(element, '[id$="-date"]').textContent).toContain('Dom 07/12');
    expect(fixture.componentInstance.form.controls.locked.value).toBeTrue();
    expect(button('unschedule-match')).toBeNull();
    expect(button('save-schedule-match')!.disabled).toBeTrue();
    expect(element.querySelector('[data-hint="save-disabled"]')?.textContent?.trim()).toBe(t('adminSchedule.dialog.disabledHint'));

    chooseZhSelectOption(fixture, zhSelectTrigger(element, '[id$="-court"]'), 'court-1');
    type('18:30');
    expect(button('save-schedule-match')!.disabled).toBeFalse();
    button('save-schedule-match')!.click();
    expect(submitted).toEqual([{ courtId: 'court-1', date: '2030-12-07', start: '18:30', locked: true }]);
  });

  it('shows the translated warnings of the last move and the API error', () => {
    render({ entry: ENTRY, warnings: ['court_busy', 'participant_unavailable'], errorKey: 'schedule.errors.match_not_found' });
    expect(Array.from(element.querySelectorAll('[data-state="match-warnings"] li')).map(li => li.textContent?.trim())).toEqual([
      t('adminSchedule.warnings.court_busy'), t('adminSchedule.warnings.participant_unavailable')
    ]);
    expect(element.querySelector('[role="alert"]')?.textContent?.trim()).toBe(t('schedule.errors.match_not_found'));
  });

  it('unschedules and cancels; nothing runs while saving', () => {
    render({ entry: ENTRY });
    button('unschedule-match')!.click();
    button('cancel-schedule-match')!.click();
    expect([unscheduled, cancelled]).toEqual([1, 1]);

    fixture.componentRef.setInput('saving', true);
    fixture.detectChanges();
    expect(button('save-schedule-match')!.disabled).toBeTrue();
    fixture.componentInstance.unschedule();
    fixture.componentInstance.cancel();
    expect([unscheduled, cancelled]).toEqual([1, 1]);
  });
});
