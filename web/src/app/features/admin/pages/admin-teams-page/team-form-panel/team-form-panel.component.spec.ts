import { ComponentFixture, TestBed, fakeAsync, flush, tick } from '@angular/core/testing';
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

const storedTeam: Team = {
  id: 'tm-1', organizationId: 'org-1', sportId: 's1', name: 'Los Tigres', categoryId: 'c1', logoUrl: null, notes: 'Martes',
  isActive: true, status: 'active', pendingSince: null, captainPlayerId: 'p2',
  members: [
    { playerId: 'p1', displayName: 'Ana Gil', isCaptain: false },
    { playerId: 'p2', displayName: 'Bruno Paz', isCaptain: true }
  ],
  createdAt: '', updatedAt: ''
};

describe('TeamFormPanelComponent', () => {
  let fixture: ComponentFixture<TeamFormPanelComponent>;
  let component: TeamFormPanelComponent;
  let facade: { searchPlayers: jasmine.Spy; save: jasmine.Spy; getSportName: jasmine.Spy };
  let i18n: I18nService;

  const el = () => fixture.nativeElement as HTMLElement;
  const t = (key: string) => i18n.translate(key);
  const submit = () => el().querySelector<HTMLButtonElement>('button[type="submit"]')!;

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

  function typeName(value: string): void {
    const name = el().querySelector<HTMLInputElement>('#team-name')!;
    name.value = value;
    name.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  beforeEach(async () => {
    facade = {
      searchPlayers: jasmine.createSpy('searchPlayers').and.resolveTo([player({}), player({ id: 'p2', firstName: 'Bruno', lastName: 'Paz' })]),
      save: jasmine.createSpy('save').and.resolveTo({ saved: true }),
      getSportName: jasmine.createSpy('getSportName').and.returnValue('Rugby')
    };
    await TestBed.configureTestingModule({
      imports: [TeamFormPanelComponent],
      providers: [provideNoopAnimations(), { provide: TeamFacadeService, useValue: facade }]
    }).compileComponents();
    i18n = TestBed.inject(I18nService);
  });

  it('lays the short fields out in the two-column grid and gives members and notes the full width (S13)', () => {
    create();
    const grid = el().querySelector('.team-form__grid')!;
    expect(grid).not.toBeNull();
    expect(grid.querySelector('#team-name')).not.toBeNull();
    expect(grid.querySelector('#team-sportId')).not.toBeNull();
    expect(grid.querySelector('#team-categoryId')).not.toBeNull();
    expect(grid.querySelector('#team-logoUrl')).not.toBeNull();
    const full = Array.from(grid.querySelectorAll('.team-form__full'));
    expect(full.some(field => field.querySelector('#team-player-search'))).toBeTrue();
    expect(full.some(field => field.querySelector('#team-notes'))).toBeTrue();
  });

  it('offers the sports enabled for the organization and the active categories in shared selects', () => {
    create();
    expect(zhSelectOptions(fixture, zhSelectTrigger(el(), '#team-sportId')).map(o => o.label))
      .toEqual([t('admin.teams.form.sportPlaceholder'), 'Fútbol 5', 'Básquet']);
    expect(zhSelectOptions(fixture, zhSelectTrigger(el(), '#team-categoryId')).map(o => o.label))
      .toEqual([t('admin.teams.form.categoryPlaceholder'), 'Primera']);
  });

  it('still shows the stored sport of an edited team that is no longer enabled', () => {
    create({ ...storedTeam, sportId: 's9' });
    expect(zhSelectOptions(fixture, zhSelectTrigger(el(), '#team-sportId')).map(o => o.label)).toContain('Rugby');
  });

  it('explains the member search and that a player cannot play for two teams of one tournament (S3)', () => {
    create();
    const hints = Array.from(el().querySelectorAll('app-field-hint')).map(h => h.textContent ?? '');
    expect(hints.some(h => h.includes(t('admin.teams.form.playerSearchHint')))).toBeTrue();
    expect(hints.some(h => h.includes(t('admin.teams.form.membershipHint')))).toBeTrue();
    expect(el().querySelector('label[for="team-player-search"]')?.textContent?.trim()).toBe(t('admin.teams.form.players'));
  });

  it('asks the players API after two characters once typing pauses, then offers the captain among the members', fakeAsync(() => {
    create();
    typeSearch('a');
    tick(300);
    expect(facade.searchPlayers).not.toHaveBeenCalled();
    expect(el().querySelector('app-child-collection-grid')).toBeNull();

    typeSearch('gi');
    typeSearch('gil');
    tick(300);
    fixture.detectChanges();
    expect(facade.searchPlayers).toHaveBeenCalledOnceWith('gil');
    expect(component.gridItems().map(p => p.id)).toEqual(['p1', 'p2']);
    expect(el().querySelector('#team-captainId')).toBeNull();

    component.onPlayerSelectionChanged(new Set(['p2']));
    fixture.detectChanges();

    expect(el().querySelector('.team-form__player-count')?.textContent?.trim())
      .toBe(i18n.plural('admin.teams.form.selectedCount', 1));
    expect(zhSelectOptions(fixture, zhSelectTrigger(el(), '#team-captainId')).map(o => o.label))
      .toEqual([t('admin.teams.form.captainPlaceholder'), 'Bruno Paz']);
    flush();
  }));

  it('explains an empty search and a failed one', fakeAsync(() => {
    create();
    facade.searchPlayers.and.resolveTo([]);
    typeSearch('zzz');
    tick(300);
    fixture.detectChanges();
    expect(el().querySelector('[data-state="no-results"]')?.textContent).toContain(t('admin.teams.form.playerSearchEmpty'));

    facade.searchPlayers.and.rejectWith(new Error('common.networkUnavailable'));
    typeSearch('zzzz');
    tick(300);
    fixture.detectChanges();
    expect(el().querySelector('[data-state="search-error"]')?.textContent?.trim()).toBe(t('admin.teams.form.playerSearchError'));
    flush();
  }));

  it('keeps the submit disabled until the required fields are set, then saves the contract body', fakeAsync(() => {
    create();
    expect(submit().disabled).toBeTrue();

    typeName('Los Tigres');
    chooseZhSelectOption(fixture, zhSelectTrigger(el(), '#team-sportId'), 's1');
    typeSearch('gil');
    tick(300);
    component.onPlayerSelectionChanged(new Set(['p1', 'p2']));
    fixture.detectChanges();
    chooseZhSelectOption(fixture, zhSelectTrigger(el(), '#team-captainId'), 'p2');
    expect(submit().disabled).toBeFalse();

    let saved = 0;
    component.saved.subscribe(() => saved++);
    submit().click();
    flush();

    expect(facade.save).toHaveBeenCalledOnceWith({
      name: 'Los Tigres', sportId: 's1', categoryId: null, logoUrl: null, notes: null,
      memberPlayerIds: ['p1', 'p2'], captainPlayerId: 'p2', isActive: true
    }, undefined);
    expect(saved).toBe(1);
  }));

  it('edits a stored team: its members and captain are loaded and removing the captain clears it', async () => {
    create(storedTeam);
    expect(component.members().map(m => m.fullName)).toEqual(['Ana Gil', 'Bruno Paz']);
    expect(zhSelectTrigger(el(), '#team-captainId').textContent).toContain('Bruno Paz');
    expect(submit().disabled).toBeTrue();

    component.onPlayerSelectionChanged(new Set(['p1']));
    fixture.detectChanges();
    submit().click();
    await fixture.whenStable();

    expect(facade.save).toHaveBeenCalledOnceWith(jasmine.objectContaining({
      memberPlayerIds: ['p1'], captainPlayerId: null, categoryId: 'c1', notes: 'Martes', isActive: true
    }), 'tm-1');
  });

  describe('contract errors', () => {
    async function refuse(errorKey: string): Promise<void> {
      facade.save.and.resolveTo({ saved: false, errorKey });
      create(storedTeam);
      typeName('Los Leones');
      submit().click();
      await fixture.whenStable();
      fixture.detectChanges();
    }

    it('shows a taken or missing name under the name', async () => {
      await refuse('teams.errors.name_taken');
      expect(el().querySelector('[data-error="name"]')?.textContent?.trim()).toBe(t('teams.errors.name_taken'));
    });

    it('shows a sport that is not enabled under the sport', async () => {
      await refuse('teams.errors.sport_not_enabled');
      expect(el().querySelector('zh-select[formcontrolname="sportId"] [role="alert"]')?.textContent?.trim())
        .toBe(t('teams.errors.sport_not_enabled'));
    });

    it('shows an invalid member under the members and an invalid captain under the captain', async () => {
      await refuse('teams.errors.invalid_member');
      expect(el().querySelector('[data-error="members"]')?.textContent?.trim()).toBe(t('teams.errors.invalid_member'));

      fixture.destroy();
      await refuse('teams.errors.invalid_captain');
      expect(el().querySelector('zh-select[formcontrolname="captainPlayerId"] [role="alert"]')?.textContent?.trim())
        .toBe(t('teams.errors.invalid_captain'));
    });

    it('shows any other refusal above the actions and clears it on the next change', async () => {
      await refuse('common.networkUnavailable');
      expect(el().querySelector('[data-error="form"]')?.textContent?.trim()).toBe(t('common.networkUnavailable'));
      typeName('Los Pumas');
      expect(el().querySelector('[data-error="form"]')).toBeNull();
    });
  });

  it('shows the required error under the sport select once it was touched', () => {
    create();
    component.form.get('sportId')!.markAsTouched();
    fixture.detectChanges();
    expect(el().querySelector('zh-select[formcontrolname="sportId"] [role="alert"]')?.textContent?.trim()).toBe(t('common.required'));
  });
});
