import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AdminDashboardPageComponent } from './admin-dashboard-page.component';
import { provideRouter } from '@angular/router';
import { computed, signal } from '@angular/core';
import { AdminDashboardService } from '../../../../core/services/admin-dashboard.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { OnboardingProgress, OnboardingStateService } from '../../../../core/services/onboarding-state.service';
import { TournamentService } from '../../../../core/services/tournament.service';
import { PermissionService } from '../../../../core/auth/permission.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { AdminDashboardSummary, Plan, Tournament } from '../../../../core/models';
import { provideHttpClient } from '@angular/common/http';

const loadedSummary: AdminDashboardSummary = {
  organizationId: 'org-1',
  totalTournaments: 3,
  activeTournaments: 2,
  finishedTournaments: 1,
  totalPlayers: 8,
  totalRegistrations: 4,
  complexCount: 1,
  courtCount: 5,
  adminCount: 1,
  activeSportsCount: 1
};

const zeroSummary: AdminDashboardSummary = {
  organizationId: 'org-1',
  totalTournaments: 0,
  activeTournaments: 0,
  finishedTournaments: 0,
  totalPlayers: 0,
  totalRegistrations: 0,
  complexCount: 0,
  courtCount: 0,
  adminCount: 0,
  activeSportsCount: 0
};

const plan: Plan = {
  id: 'plan-1',
  name: 'Starter',
  key: 'starter',
  priceMonthly: 0,
  priceAnnual: 0,
  priceSingleUse: null,
  maxTournaments: 3,
  maxRegistrations: null,
  maxAdmins: 1,
  maxComplexes: 1,
  maxCourts: 4,
  features: [],
  dedicatedServer: false,
  dedicatedDatabase: false,
  dedicatedAI: false,
  isActive: true
};

const pendingWizard: OnboardingProgress = {
  userId: 'user-1',
  wizardCompleted: false,
  wizardStep: 0,
  tourCompleted: false,
  tourStep: 0,
  createdTournament: false,
  organizationCreated: false
};

/** Tournament dates are relative to the mocked today, 2026-12-24. */
const tournament = (overrides: Partial<Tournament>): Tournament => ({
  id: 't1', organizationId: 'org-1', name: 'Copa', complexId: 'cx', complexName: 'Club Norte', categoryId: 'c',
  categoryName: 'Cuarta', genderId: 'g', genderLabel: '', tournamentTypeId: 'tt', tournamentTypeName: '', sportId: 's',
  sportName: 'Pádel', statusId: '', statusLabel: '', startDate: '2027-01-10', endDate: '2027-01-12',
  registrationStartDate: '', registrationEndDate: '', maxPairs: null, description: '', rules: '', createdAt: '',
  ...overrides
});

class AdminDashboardServiceStub {
  readonly summaryState = signal<AdminDashboardSummary | null>(loadedSummary);
  readonly summaryOrganizationIdState = signal<string | null>('org-1');
  readonly loadingState = signal(false);
  readonly errorState = signal<string | null>(null);

  readonly summary = this.summaryState.asReadonly();
  readonly summaryOrganizationId = this.summaryOrganizationIdState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  readonly error = this.errorState.asReadonly();

  readonly loadSummary = jasmine.createSpy('loadSummary').and.resolveTo();
}

class ActiveOrganizationServiceStub {
  readonly activeOrganizationId = signal<string | null>('org-1');
  readonly activeOrganization = computed(() => {
    const id = this.activeOrganizationId();
    return id ? { id, name: `Org ${id}` } : null;
  });
  readonly activeOrganizationName = computed(() => this.activeOrganization()?.name ?? '');
  readonly organizationChanged = signal(0);
}

class OnboardingStateServiceStub {
  readonly progress = signal<OnboardingProgress | null>(null);
  readonly isExempt = signal(false);
}

class TournamentServiceStub {
  readonly tournaments = signal<Tournament[]>([]);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly loadTournaments = jasmine.createSpy('loadTournaments').and.resolveTo();
}

class PermissionServiceStub {
  readonly tools = signal<string[]>(['tournaments', 'registrations', 'players', 'draw-planner']);
  hasTool(toolKey: string): boolean {
    return this.tools().includes(toolKey);
  }
}

describe('AdminDashboardPageComponent', () => {
  let component: AdminDashboardPageComponent;
  let fixture: ComponentFixture<AdminDashboardPageComponent>;
  let dashboard: AdminDashboardServiceStub;
  let activeOrg: ActiveOrganizationServiceStub;
  let onboarding: OnboardingStateServiceStub;
  let tournaments: TournamentServiceStub;
  let permissions: PermissionServiceStub;
  let i18n: I18nService;

  const root = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const query = (selector: string): HTMLElement | null => root().querySelector<HTMLElement>(selector);
  const queryAll = (selector: string): HTMLElement[] => Array.from(root().querySelectorAll<HTMLElement>(selector));
  const text = (selector: string): string => (query(selector)?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const statValues = (): string[] => queryAll('.dash-kpi__value').map(el => (el.textContent ?? '').trim());
  const actionLinks = (): string[] => queryAll('a.dash-hero__action').map(el => el.getAttribute('href') ?? '');

  const showFailure = (): void => {
    dashboard.summaryState.set(null);
    dashboard.summaryOrganizationIdState.set(null);
    dashboard.errorState.set('dashboard.summaryError');
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminDashboardPageComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        { provide: AdminDashboardService, useClass: AdminDashboardServiceStub },
        { provide: ActiveOrganizationService, useClass: ActiveOrganizationServiceStub },
        { provide: OnboardingStateService, useClass: OnboardingStateServiceStub },
        { provide: TournamentService, useClass: TournamentServiceStub },
        { provide: PermissionService, useClass: PermissionServiceStub }
      ]
    }).compileComponents();

    jasmine.clock().install();
    jasmine.clock().mockDate(new Date(2026, 11, 24, 10, 0));

    dashboard = TestBed.inject(AdminDashboardService) as unknown as AdminDashboardServiceStub;
    activeOrg = TestBed.inject(ActiveOrganizationService) as unknown as ActiveOrganizationServiceStub;
    onboarding = TestBed.inject(OnboardingStateService) as unknown as OnboardingStateServiceStub;
    tournaments = TestBed.inject(TournamentService) as unknown as TournamentServiceStub;
    permissions = TestBed.inject(PermissionService) as unknown as PermissionServiceStub;
    i18n = TestBed.inject(I18nService);

    fixture = TestBed.createComponent(AdminDashboardPageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => jasmine.clock().uninstall());

  it('loads the summary and the tournaments of the active organization', () => {
    expect(dashboard.loadSummary).toHaveBeenCalledWith('org-1');
    expect(tournaments.loadTournaments).toHaveBeenCalledTimes(1);
  });

  it('renders loaded figures, primary ones first, and hides the checklist once setup is complete', () => {
    // Active tournaments and registrations lead; players, complexes and sports follow as facts
    expect(statValues()).toEqual(['2', '4', '8', '1', '1']);
    expect(query('[data-kpi="tournaments"].dash-kpi--primary')).not.toBeNull();
    expect(query('[data-kpi="registrations"].dash-kpi--primary')).not.toBeNull();
    expect(text('[data-kpi="tournaments"] .dash-kpi__context')).toBe('3 torneos en total, 1 finalizado');
    expect(query('.setup-checklist')).toBeNull();
    expect(query('[data-testid="dashboard-summary-error"]')).toBeNull();
    expect(query('[data-testid="dashboard-summary-loading"]')).toBeNull();
  });

  describe('singular and plural labels (S7)', () => {
    const one: AdminDashboardSummary = {
      ...loadedSummary, activeTournaments: 1, totalTournaments: 1, finishedTournaments: 1, totalPlayers: 1,
      totalRegistrations: 1, complexCount: 1, courtCount: 1, activeSportsCount: 1
    };

    it('names every entity in the singular when its count is 1', () => {
      dashboard.summaryState.set(one);
      fixture.detectChanges();

      expect(text('[data-kpi="tournaments"] .dash-kpi__label')).toBe('torneo activo');
      expect(text('[data-kpi="tournaments"] .dash-kpi__context')).toBe('1 torneo en total, 1 finalizado');
      expect(text('[data-kpi="registrations"] .dash-kpi__label')).toBe('inscripción');
      expect(text('[data-kpi="players"] .dash-fact__label')).toBe('jugador');
      expect(text('[data-kpi="complexes"] .dash-fact__label')).toBe('complejo con 1 cancha');
      expect(text('[data-kpi="sports"] .dash-fact__label')).toBe('deporte activo');
    });

    it('uses the plural for any other count, zero included', () => {
      dashboard.summaryState.set({ ...one, totalPlayers: 28, totalRegistrations: 0, complexCount: 2, courtCount: 5 });
      fixture.detectChanges();

      expect(text('[data-kpi="players"] .dash-fact__label')).toBe('jugadores');
      expect(text('[data-kpi="registrations"] .dash-kpi__label')).toBe('inscripciones');
      expect(text('[data-kpi="complexes"] .dash-fact__label')).toBe('complejos con 5 canchas');
    });

    it('follows the locale', async () => {
      dashboard.summaryState.set(one);
      await i18n.setLocale('en');
      fixture.detectChanges();

      expect(text('[data-kpi="players"] .dash-fact__label')).toBe('player');
      expect(text('[data-kpi="registrations"] .dash-kpi__label')).toBe('registration');
      await i18n.setLocale('es');
    });
  });

  describe('match-day header (S14)', () => {
    it('shows the organization, today and the screens the user can open', () => {
      expect(text('.dash-hero__title')).toBe('Org org-1');
      expect(text('.dash-hero__date')).toContain('24');
      expect(actionLinks()).toEqual(['/admin/tournaments', '/admin/registrations', '/admin/players']);
      expect(query('a.dash-hero__action--primary')?.getAttribute('href')).toBe('/admin/tournaments');
    });

    it('offers only the actions whose tool the user has', () => {
      permissions.tools.set(['players']);
      fixture.detectChanges();

      expect(actionLinks()).toEqual(['/admin/players']);
    });

    it('counts the tournaments in progress and open for registration with singular and plural', () => {
      tournaments.tournaments.set([
        tournament({ id: 'live', startDate: '2026-12-23', endDate: '2026-12-26' }),
        tournament({ id: 'open1', registrationStartDate: '2026-12-01', registrationEndDate: '2027-01-05' }),
        tournament({ id: 'open2', registrationStartDate: '2026-12-20', registrationEndDate: '2026-12-24' })
      ]);
      fixture.detectChanges();

      expect(text('[data-signal="live"]')).toBe('1 torneo en curso');
      expect(text('[data-signal="open"]')).toBe('2 torneos con inscripción abierta');
      expect(query('[data-signal="quiet"]')).toBeNull();
      expect(text('[data-kpi="registrations"] .dash-kpi__context')).toBe('2 torneos con inscripción abierta');
    });

    it('says so when nothing is in progress or open', () => {
      expect(text('[data-signal="quiet"]')).toBe(i18n.translate('dashboard.signal.quiet'));
      expect(text('[data-kpi="registrations"] .dash-kpi__context')).toBe(i18n.translate('dashboard.kpi.registrationsClosed'));
    });
  });

  describe('agenda', () => {
    const rows = (): HTMLElement[] => queryAll('.dash-match');
    const links = (row: HTMLElement): (string | null)[] =>
      Array.from(row.querySelectorAll<HTMLAnchorElement>('.dash-match__link')).map(a => a.getAttribute('href'));

    it('lists unfinished tournaments of the organization, in progress first, then by start date, at most five', () => {
      tournaments.tournaments.set([
        tournament({ id: 'later', name: 'Later', startDate: '2027-03-01', endDate: '2027-03-02' }),
        tournament({
          id: 'soon', name: 'Soon', startDate: '2027-01-02', endDate: '2027-01-03',
          registrationStartDate: '2026-12-01', registrationEndDate: '2026-12-30'
        }),
        tournament({ id: 'live', name: 'Live', startDate: '2026-12-20', endDate: '2026-12-28' }),
        tournament({ id: 'done', name: 'Done', startDate: '2026-11-01', endDate: '2026-11-03' }),
        tournament({ id: 'cancelled', name: 'Cancelled', statusId: 'cancelled' }),
        tournament({ id: 'other', name: 'Other org', organizationId: 'org-2' }),
        tournament({ id: 'a', name: 'A', startDate: '2027-02-01', endDate: '2027-02-01' }),
        tournament({ id: 'b', name: 'B', startDate: '2027-02-02', endDate: '2027-02-02' }),
        tournament({ id: 'c', name: 'C', startDate: '2027-02-03', endDate: '2027-02-03' })
      ]);
      fixture.detectChanges();

      expect(rows().map(row => row.querySelector('.dash-match__name')?.textContent?.trim())).toEqual(['Live', 'Soon', 'A', 'B', 'C']);
      expect(rows().map(row => row.getAttribute('data-phase')))
        .toEqual(['in_progress', 'registration', 'upcoming', 'upcoming', 'upcoming']);
      expect(rows()[0].querySelector('.dash-match__phase')?.textContent?.trim()).toBe(i18n.translate('admin.tournaments.status.in_progress'));
      expect(rows()[1].querySelector('.dash-match__phase')?.textContent?.trim()).toBe(i18n.translate('dashboard.agenda.phase.registration'));
      expect(rows()[0].querySelector('.dash-match__day')?.textContent?.trim()).toBe('20');
      expect(rows()[0].querySelector('.dash-match__meta')?.textContent).toContain('Pádel');
    });

    it('links each tournament to its registrations and draw, and to results once it started', () => {
      tournaments.tournaments.set([
        tournament({ id: 'live', startDate: '2026-12-20', endDate: '2026-12-28' }),
        tournament({ id: 'next' })
      ]);
      fixture.detectChanges();

      expect(links(rows()[0])).toEqual(['/admin/registrations?tournamentId=live', '/admin/tournaments/live/draw', '/admin/results/live']);
      expect(links(rows()[1])).toEqual(['/admin/registrations?tournamentId=next', '/admin/tournaments/next/draw']);
    });

    it('hides the shortcuts whose tool the user lacks', () => {
      permissions.tools.set(['registrations']);
      tournaments.tournaments.set([tournament({ id: 'live', startDate: '2026-12-20', endDate: '2026-12-28' })]);
      fixture.detectChanges();

      expect(links(rows()[0])).toEqual(['/admin/registrations?tournamentId=live']);
    });

    it('invites to create a tournament when there is none coming', () => {
      const empty = query('[data-testid="dashboard-agenda-empty"]');
      expect(empty?.textContent).toContain(i18n.translate('dashboard.agenda.empty.title'));
      expect(empty?.querySelector('a')?.getAttribute('href')).toBe('/admin/tournaments');
    });

    it('reports a failed load with a retry', () => {
      tournaments.error.set('state.error');
      fixture.detectChanges();
      const alert = query('[data-testid="dashboard-agenda-error"]')!;
      expect(alert.getAttribute('role')).toBe('alert');
      expect(query('[data-testid="dashboard-signals"]')).toBeNull();
      tournaments.loadTournaments.calls.reset();

      alert.querySelector<HTMLButtonElement>('button')!.click();

      expect(tournaments.loadTournaments).toHaveBeenCalledTimes(1);
    });
  });

  it('uses icons instead of emoji and no longer repeats a quick-access list', () => {
    dashboard.summaryState.set(zeroSummary);
    fixture.detectChanges();

    expect(root().textContent).not.toMatch(/\p{Extended_Pictographic}/u);
    expect(query('a.quick-action')).toBeNull();
    expect(query('.metric-ring')).toBeNull();
  });

  it('shows a loading status instead of placeholder zeros while the summary loads', () => {
    dashboard.summaryState.set(null);
    dashboard.summaryOrganizationIdState.set(null);
    dashboard.loadingState.set(true);
    fixture.detectChanges();

    const loading = query('[data-testid="dashboard-summary-loading"]');
    expect(loading).not.toBeNull();
    expect(loading?.getAttribute('role')).toBe('status');
    expect(loading?.textContent).toContain(i18n.translate('common.loading'));
    expect(query('.setup-checklist')).toBeNull();
    expect(query('.dash-kpis')).toBeNull();
  });

  it('shows a translated error with retry instead of pending checklist, figures or usage', () => {
    component.currentPlan.set(plan);
    showFailure();

    const alert = query('[data-testid="dashboard-summary-error"]');
    expect(alert).not.toBeNull();
    expect(alert?.getAttribute('role')).toBe('alert');
    expect(i18n.translate('dashboard.summaryError')).not.toBe('dashboard.summaryError');
    expect(alert?.textContent).toContain(i18n.translate('dashboard.summaryError'));
    expect(alert?.textContent).not.toContain('dashboard.summaryError');
    expect(query('.setup-checklist')).toBeNull();
    expect(query('.dash-kpis')).toBeNull();
    expect(query('.usage-grid')).toBeNull();
  });

  it('keeps the header actions available while the summary fails or loads', () => {
    const expectedLinks = ['/admin/tournaments', '/admin/registrations', '/admin/players'];

    showFailure();
    expect(actionLinks()).toEqual(expectedLinks);
    expect(query('.dash-kpis')).toBeNull();

    dashboard.errorState.set(null);
    dashboard.loadingState.set(true);
    fixture.detectChanges();

    expect(actionLinks()).toEqual(expectedLinks);
  });

  it('shows only the truthful create-organization step when there is no active organization', () => {
    dashboard.summaryState.set(null);
    dashboard.summaryOrganizationIdState.set(null);
    activeOrg.activeOrganizationId.set(null);
    fixture.detectChanges();

    const link = query('.setup-checklist a.setup-checklist__label--link');
    expect(link).not.toBeNull();
    expect(link?.getAttribute('href')).toBe('/admin/system/organizations');
    expect(link?.textContent?.trim()).toBe(i18n.translate('dashboard.checklist.organization'));
    expect(queryAll('.setup-checklist__item').length).toBe(1);
    expect(query('.setup-checklist__progress')).toBeNull();
    expect(query('.dash-kpis')).toBeNull();
    expect(query('[data-testid="dashboard-agenda"]')).toBeNull();
    expect(query('[data-testid="dashboard-summary-loading"]')).toBeNull();
    expect(query('[data-testid="dashboard-summary-error"]')).toBeNull();
    expect(text('.dash-hero__title')).toBe(i18n.translate('admin.dashboard'));
  });

  it('retries the summary for the current active organization with a non-submitting secondary button', () => {
    showFailure();
    activeOrg.activeOrganizationId.set('org-2');
    fixture.detectChanges();
    dashboard.loadSummary.calls.reset();

    const retry = query('[data-testid="dashboard-summary-error"] app-async-button button') as HTMLButtonElement;
    expect(retry).not.toBeNull();
    expect(retry.getAttribute('type')).toBe('button');
    expect(retry.classList).toContain('async-btn--secondary');
    expect(retry.textContent).toContain(i18n.translate('common.retry'));

    retry.click();

    expect(dashboard.loadSummary).toHaveBeenCalledOnceWith('org-2');
  });

  it('replaces the error with the loading status once retry starts a new request', () => {
    showFailure();
    // Mirrors the real service: a new request clears the error and sets loading.
    dashboard.loadSummary.and.callFake(async () => {
      dashboard.errorState.set(null);
      dashboard.loadingState.set(true);
    });

    (query('[data-testid="dashboard-summary-error"] app-async-button button') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(query('[data-testid="dashboard-summary-error"]')).toBeNull();
    expect(query('[data-testid="dashboard-summary-loading"]')).not.toBeNull();
  });

  it('renders a legitimate all-zero summary as real progress', () => {
    dashboard.summaryState.set(zeroSummary);
    fixture.detectChanges();

    expect(statValues()).toEqual(['0', '0', '0', '0', '0']);
    expect(query('.setup-checklist__progress')?.textContent?.trim()).toBe('1/7');
    expect(queryAll('.setup-checklist__check').map(icon => icon.textContent?.trim()))
      .toEqual(['check_circle', 'radio_button_unchecked', 'radio_button_unchecked', 'radio_button_unchecked',
        'radio_button_unchecked', 'radio_button_unchecked', 'radio_button_unchecked']);
    expect(query('[data-testid="dashboard-summary-error"]')).toBeNull();
  });

  it('hides the previous organization summary after an organization change and reloads', () => {
    activeOrg.activeOrganizationId.set('org-2');
    dashboard.loadingState.set(true);
    fixture.detectChanges();

    expect(dashboard.loadSummary).toHaveBeenCalledWith('org-2');
    expect(tournaments.loadTournaments).toHaveBeenCalledTimes(2);
    expect(query('.dash-kpis')).toBeNull();
    expect(query('.setup-checklist')).toBeNull();
    expect(query('[data-testid="dashboard-summary-loading"]')).not.toBeNull();
  });

  it('keeps the onboarding banner driven by onboarding progress while the summary fails or loads', () => {
    onboarding.progress.set({ ...pendingWizard, wizardStep: 2, organizationCreated: true });
    showFailure();

    expect(query('.setup-banner')).not.toBeNull();
    expect(query('.setup-banner__cta')?.textContent).toContain(i18n.translate('onboarding.banner.ctaResume'));

    dashboard.errorState.set(null);
    dashboard.loadingState.set(true);
    fixture.detectChanges();

    expect(query('.setup-banner')).not.toBeNull();
  });

  it('hides the onboarding banner when the wizard is completed even if the summary fails', () => {
    onboarding.progress.set({ ...pendingWizard, wizardCompleted: true, tourCompleted: true, createdTournament: true, organizationCreated: true });
    showFailure();

    expect(query('.setup-banner')).toBeNull();
    expect(query('[data-testid="dashboard-summary-error"]')).not.toBeNull();
  });

  describe('for a real system administrator', () => {
    beforeEach(() => {
      onboarding.isExempt.set(true);
    });

    it('hides the setup prompt and checklist while the wizard is pending and setup is incomplete', () => {
      onboarding.progress.set(pendingWizard);
      dashboard.summaryState.set(zeroSummary);
      fixture.detectChanges();

      expect(query('.setup-banner')).toBeNull();
      expect(query('.setup-checklist')).toBeNull();
      expect(statValues()).toEqual(['0', '0', '0', '0', '0']);
      expect(query('a.dash-hero__action')).not.toBeNull();
    });

    it('hides the create-organization step when there is no active organization', () => {
      dashboard.summaryState.set(null);
      dashboard.summaryOrganizationIdState.set(null);
      activeOrg.activeOrganizationId.set(null);
      fixture.detectChanges();

      expect(query('.setup-checklist')).toBeNull();
    });
  });

  it('keeps the setup prompt and checklist for an organization administrator', () => {
    onboarding.progress.set(pendingWizard);
    dashboard.summaryState.set(zeroSummary);
    fixture.detectChanges();

    expect(query('.setup-banner')).not.toBeNull();
    expect(query('.setup-checklist')).not.toBeNull();
  });

  it('shows plan usage only once the summary is loaded', () => {
    component.currentPlan.set(plan);
    fixture.detectChanges();

    expect(query('.usage-grid')).not.toBeNull();
  });

  it('should return 100 percent usage when current equals plan limit', () => {
    component.currentPlan.set(plan);

    expect(component.adminUsage().current).toBe(1);
    expect(component.adminUsage().max).toBe(1);
    expect(component.adminUsage().percent).toBe(100);

    expect(component.complexUsage().current).toBe(1);
    expect(component.complexUsage().max).toBe(1);
    expect(component.complexUsage().percent).toBe(100);
  });
});
