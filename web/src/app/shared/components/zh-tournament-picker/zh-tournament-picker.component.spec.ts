import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { I18nService } from '../../../core/i18n/i18n.service';
import { Tournament } from '../../../core/models/tournament.model';
import { Sport } from '../../../core/models/sport.model';
import { TOURNAMENT_PICKER_DEBOUNCE_MS, ZhTournamentPickerComponent } from './zh-tournament-picker.component';
import { tournamentPickerStatus } from './tournament-picker.model';

const today = '2030-06-15';

function tournament(id: string, name: string, overrides: Partial<Tournament> = {}): Tournament {
  return {
    id, name, organizationId: 'org-1', complexId: '', complexName: '', categoryId: '', categoryName: '', genderId: '', genderLabel: '',
    tournamentTypeId: '', tournamentTypeName: '', sportId: 's-padel', sportName: 'Pádel', statusId: '', statusLabel: '',
    startDate: '2030-07-01', endDate: '2030-07-03', registrationStartDate: '', registrationEndDate: '', maxPairs: null,
    description: '', rules: '', createdAt: '2030-01-01T00:00:00Z', ...overrides
  };
}

const finished = tournament('t-old', 'Copa Otoño', { startDate: '2030-04-01', endDate: '2030-04-03' });
const live = tournament('t-live', 'Liga Córdoba', { startDate: '2030-06-14', endDate: '2030-06-16' });
const open = tournament('t-open', 'Copa Verano', { startDate: '2030-07-01', endDate: '2030-07-03', registrationEndDate: '2030-06-30' });
const upcoming = tournament('t-next', 'Torneo Primavera', {
  startDate: '2030-09-01', endDate: '2030-09-03', registrationStartDate: '2030-08-01', sportId: 's-tennis', sportName: 'Tenis'
});
const sports = [{ id: 's-padel', name: 'Pádel', icon: '🎾', iconSource: 'unicode' } as Sport];

describe('tournamentPickerStatus', () => {
  it('reads finished, in progress, open and upcoming from the dates and the registration window', () => {
    expect(tournamentPickerStatus(finished, today)).toBe('finished');
    expect(tournamentPickerStatus(live, today)).toBe('inProgress');
    expect(tournamentPickerStatus(open, today)).toBe('open');
    expect(tournamentPickerStatus(upcoming, today)).toBe('upcoming');
    expect(tournamentPickerStatus({ ...open, registrationsClosed: true }, today)).toBe('upcoming');
  });
});

describe('ZhTournamentPickerComponent', () => {
  let fixture: ComponentFixture<ZhTournamentPickerComponent>;
  let element: HTMLElement;
  let i18n: I18nService;
  let chosen: string[];

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [ZhTournamentPickerComponent] }).compileComponents();
    i18n = TestBed.inject(I18nService);
    fixture = TestBed.createComponent(ZhTournamentPickerComponent);
    fixture.componentRef.setInput('tournaments', [finished, open, live, upcoming]);
    fixture.componentRef.setInput('sports', sports);
    fixture.componentRef.setInput('today', today);
    fixture.componentRef.setInput('inputId', 'picker');
    chosen = [];
    fixture.componentInstance.selected.subscribe(id => chosen.push(id));
    element = fixture.nativeElement;
    fixture.detectChanges();
  });

  const field = () => element.querySelector<HTMLInputElement>('input[role="combobox"]')!;
  const optionIds = () => Array.from(element.querySelectorAll('[role="option"]')).map(o => o.getAttribute('data-tournament'));
  const panelHidden = () => element.querySelector<HTMLElement>('.ztp__panel')!.hidden;

  function focus(): void {
    field().dispatchEvent(new FocusEvent('focus'));
    fixture.detectChanges();
  }

  function key(name: string): void {
    field().dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true }));
    fixture.detectChanges();
  }

  function type(value: string): void {
    field().value = value;
    field().dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  it('renders a labelled combobox, closed, with the search placeholder', () => {
    expect(element.querySelector('label')?.getAttribute('for')).toBe('picker');
    expect(field().getAttribute('aria-expanded')).toBe('false');
    expect(field().getAttribute('aria-controls')).toBe('picker-listbox');
    expect(field().placeholder).toBe(i18n.translate('tournamentPicker.placeholder'));
    expect(panelHidden()).toBeTrue();
  });

  it('opens on focus with every tournament, most recent first, with icon, dates, status and known counts', () => {
    fixture.componentRef.setInput('registrationCounts', { 't-open': 12, 't-live': 1 });
    focus();

    expect(field().getAttribute('aria-expanded')).toBe('true');
    expect(optionIds()).toEqual(['t-next', 't-open', 't-live', 't-old']);
    const openOption = element.querySelector('[data-tournament="t-open"]')!;
    expect(openOption.querySelector('app-sport-icon')?.textContent?.trim()).toBe('🎾');
    expect(element.querySelector('[data-tournament="t-next"] mat-icon')?.textContent?.trim()).toBe('emoji_events');
    expect(openOption.querySelector('[data-field="dates"]')?.textContent).toContain('—');
    expect(openOption.querySelector('[data-status]')?.getAttribute('data-status')).toBe('open');
    expect(openOption.querySelector('[data-field="registrations"]')?.textContent?.trim())
      .toBe(i18n.translate('tournamentPicker.registrations.other').replace('{count}', '12'));
    expect(element.querySelector('[data-tournament="t-live"] [data-field="registrations"]')?.textContent?.trim())
      .toBe(i18n.translate('tournamentPicker.registrations.one').replace('{count}', '1'));
    expect(element.querySelector('[data-tournament="t-old"] [data-field="registrations"]')).toBeNull();
  });

  it('filters by name after the debounce, accent-insensitive and by every word', fakeAsync(() => {
    focus();
    type('cordoba');
    expect(optionIds().length).toBe(4);

    tick(TOURNAMENT_PICKER_DEBOUNCE_MS);
    fixture.detectChanges();
    expect(optionIds()).toEqual(['t-live']);
    expect(field().getAttribute('aria-activedescendant')).toBe('picker-option-0');

    type('copa ver');
    tick(TOURNAMENT_PICKER_DEBOUNCE_MS);
    fixture.detectChanges();
    expect(optionIds()).toEqual(['t-open']);

    type('zzz');
    tick(TOURNAMENT_PICKER_DEBOUNCE_MS);
    fixture.detectChanges();
    expect(optionIds()).toEqual([]);
    expect(element.querySelector('[data-state="no-match"]')).not.toBeNull();
    expect(element.querySelector('[role="status"]')?.textContent?.trim()).toBe(i18n.translate('tournamentPicker.results.none'));
  }));

  it('narrows the list with the status chips, each with its count', () => {
    focus();
    const chip = (filter: string) => element.querySelector<HTMLButtonElement>(`[data-filter="${filter}"]`)!;
    expect(['all', 'open', 'inProgress', 'upcoming', 'finished'].map(f => chip(f).querySelector('[data-field="count"]')?.textContent?.trim()))
      .toEqual(['4', '1', '1', '1', '1']);
    expect(chip('all').getAttribute('aria-pressed')).toBe('true');

    chip('finished').click();
    fixture.detectChanges();

    expect(chip('finished').getAttribute('aria-pressed')).toBe('true');
    expect(optionIds()).toEqual(['t-old']);
    expect(panelHidden()).toBeFalse();
  });

  it('moves with the arrows, Home and End and chooses with Enter', () => {
    focus();
    expect(field().getAttribute('aria-activedescendant')).toBe('picker-option-0');
    key('ArrowDown');
    key('ArrowDown');
    expect(field().getAttribute('aria-activedescendant')).toBe('picker-option-2');
    key('ArrowUp');
    expect(field().getAttribute('aria-activedescendant')).toBe('picker-option-1');
    key('End');
    expect(field().getAttribute('aria-activedescendant')).toBe('picker-option-3');
    key('ArrowDown');
    expect(field().getAttribute('aria-activedescendant')).toBe('picker-option-0');
    key('Home');
    key('ArrowDown');
    key('Enter');

    expect(chosen).toEqual(['t-open']);
    expect(field().getAttribute('aria-expanded')).toBe('false');
  });

  it('chooses with the pointer and closes with Escape without choosing', () => {
    focus();
    key('Escape');
    expect(field().getAttribute('aria-expanded')).toBe('false');
    expect(chosen).toEqual([]);

    key('ArrowDown');
    expect(field().getAttribute('aria-expanded')).toBe('true');
    (element.querySelector('[data-tournament="t-live"]') as HTMLElement).click();
    fixture.detectChanges();
    expect(chosen).toEqual(['t-live']);
  });

  it('shows the chosen tournament in the field and marks it in the list; choosing it again emits nothing', () => {
    fixture.componentRef.setInput('value', 't-live');
    fixture.detectChanges();
    expect(field().value).toBe('Liga Córdoba');
    expect(field().placeholder).toBe(i18n.translate('tournamentPicker.placeholderChange'));

    focus();
    expect(element.querySelector('[data-tournament="t-live"] [data-field="selected"]')).not.toBeNull();
    expect(field().getAttribute('aria-activedescendant')).toBe('picker-option-2');
    key('Enter');
    expect(chosen).toEqual([]);
  });

  it('restores the chosen name when the focus leaves the picker after typing', fakeAsync(() => {
    fixture.componentRef.setInput('value', 't-live');
    fixture.detectChanges();
    focus();
    type('cop');
    tick(TOURNAMENT_PICKER_DEBOUNCE_MS);
    fixture.detectChanges();

    element.querySelector('.ztp')!.dispatchEvent(new FocusEvent('focusout', { relatedTarget: document.body }));
    fixture.detectChanges();

    expect(field().value).toBe('Liga Córdoba');
    expect(panelHidden()).toBeTrue();
  }));

  it('disables the field while the tournaments load', () => {
    fixture.componentRef.setInput('loading', true);
    fixture.detectChanges();
    expect(field().disabled).toBeTrue();
    expect(element.querySelector('.ztp__spinner')).not.toBeNull();
  });
});
