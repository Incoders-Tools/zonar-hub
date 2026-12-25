import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CourtSlotsEditorComponent } from './court-slots-editor.component';
import { I18nService } from '../../../core/i18n/i18n.service';
import { CourtSlot } from '../../../core/models/tournament-schedule.model';

const DAYS = ['2030-12-06', '2030-12-07', '2030-12-08'];
const COURTS = [{ id: 'court-1', name: 'Central' }, { id: 'court-2', name: 'Lateral' }];

describe('CourtSlotsEditorComponent', () => {
  let fixture: ComponentFixture<CourtSlotsEditorComponent>;
  let component: CourtSlotsEditorComponent;
  let element: HTMLElement;
  let saved: CourtSlot[][];

  async function render(slots: CourtSlot[] = [], inputs: Record<string, unknown> = {}): Promise<void> {
    fixture = TestBed.createComponent(CourtSlotsEditorComponent);
    component = fixture.componentInstance;
    element = fixture.nativeElement;
    saved = [];
    component.saved.subscribe(value => saved.push(value));
    fixture.componentRef.setInput('days', DAYS);
    fixture.componentRef.setInput('courts', COURTS);
    fixture.componentRef.setInput('slots', slots);
    Object.entries(inputs).forEach(([name, value]) => fixture.componentRef.setInput(name, value));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const t = (key: string) => TestBed.inject(I18nService).translate(key);
  const court = (id: string) => element.querySelector<HTMLElement>(`[data-court="${id}"]`)!;
  const windows = (id: string) => Array.from(court(id).querySelectorAll<HTMLElement>('[data-window]'));
  const times = (id: string) => windows(id).map(row =>
    `${row.querySelector<HTMLInputElement>('[data-field="start"]')!.value}-${row.querySelector<HTMLInputElement>('[data-field="end"]')!.value}`);
  const saveButton = () => element.querySelector<HTMLButtonElement>('[data-action="save-slots"] button')!;
  function click(selector: string, root: ParentNode = element): void {
    const target = root.querySelector<HTMLElement>(selector);
    if (!target) throw new Error(`${selector} not rendered`);
    target.click();
    fixture.detectChanges();
  }
  function type(input: HTMLInputElement, value: string): void {
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }
  function chooseChip(field: string, value: string): void {
    const input = element.querySelector<HTMLInputElement>(`[data-field="${field}"] [data-value="${value}"] input`)!;
    input.click();
    fixture.detectChanges();
  }

  it('shows the first day with one lane per court, each empty, and nothing to save yet', async () => {
    await render();
    expect(element.querySelector('[data-field="slot-day"] .zh-option-card--selected')?.getAttribute('data-value')).toBe('2030-12-06');
    expect(Array.from(element.querySelectorAll('.zcs__court-name')).map(node => node.textContent?.trim())).toEqual(['Central', 'Lateral']);
    expect(court('court-1').querySelector('[data-state="court-empty"]')?.textContent?.trim()).toBe(t('courtSlotsEditor.courtEmpty'));
    expect(element.querySelector('[data-state="saved"]')?.textContent?.trim()).toBe(t('courtSlotsEditor.noChanges'));
    expect(saveButton().disabled).toBeTrue();
  });

  it('shows the stored windows of the selected day only, by start time', async () => {
    await render([
      { courtId: 'court-1', date: '2030-12-06', start: '19:00', end: '23:00' },
      { courtId: 'court-1', date: '2030-12-06', start: '09:00', end: '13:00' },
      { courtId: 'court-1', date: '2030-12-07', start: '14:00', end: '19:00' }
    ]);
    expect(times('court-1')).toEqual(['09:00-13:00', '19:00-23:00']);
    chooseChip('slot-day', '2030-12-07');
    expect(times('court-1')).toEqual(['14:00-19:00']);
    expect(element.querySelector('[data-field="slot-day"] [data-value="2030-12-06"] .zh-option-card__badge')?.textContent).toBe('2');
  });

  it('adds the translated presets to one court or to every court, without repeating an identical window', async () => {
    await render();
    expect(Array.from(court('court-1').querySelectorAll('[data-preset]')).map(node => node.textContent?.trim())).toEqual([
      t('courtSlotsEditor.presets.morning'), t('courtSlotsEditor.presets.afternoon'), t('courtSlotsEditor.presets.night'), t('courtSlotsEditor.presets.allDay')
    ]);
    click('[data-preset="morning"]', court('court-1'));
    click('[data-preset="morning"]', court('court-1'));
    expect(times('court-1')).toEqual(['09:00-13:00']);
    expect(times('court-2')).toEqual([]);

    click('.zcs__bulk [data-preset="night"]');
    expect(times('court-1')).toEqual(['09:00-13:00', '19:00-23:00']);
    expect(times('court-2')).toEqual(['19:00-23:00']);
  });

  it('adds a window after the last one of the court and removes a window', async () => {
    await render([{ courtId: 'court-2', date: '2030-12-06', start: '09:00', end: '13:00' }]);
    click('[data-action="add-window"]', court('court-2'));
    expect(times('court-2')).toEqual(['09:00-13:00', '13:00-17:00']);
    click('[data-action="remove-window"]', court('court-2'));
    expect(times('court-2')).toEqual(['13:00-17:00']);
    expect(court('court-2').querySelector('[data-action="remove-window"]')?.getAttribute('aria-label'))
      .toBe(t('courtSlotsEditor.remove').replace('{court}', 'Lateral'));
  });

  it('refuses a start not before the end and an overlap with translated messages, and blocks the save', async () => {
    await render();
    click('[data-preset="morning"]', court('court-1'));
    click('[data-preset="afternoon"]', court('court-1'));
    const [first, second] = windows('court-1');

    type(first.querySelector<HTMLInputElement>('[data-field="end"]')!, '08:00');
    expect(first.querySelector('[role="alert"]')?.textContent?.trim()).toBe(t('courtSlotsEditor.issues.invalidRange'));
    expect(first.querySelector('[data-field="end"]')?.getAttribute('aria-invalid')).toBe('true');
    expect(saveButton().disabled).toBeTrue();

    type(first.querySelector<HTMLInputElement>('[data-field="end"]')!, '15:00');
    expect(first.querySelector('[role="alert"]')?.textContent?.trim()).toBe(t('courtSlotsEditor.issues.overlap'));
    expect(second.querySelector('[role="alert"]')?.textContent?.trim()).toBe(t('courtSlotsEditor.issues.overlap'));
    expect(element.querySelector('[data-state="slot-issues"]')?.textContent?.trim())
      .toBe(t('courtSlotsEditor.issueCount').replace('{count}', '2').replace('{days}', component.dayLabel('2030-12-06')));
    saveButton().click();
    expect(saved).toEqual([]);

    type(first.querySelector<HTMLInputElement>('[data-field="end"]')!, '14:00');
    expect(element.querySelector('[data-state="slot-issues"]')).toBeNull();
    expect(saveButton().disabled).toBeFalse();
  });

  it('copies the selected day to the chosen days, replacing their windows', async () => {
    await render([
      { courtId: 'court-1', date: '2030-12-06', start: '09:00', end: '13:00' },
      { courtId: 'court-2', date: '2030-12-06', start: '19:00', end: '23:00' },
      { courtId: 'court-1', date: '2030-12-08', start: '14:00', end: '19:00' }
    ]);
    const copy = () => element.querySelector<HTMLButtonElement>('[data-action="copy-day"] button')!;
    expect(copy().disabled).toBeTrue();
    expect(Array.from(element.querySelectorAll('[data-field="copy-targets"] [data-value]')).map(node => node.getAttribute('data-value')))
      .toEqual(['2030-12-07', '2030-12-08']);

    chooseChip('copy-targets', '2030-12-08');
    copy().click();
    fixture.detectChanges();
    chooseChip('slot-day', '2030-12-08');
    expect(times('court-1')).toEqual(['09:00-13:00']);
    expect(times('court-2')).toEqual(['19:00-23:00']);
    chooseChip('slot-day', '2030-12-07');
    expect(times('court-1')).toEqual([]);
  });

  it('emits the whole set sorted by day, court and time when saved', async () => {
    await render([{ courtId: 'court-2', date: '2030-12-07', start: '19:00', end: '23:00' }]);
    click('[data-preset="morning"]', court('court-1'));
    saveButton().click();
    expect(saved).toEqual([[
      { courtId: 'court-1', date: '2030-12-06', start: '09:00', end: '13:00' },
      { courtId: 'court-2', date: '2030-12-07', start: '19:00', end: '23:00' }
    ]]);
  });

  it('starts again from a new stored set and shows the save state and error from the host', async () => {
    await render();
    click('[data-preset="morning"]', court('court-1'));
    fixture.componentRef.setInput('errorKey', 'schedule.errors.invalid_slots');
    fixture.componentRef.setInput('saving', true);
    fixture.detectChanges();
    expect(element.querySelector('[data-state="save-error"]')?.textContent?.trim()).toBe(t('schedule.errors.invalid_slots'));
    expect(saveButton().disabled).toBeTrue();

    fixture.componentRef.setInput('saving', false);
    fixture.componentRef.setInput('slots', [{ courtId: 'court-2', date: '2030-12-06', start: '14:00', end: '19:00' }]);
    fixture.detectChanges();
    expect(times('court-1')).toEqual([]);
    expect(times('court-2')).toEqual(['14:00-19:00']);
    expect(saveButton().disabled).toBeTrue();
  });

  it('offers to remove stored windows of courts or days the tournament no longer has', async () => {
    await render([
      { courtId: 'court-9', date: '2030-12-06', start: '09:00', end: '13:00' },
      { courtId: 'court-1', date: '2030-12-20', start: '09:00', end: '13:00' },
      { courtId: 'court-1', date: '2030-12-06', start: '14:00', end: '19:00' }
    ]);
    expect(saveButton().disabled).toBeTrue();
    click('[data-action="remove-stale"]');
    expect(element.querySelector('[data-action="remove-stale"]')).toBeNull();
    saveButton().click();
    expect(saved).toEqual([[{ courtId: 'court-1', date: '2030-12-06', start: '14:00', end: '19:00' }]]);
  });

  it('explains why nothing can be edited without tournament days or courts', async () => {
    await render([], { days: [] });
    expect(element.querySelector('[data-state="no-days"]')?.textContent).toContain(t('courtSlotsEditor.noDays'));
    fixture.componentRef.setInput('days', DAYS);
    fixture.componentRef.setInput('courts', []);
    fixture.detectChanges();
    expect(element.querySelector('[data-state="no-courts"]')?.textContent).toContain(t('courtSlotsEditor.noCourts'));
    expect(element.querySelector('[data-action="save-slots"]')).toBeNull();
  });
});
