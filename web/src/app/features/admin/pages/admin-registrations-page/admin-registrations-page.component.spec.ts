import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { AdminRegistrationsPageComponent } from './admin-registrations-page.component';
import { ApiRegistrationRepository } from '../../../../core/repositories/api/api-registration.repository';
import { ApiTournamentAdminRepository } from '../../../../core/repositories/api/api-tournament-admin.repository';
import { ApiEligibilityProfileRepository } from '../../../../core/repositories/api/api-eligibility-profile.repository';
import { ApiCategoryRepository } from '../../../../core/repositories/api/api-category.repository';
import { ApiGenderRepository } from '../../../../core/repositories/api/api-gender.repository';
import { ApiPlayerRepository } from '../../../../core/repositories/api/api-player.repository';
import { ApiTeamRepository } from '../../../../core/repositories/api/api-team.repository';
import { TournamentService } from '../../../../core/services/tournament.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { Tournament, TournamentRegistrationList } from '../../../../core/models';
import { buildCapacity, buildRegistration } from '../../../../core/models/tournament-registration.testing';
import { By } from '@angular/platform-browser';
import { ChatbotBubbleComponent } from '../../../../shared/components/chatbot-bubble/chatbot-bubble.component';
import { ZhCollectionViewComponent } from '../../../../shared/components/zh-collection-view/zh-collection-view.component';
import { SportService } from '../../../../core/services/sport.service';
import { storageKey } from '../../../../core/services/admin-tournament-selection.service';
import { REGISTRATIONS_SELECTION_SCOPE } from './admin-registrations-page.component';

const rememberedKey = storageKey(REGISTRATIONS_SELECTION_SCOPE, 'org-1');

const tournament = {
  id: 't-1', organizationId: 'org-1', name: 'Copa Verano', complexId: 'c-1', complexName: 'Arena', categoryId: 'c-4',
  categoryName: 'Cuarta', genderId: 'g-f', genderLabel: 'Femenino', tournamentTypeId: 'tt-1', tournamentTypeName: '',
  sportId: 's-1', sportName: '', statusId: 'upcoming', statusLabel: '', startDate: '2030-12-01', endDate: '2030-12-03',
  registrationStartDate: '', registrationEndDate: '', maxPairs: 8, description: '', rules: '',
  createdAt: '2026-01-01T00:00:00Z', isActive: true, isPublic: true, publicSlug: 'copa-verano-a1b2', modalityKey: 'doubles',
  modalityName: 'Dobles', registrationsClosed: false, registrationsClosedAtUtc: null
} as Tournament;

const pending = buildRegistration();
const waitlistedPaid = buildRegistration({
  id: 'r-2', status: 'waitlisted', paymentStatus: 'paid',
  participants: [{ slotNumber: 1, playerId: 'p-3', firstName: 'Caro', lastName: 'Ruiz', displayName: 'Caro Ruiz', club: 'Sur' }]
});
const confirmedFree = buildRegistration({
  id: 'r-3', status: 'confirmed', paymentStatus: 'notRequired', seedRank: 1,
  participants: [{ slotNumber: 1, playerId: 'p-4', firstName: 'Dani', lastName: 'Sosa', displayName: 'Dani Sosa', club: null }]
});
const rejected = buildRegistration({
  id: 'r-4', status: 'rejected', paymentStatus: 'notRequired',
  participants: [{ slotNumber: 1, playerId: 'p-5', firstName: 'Eva', lastName: 'Luna', displayName: 'Eva Luna', club: null }]
});
const confirmedSecond = buildRegistration({
  id: 'r-5', status: 'confirmed', paymentStatus: 'notRequired',
  participants: [{ slotNumber: 1, playerId: 'p-6', firstName: 'Flor', lastName: 'Paz', displayName: 'Flor Paz', club: null }]
});

const settle = async (fixture: ComponentFixture<unknown>) => {
  for (let i = 0; i < 4; i++) {
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }
};

describe('AdminRegistrationsPageComponent', () => {
  let fixture: ComponentFixture<AdminRegistrationsPageComponent>;
  let component: AdminRegistrationsPageComponent;
  let element: HTMLElement;
  let repo: jasmine.SpyObj<ApiRegistrationRepository>;
  let notifications: jasmine.SpyObj<NotificationService>;
  let i18n: I18nService;
  let tournaments: ReturnType<typeof signal<Tournament[]>>;
  let saveTournament: jasmine.Spy;
  let refreshTournament: jasmine.Spy;
  let pendingPlayerIds: string[];
  let teamRepo: jasmine.SpyObj<ApiTeamRepository>;
  const organizationChanged = signal(0);

  beforeEach(async () => {
    localStorage.removeItem('zh.collection-view.mode.admin-registrations');
    localStorage.removeItem(rememberedKey);
    repo = jasmine.createSpyObj<ApiRegistrationRepository>('ApiRegistrationRepository',
      ['list', 'getById', 'create', 'transition', 'setPayment', 'getDrawParticipants', 'close', 'reopen', 'saveSeeds']);
    repo.list.and.resolveTo({ items: [pending, waitlistedPaid, confirmedFree, rejected], capacity: buildCapacity() });
    repo.transition.and.callFake(async (_t, id, transition) =>
      ({ ...pending, id, status: transition === 'confirm' ? 'confirmed' : pending.status }));
    repo.setPayment.and.callFake(async (_t, id, paymentStatus) => ({ ...pending, id, paymentStatus }));
    repo.close.and.resolveTo();
    repo.reopen.and.resolveTo();
    repo.saveSeeds.and.resolveTo();
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'warning', 'info']);
    tournaments = signal<Tournament[]>([tournament, { ...tournament, id: 't-9', organizationId: 'org-2', name: 'Otra org' }]);
    saveTournament = jasmine.createSpy('saveTournament').and.callFake(async (changes: Partial<Tournament>) => {
      const updated = { ...tournaments().find(t => t.id === changes.id)!, ...changes, publicSlug: 'copa-verano-a1b2' };
      tournaments.update(items => items.map(t => (t.id === updated.id ? updated : t)));
      return updated;
    });
    refreshTournament = jasmine.createSpy('refreshTournament').and.resolveTo(undefined);
    pendingPlayerIds = [];
    teamRepo = jasmine.createSpyObj<ApiTeamRepository>('ApiTeamRepository', ['getPage', 'getById']);
    teamRepo.getPage.and.resolveTo({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    teamRepo.getById.and.resolveTo(undefined);

    await TestBed.configureTestingModule({
      imports: [AdminRegistrationsPageComponent],
      providers: [
        provideNoopAnimations(),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ApiRegistrationRepository, useValue: repo },
        { provide: ApiTeamRepository, useValue: teamRepo },
        { provide: NotificationService, useValue: notifications },
        {
          provide: TournamentService,
          useValue: {
            tournaments,
            loadTournaments: jasmine.createSpy('loadTournaments').and.resolveTo(),
            getTournamentById: (id: string) => tournaments().find(t => t.id === id),
            saveTournament,
            refreshTournament
          }
        },
        { provide: ActiveOrganizationService, useValue: { organizationChanged, activeOrganizationId: signal('org-1') } },
        { provide: SportService, useValue: { sports: signal([]), loadSports: jasmine.createSpy('loadSports').and.resolveTo() } },
        { provide: ApiTournamentAdminRepository, useValue: { getEligibilityProfileId: () => Promise.resolve(null) } },
        { provide: ApiEligibilityProfileRepository, useValue: { getById: () => Promise.resolve(undefined) } },
        { provide: ApiCategoryRepository, useValue: { getAll: () => Promise.resolve([]) } },
        { provide: ApiGenderRepository, useValue: { getAll: () => Promise.resolve([]) } },
        {
          provide: ApiPlayerRepository,
          useValue: {
            getPage: async () => ({ items: pendingPlayerIds.map(id => ({ id })), page: 1, pageSize: 200, totalCount: pendingPlayerIds.length })
          }
        }
      ]
    }).compileComponents();

    i18n = TestBed.inject(I18nService);
    fixture = TestBed.createComponent(AdminRegistrationsPageComponent);
    component = fixture.componentInstance;
    element = fixture.nativeElement;
    fixture.detectChanges();
    await settle(fixture);
  });

  afterEach(() => {
    localStorage.removeItem('zh.collection-view.mode.admin-registrations');
    localStorage.removeItem(rememberedKey);
  });

  function pickerField(): HTMLInputElement {
    return element.querySelector('zh-tournament-picker input[role="combobox"]') as HTMLInputElement;
  }

  function pickerOptionIds(): string[] {
    pickerField().dispatchEvent(new FocusEvent('focus'));
    fixture.detectChanges();
    return Array.from(element.querySelectorAll('zh-tournament-picker [role="option"]')).map(o => o.getAttribute('data-tournament') ?? '');
  }

  async function pickInPicker(id: string): Promise<void> {
    pickerOptionIds();
    (element.querySelector(`zh-tournament-picker [data-tournament="${id}"]`) as HTMLElement).click();
    await settle(fixture);
  }

  async function selectTournament(id = 't-1'): Promise<void> {
    component.tournamentControl.setValue(id);
    await settle(fixture);
  }

  function setTournament(changes: Partial<Tournament>): void {
    tournaments.update(items => items.map(t => (t.id === 't-1' ? { ...t, ...changes } : t)));
  }

  function rowOf(name: string): HTMLTableRowElement {
    const row = Array.from(element.querySelectorAll<HTMLTableRowElement>('app-data-table tbody tr'))
      .find(tr => tr.textContent?.includes(name));
    if (!row) throw new Error(`row ${name} not rendered`);
    return row;
  }

  function rowNames(): string[] {
    return Array.from(element.querySelectorAll('app-data-table tbody tr'))
      .map(tr => tr.querySelector('td:not(.data-table__td--checkbox)')?.textContent?.trim() ?? '');
  }

  function actionLabels(name: string): string[] {
    return Array.from(rowOf(name).querySelectorAll('.data-table__action-btn')).map(b => b.getAttribute('aria-label') ?? '');
  }

  function labels(...keys: string[]): string[] {
    return keys.map(key => i18n.translate(key));
  }

  async function clickAction(name: string, key: string): Promise<void> {
    const label = i18n.translate(key);
    const button = Array.from(rowOf(name).querySelectorAll<HTMLButtonElement>('.data-table__action-btn'))
      .find(b => b.getAttribute('aria-label') === label);
    if (!button) throw new Error(`${key} not offered for ${name}`);
    button.click();
    await settle(fixture);
  }

  function button(action: string): HTMLButtonElement | null {
    return element.querySelector(`[data-action="${action}"] button`);
  }

  async function click(action: string): Promise<void> {
    const target = button(action);
    if (!target) throw new Error(`${action} not rendered`);
    target.click();
    await settle(fixture);
  }

  function text(selector: string): string {
    return element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  function workspaceDialog(): HTMLElement | null {
    return element.querySelector('app-confirm-dialog[data-dialog="workspace"]');
  }

  async function confirmWorkspaceDialog(): Promise<void> {
    (workspaceDialog()!.querySelector('.confirm-dialog__confirm button') as HTMLButtonElement).click();
    await settle(fixture);
  }

  async function cancelWorkspaceDialog(): Promise<void> {
    (workspaceDialog()!.querySelector('.confirm-dialog__cancel button') as HTMLButtonElement).click();
    await settle(fixture);
  }

  describe('tournament picker (S9, S10)', () => {
    it('leads the page with the search picker of the active organization and loads nothing until one is picked', () => {
      expect(element.querySelector('[data-section="picker"] zh-tournament-picker')).not.toBeNull();
      expect(element.querySelector('.admin-registrations__header zh-tournament-picker')).toBeNull();
      expect(element.querySelector('zh-select[data-field="tournament"]')).toBeNull();
      expect(pickerOptionIds()).toEqual(['t-1']);
      expect(text('[data-state="no-tournament"]')).toContain(i18n.translate('registrations.picker.chooseFirst'));
      expect(element.querySelector('[data-section="tournament"]')).toBeNull();
      expect(element.querySelector('[role="tablist"]')).toBeNull();
      expect(button('create')).toBeNull();
      expect(repo.list).not.toHaveBeenCalled();
    });

    it('shows the tournament header right under the picker and the tabs once a tournament is picked', async () => {
      await pickInPicker('t-1');

      expect(repo.list).toHaveBeenCalledOnceWith('t-1', undefined);
      const sections = Array.from(element.querySelectorAll('.admin-registrations > *')).map(e => e.getAttribute('data-section') ?? e.tagName.toLowerCase());
      expect(sections.slice(0, 4)).toEqual(['header', 'picker', 'tournament', 'nav']);
      expect(pickerField().value).toBe('Copa Verano');
      expect(element.querySelector('[data-state="no-tournament"]')).toBeNull();
    });

    it('shows the registration count of the picked tournament in the picker', async () => {
      await pickInPicker('t-1');

      pickerOptionIds();
      expect(text('zh-tournament-picker [data-tournament="t-1"] [data-field="registrations"]'))
        .toBe(i18n.translate('tournamentPicker.registrations.other').replace('{count}', '5'));
    });

    it('remembers the picked tournament and opens it again', async () => {
      await pickInPicker('t-1');
      expect(localStorage.getItem(rememberedKey)).toBe('t-1');

      fixture.destroy();
      fixture = TestBed.createComponent(AdminRegistrationsPageComponent);
      component = fixture.componentInstance;
      element = fixture.nativeElement;
      fixture.detectChanges();
      await settle(fixture);

      expect(component.tournamentControl.value).toBe('t-1');
      expect(text('#admin-registrations-tournament-name')).toBe('Copa Verano');
    });

    it('opens the tournament named in the tournamentId query parameter (dashboard links), over the remembered one', async () => {
      localStorage.setItem(rememberedKey, 't-1');
      tournaments.update(items => [...items, { ...items[0], id: 't-2', name: 'Copa Invierno' }]);
      await TestBed.inject(Router).navigateByUrl('/?tournamentId=t-2');
      fixture.destroy();
      fixture = TestBed.createComponent(AdminRegistrationsPageComponent);
      component = fixture.componentInstance;
      element = fixture.nativeElement;
      fixture.detectChanges();
      await settle(fixture);

      expect(component.tournamentControl.value).toBe('t-2');
    });

    it('ignores a tournamentId query parameter of another organization', async () => {
      await TestBed.inject(Router).navigateByUrl('/?tournamentId=t-9');
      fixture.destroy();
      fixture = TestBed.createComponent(AdminRegistrationsPageComponent);
      component = fixture.componentInstance;
      element = fixture.nativeElement;
      fixture.detectChanges();
      await settle(fixture);

      expect(component.tournamentControl.value).toBe('');
    });

    it('ignores a remembered tournament that is not of the organization', async () => {
      localStorage.setItem(rememberedKey, 't-9');
      fixture.destroy();
      fixture = TestBed.createComponent(AdminRegistrationsPageComponent);
      component = fixture.componentInstance;
      element = fixture.nativeElement;
      fixture.detectChanges();
      await settle(fixture);

      expect(component.tournamentControl.value).toBe('');
      expect(element.querySelector('[data-state="no-tournament"]')).not.toBeNull();
    });

    it('explains that the organization has no tournaments instead of showing the picker', async () => {
      tournaments.set([]);
      await settle(fixture);

      expect(element.querySelector('zh-tournament-picker')).toBeNull();
      expect(element.querySelector('[data-state="no-tournaments"]')).not.toBeNull();
    });
  });

  describe('tabs (S9)', () => {
    it('keeps list, seeds and importer first and the assistant last and secondary; no tokens tab (S1)', async () => {
      await selectTournament();

      const tabs = Array.from(element.querySelectorAll('[role="tab"]'));
      expect(tabs.map(tab => tab.getAttribute('data-tab'))).toEqual(['list', 'seeds', 'importer', 'agent']);
      expect(tabs[3].classList).toContain('admin-registrations__tab--secondary');
      expect(tabs[3].textContent).toContain(i18n.translate('registrations.tabs.assistant'));
      expect(text('[data-tab="list"] [data-field="tab-count"]')).toBe('4');
      expect(element.querySelector('[role="tabpanel"]')?.getAttribute('aria-labelledby')).toBe('admin-registrations-tab-list');
    });

    it('moves between the tabs with the arrow keys, Home and End', async () => {
      await selectTournament();
      const tablist = element.querySelector('[role="tablist"]') as HTMLElement;
      const press = (key: string) => {
        tablist.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
        fixture.detectChanges();
      };

      press('ArrowRight');
      expect(component.activeTab()).toBe('seeds');
      expect(document.activeElement?.getAttribute('data-tab')).toBe('seeds');
      press('ArrowLeft');
      press('ArrowLeft');
      expect(component.activeTab()).toBe('agent');
      press('Home');
      expect(component.activeTab()).toBe('list');
      press('End');
      expect(component.activeTab()).toBe('agent');
      expect(element.querySelector('[data-tab="agent"]')?.getAttribute('tabindex')).toBe('0');
      expect(element.querySelector('[data-tab="list"]')?.getAttribute('tabindex')).toBe('-1');
    });
  });

  describe('tournament header (S1)', () => {
    it('shows the tournament, its facts, its places and its public state on one surface', async () => {
      await selectTournament();

      expect(repo.list).toHaveBeenCalledOnceWith('t-1', undefined);
      expect(text('#admin-registrations-tournament-name')).toBe('Copa Verano');
      expect(text('.admin-registrations__tournament-meta')).toContain('Cuarta');
      expect(text('.admin-registrations__tournament-meta')).toContain('Femenino');
      expect(text('.admin-registrations__tournament-meta')).toContain('Dobles');
      expect(element.querySelector('[data-chip="window"]')?.getAttribute('data-status')).toBe('open');
      expect(text('[data-chip="window"]')).toBe(i18n.translate('registrations.window.status.open'));
      expect(text('[data-chip="capacity"] .admin-registrations__chip-value')).toBe('3 / 8');
      expect(element.querySelector('[data-chip="public"]')?.getAttribute('data-status')).toBe('public');
      expect(element.querySelector('[data-hint="capacity-full"]')).toBeNull();
      expect(button('create')?.disabled).toBeFalse();
    });

    it('shows only the confirmed count for a tournament without maxPairs', async () => {
      repo.list.and.resolveTo({ items: [], capacity: buildCapacity({ maxPairs: null, placesLeft: null }) });
      await selectTournament();

      expect(text('[data-chip="capacity"] .admin-registrations__chip-value')).toBe('3');
    });

    it('reads the registration window from the dates and the manual close', async () => {
      setTournament({ registrationStartDate: '2099-01-01', registrationEndDate: '2099-02-01' });
      await selectTournament();
      expect(element.querySelector('[data-chip="window"]')?.getAttribute('data-status')).toBe('notStarted');

      setTournament({ registrationStartDate: '2020-01-01', registrationEndDate: '2020-02-01' });
      fixture.detectChanges();
      expect(element.querySelector('[data-chip="window"]')?.getAttribute('data-status')).toBe('ended');

      setTournament({ registrationStartDate: '', registrationEndDate: '', registrationsClosed: true });
      fixture.detectChanges();
      expect(element.querySelector('[data-chip="window"]')?.getAttribute('data-status')).toBe('closed');
      expect(text('[data-chip="window"]')).toBe(i18n.translate('registrations.window.status.closed'));
    });

    it('explains a full tournament in the header', async () => {
      repo.list.and.resolveTo({ items: [pending], capacity: buildCapacity({ confirmed: 8, placesLeft: 0 }) });
      await selectTournament();

      expect(element.querySelector('[data-hint="capacity-full"]')?.textContent)
        .toContain(i18n.translate('registrations.capacity.fullExplanation'));
    });
  });

  describe('public registration (S1)', () => {
    it('shows the registration link with copy, open and the public confirmed pairs', async () => {
      const writeText = spyOn(navigator.clipboard, 'writeText').and.resolveTo();
      await selectTournament();

      const url = `${window.location.origin}/tournaments/copa-verano-a1b2/register`;
      expect(text('[data-field="registration-url"]')).toBe(url);
      expect(element.querySelector('[data-action="open-link"]')?.getAttribute('href')).toBe(url);
      expect(element.querySelector('[data-action="open-link"]')?.getAttribute('target')).toBe('_blank');
      expect(element.querySelector('[data-action="confirmed-pairs"]')?.getAttribute('href'))
        .toBe('/tournaments/copa-verano-a1b2/confirmed-pairs');
      expect(button('make-public')).toBeNull();

      await click('copy-link');
      expect(writeText).toHaveBeenCalledOnceWith(url);
      expect(notifications.success).toHaveBeenCalledWith('admin.tournaments.share.copySuccess');
    });

    it('makes a private tournament public only after the confirm-dialog', async () => {
      setTournament({ isPublic: false, publicSlug: undefined });
      await selectTournament();
      expect(element.querySelector('[data-chip="public"]')?.getAttribute('data-status')).toBe('private');
      expect(element.querySelector('[data-field="registration-url"]')).toBeNull();

      await click('make-public');
      expect(workspaceDialog()).not.toBeNull();
      await cancelWorkspaceDialog();
      expect(workspaceDialog()).toBeNull();
      expect(saveTournament).not.toHaveBeenCalled();

      await click('make-public');
      await confirmWorkspaceDialog();

      expect(saveTournament).toHaveBeenCalledOnceWith({ id: 't-1', isPublic: true });
      expect(notifications.success).toHaveBeenCalledWith(i18n.translate('registrations.public.feedback.published'));
      expect(workspaceDialog()).toBeNull();
      expect(text('[data-field="registration-url"]')).toContain('/tournaments/copa-verano-a1b2/register');
    });

    it('reports a refused publication with its translation key', async () => {
      setTournament({ isPublic: false, publicSlug: undefined });
      saveTournament.and.rejectWith(new Error('tournaments.errors.forbidden'));
      await selectTournament();

      await click('make-public');
      await confirmWorkspaceDialog();

      expect(notifications.error).toHaveBeenCalledWith(i18n.translate('tournaments.errors.forbidden'));
      expect(element.querySelector('[data-chip="public"]')?.getAttribute('data-status')).toBe('private');
    });

    it('explains that the link comes with the first public save while the slug is missing', async () => {
      setTournament({ publicSlug: undefined });
      await selectTournament();

      expect(element.querySelector('[data-state="link-pending"]')).not.toBeNull();
      expect(element.querySelector('[data-field="registration-url"]')).toBeNull();
    });
  });

  describe('close and reopen (S1)', () => {
    it('closes registrations only after the confirm-dialog and reads the tournament again', async () => {
      refreshTournament.and.callFake(async () => {
        setTournament({ registrationsClosed: true });
        return undefined;
      });
      await selectTournament();

      await click('close');
      await cancelWorkspaceDialog();
      expect(repo.close).not.toHaveBeenCalled();

      await click('close');
      await confirmWorkspaceDialog();

      expect(repo.close).toHaveBeenCalledOnceWith('t-1');
      expect(refreshTournament).toHaveBeenCalledOnceWith('t-1');
      expect(element.querySelector('[data-chip="window"]')?.getAttribute('data-status')).toBe('closed');
      expect(button('close')).toBeNull();
      expect(button('reopen')).not.toBeNull();
    });

    it('reopens closed registrations after the confirm-dialog', async () => {
      setTournament({ registrationsClosed: true });
      await selectTournament();

      await click('reopen');
      await confirmWorkspaceDialog();

      expect(repo.reopen).toHaveBeenCalledOnceWith('t-1');
      expect(refreshTournament).toHaveBeenCalledOnceWith('t-1');
    });

    it('keeps the tournament as it was when the API refuses the close', async () => {
      repo.close.and.rejectWith(new Error('tournaments.errors.forbidden'));
      await selectTournament();

      await click('close');
      await confirmWorkspaceDialog();

      expect(notifications.error).toHaveBeenCalledWith(i18n.translate('tournaments.errors.forbidden'));
      expect(refreshTournament).not.toHaveBeenCalled();
    });
  });

  describe('generate draw (S1)', () => {
    let navigate: jasmine.Spy;

    beforeEach(() => {
      navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
      repo.list.and.resolveTo({ items: [pending, confirmedFree, confirmedSecond], capacity: buildCapacity() });
    });

    const drawRoute = [['/admin/tournaments', 't-1', 'draw'], { queryParams: { import: 'confirmed' } }];

    it('warns that registrations are still open and opens the planner only after confirmation', async () => {
      await selectTournament();

      await click('generate-draw');
      expect(text('app-confirm-dialog[data-dialog="workspace"] .confirm-dialog__title'))
        .toBe(i18n.translate('registrations.workspace.confirm.generateDraw.title'));
      await cancelWorkspaceDialog();
      expect(navigate).not.toHaveBeenCalled();

      await click('generate-draw');
      await confirmWorkspaceDialog();
      expect(navigate).toHaveBeenCalledOnceWith(...drawRoute as [string[], object]);
    });

    it('opens the planner at once when registrations are closed', async () => {
      setTournament({ registrationsClosed: true });
      await selectTournament();

      await click('generate-draw');

      expect(workspaceDialog()).toBeNull();
      expect(navigate).toHaveBeenCalledOnceWith(...drawRoute as [string[], object]);
    });

    it('stays disabled and explains why with fewer than two confirmed registrations', async () => {
      repo.list.and.resolveTo({ items: [pending, confirmedFree], capacity: buildCapacity() });
      await selectTournament();

      expect(button('generate-draw')?.disabled).toBeTrue();
      expect(element.querySelector('[data-hint="draw-needs-confirmed"]')).not.toBeNull();
    });
  });

  describe('list', () => {
    it('shows the loading state while the list is read', async () => {
      let resolve!: (list: TournamentRegistrationList) => void;
      repo.list.and.returnValue(new Promise(r => (resolve = r)));
      await selectTournament();
      expect(element.querySelector('app-data-table app-loading-state')).not.toBeNull();

      resolve({ items: [pending], capacity: buildCapacity() });
      await settle(fixture);
      expect(element.querySelector('app-data-table app-loading-state')).toBeNull();
      expect(rowOf('Ana Gil')).toBeTruthy();
    });

    it('shows the empty state when the tournament has no registrations', async () => {
      repo.list.and.resolveTo({ items: [], capacity: buildCapacity({ confirmed: 0, pending: 0, waitlisted: 0, placesLeft: 8 }) });
      await selectTournament();

      expect(element.querySelector('app-data-table app-empty-state')).not.toBeNull();
    });

    it('shows the translated load error and retries', async () => {
      repo.list.and.rejectWith(new Error('registrations.errors.tournament_not_found'));
      await selectTournament();

      const alert = element.querySelector('.admin-registrations__load-error');
      expect(alert?.textContent?.trim()).toBe(i18n.translate('registrations.errors.tournament_not_found'));
      expect(element.querySelector('app-data-table app-error-state')).not.toBeNull();

      repo.list.and.resolveTo({ items: [pending], capacity: buildCapacity() });
      (element.querySelector('app-data-table app-error-state button') as HTMLButtonElement).click();
      await settle(fixture);
      expect(element.querySelector('.admin-registrations__load-error')).toBeNull();
      expect(rowOf('Ana Gil')).toBeTruthy();
    });

    it('splits the list into status segments with their counts, without reading it again (S1)', async () => {
      await selectTournament();

      const segments = Array.from(element.querySelectorAll('.admin-registrations__segment'));
      expect(segments.map(segment => segment.getAttribute('data-group'))).toEqual(['pending', 'confirmed', 'waitlisted', 'closed', 'all']);
      expect(segments.map(segment => segment.querySelector('[data-field="count"]')?.textContent?.trim())).toEqual(['1', '1', '1', '1', '4']);
      expect(element.querySelector('[data-group="all"]')?.getAttribute('aria-pressed')).toBe('true');
      expect(rowNames().length).toBe(4);

      (element.querySelector('[data-group="pending"]') as HTMLButtonElement).click();
      await settle(fixture);
      expect(element.querySelector('[data-group="pending"]')?.getAttribute('aria-pressed')).toBe('true');
      expect(rowNames()).toEqual(['Ana Gil / Bea Paz']);

      (element.querySelector('[data-group="closed"]') as HTMLButtonElement).click();
      await settle(fixture);
      expect(rowNames()).toEqual(['Eva Luna']);
      expect(repo.list).toHaveBeenCalledTimes(1);
    });

    it('filters payment and names locally inside the segment', async () => {
      await selectTournament();

      component.onFiltersApplied({ paymentStatus: 'paid', search: '' });
      await settle(fixture);

      expect(rowNames()).toEqual(['Caro Ruiz']);
      expect(repo.list).toHaveBeenCalledTimes(1);
    });

    it('flags the registrations the API holds for a gender review, in the table and the cards (S4)', async () => {
      repo.list.and.resolveTo({
        items: [{ ...pending, requiresGenderReview: true }, waitlistedPaid, confirmedFree, rejected], capacity: buildCapacity()
      });
      await selectTournament();
      const badge = i18n.translate('registrations.genderReview.badge');

      expect(rowOf('Ana Gil').textContent).toContain(badge);
      expect(rowOf('Caro Ruiz').textContent).not.toContain(badge);

      fixture.debugElement.query(By.directive(ZhCollectionViewComponent)).componentInstance.setMode('cards');
      await settle(fixture);
      const card = (name: string) => Array.from(element.querySelectorAll<HTMLElement>('zh-list-card'))
        .find(c => c.textContent?.includes(name))!;

      expect(card('Ana Gil').textContent).toContain(badge);
      expect(card('Caro Ruiz').textContent).not.toContain(badge);
    });

    it('marks the participants pending approval and explains that confirming approves them (S2)', async () => {
      pendingPlayerIds = ['p-2'];
      await selectTournament();
      const badge = i18n.translate('registrations.pendingPlayer.badge');

      expect(rowOf('Ana Gil').textContent).toContain(badge);
      expect(rowOf('Caro Ruiz').textContent).not.toContain(badge);
      expect(element.querySelector('[data-hint="pending-players"]')!.textContent)
        .toContain(i18n.translate('registrations.pendingPlayer.hint'));
      expect(component.helpSections.some(s => s.titleKey === 'registrations.help.pendingPlayersTitle')).toBeTrue();

      fixture.debugElement.query(By.directive(ZhCollectionViewComponent)).componentInstance.setMode('cards');
      await settle(fixture);
      const card = (name: string) => Array.from(element.querySelectorAll<HTMLElement>('zh-list-card'))
        .find(c => c.textContent?.includes(name))!;
      expect(card('Ana Gil').querySelector('[data-field="pending-players"]')!.textContent).toContain('Bea Paz');
      expect(card('Caro Ruiz').querySelector('[data-field="pending-players"]')).toBeNull();
    });

    it('shows no pending-player hint when every participant is an approved player', async () => {
      await selectTournament();
      expect(element.querySelector('[data-hint="pending-players"]')).toBeNull();
      expect(rowOf('Ana Gil').textContent).not.toContain(i18n.translate('registrations.pendingPlayer.badge'));
    });

    it('shows the seed of a seeded registration', async () => {
      await selectTournament();

      expect(rowOf('Dani Sosa').textContent).toContain('#1');
    });

    it('offers only the D2 transitions and payment marks of each row', async () => {
      await selectTournament();

      expect(actionLabels('Ana Gil')).toEqual(labels(
        'registrations.action.details', 'registrations.action.confirm', 'registrations.action.reject', 'registrations.action.waitlist',
        'registrations.action.withdraw.pair', 'registrations.action.markPaid', 'share.label'));
      expect(actionLabels('Caro Ruiz')).toEqual(labels(
        'registrations.action.details', 'registrations.action.confirm', 'registrations.action.withdraw.pair',
        'registrations.action.markRefunded', 'share.label'));
      expect(actionLabels('Dani Sosa')).toEqual(labels('registrations.action.details', 'registrations.action.withdraw.pair', 'share.label'));
      expect(actionLabels('Eva Luna')).toEqual(labels('registrations.action.details', 'share.label'));
    });

    it('confirms at once with the revision that was read', async () => {
      await selectTournament();
      await clickAction('Ana Gil', 'registrations.action.confirm');

      expect(element.querySelector('app-confirm-dialog')).toBeNull();
      expect(repo.transition).toHaveBeenCalledOnceWith('t-1', 'r-1', 'confirm', 2);
      expect(notifications.success).toHaveBeenCalled();
      expect(repo.list).toHaveBeenCalledTimes(2);
    });

    it('waitlists at once', async () => {
      await selectTournament();
      await clickAction('Ana Gil', 'registrations.action.waitlist');

      expect(repo.transition).toHaveBeenCalledOnceWith('t-1', 'r-1', 'waitlist', 2);
    });

    it('replaces confirm with its explanation while the places are taken', async () => {
      repo.list.and.resolveTo({ items: [pending], capacity: buildCapacity({ confirmed: 8, placesLeft: 0 }) });
      await selectTournament();

      expect(actionLabels('Ana Gil')).not.toContain(i18n.translate('registrations.action.confirm'));
      await clickAction('Ana Gil', 'registrations.action.confirmFull');

      expect(notifications.warning).toHaveBeenCalledOnceWith(i18n.translate('registrations.capacity.fullExplanation'));
      expect(repo.transition).not.toHaveBeenCalled();
    });

    it('rejects only after the confirm-dialog and never when it is cancelled', async () => {
      await selectTournament();

      await clickAction('Ana Gil', 'registrations.action.reject');
      expect(element.querySelector('app-confirm-dialog')).not.toBeNull();
      (element.querySelector('.confirm-dialog__cancel button') as HTMLButtonElement).click();
      await settle(fixture);
      expect(element.querySelector('app-confirm-dialog')).toBeNull();
      expect(repo.transition).not.toHaveBeenCalled();

      await clickAction('Ana Gil', 'registrations.action.reject');
      (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);
      expect(repo.transition).toHaveBeenCalledOnceWith('t-1', 'r-1', 'reject', 2);
      expect(element.querySelector('app-confirm-dialog')).toBeNull();
    });

    it('withdraws a confirmed pair only after a confirm-dialog that explains the players are freed (S3)', async () => {
      await selectTournament();

      await clickAction('Dani Sosa', 'registrations.action.withdraw.pair');
      expect(repo.transition).not.toHaveBeenCalled();
      expect(text('.confirm-dialog__title')).toBe(i18n.translate('registrations.confirmAction.withdraw.pair.title'));
      expect(text('.confirm-dialog__message'))
        .toBe(i18n.translate('registrations.confirmAction.withdraw.pair.message').replace('{names}', 'Dani Sosa'));
      expect(text('.confirm-dialog__warning')).toBe(i18n.translate('registrations.confirmAction.withdraw.warning'));
      expect(text('.confirm-dialog__confirm')).toBe(i18n.translate('registrations.action.withdraw.pair'));
      (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);
      expect(repo.transition).toHaveBeenCalledOnceWith('t-1', 'r-3', 'cancel', 2);
    });

    it('withdraws nothing when the confirm-dialog is cancelled', async () => {
      await selectTournament();

      await clickAction('Ana Gil', 'registrations.action.withdraw.pair');
      (element.querySelector('.confirm-dialog__cancel button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(element.querySelector('app-confirm-dialog')).toBeNull();
      expect(repo.transition).not.toHaveBeenCalled();
      expect(repo.list).toHaveBeenCalledTimes(1);
    });

    it('names the withdrawal by the modality: a player in singles, a team in team sports', async () => {
      setTournament({ modalityKey: 'single' });
      await selectTournament();
      expect(actionLabels('Dani Sosa')).toContain(i18n.translate('registrations.action.withdraw.player'));

      setTournament({ modalityKey: 'teams' });
      fixture.detectChanges();
      expect(actionLabels('Dani Sosa')).toContain(i18n.translate('registrations.action.withdraw.team'));
    });

    it('shows each registration availability compactly in the list and the cards (S5)', async () => {
      repo.list.and.resolveTo({
        items: [
          { ...pending, availability: { kind: 'available', windows: [
            { date: '2030-12-07', start: '09:00', end: '13:00' }, { date: '2030-12-06', start: '18:00', end: '23:00' }
          ] } },
          { ...confirmedFree, availability: { kind: 'unavailable', windows: [{ date: '2030-12-08', start: '00:00', end: '23:59' }] } },
          rejected
        ],
        capacity: buildCapacity()
      });
      await selectTournament();

      const short = (day: string) => i18n.translate(`availability.weekday.short.${day}`);
      expect(rowOf('Ana Gil').textContent)
        .toContain(`${i18n.translate('registrations.availability.available')}: ${short('fri')} 18–23, ${short('sat')} 9–13`);
      expect(rowOf('Dani Sosa').textContent).toContain(`${i18n.translate('registrations.availability.unavailable')}: ${short('sun')}`);
      expect(rowOf('Eva Luna').textContent).toContain(i18n.translate('registrations.availability.none'));

      fixture.debugElement.query(By.directive(ZhCollectionViewComponent)).componentInstance.setMode('cards');
      fixture.detectChanges();
      expect(text('[data-field="availability"]'))
        .toContain(`${i18n.translate('registrations.availability.available')}: ${short('fri')} 18–23`);
    });

    it('marks a payment as paid at once and as refunded only after the confirm-dialog', async () => {
      await selectTournament();

      await clickAction('Ana Gil', 'registrations.action.markPaid');
      expect(repo.setPayment).toHaveBeenCalledOnceWith('t-1', 'r-1', 'paid', 2);

      await clickAction('Caro Ruiz', 'registrations.action.markRefunded');
      expect(repo.setPayment).toHaveBeenCalledTimes(1);
      (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);
      expect(repo.setPayment).toHaveBeenCalledWith('t-1', 'r-2', 'refunded', 2);
    });

    it('opens the new registration in a side sheet and closes it again (S1)', async () => {
      await selectTournament();
      await click('create');

      const sheet = element.querySelector('[data-section="create-sheet"]');
      expect(sheet?.getAttribute('role')).toBe('dialog');
      expect(sheet?.getAttribute('aria-modal')).toBe('true');
      expect(sheet?.querySelector('app-registration-form-panel')).not.toBeNull();

      (element.querySelector('.admin-registrations__sheet-close') as HTMLButtonElement).click();
      await settle(fixture);
      expect(element.querySelector('[data-section="create-sheet"]')).toBeNull();
    });
  });

  describe('seeds (S1)', () => {
    beforeEach(async () => {
      repo.list.and.resolveTo({ items: [pending, confirmedFree, confirmedSecond], capacity: buildCapacity() });
      await selectTournament();
      component.setTab('seeds');
      await settle(fixture);
    });

    function seedInput(registrationId: string): HTMLInputElement {
      return element.querySelector(`[data-registration="${registrationId}"] input`) as HTMLInputElement;
    }

    async function typeSeed(registrationId: string, value: string): Promise<void> {
      const input = seedInput(registrationId);
      input.value = value;
      input.dispatchEvent(new Event('input'));
      await settle(fixture);
    }

    function issueOf(registrationId: string): string {
      return text(`[data-registration="${registrationId}"] .admin-registrations__seed-issue`);
    }

    it('lists only the confirmed registrations, seeded first, with their stored seed', () => {
      const rows = Array.from(element.querySelectorAll('[data-registration]')).map(row => row.getAttribute('data-registration'));
      expect(rows).toEqual(['r-3', 'r-5']);
      expect(seedInput('r-3').value).toBe('1');
      expect(seedInput('r-5').value).toBe('');
      expect(element.querySelector('[data-hint="seeds-pending"]')).not.toBeNull();
      expect(button('save-seeds')?.disabled).toBeTrue();
    });

    it('blocks a repeated rank and a rank above the confirmed count', async () => {
      await typeSeed('r-5', '1');
      expect(issueOf('r-3')).toBe(i18n.translate('registrations.seeds.issues.duplicate'));
      expect(issueOf('r-5')).toBe(i18n.translate('registrations.seeds.issues.duplicate'));
      expect(seedInput('r-5').getAttribute('aria-invalid')).toBe('true');
      expect(button('save-seeds')?.disabled).toBeTrue();

      await typeSeed('r-5', '3');
      expect(issueOf('r-5')).toBe(i18n.translate('registrations.seeds.issues.outOfRange').replace('{max}', '2'));
      expect(button('save-seeds')?.disabled).toBeTrue();

      await typeSeed('r-5', '0');
      expect(issueOf('r-5')).toBe(i18n.translate('registrations.seeds.issues.invalid'));
      expect(button('save-seeds')?.disabled).toBeTrue();
    });

    it('saves every confirmed registration with its rank and confirms', async () => {
      await typeSeed('r-5', '2');
      expect(button('save-seeds')?.disabled).toBeFalse();

      await click('save-seeds');

      expect(repo.saveSeeds).toHaveBeenCalledOnceWith('t-1', [
        { registrationId: 'r-3', seedRank: 1 },
        { registrationId: 'r-5', seedRank: 2 }
      ]);
      expect(notifications.success).toHaveBeenCalledWith(i18n.translate('registrations.seeds.feedback.saved'));
      expect(repo.list).toHaveBeenCalledTimes(2);
    });

    it('clears every seed with null', async () => {
      await click('clear-seeds');
      await click('save-seeds');

      expect(repo.saveSeeds).toHaveBeenCalledOnceWith('t-1', [
        { registrationId: 'r-3', seedRank: null },
        { registrationId: 'r-5', seedRank: null }
      ]);
    });

    it('shows the translated API refusal by its code and keeps the typed ranks', async () => {
      repo.saveSeeds.and.rejectWith(new Error('registrations.errors.seed_not_confirmed'));
      await typeSeed('r-5', '2');

      await click('save-seeds');

      expect(text('[data-state="seeds-error"]')).toBe(i18n.translate('registrations.errors.seed_not_confirmed'));
      expect(seedInput('r-5').value).toBe('2');
    });

    it('discards the typed ranks', async () => {
      await typeSeed('r-5', '2');
      await click('discard-seeds');

      expect(seedInput('r-5').value).toBe('');
      expect(button('save-seeds')?.disabled).toBeTrue();
    });

    it('explains that there is nothing to seed without confirmed registrations', async () => {
      repo.list.and.resolveTo({ items: [pending], capacity: buildCapacity() });
      await component.facade.load();
      await settle(fixture);

      expect(element.querySelector('[data-state="no-confirmed"]')).not.toBeNull();
    });
  });

  describe('registration detail (S3, S5)', () => {
    const withAvailability = {
      ...pending,
      contactEmail: 'ana@club.test', notes: 'Paga en efectivo',
      availability: { kind: 'available' as const, windows: [
        { date: '2030-12-02', start: '09:00', end: '13:00' }, { date: '2030-12-01', start: '18:00', end: '23:00' },
        { date: '2030-12-03', start: '00:00', end: '23:59' }
      ] }
    };

    async function openDetail(name: string): Promise<HTMLElement> {
      await clickAction(name, 'registrations.action.details');
      const sheet = element.querySelector('[data-section="detail-sheet"]') as HTMLElement;
      if (!sheet) throw new Error('detail sheet not open');
      return sheet;
    }

    it('shows the participants, status, contact, notes and the full availability', async () => {
      repo.list.and.resolveTo({ items: [withAvailability, confirmedFree], capacity: buildCapacity() });
      await selectTournament();
      const sheet = await openDetail('Ana Gil');

      expect(sheet.getAttribute('role')).toBe('dialog');
      expect(text('#admin-registrations-detail-title')).toBe('Ana Gil / Bea Paz');
      expect(sheet.querySelector('[data-chip="status"]')?.getAttribute('data-status')).toBe('pending');
      expect(text('[data-field="contact"]')).toBe('ana@club.test');
      expect(text('[data-field="notes"]')).toBe('Paga en efectivo');
      expect(text('.admin-registrations__detail-kind')).toContain(i18n.translate('registrations.availability.detail.available'));
      const windows = Array.from(sheet.querySelectorAll('[data-field="availability-windows"] li')).map(li => li.textContent?.trim());
      const long = (day: string) => i18n.translate(`availability.weekday.long.${day}`);
      expect(windows).toEqual([
        `${long('sun')} 01/12 · 18:00–23:00`,
        `${long('mon')} 02/12 · 09:00–13:00`,
        `${long('tue')} 03/12 · ${i18n.translate('registrations.availability.wholeDay')}`
      ]);
    });

    it('says when no availability was given', async () => {
      await selectTournament();
      await openDetail('Dani Sosa');

      expect(text('[data-state="no-availability"]')).toBe(i18n.translate('registrations.availability.notGiven'));
    });

    it('offers the allowed actions and withdraws the pair from the detail after the confirm-dialog', async () => {
      await selectTournament();
      const sheet = await openDetail('Dani Sosa');

      expect(Array.from(sheet.querySelectorAll('[data-detail-action]')).map(a => a.getAttribute('data-detail-action'))).toEqual(['cancel']);
      expect(text('[data-hint="withdraw"]')).toBe(i18n.translate('registrations.detail.withdrawHint.pair'));
      (sheet.querySelector('[data-detail-action="cancel"] button') as HTMLButtonElement).click();
      await settle(fixture);
      expect(repo.transition).not.toHaveBeenCalled();
      (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(repo.transition).toHaveBeenCalledOnceWith('t-1', 'r-3', 'cancel', 2);
      expect(element.querySelector('[data-section="detail-sheet"]')).toBeNull();
    });

    it('keeps the detail open when the API refuses the withdrawal', async () => {
      repo.transition.and.rejectWith(new Error('registrations.errors.invalid_transition'));
      await selectTournament();
      const sheet = await openDetail('Dani Sosa');
      (sheet.querySelector('[data-detail-action="cancel"] button') as HTMLButtonElement).click();
      await settle(fixture);
      (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(notifications.error).toHaveBeenCalledOnceWith(i18n.translate('registrations.errors.invalid_transition'));
      expect(element.querySelector('[data-section="detail-sheet"]')).not.toBeNull();
    });

    it('offers no actions and no withdrawal hint for a rejected registration, and closes', async () => {
      await selectTournament();
      const sheet = await openDetail('Eva Luna');

      expect(sheet.querySelector('[data-section="detail-actions"]')).toBeNull();
      expect(sheet.querySelector('[data-hint="withdraw"]')).toBeNull();
      (element.querySelector('[data-action="close-detail"]') as HTMLButtonElement).click();
      await settle(fixture);
      expect(element.querySelector('[data-section="detail-sheet"]')).toBeNull();
    });
  });

  it('starts without a selection when the organization changes', async () => {
    await selectTournament();
    organizationChanged.update(v => v + 1);
    await settle(fixture);

    expect(component.tournamentControl.value).toBe('');
    expect(element.querySelector('[data-state="no-tournament"]')).not.toBeNull();
    expect(component.facade.registrations()).toEqual([]);
  });

  describe('teams tournament (teams S1)', () => {
    const tigres = buildRegistration({
      id: 'r-t1', participants: [], team: { id: 'tm-1', name: 'Los Tigres', memberCount: 7, status: 'pending_approval' }
    });
    const leones = buildRegistration({
      id: 'r-t2', status: 'confirmed', participants: [], team: { id: 'tm-2', name: 'Los Leones', memberCount: 1, status: 'active' }
    });

    beforeEach(async () => {
      setTournament({ modalityKey: 'teams', modalityName: 'Equipos' });
      repo.list.and.resolveTo({ items: [tigres, leones], capacity: buildCapacity() });
      await selectTournament();
    });

    it('lists the teams with their member count and marks the one pending approval', () => {
      expect(component.listColumns().slice(0, 3).map(c => c.labelKey)).toEqual([
        'registrations.column.team', 'registrations.column.members', 'registrations.column.teamReview'
      ]);
      expect(rowNames()).toEqual(['Los Tigres', 'Los Leones']);
      expect(rowOf('Los Tigres').textContent).toContain(i18n.plural('registrations.team.memberCount', 7));
      expect(rowOf('Los Tigres').textContent).toContain(i18n.translate('registrations.team.pendingBadge'));
      expect(rowOf('Los Leones').textContent).toContain(i18n.plural('registrations.team.memberCount', 1));
      expect(rowOf('Los Leones').textContent).not.toContain(i18n.translate('registrations.team.pendingBadge'));
    });

    it('shows the team, its member count and the pending badge in the cards', async () => {
      fixture.debugElement.query(By.directive(ZhCollectionViewComponent)).componentInstance.setMode('cards');
      await settle(fixture);
      const card = Array.from(element.querySelectorAll('zh-list-card')).find(c => c.textContent?.includes('Los Tigres'))!;
      expect(card.querySelector('.zh-list-card__title')?.textContent?.trim()).toBe('Los Tigres');
      expect(card.querySelector('[data-field="team-members"]')?.textContent).toContain(i18n.plural('registrations.team.memberCount', 7));
      expect(card.textContent).toContain(i18n.translate('registrations.team.pendingBadge'));
    });

    it('finds a registration by its team name', async () => {
      component.onFiltersApplied({ search: 'leon' });
      await settle(fixture);
      expect(rowNames()).toEqual(['Los Leones']);
    });

    it('shows the members of the team in the detail sheet, with its captain', async () => {
      teamRepo.getById.and.resolveTo({
        id: 'tm-1', organizationId: 'org-1', sportId: 's-1', name: 'Los Tigres', categoryId: null, logoUrl: null, notes: null,
        isActive: true, status: 'pending_approval', pendingSince: null, captainPlayerId: 'p-2',
        members: [{ playerId: 'p-1', displayName: 'Ana Gil', isCaptain: false }, { playerId: 'p-2', displayName: 'Bea Paz', isCaptain: true }],
        createdAt: '', updatedAt: ''
      });
      await clickAction('Los Tigres', 'registrations.action.details');

      expect(teamRepo.getById).toHaveBeenCalledOnceWith('tm-1');
      expect(text('#admin-registrations-detail-title')).toBe('Los Tigres');
      const members = Array.from(element.querySelectorAll('[data-field="team-members"] li')).map(li => li.textContent?.replace(/\s+/g, ' ').trim());
      expect(members).toEqual(['Ana Gil', `Bea Paz · ${i18n.translate('registrations.team.captain')}`]);
      expect(text('[data-hint="team-pending"]')).toContain(i18n.translate('registrations.team.pendingHint'));
    });

    it('says when the members cannot be read', async () => {
      teamRepo.getById.and.rejectWith(new Error('common.networkUnavailable'));
      await clickAction('Los Leones', 'registrations.action.details');
      expect(text('[data-state="team-members-unknown"]')).toBe(i18n.translate('registrations.team.membersUnavailable'));
    });

    it('names the team when withdrawing it', async () => {
      await clickAction('Los Leones', 'registrations.action.withdraw.team');
      expect(element.querySelector('app-confirm-dialog')?.textContent).toContain('Los Leones');
    });
  });

  describe('assistant tab (S12)', () => {
    async function openAssistant(): Promise<ChatbotBubbleComponent> {
      await selectTournament();
      component.setTab('agent');
      fixture.detectChanges();
      component.openEmbeddedChat();
      await settle(fixture);
      return fixture.debugElement.query(By.directive(ChatbotBubbleComponent)).componentInstance;
    }

    it('presents the keyword assistant as one compact, secondary card (S9)', async () => {
      await selectTournament();
      component.setTab('agent');
      fixture.detectChanges();

      expect(text('.admin-registrations__agent-desc')).toBe(i18n.translate('registrations.agent.summary'));
      expect(element.querySelector('.admin-registrations__agent-how-list')).toBeNull();
      expect(button('open-assistant')).not.toBeNull();
    });

    it('offers the tournaments of the active organization and "Otro" in the assistant greeting', async () => {
      await openAssistant();

      const chips = Array.from(element.querySelectorAll('.chatbot__quick-reply')).map(chip => chip.textContent?.trim());
      expect(chips).toEqual(['Copa Verano', 'Otro']);
    });

    it('selects the tournament chosen in the assistant in the page and remembers it', async () => {
      tournaments.update(items => [...items, { ...tournament, id: 't-2', name: 'Copa Invierno' }]);
      const chatbot = await openAssistant();

      chatbot.tournamentSelected.emit('t-2');
      await settle(fixture);

      expect(component.tournamentControl.value).toBe('t-2');
      expect(repo.list.calls.mostRecent().args[0]).toBe('t-2');
      expect(localStorage.getItem(rememberedKey)).toBe('t-2');
    });

    it('ignores a tournament outside the active organization', async () => {
      const chatbot = await openAssistant();

      chatbot.tournamentSelected.emit('t-9');
      await settle(fixture);

      expect(component.tournamentControl.value).toBe('t-1');
      expect(localStorage.getItem(rememberedKey)).toBeNull();
    });
  });

  describe('importer tab', () => {
    const importerButton = (action: string) =>
      element.querySelector(`app-file-importer [data-action="${action}"] button, app-file-importer button[data-action="${action}"]`) as HTMLButtonElement;

    it('appears only once a tournament is chosen: the page picker drives it, it has no selector of its own', async () => {
      expect(element.querySelector('[data-tab="importer"]')).toBeNull();

      await selectTournament();
      component.setTab('importer');
      fixture.detectChanges();

      expect(element.querySelectorAll('zh-tournament-picker').length).toBe(1);
      expect(element.querySelector('[data-section="importer"] zh-select')).toBeNull();
      expect(element.querySelector('[data-state="importer-tournament"]')).toBeNull();
      expect(element.querySelector('app-file-importer .file-importer__notice')).toBeNull();
    });

    it('says that the importer is still a simulated preview (S9)', async () => {
      await selectTournament();
      component.setTab('importer');
      fixture.detectChanges();

      expect(text('[data-hint="importer-preview"]')).toContain(i18n.translate('registrations.importer.previewNotice'));
    });

    it('downloads the template and processes the file once a tournament is chosen', async () => {
      const download = spyOn(component, 'downloadRegistrationTemplate');
      const process = spyOn(component, 'processImporterFile').and.resolveTo();
      await selectTournament();
      component.setTab('importer');
      await settle(fixture);

      expect(component.importerTournamentId()).toBe('t-1');
      importerButton('download-template').click();
      expect(download).toHaveBeenCalled();

      component.onImporterFileChange(new File(['a'], 'inscripciones.csv', { type: 'text/csv' }));
      await settle(fixture);
      expect(element.querySelector('app-file-importer .file-importer__file-name')?.textContent?.trim()).toBe('inscripciones.csv');
      importerButton('process').click();
      expect(process).toHaveBeenCalled();
    });

    it('clears the file but keeps the page tournament when the importer is reset', async () => {
      await selectTournament();
      component.setTab('importer');
      component.onImporterFileChange(new File(['a'], 'inscripciones.csv', { type: 'text/csv' }));
      component.resetImporter();
      await settle(fixture);

      expect(component.importerTournamentId()).toBe('t-1');
      expect(component.importerFile()).toBeNull();
      expect(importerButton('download-template').disabled).toBeFalse();
    });

    it('drops the chosen file when the page tournament changes', async () => {
      await selectTournament();
      component.setTab('importer');
      component.onImporterFileChange(new File(['a'], 'inscripciones.csv', { type: 'text/csv' }));
      await selectTournament('');

      expect(component.importerFile()).toBeNull();
      expect(component.importerTournamentId()).toBe('');
      expect(element.querySelector('app-file-importer')).toBeNull();
    });
  });
});
