import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ScheduleTimelineBlock, ScheduleTimelineComponent } from './schedule-timeline.component';
import { I18nService } from '../../../core/i18n/i18n.service';

const COURTS = [{ id: 'court-1', name: 'Central' }, { id: 'court-2', name: 'Lateral' }];

function block(id: string, overrides: Partial<ScheduleTimelineBlock> = {}): ScheduleTimelineBlock {
  return {
    id, courtId: 'court-1', start: '09:00', end: '10:30', title: 'Semifinales', detail: 'Gil / Paz vs Ruiz / Sosa',
    locked: false, flagged: false, tone: 0, ...overrides
  };
}

describe('ScheduleTimelineComponent', () => {
  let fixture: ComponentFixture<ScheduleTimelineComponent>;
  let element: HTMLElement;
  let selected: string[];

  function render(blocks: ScheduleTimelineBlock[], windows = [{ courtId: 'court-1', start: '09:00', end: '13:00' }]): void {
    fixture = TestBed.createComponent(ScheduleTimelineComponent);
    element = fixture.nativeElement;
    selected = [];
    fixture.componentInstance.blockSelected.subscribe(id => selected.push(id));
    fixture.componentRef.setInput('courts', COURTS);
    fixture.componentRef.setInput('blocks', blocks);
    fixture.componentRef.setInput('windows', windows);
    fixture.componentRef.setInput('label', 'Cronograma del sáb 06/12');
    fixture.detectChanges();
  }

  const lane = (courtId: string) => element.querySelector<HTMLElement>(`.zst__lane[data-court="${courtId}"]`)!;
  const gridBlock = (id: string) => element.querySelector<HTMLButtonElement>(`.zst__block[data-match="${id}"]`)!;

  it('draws one lane per court with whole hours from the first window to the last match', () => {
    render([block('KO-R1-M1', { courtId: 'court-2', start: '14:00', end: '15:30' })]);
    expect(Array.from(element.querySelectorAll('.zst__court')).map(node => node.textContent?.trim())).toEqual(['Central', 'Lateral']);
    expect(Array.from(element.querySelectorAll('.zst__hour')).map(node => node.textContent?.trim()))
      .toEqual(['09:00', '10:00', '11:00', '12:00', '13:00', '14:00', '15:00']);
    expect(element.querySelector('.zst__scroller')?.getAttribute('aria-label')).toBe('Cronograma del sáb 06/12');
  });

  it('places each match on its court at its start with its length, and lights the open windows', () => {
    render([block('KO-R1-M1', { start: '10:00', end: '11:30' })], [{ courtId: 'court-1', start: '09:00', end: '13:00' }]);
    const item = gridBlock('KO-R1-M1').parentElement as HTMLElement;
    expect(lane('court-1').contains(item)).toBeTrue();
    expect(parseFloat(item.style.left)).toBeCloseTo(25, 1);
    expect(parseFloat(item.style.width)).toBeCloseTo(37.5, 1);
    const open = lane('court-1').querySelector<HTMLElement>('[data-part="open-window"]')!;
    expect(parseFloat(open.style.left)).toBe(0);
    expect(parseFloat(open.style.width)).toBe(100);
    expect(lane('court-2').querySelector('[data-part="open-window"]')).toBeNull();
  });

  it('shows the time, round and participants, a lock for locked matches and an outline for flagged ones', () => {
    render([
      block('KO-R1-M1', { locked: true }),
      block('KO-R1-M2', { start: '10:30', end: '12:00', flagged: true, flagLabel: 'La cancha ya tiene otro partido a esa hora.', tone: 1 })
    ]);
    const first = gridBlock('KO-R1-M1');
    expect(first.querySelector('.zst__block-time')?.textContent?.trim()).toBe('09:00');
    expect(first.querySelector('.zst__block-title')?.textContent?.trim()).toBe('Semifinales');
    expect(first.querySelector('.zst__block-detail')?.textContent?.trim()).toBe('Gil / Paz vs Ruiz / Sosa');
    expect(first.querySelector('[data-icon="locked"]')).not.toBeNull();
    expect(first.classList).not.toContain('zst__block--flagged');

    const second = gridBlock('KO-R1-M2');
    expect(second.classList).toContain('zst__block--flagged');
    expect(second.getAttribute('data-tone')).toBe('1');
    expect(second.getAttribute('aria-label')).toBe('10:30–12:00. Central. Semifinales. Gil / Paz vs Ruiz / Sosa. La cancha ya tiene otro partido a esa hora.');
  });

  it('emits the match id when a block or an agenda row is chosen', () => {
    render([block('KO-R1-M1')]);
    gridBlock('KO-R1-M1').click();
    element.querySelector<HTMLButtonElement>('[data-agenda-match="KO-R1-M1"]')!.click();
    expect(selected).toEqual(['KO-R1-M1', 'KO-R1-M1']);
  });

  it('lists the same day as an agenda by time, then court order', () => {
    render([
      block('B', { courtId: 'court-2', start: '09:00', end: '10:30' }),
      block('C', { start: '11:00', end: '12:30' }),
      block('A', { start: '09:00', end: '10:30' })
    ]);
    const rows = Array.from(element.querySelectorAll<HTMLElement>('[data-agenda-match]'));
    expect(rows.map(row => row.getAttribute('data-agenda-match'))).toEqual(['A', 'B', 'C']);
    expect(rows[1].querySelector('.zst__agenda-court')?.textContent?.trim()).toBe('Lateral');
  });

  it('marks the selected block as pressed', () => {
    render([block('KO-R1-M1')]);
    fixture.componentRef.setInput('selectedId', 'KO-R1-M1');
    fixture.detectChanges();
    expect(gridBlock('KO-R1-M1').getAttribute('aria-pressed')).toBe('true');
  });

  it('says the day has no matches in the agenda', () => {
    render([]);
    expect(element.querySelector('.zst__agenda-empty')?.textContent?.trim()).toBe(TestBed.inject(I18nService).translate('scheduleTimeline.empty'));
  });
});
