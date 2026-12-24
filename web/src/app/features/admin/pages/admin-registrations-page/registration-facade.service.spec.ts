import { TestBed } from '@angular/core/testing';
import { RegistrationFacadeService } from './registration-facade.service';
import { ApiRegistrationRepository } from '../../../../core/repositories/api/api-registration.repository';
import { ApiPlayerRepository } from '../../../../core/repositories/api/api-player.repository';
import { ApiTeamRepository } from '../../../../core/repositories/api/api-team.repository';
import { Player, Team } from '../../../../core/models';
import { NotificationService } from '../../../../core/services/notification.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { buildCapacity, buildRegistration } from '../../../../core/models/tournament-registration.testing';

const openCapacity = buildCapacity();

describe('RegistrationFacadeService', () => {
  let facade: RegistrationFacadeService;
  let repo: jasmine.SpyObj<ApiRegistrationRepository>;
  let notifications: jasmine.SpyObj<NotificationService>;
  let playerRepo: jasmine.SpyObj<ApiPlayerRepository>;
  let teamRepo: jasmine.SpyObj<ApiTeamRepository>;
  const pendingPlayer = { id: 'p-2', firstName: 'Bea', lastName: 'Paz', status: 'pending_approval' } as Player;

  const pending = buildRegistration();
  const waitlisted = buildRegistration({
    id: 'r-2', status: 'waitlisted', paymentStatus: 'paid',
    participants: [{ slotNumber: 1, playerId: 'p-3', firstName: 'Caro', lastName: 'Ruiz', displayName: 'Caro Ruiz', club: null }]
  });

  beforeEach(() => {
    repo = jasmine.createSpyObj<ApiRegistrationRepository>('ApiRegistrationRepository',
      ['list', 'getById', 'create', 'transition', 'setPayment', 'getDrawParticipants', 'close', 'reopen', 'saveSeeds']);
    repo.list.and.resolveTo({ items: [pending, waitlisted], capacity: openCapacity });
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'warning', 'info']);
    playerRepo = jasmine.createSpyObj<ApiPlayerRepository>('ApiPlayerRepository', ['getPage']);
    playerRepo.getPage.and.resolveTo({ items: [], page: 1, pageSize: 200, totalCount: 0 });
    teamRepo = jasmine.createSpyObj<ApiTeamRepository>('ApiTeamRepository', ['getPage', 'getById']);
    TestBed.configureTestingModule({
      providers: [
        RegistrationFacadeService,
        { provide: ApiRegistrationRepository, useValue: repo },
        { provide: ApiPlayerRepository, useValue: playerRepo },
        { provide: ApiTeamRepository, useValue: teamRepo },
        { provide: NotificationService, useValue: notifications },
        { provide: I18nService, useValue: { translate: (key: string) => `t:${key}` } }
      ]
    });
    facade = TestBed.inject(RegistrationFacadeService);
  });

  it('loads nothing until a tournament is selected', async () => {
    await facade.load();
    expect(repo.list).not.toHaveBeenCalled();
    expect(facade.registrations()).toEqual([]);
    expect(facade.capacity()).toBeNull();
  });

  it('loads the selected tournament registrations and capacity', async () => {
    await facade.selectTournament('t-1');
    expect(repo.list).toHaveBeenCalledOnceWith('t-1', undefined);
    expect(facade.registrations().map(r => r.id)).toEqual(['r-1', 'r-2']);
    expect(facade.capacity()).toEqual(openCapacity);
    expect(facade.loading()).toBeFalse();
    expect(facade.error()).toBeNull();
  });

  describe('teams (teams S1)', () => {
    const team = { id: 'tm-1', name: 'Los Tigres', members: [{ playerId: 'p-1', displayName: 'Ana Gil', isCaptain: true }] } as Team;

    it('searches teams of the tournament sport through the teams API', async () => {
      teamRepo.getPage.and.resolveTo({ items: [team], page: 1, pageSize: 20, totalCount: 1 });
      expect(await facade.searchTeams('s-fut', ' tig ')).toEqual([team]);
      expect(teamRepo.getPage).toHaveBeenCalledOnceWith({ page: 1, pageSize: 20, sportId: 's-fut', search: 'tig' });
    });

    it('reads the members of a registered team for the detail, unknown when the read fails', async () => {
      teamRepo.getById.and.resolveTo(team);
      const loading = facade.loadTeamDetail('tm-1');
      expect(facade.teamDetail()).toEqual({ teamId: 'tm-1', loading: true, members: null });
      await loading;
      expect(facade.teamDetail()).toEqual({ teamId: 'tm-1', loading: false, members: team.members });

      teamRepo.getById.and.rejectWith(new Error('common.networkUnavailable'));
      await facade.loadTeamDetail('tm-1');
      expect(facade.teamDetail()).toEqual({ teamId: 'tm-1', loading: false, members: null });
      facade.clearTeamDetail();
      expect(facade.teamDetail()).toBeNull();
    });

    it('finds registrations by the team name', async () => {
      repo.list.and.resolveTo({
        items: [pending, buildRegistration({ id: 'r-t', participants: [], team: { id: 'tm-1', name: 'Los Tigres', memberCount: 7, status: 'active' } })],
        capacity: openCapacity
      });
      await facade.selectTournament('t-1');
      await facade.applyFilters({ search: 'TIGRES' });
      expect(facade.filteredRegistrations().map(r => r.id)).toEqual(['r-t']);
    });
  });

  describe('pending players (registration-experience S2)', () => {
    it('reads the organization pending players with every load and lists them per registration', async () => {
      playerRepo.getPage.and.resolveTo({ items: [pendingPlayer], page: 1, pageSize: 200, totalCount: 1 });
      await facade.selectTournament('t-1');

      expect(playerRepo.getPage).toHaveBeenCalledOnceWith({ page: 1, pageSize: 200, status: 'pending_approval' });
      expect([...facade.pendingPlayerIds()]).toEqual(['p-2']);
      expect(facade.pendingParticipants(pending).map(p => p.displayName)).toEqual(['Bea Paz']);
      expect(facade.pendingParticipants(waitlisted)).toEqual([]);
    });

    it('reads them again after a confirm, so approved players lose the mark', async () => {
      playerRepo.getPage.and.resolveTo({ items: [pendingPlayer], page: 1, pageSize: 200, totalCount: 1 });
      await facade.selectTournament('t-1');
      repo.transition.and.resolveTo({ ...pending, status: 'confirmed' });
      playerRepo.getPage.and.resolveTo({ items: [], page: 1, pageSize: 200, totalCount: 0 });

      await facade.transition(pending, 'confirm');
      expect(playerRepo.getPage).toHaveBeenCalledTimes(2);
      expect(facade.pendingParticipants(pending)).toEqual([]);
    });

    it('keeps the list without marks when the pending players cannot be read', async () => {
      playerRepo.getPage.and.rejectWith(new Error('common.forbidden'));
      await facade.selectTournament('t-1');
      expect(facade.error()).toBeNull();
      expect(facade.registrations().length).toBe(2);
      expect(facade.pendingPlayerIds().size).toBe(0);
    });
  });

  it('keeps the translation key of a failed load as the error state', async () => {
    repo.list.and.rejectWith(new Error('tournaments.errors.forbidden'));
    await facade.selectTournament('t-1');
    expect(facade.error()).toBe('tournaments.errors.forbidden');
    expect(facade.registrations()).toEqual([]);
  });

  it('asks the API for a status and filters payment and names locally', async () => {
    await facade.selectTournament('t-1');
    await facade.applyFilters({ status: 'waitlisted', paymentStatus: 'paid', search: 'caro' });
    expect(repo.list.calls.mostRecent().args).toEqual(['t-1', 'waitlisted']);
    expect(facade.filteredRegistrations().map(r => r.id)).toEqual(['r-2']);

    await facade.applyFilters({ search: 'gil' });
    expect(facade.filteredRegistrations().map(r => r.id)).toEqual(['r-1']);
  });

  it('sends the transition with the revision that was read, confirms it and reloads', async () => {
    await facade.selectTournament('t-1');
    repo.transition.and.resolveTo({ ...pending, status: 'confirmed', revision: 3 });

    expect(await facade.transition(pending, 'confirm')).toBeTrue();
    expect(repo.transition).toHaveBeenCalledOnceWith('t-1', 'r-1', 'confirm', 2);
    expect(notifications.success).toHaveBeenCalledWith('t:registrations.feedback.confirm');
    expect(repo.list).toHaveBeenCalledTimes(2);
  });

  it('reloads with a translated warning when someone else changed the registration', async () => {
    await facade.selectTournament('t-1');
    repo.transition.and.rejectWith(new Error('registrations.errors.concurrent_modification'));

    expect(await facade.transition(pending, 'reject')).toBeFalse();
    expect(notifications.warning).toHaveBeenCalledWith('t:registrations.errors.concurrent_modification');
    expect(notifications.error).not.toHaveBeenCalled();
    expect(repo.list).toHaveBeenCalledTimes(2);
  });

  it('reports other refusals as errors and shows the stored state again', async () => {
    await facade.selectTournament('t-1');
    repo.transition.and.rejectWith(new Error('registrations.errors.capacity_reached'));

    expect(await facade.transition(waitlisted, 'confirm')).toBeFalse();
    expect(notifications.error).toHaveBeenCalledWith('t:registrations.errors.capacity_reached');
    expect(repo.list).toHaveBeenCalledTimes(2);
  });

  it('never sends a transition D2 does not allow for the status', async () => {
    await facade.selectTournament('t-1');
    expect(await facade.transition(waitlisted, 'reject')).toBeFalse();
    expect(repo.transition).not.toHaveBeenCalled();
  });

  it('never confirms while the places are taken', async () => {
    repo.list.and.resolveTo({ items: [pending], capacity: { ...openCapacity, confirmed: 8, placesLeft: 0 } });
    await facade.selectTournament('t-1');
    expect(facade.capacityFull()).toBeTrue();
    expect(await facade.transition(pending, 'confirm')).toBeFalse();
    expect(repo.transition).not.toHaveBeenCalled();
  });

  it('marks a manual payment with the revision and reloads', async () => {
    await facade.selectTournament('t-1');
    repo.setPayment.and.resolveTo({ ...pending, paymentStatus: 'paid', revision: 3 });

    expect(await facade.setPayment(pending, 'paid')).toBeTrue();
    expect(repo.setPayment).toHaveBeenCalledOnceWith('t-1', 'r-1', 'paid', 2);
    expect(notifications.success).toHaveBeenCalledWith('t:registrations.feedback.paid');
    expect(repo.list).toHaveBeenCalledTimes(2);
  });

  it('never sends a payment change the payment status does not allow', async () => {
    await facade.selectTournament('t-1');
    expect(await facade.setPayment(pending, 'refunded')).toBeFalse();
    expect(repo.setPayment).not.toHaveBeenCalled();
  });

  it('creates a registration for the selected tournament and reloads', async () => {
    await facade.selectTournament('t-1');
    repo.create.and.resolveTo(pending);
    const body = { participants: [{ slotNumber: 1, playerId: 'p-1' }], status: 'pending' as const, publicNameConsent: false };

    expect(await facade.create(body)).toBeTrue();
    expect(repo.create).toHaveBeenCalledOnceWith('t-1', body);
    expect(notifications.success).toHaveBeenCalledWith('t:registrations.feedback.created');
    expect(facade.saving()).toBeFalse();
    expect(repo.list).toHaveBeenCalledTimes(2);
  });

  it('reports a refused create with its translation key and keeps the list', async () => {
    await facade.selectTournament('t-1');
    repo.create.and.rejectWith(new Error('registrations.errors.player_already_registered'));

    expect(await facade.create({ participants: [], status: 'pending', publicNameConsent: false })).toBeFalse();
    expect(notifications.error).toHaveBeenCalledWith('t:registrations.errors.player_already_registered');
    expect(repo.list).toHaveBeenCalledTimes(1);
  });

  describe('status segments (S1)', () => {
    const confirmed = buildRegistration({ id: 'r-3', status: 'confirmed' });
    const rejected = buildRegistration({ id: 'r-4', status: 'rejected' });
    const cancelled = buildRegistration({ id: 'r-5', status: 'cancelled' });

    beforeEach(async () => {
      repo.list.and.resolveTo({ items: [pending, waitlisted, confirmed, rejected, cancelled], capacity: openCapacity });
      await facade.selectTournament('t-1');
    });

    it('counts every segment over the loaded list, rejected and cancelled together', () => {
      expect(facade.statusCounts()).toEqual({ pending: 1, confirmed: 1, waitlisted: 1, closed: 2, all: 5 });
    });

    it('shows every registration by default and only the segment once one is chosen, without reading again', () => {
      expect(facade.statusGroup()).toBe('all');
      expect(facade.filteredRegistrations().length).toBe(5);

      facade.selectStatusGroup('closed');
      expect(facade.filteredRegistrations().map(r => r.id)).toEqual(['r-4', 'r-5']);
      facade.selectStatusGroup('pending');
      expect(facade.filteredRegistrations().map(r => r.id)).toEqual(['r-1']);
      expect(repo.list).toHaveBeenCalledTimes(1);
    });

    it('lists the confirmed registrations for the seeds', () => {
      expect(facade.confirmedRegistrations().map(r => r.id)).toEqual(['r-3']);
    });
  });

  describe('seeds (S1)', () => {
    const seeds = [{ registrationId: 'r-3', seedRank: 1 }, { registrationId: 'r-6', seedRank: null }];

    it('saves the seeds of the selected tournament, confirms and reloads', async () => {
      await facade.selectTournament('t-1');
      repo.saveSeeds.and.resolveTo();

      expect(await facade.saveSeeds(seeds)).toBeTrue();
      expect(repo.saveSeeds).toHaveBeenCalledOnceWith('t-1', seeds);
      expect(notifications.success).toHaveBeenCalledWith('t:registrations.seeds.feedback.saved');
      expect(facade.seedsError()).toBeNull();
      expect(facade.seedsSaving()).toBeFalse();
      expect(repo.list).toHaveBeenCalledTimes(2);
    });

    it('keeps the translated refusal for the panel and does not reload', async () => {
      await facade.selectTournament('t-1');
      repo.saveSeeds.and.rejectWith(new Error('registrations.errors.duplicate_seed_rank'));

      expect(await facade.saveSeeds(seeds)).toBeFalse();
      expect(facade.seedsError()).toBe('registrations.errors.duplicate_seed_rank');
      expect(notifications.error).toHaveBeenCalledWith('t:registrations.errors.duplicate_seed_rank');
      expect(repo.list).toHaveBeenCalledTimes(1);
    });

    it('saves nothing without a tournament', async () => {
      expect(await facade.saveSeeds(seeds)).toBeFalse();
      expect(repo.saveSeeds).not.toHaveBeenCalled();
    });
  });

  describe('close and reopen (S1)', () => {
    it('closes the selected tournament registrations and confirms', async () => {
      await facade.selectTournament('t-1');
      repo.close.and.resolveTo();

      expect(await facade.closeRegistrations()).toBeTrue();
      expect(repo.close).toHaveBeenCalledOnceWith('t-1');
      expect(notifications.success).toHaveBeenCalledWith('t:registrations.window.feedback.closed');
      expect(facade.windowBusy()).toBeFalse();
    });

    it('reopens them and reports a refusal with its key', async () => {
      await facade.selectTournament('t-1');
      repo.reopen.and.rejectWith(new Error('tournaments.errors.forbidden'));

      expect(await facade.reopenRegistrations()).toBeFalse();
      expect(repo.reopen).toHaveBeenCalledOnceWith('t-1');
      expect(notifications.error).toHaveBeenCalledWith('t:tournaments.errors.forbidden');
    });
  });

  it('clears the list when the tournament selection is cleared', async () => {
    await facade.selectTournament('t-1');
    await facade.selectTournament(null);
    expect(facade.registrations()).toEqual([]);
    expect(facade.capacity()).toBeNull();
    expect(facade.tournamentId()).toBeNull();
  });
});
