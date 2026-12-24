import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { By } from '@angular/platform-browser';
import { AdminTeamsPageComponent, TeamRow } from './admin-teams-page.component';
import { ApiTeamRepository } from '../../../../core/repositories/api/api-team.repository';
import { ApiSportRepository } from '../../../../core/repositories/api/api-sport.repository';
import { ApiCategoryRepository } from '../../../../core/repositories/api/api-category.repository';
import { ApiPlayerRepository } from '../../../../core/repositories/api/api-player.repository';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { Sport, Team, TeamPageQuery } from '../../../../core/models';
import { ZhCollectionViewComponent } from '../../../../shared/components/zh-collection-view/zh-collection-view.component';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';

const tigres: Team = {
  id: 'tm-1', organizationId: 'org-1', sportId: 's-fut', name: 'Los Tigres', categoryId: null, logoUrl: null, notes: null,
  isActive: true, status: 'pending_approval', pendingSince: '2026-12-01T10:00:00Z', captainPlayerId: 'p-2',
  members: [
    { playerId: 'p-1', displayName: 'Ana Gil', isCaptain: false },
    { playerId: 'p-2', displayName: 'Bea Paz', isCaptain: true }
  ],
  createdAt: '', updatedAt: ''
};
const leones: Team = { ...tigres, id: 'tm-2', name: 'Los Leones', status: 'active', pendingSince: null, captainPlayerId: null, members: [] };

const settle = async (fixture: ComponentFixture<unknown>) => {
  for (let i = 0; i < 4; i++) {
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }
};

describe('AdminTeamsPageComponent', () => {
  let fixture: ComponentFixture<AdminTeamsPageComponent>;
  let component: AdminTeamsPageComponent;
  let repo: jasmine.SpyObj<ApiTeamRepository>;
  let i18n: I18nService;
  const t = (key: string) => i18n.translate(key);
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    localStorage.setItem('zh.collection-view.mode.admin-teams', 'cards');
    repo = jasmine.createSpyObj<ApiTeamRepository>('ApiTeamRepository', ['getPage', 'getById', 'create', 'update', 'delete', 'approve', 'reject']);
    repo.getPage.and.callFake(async (query: TeamPageQuery) => query.pageSize === 1
      ? { items: [], page: 1, pageSize: 1, totalCount: 1 }
      : { items: [tigres, leones], page: 1, pageSize: 25, totalCount: 2 });
    repo.reject.and.resolveTo();
    repo.delete.and.resolveTo();

    await TestBed.configureTestingModule({
      imports: [AdminTeamsPageComponent],
      providers: [
        provideNoopAnimations(),
        { provide: ApiTeamRepository, useValue: repo },
        {
          provide: ApiSportRepository,
          useValue: {
            getAll: () => Promise.resolve([{ id: 's-fut', name: 'Fútbol', isActive: true, icon: '⚽', iconSource: 'unicode' } as Sport]),
            getForOrganization: () => Promise.resolve([{ id: 's-fut' } as Sport])
          }
        },
        { provide: ApiCategoryRepository, useValue: { getAll: () => Promise.resolve([]) } },
        { provide: ApiPlayerRepository, useValue: { search: () => Promise.resolve([]) } },
        { provide: ActiveOrganizationService, useValue: { organizationChanged: signal(0), activeOrganizationId: signal('org-1') } },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error', 'warning']) }
      ]
    }).compileComponents();

    i18n = TestBed.inject(I18nService);
    fixture = TestBed.createComponent(AdminTeamsPageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await settle(fixture);
  });

  afterEach(() => localStorage.removeItem('zh.collection-view.mode.admin-teams'));

  it('reads the teams once on init through the shared collection view, server paged', () => {
    const listCalls = repo.getPage.calls.allArgs().filter(([q]) => q.pageSize === 25);
    expect(listCalls.length).toBe(1);
    const view = fixture.debugElement.query(By.directive(ZhCollectionViewComponent)).componentInstance as ZhCollectionViewComponent<TeamRow>;
    expect(view.serverSide()).toBeTrue();
    expect(view.totalCount()).toBe(2);
  });

  it('shows the status segments Activos, Pendientes, Rechazados and Todos with the pending total', () => {
    const segments = Array.from(el().querySelectorAll<HTMLButtonElement>('.teams-page__segment'));
    expect(segments.map(s => s.dataset['status'])).toEqual(['active', 'pending_approval', 'rejected', 'all']);
    expect(segments.map(s => s.querySelector('span')!.textContent!.trim())).toEqual([
      t('admin.teams.statusFilter.active'), t('admin.teams.statusFilter.pending_approval'),
      t('admin.teams.statusFilter.rejected'), t('admin.teams.statusFilter.all')
    ]);
    expect(el().querySelector('[data-field="pending-count"]')?.textContent?.trim()).toBe('1');
    expect(segments[3].getAttribute('aria-pressed')).toBe('true');
  });

  it('sends the chosen segment to the API and explains the pending review', async () => {
    el().querySelector<HTMLButtonElement>('[data-status="pending_approval"]')!.click();
    await settle(fixture);
    expect(repo.getPage.calls.mostRecent().args[0].status).toBe('pending_approval');
    expect(el().querySelector('[data-hint="pending"]')?.textContent).toContain(t('admin.teams.review.hint'));
  });

  it('cards show the sport icon, name, member count, captain and the "Pendiente de alta" badge', () => {
    const cards = Array.from(el().querySelectorAll('zh-list-card'));
    expect(cards.length).toBe(2);
    const first = cards[0];
    expect(first.querySelector('.zh-list-card__title')?.textContent?.trim()).toBe('Los Tigres');
    expect(first.querySelector('[data-field="sport"] app-sport-icon')).not.toBeNull();
    expect(first.querySelector('[data-field="sport"]')?.textContent).toContain('Fútbol');
    expect(first.querySelector('[data-field="members"]')?.textContent).toContain('2');
    expect(first.querySelector('[data-field="captain"]')?.textContent).toContain('Bea Paz');
    expect(first.querySelector('.zh-list-card__status')?.textContent?.trim()).toBe(t('admin.teams.review.pending'));
    expect(ES_TRANSLATIONS['admin.teams.review.pending']).toBe('Pendiente de alta');
    expect(cards[1].querySelector('.zh-list-card__status')?.textContent?.trim()).toBe(t('admin.teams.status.active'));
    expect(cards[1].querySelector('[data-field="captain"]')).toBeNull();
  });

  it('offers approve and reject only to a pending team; every team can be edited and deleted', () => {
    const [pendingRow, activeRow] = component.tableData();
    expect(component.teamRowActionsFilter(pendingRow).map(a => a.action)).toEqual(['edit', 'approve', 'reject', 'delete']);
    expect(component.teamRowActionsFilter(activeRow).map(a => a.action)).toEqual(['edit', 'delete']);
  });

  it('rejects a pending team only after a confirmation that explains its pending registrations are cancelled', async () => {
    component.onRowActionClicked({ action: 'reject', row: component.tableData()[0] });
    fixture.detectChanges();
    const dialog = el().querySelector('app-confirm-dialog[data-dialog="review"]')!;
    expect(dialog.textContent).toContain(t('admin.teams.confirm.rejectWarning'));
    expect(repo.reject).not.toHaveBeenCalled();

    await component.executeReview();
    fixture.detectChanges();
    expect(repo.reject).toHaveBeenCalledOnceWith('tm-1');
    expect(el().querySelector('app-confirm-dialog[data-dialog="review"]')).toBeNull();
  });

  it('deletes after the confirmation and closes it even when the team is in use', async () => {
    repo.delete.and.rejectWith(new Error('teams.errors.in_use'));
    component.onRowActionClicked({ action: 'delete', row: component.tableData()[1] });
    fixture.detectChanges();
    expect(el().querySelector('app-confirm-dialog[data-dialog="delete"]')?.textContent).toContain(t('admin.teams.deleteConfirm.warning'));

    await component.executeDelete();
    fixture.detectChanges();
    expect(repo.delete).toHaveBeenCalledOnceWith('tm-2');
    expect(el().querySelector('app-confirm-dialog[data-dialog="delete"]')).toBeNull();
  });

  it('opens the form to create and to edit the chosen team', () => {
    component.openCreate();
    expect(component.showFormPanel()).toBeTrue();
    expect(component.editingTeam()).toBeNull();

    component.onRowActionClicked({ action: 'edit', row: component.tableData()[0] });
    expect(component.editingTeam()?.id).toBe('tm-1');
    component.closeFormPanel();
    expect(component.showFormPanel()).toBeFalse();
  });
});
