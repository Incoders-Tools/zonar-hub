import { ComponentFixture, TestBed } from '@angular/core/testing';
import { DrawMatchActivation, DrawMatchListComponent, DrawMatchListGroup } from './draw-match-list.component';
import { DrawKnockoutPhaseView, buildDrawView } from '../draw-view.model';
import { buildEightPairKnockoutDraw, buildKnockoutDraw } from '../../../../core/models/tournament-draw.testing';

describe('DrawMatchListComponent (S1)', () => {
  let fixture: ComponentFixture<DrawMatchListComponent>;
  let element: HTMLElement;

  const text = (node: Element | null | undefined) => (node?.textContent ?? '').replace(/\s+/g, ' ').trim();

  function groupsOf(draw = buildEightPairKnockoutDraw()): DrawMatchListGroup[] {
    const phase = buildDrawView(draw, key => key).phases[0] as DrawKnockoutPhaseView;
    return phase.rounds.map(round => ({ key: round.key, title: round.label, spokenTitle: round.spokenLabel, matches: round.matches }));
  }

  function render(groups: DrawMatchListGroup[], options: { resultEntry?: boolean; showCount?: boolean } = {}): void {
    fixture = TestBed.createComponent(DrawMatchListComponent);
    fixture.componentRef.setInput('groups', groups);
    fixture.componentRef.setInput('idPrefix', 'list-test');
    fixture.componentRef.setInput('resultEntry', options.resultEntry ?? false);
    fixture.componentRef.setInput('showCount', options.showCount ?? false);
    fixture.detectChanges();
    element = fixture.nativeElement;
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [DrawMatchListComponent] }).compileComponents();
  });

  it('renders one headed section per group, linked to its heading, with its match cards', () => {
    render(groupsOf());

    const sections = Array.from(element.querySelectorAll('.draw-list__round'));
    expect(sections.map(section => section.getAttribute('data-round'))).toEqual(['KO-R1', 'KO-R2', 'KO-R3']);
    expect(sections[0].getAttribute('aria-labelledby')).toBe('list-test-KO-R1');
    expect(element.querySelector('#list-test-KO-R1')?.tagName).toBe('H3');
    expect(sections.map(section => section.querySelectorAll('app-draw-match-card').length)).toEqual([4, 2, 1]);
    expect(element.querySelector('.draw-list__count')).toBeNull();
  });

  it('reads the spoken title instead of a short visible one', () => {
    render(groupsOf(buildKnockoutDraw(16)));

    const heading = element.querySelector('#list-test-KO-R1') as HTMLElement;
    expect(heading.querySelector('[aria-hidden="true"]')?.textContent).toBe('bracket.round.roundOf');
    expect(text(heading.querySelector('.draw-list__sr-only'))).toBe('bracket.round.roundOfLong');
  });

  it('shows the schedule line on the cards of scheduled matches only (match scheduling S5)', () => {
    const draw = buildEightPairKnockoutDraw();
    const round = draw.phases[0].rounds[0];
    round.matches[1] = { ...round.matches[1], schedule: { date: '2026-12-26', start: '09:00', courtName: 'Central' } } as typeof round.matches[number];
    render(groupsOf(draw));

    const lines = Array.from(element.querySelectorAll('.match-card__schedule-text'));
    expect(lines.length).toBe(1);
    expect(lines[0].closest('[data-match-id]')?.getAttribute('data-match-id')).toBe('KO-R1-M2');
    expect(text(lines[0])).toBe('Sáb 26/12 · 09:00 · Central');
  });

  it('shows the match count of each group when asked', () => {
    render(groupsOf(), { showCount: true });

    expect(Array.from(element.querySelectorAll('.draw-list__count')).map(text)).toEqual(['4', '2', '1']);
  });

  it('emits the activated match with the card that triggered it', () => {
    render(groupsOf(), { resultEntry: true });
    const activations: DrawMatchActivation[] = [];
    fixture.componentInstance.matchActivated.subscribe(activation => activations.push(activation));

    const card = element.querySelector('button[data-match-id="KO-R2-M1"]') as HTMLButtonElement;
    expect(card.getAttribute('data-entry')).toBe('enter');
    card.click();

    expect(activations.length).toBe(1);
    expect(activations[0].match.id).toBe('KO-R2-M1');
    expect(activations[0].trigger).toBe(card);
  });
});
