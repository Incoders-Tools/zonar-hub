import { Component, inject, computed, signal, effect, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { TranslatePluralPipe } from '../../../../shared/pipes/translate-plural.pipe';
import { FormatDatePipe } from '../../../../shared/pipes/format-date.pipe';
import { AsyncButtonComponent } from '../../../../shared/components/async-button/async-button.component';
import { AdminDashboardService } from '../../../../core/services/admin-dashboard.service';
import { TenantContextService } from '../../../../core/services/tenant-context.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { TournamentService } from '../../../../core/services/tournament.service';
import { ApiPlanRepository } from '../../../../core/repositories/api/api-plan.repository';
import { OnboardingStateService } from '../../../../core/services/onboarding-state.service';
import { PermissionService } from '../../../../core/auth/permission.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { Plan, Tournament } from '../../../../core/models';

interface SetupCheckItem {
  labelKey: string;
  done: boolean;
  routerLink?: string;
  icon: string;
}

interface UsageProgress {
  current: number;
  max: number | null;
  percent: number;
}

/** Where a tournament of the agenda stands today. */
export type AgendaPhase = 'in_progress' | 'registration' | 'upcoming';

export interface AgendaItem {
  id: string;
  name: string;
  /** Sport, category and complex, whichever the tournament has. */
  details: string[];
  phase: AgendaPhase;
  startDate: string;
  endDate: string;
  /** Day of the month and short month of the start date, for the calendar block. */
  day: string;
  month: string;
}

export interface DashboardAction {
  labelKey: string;
  icon: string;
  routerLink: string;
  toolKey: string;
}

const AGENDA_SIZE = 5;

const PHASE_LABEL_KEYS: Record<AgendaPhase, string> = {
  in_progress: 'admin.tournaments.status.in_progress',
  registration: 'dashboard.agenda.phase.registration',
  upcoming: 'admin.tournaments.status.upcoming'
};

/** Today as `YYYY-MM-DD` in the user's time zone, the format of tournament dates. */
function localIsoDate(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

/** A `YYYY-MM-DD` date as a local calendar day (no time zone shift). */
function parseIsoDate(value: string): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value ?? '');
  return match ? new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3])) : null;
}

@Component({
  selector: 'app-admin-dashboard-page',
  standalone: true,
  imports: [TranslatePipe, TranslatePluralPipe, FormatDatePipe, RouterLink, MatIcon, AsyncButtonComponent],
  templateUrl: './admin-dashboard-page.component.html',
  styleUrl: './admin-dashboard-page.component.scss'
})
export class AdminDashboardPageComponent {
  protected readonly dashboardService = inject(AdminDashboardService);
  protected readonly tenantContext = inject(TenantContextService);
  protected readonly activeOrg = inject(ActiveOrganizationService);
  protected readonly tournamentService = inject(TournamentService);
  private readonly planRepo = inject(ApiPlanRepository);
  protected readonly onboarding = inject(OnboardingStateService);
  private readonly permissions = inject(PermissionService);
  private readonly i18n = inject(I18nService);

  readonly currentPlan = signal<Plan | null>(null);
  /** Summary of the active organization only; null while loading, after a failure, or when stale. */
  readonly summary = computed(() => {
    const organizationId = this.activeOrg.activeOrganizationId();
    const summary = this.dashboardService.summary();
    return organizationId && summary && this.dashboardService.summaryOrganizationId() === organizationId
      ? summary
      : null;
  });
  readonly summaryLoading = computed(
    () => !!this.activeOrg.activeOrganizationId() && !this.summary() && !this.dashboardService.error()
  );
  readonly complexCount = computed(() => this.summary()?.complexCount ?? 0);
  readonly adminCount = computed(() => this.summary()?.adminCount ?? 0);
  readonly activeSportsCount = computed(() => this.summary()?.activeSportsCount ?? 0);
  readonly courtCount = computed(() => this.summary()?.courtCount ?? 0);

  /** Setup progress checklist */
  readonly setupChecklist = computed<SetupCheckItem[]>(() => {
    const hasOrg = !!this.activeOrg.activeOrganization();
    const hasComplex = this.complexCount() > 0;
    const hasCourts = this.courtCount() > 0;
    const hasSports = this.activeSportsCount() > 0;
    const hasTournament = this.totalTournaments() > 0;
    const hasRegistrations = this.totalRegistrations() > 0;
    const hasPlayers = this.totalPlayers() > 0;

    return [
      { labelKey: 'dashboard.checklist.organization', done: hasOrg, routerLink: '/admin/system/organizations', icon: 'corporate_fare' },
      { labelKey: 'dashboard.checklist.complex', done: hasComplex, routerLink: '/admin/catalogs/complexes', icon: 'stadium' },
      { labelKey: 'dashboard.checklist.courts', done: hasCourts, routerLink: '/admin/catalogs/complexes', icon: 'sports_tennis' },
      { labelKey: 'dashboard.checklist.sports', done: hasSports, routerLink: '/admin/catalogs/sports', icon: 'sports' },
      { labelKey: 'dashboard.checklist.tournament', done: hasTournament, routerLink: '/admin/tournaments', icon: 'emoji_events' },
      { labelKey: 'dashboard.checklist.players', done: hasPlayers, routerLink: '/admin/players', icon: 'groups' },
      { labelKey: 'dashboard.checklist.registrations', done: hasRegistrations, routerLink: '/admin/registrations', icon: 'how_to_reg' }
    ];
  });

  readonly setupProgress = computed(() => {
    const items = this.setupChecklist();
    const done = items.filter(i => i.done).length;
    return { done, total: items.length, percent: Math.round((done / items.length) * 100) };
  });

  readonly isSetupComplete = computed(() => this.setupProgress().percent === 100);

  /** Header actions (S14): the screens an organizer opens most, each only when the user has its tool. */
  private readonly allActions: DashboardAction[] = [
    { labelKey: 'admin.tournaments', icon: 'emoji_events', routerLink: '/admin/tournaments', toolKey: 'tournaments' },
    { labelKey: 'admin.registrations', icon: 'how_to_reg', routerLink: '/admin/registrations', toolKey: 'registrations' },
    { labelKey: 'admin.players', icon: 'groups', routerLink: '/admin/players', toolKey: 'players' }
  ];
  readonly actions = computed(() => this.allActions.filter(action => this.permissions.hasTool(action.toolKey)));
  readonly canOpenRegistrations = computed(() => this.permissions.hasTool('registrations'));
  readonly canOpenDraw = computed(() => this.permissions.hasTool('draw-planner'));
  readonly canOpenTournaments = computed(() => this.permissions.hasTool('tournaments'));

  /** Long date of today in the rendered locale, shown above the organization name. */
  readonly todayLabel = computed(() =>
    new Intl.DateTimeFormat(this.i18n.locale(), { weekday: 'long', day: 'numeric', month: 'long' }).format(new Date()));

  /** Tournaments of the active organization that have not ended, cancelled ones left out, with their phase today. */
  private readonly currentTournaments = computed(() => {
    const organizationId = this.activeOrg.activeOrganizationId();
    if (!organizationId) return [];
    const today = localIsoDate(new Date());
    return this.tournamentService.tournaments()
      .filter(t => !t.organizationId || t.organizationId === organizationId)
      .filter(t => (t.statusId || '').toLowerCase() !== 'cancelled')
      .filter(t => (t.endDate || t.startDate || '') >= today)
      .map(tournament => ({ tournament, phase: this.phaseOf(tournament, today) }));
  });

  /** The agenda: in progress first, then by start date; the first five. */
  readonly agenda = computed<AgendaItem[]>(() => {
    const monthFormat = new Intl.DateTimeFormat(this.i18n.locale(), { month: 'short' });
    return this.currentTournaments()
      .map(({ tournament, phase }) => this.toAgendaItem(tournament, phase, monthFormat))
      .sort((a, b) => {
        if ((a.phase === 'in_progress') !== (b.phase === 'in_progress')) return a.phase === 'in_progress' ? -1 : 1;
        return (a.startDate || '').localeCompare(b.startDate || '');
      })
      .slice(0, AGENDA_SIZE);
  });

  /** Every tournament of the organization in each phase, not only the five listed. */
  readonly liveCount = computed(() => this.currentTournaments().filter(t => t.phase === 'in_progress').length);
  readonly openCount = computed(() => this.currentTournaments().filter(t => t.phase === 'registration').length);
  readonly agendaLoading = computed(() => this.tournamentService.loading() && this.agenda().length === 0);
  readonly agendaError = computed(() => !!this.tournamentService.error() && !this.tournamentService.loading());

  constructor() {
    effect(() => {
      this.activeOrg.organizationChanged();
      const organizationId = this.activeOrg.activeOrganizationId();
      void this.dashboardService.loadSummary(organizationId);
      if (organizationId) untracked(() => void this.tournamentService.loadTournaments());
    });

    effect(() => {
      const planId = this.tenantContext.tenant()?.planId;
      if (planId) {
        this.planRepo
          .getById(planId)
          .then(plan => this.currentPlan.set(plan))
          .catch(() => this.currentPlan.set(null));
      } else {
        this.currentPlan.set(null);
      }
    });
  }

  retrySummary(): void {
    void this.dashboardService.loadSummary(this.activeOrg.activeOrganizationId());
  }

  retryAgenda(): void {
    void this.tournamentService.loadTournaments();
  }

  phaseLabelKey(phase: AgendaPhase): string {
    return PHASE_LABEL_KEYS[phase];
  }

  /** The setup prompt and checklist are for organization administrators; a real system administrator never sees them. */
  readonly showSetupGuidance = computed(() => !this.onboarding.isExempt());

  readonly showSetupPrompt = computed(() => {
    const progress = this.onboarding.progress();
    return this.showSetupGuidance() && progress !== null && !progress.wizardCompleted;
  });

  readonly wizardInProgress = computed(() => {
    const progress = this.onboarding.progress();
    return progress !== null && !progress.wizardCompleted && (progress.wizardStep ?? 0) > 0;
  });

  readonly activeTournaments = computed(() => this.summary()?.activeTournaments ?? 0);

  readonly finishedTournaments = computed(() => this.summary()?.finishedTournaments ?? 0);

  readonly totalPlayers = computed(() => this.summary()?.totalPlayers ?? 0);
  readonly totalRegistrations = computed(() => this.summary()?.totalRegistrations ?? 0);
  readonly totalTournaments = computed(() => this.summary()?.totalTournaments ?? 0);

  /** Usage progress: tournaments */
  readonly tournamentUsage = computed(() =>
    this.toUsageProgress(this.totalTournaments(), this.currentPlan()?.maxTournaments ?? null)
  );

  /** Usage progress: registrations (data scoped to active organization). */
  readonly registrationUsage = computed(() =>
    this.toUsageProgress(this.totalRegistrations(), this.currentPlan()?.maxRegistrations ?? null)
  );

  /** Usage progress: admins */
  readonly adminUsage = computed(() =>
    this.toUsageProgress(this.adminCount(), this.currentPlan()?.maxAdmins ?? null)
  );

  /** Usage progress: complexes */
  readonly complexUsage = computed(() =>
    this.toUsageProgress(this.complexCount(), this.currentPlan()?.maxComplexes ?? null)
  );

  private toAgendaItem(t: Tournament, phase: AgendaPhase, monthFormat: Intl.DateTimeFormat): AgendaItem {
    const start = parseIsoDate(t.startDate);
    return {
      id: t.id,
      name: t.name,
      details: [t.sportName, t.categoryName, t.complexName].filter((value): value is string => !!value?.trim()),
      phase,
      startDate: t.startDate,
      endDate: t.endDate,
      day: start ? String(start.getDate()) : '',
      month: start ? monthFormat.format(start).replace('.', '') : ''
    };
  }

  private phaseOf(t: Tournament, today: string): AgendaPhase {
    if (t.startDate && t.startDate <= today && (!t.endDate || today <= t.endDate)) return 'in_progress';
    if (t.registrationStartDate && t.registrationEndDate
      && t.registrationStartDate <= today && today <= t.registrationEndDate) return 'registration';
    return 'upcoming';
  }

  private toUsageProgress(currentRaw: unknown, maxRaw: unknown): UsageProgress {
    const current = this.toNonNegativeNumber(currentRaw);
    const max = this.toPositiveNumberOrNull(maxRaw);

    if (max === null) {
      return { current, max: null, percent: 0 };
    }

    const rawPercent = (current / max) * 100;
    const clampedPercent = Number.isFinite(rawPercent)
      ? Math.max(0, Math.min(100, Math.round(rawPercent)))
      : 0;

    return {
      current,
      max,
      percent: current >= max ? 100 : clampedPercent
    };
  }

  private toNonNegativeNumber(value: unknown): number {
    const parsed = Number(value);
    return Number.isFinite(parsed) && parsed > 0 ? parsed : 0;
  }

  private toPositiveNumberOrNull(value: unknown): number | null {
    const parsed = Number(value);
    if (!Number.isFinite(parsed) || parsed <= 0) {
      return null;
    }

    return parsed;
  }
}
