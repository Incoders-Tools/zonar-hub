import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { TeamFormPanelComponent } from './team-form-panel.component';
import { TeamFacadeService } from '../team-facade.service';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { Category, Player, Sport, Team } from '../../../../../core/models';
import { chooseZhSelectOption, zhSelectOptions, zhSelectTrigger } from '../../../../../shared/components/zh-select/zh-select.testing';

const sport = (overrides: Partial<Sport>): Sport => ({ id: 's1', name: 'Fútbol 5', isActive: true, ...overrides } as Sport);
const category = (overrides: Partial<Category>): Category => ({ id: 'c1', name: 'Primera', isActive: true, ...overrides } as Category);
const player = (overrides: Partial<Player>): Player => ({
  id: 'p1', firstName: 'Ana', lastName: 'Gil', email: '', isActive: true, createdAt: '', ...overrides
} as Player);

describe('TeamFormPanelComponent', () => {
  let fixture: ComponentFixture<TeamFormPanelComponent>;
  let component: TeamFormPanelComponent;
  let facade: { players: ReturnType<typeof signal<Player[]>>; save: jasmine.Spy; getSportName: jasmine.Spy; getCategoryName: jasmine.Spy };
  let i18n: I18nService;

  const el = () => fixture.nativeElement as HTMLElement;
  const t = (key: string) => i18n.translate(key);

  function create(team: Team | null = null): void {
    fixture = TestBed.createComponent(TeamFormPanelComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('team', team);
    fixture.componentRef.setInput('sports', [sport({}), sport({ id: 's2', name: 'Vóley', isActive: false }), sport({ id: 's3', name: 'Básquet' })]);
    fixture.componentRef.setInput('categories', [category({}), category({ id: 'c2', name: 'Vieja', isActive: false })]);
    fixture.detectChanges();
  }

  function typeSearch(value: string): void {
    const input = el().querySelector<HTMLInputElement>('#team-player-search')!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  beforeEach(async () => {
    facade = {
      players: signal<Player[]>([player({}), player({ id: 'p2', firstName: 'Bruno', lastName: 'Paz' }), player({ id: 'p3', firstName: 'Ciro', isActive: false })]),
      save: jasmine.createSpy('save').and.resolveTo(true),
      getSportName: jasmine.createSpy('getSportName').and.returnValue('Fútbol 5'),
      getCategoryName: jasmine.createSpy('getCategoryName').and.returnValue('Primera')
    };
    await TestBed.configureTestingModule({
      imports: [TeamFormPanelComponent],
      providers: [provideNoopAnimations(), { provide: TeamFacadeService, useValue: facade }]
    }).compileComponents();
    i18n = TestBed.inject(I18nService);
    create();
  });

  it('lays the short fields out in the two-column grid and gives members and notes the full width (S13)', () => {
    const grid = el().querySelector('.team-form__grid')!;
    expect(grid).not.toBeNull();
    expect(grid.querySelector('#team-name')).not.toBeNull();
    expect(grid.querySelector('#team-sportId')).not.toBeNull();
    expect(grid.querySelector('#team-categoryId')).not.toBeNull();
    expect(grid.querySelector('#team-logoUrl')).not.toBeNull();
    const full = Array.from(grid.querySelectorAll('.team-form__full'));
    expect(full.some(field => field.querySelector('#team-player-search'))).toBeTrue();
    expect(full.some(field => field.querySelector('#team-observations'))).toBeTrue();
  });

  it('lists only active sports and categories in shared selects', () => {
    expect(zhSelectOptions(fixture, zhSelectTrigger(el(), '#team-sportId')).map(o => o.label))
      .toEqual([t('admin.teams.form.sportPlaceholder'), 'Fútbol 5', 'Básquet']);
    expect(zhSelectOptions(fixture, zhSelectTrigger(el(), '#team-categoryId')).map(o => o.label))
      .toEqual([t('admin.teams.form.categoryPlaceholder'), 'Primera']);
  });

  it('explains the member search with the shared field hint, not an ad-hoc legend', () => {
    const hint = el().querySelector('app-field-hint');
    expect(hint?.textContent).toContain(t('admin.teams.form.playerSearchHint'));
    expect(el().querySelector('p.form-field__hint')).toBeNull();
    expect(el().querySelector('label[for="team-player-search"]')?.textContent?.trim()).toBe(t('admin.teams.form.players'));
  });

  it('shows the active players that match after two characters, and the captain choice once one is selected', () => {
    typeSearch('a');
    expect(el().querySelector('app-child-collection-grid')).toBeNull();
    typeSearch('gil');
    expect(el().querySelector('app-child-collection-grid')).not.toBeNull();
    expect(component.filteredPlayersForGrid().map(p => p.id)).toEqual(['p1']);
    expect(el().querySelector('#team-captainId')).toBeNull();

    component.onPlayerSelectionChanged(new Set(['p1']));
    fixture.detectChanges();

    expect(el().querySelector('.team-form__player-count')?.textContent?.trim())
      .toBe(i18n.plural('admin.teams.form.selectedCount', 1));
    expect(zhSelectOptions(fixture, zhSelectTrigger(el(), '#team-captainId')).map(o => o.value)).toEqual(['', 'p1']);
    expect(el().querySelector('app-field-hint')?.textContent).toContain(t('admin.teams.form.captainHint'));
  });

  it('keeps the submit disabled until the required fields are set, then saves the team', async () => {
    const submit = () => el().querySelector<HTMLButtonElement>('button[type="submit"]')!;
    expect(submit().disabled).toBeTrue();

    const name = el().querySelector<HTMLInputElement>('#team-name')!;
    name.value = 'Los Tigres';
    name.dispatchEvent(new Event('input'));
    chooseZhSelectOption(fixture, zhSelectTrigger(el(), '#team-sportId'), 's1');
    component.onPlayerSelectionChanged(new Set(['p1', 'p2']));
    fixture.detectChanges();
    chooseZhSelectOption(fixture, zhSelectTrigger(el(), '#team-captainId'), 'p2');
    expect(submit().disabled).toBeFalse();

    let saved = 0;
    component.saved.subscribe(() => saved++);
    submit().click();
    await fixture.whenStable();

    expect(facade.save).toHaveBeenCalledTimes(1);
    const [payload, id] = facade.save.calls.mostRecent().args;
    expect(id).toBeUndefined();
    expect(payload).toEqual(jasmine.objectContaining({
      name: 'Los Tigres', sportId: 's1', sportName: 'Fútbol 5', captainId: 'p2', captainName: 'Bruno Paz', isActive: true
    }));
    expect(payload.players.map((p: { playerId: string; sortOrder: number }) => [p.playerId, p.sortOrder])).toEqual([['p1', 1], ['p2', 2]]);
    expect(saved).toBe(1);
  });

  it('shows the required error under the sport select once it was touched', () => {
    component.form.get('sportId')!.markAsTouched();
    fixture.detectChanges();
    expect(el().querySelector('zh-select[formcontrolname="sportId"] [role="alert"]')?.textContent?.trim()).toBe(t('common.required'));
  });
});
