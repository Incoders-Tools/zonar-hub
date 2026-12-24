import { Injectable, inject, signal, computed } from '@angular/core';
import { Team, TeamStatus, TeamWrite, Sport, Category, Player } from '../../../../core/models';
import { ApiTeamRepository } from '../../../../core/repositories/api/api-team.repository';
import { ApiSportRepository } from '../../../../core/repositories/api/api-sport.repository';
import { ApiCategoryRepository } from '../../../../core/repositories/api/api-category.repository';
import { ApiPlayerRepository } from '../../../../core/repositories/api/api-player.repository';
import { NotificationService } from '../../../../core/services/notification.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';

export interface TeamFilters {
  search?: string;
  sportId?: string;
}

/** Review-state segments of the list; `all` sends no status, so the API leaves rejected teams out. */
export type TeamStatusFilter = TeamStatus | 'all';

export const TEAM_STATUS_FILTERS: TeamStatusFilter[] = ['active', 'pending_approval', 'rejected', 'all'];

/** Decision on a pending team: approve makes it active, reject cancels its pending and waitlisted registrations. */
export type TeamReviewDecision = 'approve' | 'reject';

/** Outcome of a save: the translation key of the refusal, so the form can show it under its field. */
export interface TeamSaveResult {
  saved: boolean;
  errorKey?: string;
}

const TEAMS_PAGE_SIZE = 25;

/** Members are searched after this many characters (the shared players search). */
export const TEAM_MEMBER_SEARCH_MIN_LENGTH = 2;

/**
 * Server-paged teams of the active organization (teams S1). The API owns search, the sport and status filters, the
 * order and the total count. Sports are the ones enabled for the organization (the API refuses any other one,
 * `teams.sport_not_enabled`); every sport is still kept to name and draw the icon of an existing team.
 *
 * Teams created by a public registration arrive `pending_approval`: the status segment is sent as `status`, the
 * pending total is read with a one-item page, and the organizer approves or rejects each pending team.
 */
@Injectable()
export class TeamFacadeService {
  private readonly repo = inject(ApiTeamRepository);
  private readonly sportRepo = inject(ApiSportRepository);
  private readonly categoryRepo = inject(ApiCategoryRepository);
  private readonly playerRepo = inject(ApiPlayerRepository);
  private readonly notification = inject(NotificationService);
  private readonly i18n = inject(I18nService);
  private readonly activeOrg = inject(ActiveOrganizationService);

  readonly pageSize = TEAMS_PAGE_SIZE;

  private readonly teamsState = signal<Team[]>([]);
  private readonly pageState = signal(1);
  private readonly totalCountState = signal(0);
  private readonly loadingState = signal(false);
  /** Translation key of the last load failure. */
  private readonly errorState = signal<string | null>(null);
  private readonly savingState = signal(false);
  private readonly deletingState = signal(false);
  private readonly reviewingState = signal(false);
  private readonly filtersState = signal<TeamFilters>({});
  private readonly statusFilterState = signal<TeamStatusFilter>('all');
  /** Pending teams of the organization whatever the other filters say; null while unknown. */
  private readonly pendingCountState = signal<number | null>(null);
  /** Every sport, to name and draw the icon of any team. */
  private readonly allSportsState = signal<Sport[]>([]);
  /** Sports enabled for the organization, the only ones a team may have. */
  private readonly sportsState = signal<Sport[]>([]);
  private readonly categoriesState = signal<Category[]>([]);

  readonly teams = this.teamsState.asReadonly();
  readonly page = this.pageState.asReadonly();
  readonly totalCount = this.totalCountState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly error = this.errorState.asReadonly();
  readonly saving = this.savingState.asReadonly();
  readonly deleting = this.deletingState.asReadonly();
  readonly reviewing = this.reviewingState.asReadonly();
  readonly filters = this.filtersState.asReadonly();
  readonly statusFilter = this.statusFilterState.asReadonly();
  readonly pendingCount = this.pendingCountState.asReadonly();
  readonly sports = this.sportsState.asReadonly();
  readonly categories = this.categoriesState.asReadonly();

  private readonly sportsById = computed(() => new Map(this.allSportsState().map(s => [s.id, s])));

  // Monotonic id of the latest load; older responses are ignored when superseded
  private loadRequestId = 0;

  async load(): Promise<void> {
    const requestId = ++this.loadRequestId;
    const filters = this.filtersState();
    const statusFilter = this.statusFilterState();
    const status = statusFilter === 'all' ? undefined : statusFilter;
    // The unfiltered pending segment already carries the pending total
    const countFromPage = status === 'pending_approval' && !filters.search && !filters.sportId;
    this.loadingState.set(true);
    this.errorState.set(null);
    try {
      const [result, pendingCount] = await Promise.all([
        this.repo.getPage({ page: this.pageState(), pageSize: this.pageSize, search: filters.search, sportId: filters.sportId, status }),
        countFromPage ? Promise.resolve(null) : this.loadPendingCount(),
        this.loadLookups()
      ]);
      if (requestId !== this.loadRequestId) return;
      this.teamsState.set(result.items);
      this.totalCountState.set(result.totalCount);
      this.pendingCountState.set(countFromPage ? result.totalCount : pendingCount);
    } catch (error) {
      if (requestId !== this.loadRequestId) return;
      this.teamsState.set([]);
      this.totalCountState.set(0);
      this.errorState.set(errorKey(error));
    } finally {
      if (requestId === this.loadRequestId) this.loadingState.set(false);
    }
  }

  /** Lookups are read once per organization; `reset` forgets them when the organization changes. */
  private async loadLookups(): Promise<void> {
    if (this.allSportsState().length && this.categoriesState().length) return;
    const organizationId = this.activeOrg.activeOrganizationId();
    const [allSports, orgSports, categories] = await Promise.all([
      this.sportRepo.getAll(),
      organizationId ? this.sportRepo.getForOrganization(organizationId) : Promise.resolve<Sport[]>([]),
      this.categoryRepo.getAll()
    ]);
    const enabledIds = new Set(orgSports.map(s => s.id));
    this.allSportsState.set(allSports);
    this.sportsState.set(organizationId ? allSports.filter(s => s.isActive && enabledIds.has(s.id)) : allSports.filter(s => s.isActive));
    this.categoriesState.set(categories);
  }

  /** A new organization: its own sports, page 1, every team. */
  reset(): void {
    this.allSportsState.set([]);
    this.sportsState.set([]);
    this.categoriesState.set([]);
    this.filtersState.set({});
    this.statusFilterState.set('all');
    this.goToPage(1);
  }

  goToPage(page: number): void {
    if (!Number.isInteger(page) || page < 1) return;
    this.pageState.set(page);
    void this.load();
  }

  applyFilters(filters: TeamFilters): void {
    this.filtersState.set(filters);
    this.pageState.set(1);
    void this.load();
  }

  clearFilters(): void {
    this.applyFilters({});
  }

  /** Shows one review state (or every team except rejected ones) from page 1; the panel filters stay. */
  selectStatus(status: TeamStatusFilter): void {
    this.statusFilterState.set(status);
    this.pageState.set(1);
    void this.load();
  }

  getSport(id: string): Sport | undefined {
    return this.sportsById().get(id);
  }

  getSportName(id: string): string {
    return this.getSport(id)?.name ?? '';
  }

  getCategoryName(id: string | null): string {
    return id ? this.categoriesState().find(c => c.id === id)?.name ?? '' : '';
  }

  /**
   * Organization players for the member search (the players API): active ones only, never rejected ones (the API
   * refuses them, `teams.invalid_member`). Shorter terms answer nothing; a failure answers nothing too.
   */
  async searchPlayers(term: string): Promise<Player[]> {
    if (term.trim().length < TEAM_MEMBER_SEARCH_MIN_LENGTH) return [];
    const players = await this.playerRepo.search(term.trim());
    return players.filter(p => p.status !== 'rejected');
  }

  /** Creates or updates; the refusal key goes back to the form and to a translated toast. */
  async save(team: TeamWrite, editId?: string): Promise<TeamSaveResult> {
    if (this.savingState()) return { saved: false };
    this.savingState.set(true);
    try {
      if (editId) {
        await this.repo.update(editId, { ...team, isActive: team.isActive ?? true });
      } else {
        await this.repo.create(team);
      }
      this.notification.success(this.i18n.translate('toast.saveSuccess'));
    } catch (error) {
      const key = errorKey(error);
      this.notification.error(this.i18n.translate(key));
      return { saved: false, errorKey: key };
    } finally {
      this.savingState.set(false);
    }
    await this.load();
    return { saved: true };
  }

  /** Deletes a team; a team that still holds registrations is refused (`teams.errors.in_use`). */
  async deleteTeam(id: string): Promise<boolean> {
    if (this.deletingState()) return false;
    this.deletingState.set(true);
    try {
      await this.repo.delete(id);
      this.notification.success(this.i18n.translate('toast.deleteSuccess'));
    } catch (error) {
      this.notification.error(this.i18n.translate(errorKey(error)));
      return false;
    } finally {
      this.deletingState.set(false);
    }
    await this.load();
    return true;
  }

  /** Approves (the team becomes active) or rejects (the API cancels its pending and waitlisted registrations). */
  async review(id: string, decision: TeamReviewDecision): Promise<boolean> {
    if (this.reviewingState()) return false;
    this.reviewingState.set(true);
    let reviewed = false;
    try {
      await (decision === 'approve' ? this.repo.approve(id) : this.repo.reject(id));
      this.notification.success(this.i18n.translate(
        decision === 'approve' ? 'admin.teams.feedback.approved' : 'admin.teams.feedback.rejected'));
      reviewed = true;
    } catch (error) {
      this.notification.error(this.i18n.translate(errorKey(error)));
    } finally {
      this.reviewingState.set(false);
    }
    await this.load();
    return reviewed;
  }

  /** The count is a convenience: a failure leaves it unknown and never fails the list. */
  private loadPendingCount(): Promise<number | null> {
    return this.repo.getPage({ page: 1, pageSize: 1, status: 'pending_approval' })
      .then(page => page.totalCount, () => null);
  }
}

function errorKey(error: unknown): string {
  return error instanceof Error && error.message ? error.message : 'toast.error';
}
