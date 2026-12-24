import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { TeamFacadeService } from './team-facade.service';
import { ApiTeamRepository } from '../../../../core/repositories/api/api-team.repository';
import { ApiSportRepository } from '../../../../core/repositories/api/api-sport.repository';
import { ApiCategoryRepository } from '../../../../core/repositories/api/api-category.repository';
import { ApiPlayerRepository } from '../../../../core/repositories/api/api-player.repository';
import { NotificationService } from '../../../../core/services/notification.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { Player, Sport, Team, TeamPageQuery } from '../../../../core/models';

const team = (overrides: Partial<Team> = {}): Team => ({
  id: 'tm-1', organizationId: 'org-1', sportId: 's-fut', name: 'Los Tigres', categoryId: null, logoUrl: null, notes: null,
  isActive: true, status: 'active', pendingSince: null, captainPlayerId: null, members: [], createdAt: '', updatedAt: '',
  ...overrides
});

const sport = (id: string, isActive = true): Sport => ({ id, name: id, isActive, icon: '⚽', iconSource: 'unicode' } as Sport);

const settle = () => new Promise<void>(resolve => setTimeout(resolve));

describe('TeamFacadeService', () => {
  let service: TeamFacadeService;
  let repo: jasmine.SpyObj<ApiTeamRepository>;
  let players: jasmine.SpyObj<ApiPlayerRepository>;
  let notification: jasmine.SpyObj<NotificationService>;
  let i18n: I18nService;

  beforeEach(() => {
    repo = jasmine.createSpyObj<ApiTeamRepository>('ApiTeamRepository', ['getPage', 'getById', 'create', 'update', 'delete', 'approve', 'reject']);
    repo.getPage.and.callFake(async (query: TeamPageQuery) => query.pageSize === 1
      ? { items: [], page: 1, pageSize: 1, totalCount: 3 }
      : { items: [team()], page: query.page, pageSize: query.pageSize, totalCount: 1 });
    players = jasmine.createSpyObj<ApiPlayerRepository>('ApiPlayerRepository', ['search']);
    notification = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'warning']);

    TestBed.configureTestingModule({
      providers: [
        TeamFacadeService,
        { provide: ApiTeamRepository, useValue: repo },
        {
          provide: ApiSportRepository,
          useValue: {
            getAll: () => Promise.resolve([sport('s-fut'), sport('s-rug'), sport('s-old', false)]),
            getForOrganization: () => Promise.resolve([sport('s-fut'), sport('s-old', false)])
          }
        },
        { provide: ApiCategoryRepository, useValue: { getAll: () => Promise.resolve([]) } },
        { provide: ApiPlayerRepository, useValue: players },
        { provide: NotificationService, useValue: notification },
        { provide: ActiveOrganizationService, useValue: { activeOrganizationId: signal('org-1') } }
      ]
    });
    service = TestBed.inject(TeamFacadeService);
    i18n = TestBed.inject(I18nService);
  });

  it('reads the first page of every team except rejected ones, the pending total and the enabled sports', async () => {
    await service.load();

    expect(repo.getPage).toHaveBeenCalledWith({ page: 1, pageSize: 25, search: undefined, sportId: undefined, status: undefined });
    expect(repo.getPage).toHaveBeenCalledWith({ page: 1, pageSize: 1, status: 'pending_approval' });
    expect(service.teams().map(t => t.id)).toEqual(['tm-1']);
    expect(service.pendingCount()).toBe(3);
    expect(service.sports().map(s => s.id)).toEqual(['s-fut']);
    // Every sport still names a team
    expect(service.getSportName('s-rug')).toBe('s-rug');
  });

  it('sends the status segment, sport and search from page 1', async () => {
    service.goToPage(3);
    await settle();
    service.applyFilters({ search: 'tig', sportId: 's-fut' });
    await settle();
    service.selectStatus('rejected');
    await settle();

    const listQueries = repo.getPage.calls.allArgs().map(([q]) => q).filter(q => q.pageSize === 25);
    expect(listQueries[listQueries.length - 1]).toEqual({ page: 1, pageSize: 25, search: 'tig', sportId: 's-fut', status: 'rejected' });
    expect(service.page()).toBe(1);
  });

  it('reads the pending total from the unfiltered pending segment itself', async () => {
    service.selectStatus('pending_approval');
    await settle();
    const pageSizes = repo.getPage.calls.allArgs().filter(([q]) => q.status === 'pending_approval').map(([q]) => q.pageSize);
    expect(pageSizes).toEqual([25]);
    expect(service.pendingCount()).toBe(1);
  });

  it('keeps the translated load failure', async () => {
    repo.getPage.and.rejectWith(new Error('common.forbidden'));
    await service.load();
    expect(service.error()).toBe('common.forbidden');
    expect(service.teams()).toEqual([]);
  });

  it('searches active, non-rejected players after two characters', async () => {
    players.search.and.resolveTo([
      { id: 'p-1', status: 'active' } as Player, { id: 'p-2', status: 'rejected' } as Player, { id: 'p-3', status: 'pending_approval' } as Player
    ]);
    expect(await service.searchPlayers('a')).toEqual([]);
    expect(players.search).not.toHaveBeenCalled();
    expect((await service.searchPlayers(' gil ')).map(p => p.id)).toEqual(['p-1', 'p-3']);
    expect(players.search).toHaveBeenCalledOnceWith('gil');
  });

  it('creates and updates (with isActive) and reloads the list', async () => {
    repo.create.and.resolveTo();
    repo.update.and.resolveTo();
    const body = { name: 'Los Tigres', sportId: 's-fut', memberPlayerIds: ['p-1'], captainPlayerId: 'p-1' };

    expect(await service.save(body)).toEqual({ saved: true });
    expect(repo.create).toHaveBeenCalledOnceWith(body);
    expect(await service.save({ ...body, isActive: false }, 'tm-1')).toEqual({ saved: true });
    expect(repo.update).toHaveBeenCalledOnceWith('tm-1', { ...body, isActive: false });
    expect(notification.success).toHaveBeenCalledWith(i18n.translate('toast.saveSuccess'));
  });

  it('returns the refusal key of a save and shows it translated', async () => {
    repo.create.and.rejectWith(new Error('teams.errors.name_taken'));
    const result = await service.save({ name: 'Los Tigres', sportId: 's-fut', memberPlayerIds: [] });
    expect(result).toEqual({ saved: false, errorKey: 'teams.errors.name_taken' });
    expect(notification.error).toHaveBeenCalledOnceWith(i18n.translate('teams.errors.name_taken'));
  });

  it('explains why a team in use cannot be deleted', async () => {
    repo.delete.and.rejectWith(new Error('teams.errors.in_use'));
    expect(await service.deleteTeam('tm-1')).toBeFalse();
    expect(notification.error).toHaveBeenCalledOnceWith(i18n.translate('teams.errors.in_use'));
  });

  it('approves and rejects a pending team, then reloads the list', async () => {
    repo.approve.and.resolveTo();
    repo.reject.and.resolveTo();
    expect(await service.review('tm-1', 'approve')).toBeTrue();
    expect(repo.approve).toHaveBeenCalledOnceWith('tm-1');
    expect(await service.review('tm-1', 'reject')).toBeTrue();
    expect(repo.reject).toHaveBeenCalledOnceWith('tm-1');
    expect(notification.success.calls.allArgs()).toEqual([
      [i18n.translate('admin.teams.feedback.approved')], [i18n.translate('admin.teams.feedback.rejected')]
    ]);
    expect(repo.getPage).toHaveBeenCalled();
  });
});
