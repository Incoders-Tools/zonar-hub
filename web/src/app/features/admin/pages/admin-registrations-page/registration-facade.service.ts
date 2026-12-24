import { Injectable, inject, signal, computed } from '@angular/core';
import {
  ManualPaymentStatus,
  RegistrationCapacity,
  RegistrationPaymentStatus,
  RegistrationSeedAssignment,
  RegistrationTransition,
  Team,
  TeamMember,
  TournamentRegistration,
  TournamentRegistrationCreate,
  TournamentRegistrationStatus,
  allowedManualPayments,
  allowedRegistrationTransitions,
  isRegistrationCapacityFull
} from '../../../../core/models';
import { ApiRegistrationRepository } from '../../../../core/repositories/api/api-registration.repository';
import { ApiPlayerRepository } from '../../../../core/repositories/api/api-player.repository';
import { ApiTeamRepository } from '../../../../core/repositories/api/api-team.repository';
import { NotificationService } from '../../../../core/services/notification.service';
import { I18nService } from '../../../../core/i18n/i18n.service';

export interface RegistrationFilters {
  /** Contains match on a participant's name, case-insensitive (client side). */
  search?: string;
  /** Sent to the API as `status`. */
  status?: TournamentRegistrationStatus;
  /** The API has no payment filter: applied client side. */
  paymentStatus?: RegistrationPaymentStatus;
}

/** Status segments of the list (S1): one status each, rejected and cancelled together, or every registration. */
export type RegistrationStatusGroup = 'pending' | 'confirmed' | 'waitlisted' | 'closed' | 'all';

export const REGISTRATION_STATUS_GROUPS: RegistrationStatusGroup[] = ['pending', 'confirmed', 'waitlisted', 'closed', 'all'];

const GROUP_STATUSES: Record<Exclude<RegistrationStatusGroup, 'all'>, TournamentRegistrationStatus[]> = {
  pending: ['pending'],
  confirmed: ['confirmed'],
  waitlisted: ['waitlisted'],
  closed: ['rejected', 'cancelled']
};

function inGroup(status: TournamentRegistrationStatus, group: RegistrationStatusGroup): boolean {
  return group === 'all' || GROUP_STATUSES[group].includes(status);
}

/** D2: another user changed the registration since it was read; the list is read again. */
const CONCURRENT_MODIFICATION_KEY = 'registrations.errors.concurrent_modification';

/** Largest player page of the API: the pending players of an organization are read in one request. */
const PENDING_PLAYERS_PAGE_SIZE = 200;

/** Teams offered by one search of the admin create of a teams tournament. */
const TEAM_SEARCH_PAGE_SIZE = 20;

/** Members of the team shown in the detail side sheet; `members` is null while they are read or when they could not be. */
export interface RegistrationTeamDetail {
  teamId: string;
  loading: boolean;
  members: TeamMember[] | null;
}

/**
 * Registrations of one tournament (S4) on the admin API. The page picks the tournament; the API owns the D2
 * transitions, the capacity and the D3 eligibility, and this facade only offers what D2 allows for each status
 * (confirm also needs a free place). Every status and payment change sends the revision that was read; a stale one
 * (409 `concurrent_modification`) reloads the list with a translated warning, any other refusal reloads it too, so
 * the screen always shows the stored state.
 *
 * S1: the list is read whole and split client side into status segments with their counts; the facade also closes and
 * reopens public sign-ups and saves the seed ranks of the confirmed registrations.
 *
 * Registration-experience S2: the participants have no review state of their own, so every load also reads the
 * organization's `pending_approval` players and marks them; confirming a registration approves them on the API.
 */
@Injectable()
export class RegistrationFacadeService {
  private readonly repo = inject(ApiRegistrationRepository);
  private readonly playerRepo = inject(ApiPlayerRepository);
  private readonly teamRepo = inject(ApiTeamRepository);
  private readonly notification = inject(NotificationService);
  private readonly i18n = inject(I18nService);

  private readonly tournamentIdState = signal<string | null>(null);
  private readonly registrationsState = signal<TournamentRegistration[]>([]);
  private readonly capacityState = signal<RegistrationCapacity | null>(null);
  private readonly loadingState = signal(false);
  /** Translation key of the last load failure. */
  private readonly errorState = signal<string | null>(null);
  private readonly savingState = signal(false);
  /** Registration whose status or payment change is running. */
  private readonly busyIdState = signal<string | null>(null);
  private readonly filtersState = signal<RegistrationFilters>({});
  private readonly statusGroupState = signal<RegistrationStatusGroup>('all');
  private readonly seedsSavingState = signal(false);
  /** Translation key of the last refused seeds save. */
  private readonly seedsErrorState = signal<string | null>(null);
  /** Close or reopen of public sign-ups is running. */
  private readonly windowBusyState = signal(false);
  /** Ids of the organization's players still pending approval. */
  private readonly pendingPlayerIdsState = signal<ReadonlySet<string>>(new Set());
  /** Team of the registration open in the detail side sheet. */
  private readonly teamDetailState = signal<RegistrationTeamDetail | null>(null);

  readonly tournamentId = this.tournamentIdState.asReadonly();
  readonly registrations = this.registrationsState.asReadonly();
  readonly capacity = this.capacityState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly error = this.errorState.asReadonly();
  readonly saving = this.savingState.asReadonly();
  readonly busyId = this.busyIdState.asReadonly();
  readonly filters = this.filtersState.asReadonly();
  readonly statusGroup = this.statusGroupState.asReadonly();
  readonly seedsSaving = this.seedsSavingState.asReadonly();
  readonly seedsError = this.seedsErrorState.asReadonly();
  readonly windowBusy = this.windowBusyState.asReadonly();
  readonly pendingPlayerIds = this.pendingPlayerIdsState.asReadonly();
  readonly teamDetail = this.teamDetailState.asReadonly();

  /** Confirmed registrations already reach `maxPairs`: confirm is refused until a place frees. */
  readonly capacityFull = computed(() => isRegistrationCapacityFull(this.capacityState()));

  readonly filteredRegistrations = computed(() => {
    const { search, paymentStatus } = this.filtersState();
    const group = this.statusGroupState();
    const term = search?.trim().toLocaleLowerCase();
    return this.registrationsState().filter(r =>
      inGroup(r.status, group)
      && (!paymentStatus || r.paymentStatus === paymentStatus)
      && (!term
        || r.participants.some(p => p.displayName.toLocaleLowerCase().includes(term))
        || !!r.team?.name.toLocaleLowerCase().includes(term)));
  });

  /** Registrations of each status segment, over the loaded list. */
  readonly statusCounts = computed<Record<RegistrationStatusGroup, number>>(() => {
    const registrations = this.registrationsState();
    const count = (group: RegistrationStatusGroup) => registrations.filter(r => inGroup(r.status, group)).length;
    return {
      pending: count('pending'), confirmed: count('confirmed'), waitlisted: count('waitlisted'),
      closed: count('closed'), all: registrations.length
    };
  });

  /** Confirmed registrations, the only ones that take a seed and reach the draw. */
  readonly confirmedRegistrations = computed(() => this.registrationsState().filter(r => r.status === 'confirmed'));

  // Monotonic id of the latest load; older responses are ignored when superseded
  private loadRequestId = 0;

  /** Shows the registrations of a tournament, or nothing when the selection is cleared. */
  async selectTournament(tournamentId: string | null): Promise<void> {
    this.tournamentIdState.set(tournamentId || null);
    await this.load();
  }

  async load(): Promise<void> {
    const requestId = ++this.loadRequestId;
    const tournamentId = this.tournamentIdState();
    this.errorState.set(null);
    if (!tournamentId) {
      this.registrationsState.set([]);
      this.capacityState.set(null);
      this.loadingState.set(false);
      return;
    }
    this.loadingState.set(true);
    try {
      const [list, pendingPlayerIds] = await Promise.all([
        this.repo.list(tournamentId, this.filtersState().status),
        this.loadPendingPlayerIds()
      ]);
      if (requestId !== this.loadRequestId) return;
      this.registrationsState.set(list.items);
      this.pendingPlayerIdsState.set(pendingPlayerIds);
      this.capacityState.set(list.capacity);
    } catch (error) {
      if (requestId !== this.loadRequestId) return;
      this.registrationsState.set([]);
      this.capacityState.set(null);
      this.errorState.set(errorKey(error));
    } finally {
      if (requestId === this.loadRequestId) this.loadingState.set(false);
    }
  }

  /** A new status is read from the API; search and payment filter the loaded list. */
  async applyFilters(filters: RegistrationFilters): Promise<void> {
    const statusChanged = filters.status !== this.filtersState().status;
    this.filtersState.set(filters);
    if (statusChanged) await this.load();
  }

  clearFilters(): Promise<void> {
    return this.applyFilters({});
  }

  /** Participants of the registration whose player is still pending approval, in slot order. */
  pendingParticipants(registration: TournamentRegistration): TournamentRegistration['participants'] {
    const pending = this.pendingPlayerIdsState();
    return registration.participants.filter(p => pending.has(p.playerId));
  }

  selectStatusGroup(group: RegistrationStatusGroup): void {
    this.statusGroupState.set(group);
  }

  /** True when D2 allows the change for the registration's status and, for confirm, a place is free. */
  canTransition(registration: TournamentRegistration, transition: RegistrationTransition): boolean {
    return allowedRegistrationTransitions(registration.status).includes(transition)
      && (transition !== 'confirm' || !this.capacityFull());
  }

  canSetPayment(registration: TournamentRegistration, paymentStatus: ManualPaymentStatus): boolean {
    return allowedManualPayments(registration.paymentStatus).includes(paymentStatus);
  }

  transition(registration: TournamentRegistration, transition: RegistrationTransition): Promise<boolean> {
    if (!this.canTransition(registration, transition)) return Promise.resolve(false);
    return this.change(registration, `registrations.feedback.${transition}`, tournamentId =>
      this.repo.transition(tournamentId, registration.id, transition, registration.revision));
  }

  setPayment(registration: TournamentRegistration, paymentStatus: ManualPaymentStatus): Promise<boolean> {
    if (!this.canSetPayment(registration, paymentStatus)) return Promise.resolve(false);
    return this.change(registration, `registrations.feedback.${paymentStatus}`, tournamentId =>
      this.repo.setPayment(tournamentId, registration.id, paymentStatus, registration.revision));
  }

  /** Admin create from organization players; the API applies D3 and decides pending or waitlisted. */
  async create(registration: TournamentRegistrationCreate): Promise<boolean> {
    const tournamentId = this.tournamentIdState();
    if (!tournamentId || this.savingState()) return false;
    this.savingState.set(true);
    try {
      await this.repo.create(tournamentId, registration);
      this.notification.success(this.i18n.translate('registrations.feedback.created'));
    } catch (error) {
      this.notification.error(this.i18n.translate(errorKey(error)));
      return false;
    } finally {
      this.savingState.set(false);
    }
    await this.load();
    return true;
  }

  /**
   * Teams of the tournament's sport for the admin create (teams contract): the API leaves rejected teams out; the form
   * marks the ones that cannot register. A failure is the caller's to explain.
   */
  async searchTeams(sportId: string, term: string): Promise<Team[]> {
    const page = await this.teamRepo.getPage({ page: 1, pageSize: TEAM_SEARCH_PAGE_SIZE, sportId, search: term.trim() || undefined });
    return page.items;
  }

  /** Reads the members of a registered team for the detail side sheet; a failure leaves them unknown. */
  async loadTeamDetail(teamId: string): Promise<void> {
    this.teamDetailState.set({ teamId, loading: true, members: null });
    let members: TeamMember[] | null = null;
    try {
      members = (await this.teamRepo.getById(teamId))?.members ?? null;
    } catch {
      members = null;
    }
    if (this.teamDetailState()?.teamId !== teamId) return;
    this.teamDetailState.set({ teamId, loading: false, members });
  }

  clearTeamDetail(): void {
    this.teamDetailState.set(null);
  }

  /** The marks are a convenience: a failed read leaves them out and never fails the list. */
  private loadPendingPlayerIds(): Promise<ReadonlySet<string>> {
    return this.playerRepo.getPage({ page: 1, pageSize: PENDING_PLAYERS_PAGE_SIZE, status: 'pending_approval' })
      .then(page => new Set(page.items.map(p => p.id)), () => new Set<string>());
  }

  private async change(
    registration: TournamentRegistration,
    successKey: string,
    write: (tournamentId: string) => Promise<TournamentRegistration>
  ): Promise<boolean> {
    const tournamentId = this.tournamentIdState();
    if (!tournamentId || this.busyIdState()) return false;
    this.busyIdState.set(registration.id);
    let changed = false;
    try {
      await write(tournamentId);
      this.notification.success(this.i18n.translate(successKey));
      changed = true;
    } catch (error) {
      const key = errorKey(error);
      if (key === CONCURRENT_MODIFICATION_KEY) {
        this.notification.warning(this.i18n.translate(key));
      } else {
        this.notification.error(this.i18n.translate(key));
      }
    } finally {
      this.busyIdState.set(null);
    }
    await this.load();
    return changed;
  }

  /**
   * Seed ranks of the confirmed registrations (null clears). A refusal keeps its translation key in `seedsError` for the
   * seeds panel; a success reloads the list so every row shows the stored seed.
   */
  async saveSeeds(seeds: RegistrationSeedAssignment[]): Promise<boolean> {
    const tournamentId = this.tournamentIdState();
    if (!tournamentId || this.seedsSavingState()) return false;
    this.seedsSavingState.set(true);
    this.seedsErrorState.set(null);
    try {
      await this.repo.saveSeeds(tournamentId, seeds);
      this.notification.success(this.i18n.translate('registrations.seeds.feedback.saved'));
    } catch (error) {
      const key = errorKey(error);
      this.seedsErrorState.set(key);
      this.notification.error(this.i18n.translate(key));
      return false;
    } finally {
      this.seedsSavingState.set(false);
    }
    await this.load();
    return true;
  }

  clearSeedsError(): void {
    this.seedsErrorState.set(null);
  }

  /** Closes public sign-ups by hand; the page reads the tournament again to show the new state. */
  closeRegistrations(): Promise<boolean> {
    return this.changeWindow('registrations.window.feedback.closed', (tournamentId) => this.repo.close(tournamentId));
  }

  /** Reopens public sign-ups: the date window decides again. */
  reopenRegistrations(): Promise<boolean> {
    return this.changeWindow('registrations.window.feedback.reopened', (tournamentId) => this.repo.reopen(tournamentId));
  }

  private async changeWindow(successKey: string, write: (tournamentId: string) => Promise<void>): Promise<boolean> {
    const tournamentId = this.tournamentIdState();
    if (!tournamentId || this.windowBusyState()) return false;
    this.windowBusyState.set(true);
    try {
      await write(tournamentId);
      this.notification.success(this.i18n.translate(successKey));
      return true;
    } catch (error) {
      this.notification.error(this.i18n.translate(errorKey(error)));
      return false;
    } finally {
      this.windowBusyState.set(false);
    }
  }
}

function errorKey(error: unknown): string {
  return error instanceof Error && error.message ? error.message : 'common.unexpectedError';
}
