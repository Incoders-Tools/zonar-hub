import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { AdminLayoutComponent } from './admin-layout.component';
import { AuthService } from '../../core/auth/auth.service';
import { PermissionService } from '../../core/auth/permission.service';
import { toolGuard } from '../../core/auth/auth.guards';
import { SessionTimeoutService } from '../../core/auth/session-timeout.service';
import { UserPreferencesService } from '../../core/services/user-preferences.service';
import { OnboardingStateService } from '../../core/services/onboarding-state.service';
import { ActiveOrganizationService } from '../../core/services/active-organization.service';
import { SportContextService } from '../../core/services/sport-context.service';
import { ImpersonationService } from '../../core/impersonation/impersonation.service';
import { NotificationService } from '../../core/services/notification.service';
import { ApiPermissionRepository } from '../../core/repositories/api/api-permission.repository';
import { ApiSystemSettingRepository } from '../../core/repositories/api/api-system-setting.repository';

/**
 * The modalities catalog (S11) and the plans tool (S13) are for system administrators only: the sidebar and the
 * route guard hide them from organization administrators, including when the role defaults are the fallback.
 */
describe('AdminLayoutComponent navigation of system-admin-only tools', () => {
  const restrictedRoutes = ['/admin/catalogs/tournament-modalities', '/admin/system/plans'];

  async function setUp(role: string): Promise<AdminLayoutComponent> {
    // The permission endpoints are unreachable, so the menu uses the role defaults.
    const repository = jasmine.createSpyObj<ApiPermissionRepository>('ApiPermissionRepository', ['getCatalog', 'getEffectivePermissions']);
    repository.getCatalog.and.rejectWith(new Error('common.networkUnavailable'));
    repository.getEffectivePermissions.and.rejectWith(new Error('common.networkUnavailable'));

    await TestBed.configureTestingModule({
      imports: [AdminLayoutComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            currentUser: signal({ id: 'user-1', role, fullName: 'Ana Paz', organizationId: null }),
            userRole: signal(role),
            isSystemAdmin: signal(role === 'system_admin'),
            logout: () => undefined
          }
        },
        { provide: ActiveOrganizationService, useValue: { activeOrganizationId: signal(null) } },
        { provide: ApiPermissionRepository, useValue: repository },
        { provide: SessionTimeoutService, useValue: jasmine.createSpyObj('SessionTimeoutService', ['startMonitoring', 'stopMonitoring']) },
        { provide: UserPreferencesService, useValue: { effective: signal({ showChatbot: false }) } },
        { provide: OnboardingStateService, useValue: { needsTour: signal(false) } },
        { provide: SportContextService, useValue: { hasTeamModality: signal(true) } },
        { provide: ImpersonationService, useValue: {} },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error']) }
      ]
    })
      .overrideComponent(AdminLayoutComponent, { set: { template: '', imports: [] } })
      .compileComponents();

    await TestBed.inject(PermissionService).ensureLoaded(null);
    return TestBed.createComponent(AdminLayoutComponent).componentInstance;
  }

  function menuRoutes(layout: AdminLayoutComponent): string[] {
    const collect = (items: { route?: string; children?: { route?: string }[] }[]): string[] =>
      items.flatMap(item => [...(item.route ? [item.route] : []), ...collect(item.children ?? [])]);
    return layout.filteredNavGroups().flatMap(group => collect(group.items));
  }

  /** Runs the real route guard; a redirect comes back as its URL. */
  async function guard(toolKey: string): Promise<boolean | string> {
    const route = { data: { toolKey } } as unknown as ActivatedRouteSnapshot;
    const result = await TestBed.runInInjectionContext(() =>
      toolGuard(route, {} as RouterStateSnapshot) as Promise<boolean | UrlTree>);
    return result instanceof UrlTree ? TestBed.inject(Router).serializeUrl(result) : result;
  }

  it('hides modalities and plans from an organization admin but keeps the other catalogs and billing', async () => {
    const layout = await setUp('admin');

    const routes = menuRoutes(layout);

    expect(routes).not.toContain(restrictedRoutes[0]);
    expect(routes).not.toContain(restrictedRoutes[1]);
    expect(routes).toContain('/admin/catalogs/sports');
    expect(routes).toContain('/admin/catalogs/tournament-statuses');
    expect(routes).toContain('/admin/billing');
  });

  it('hides modalities from an editor', async () => {
    const layout = await setUp('editor');

    expect(menuRoutes(layout)).not.toContain(restrictedRoutes[0]);
    expect(menuRoutes(layout)).toContain('/admin/catalogs/sports');
  });

  it('shows modalities and plans to a system admin', async () => {
    const layout = await setUp('system_admin');

    expect(menuRoutes(layout)).toEqual(jasmine.arrayContaining(restrictedRoutes));
  });

  it('redirects an organization admin who opens the modalities or plans route', async () => {
    await setUp('admin');

    expect(await guard('tournament-modalities')).toBe('/admin');
    expect(await guard('plans')).toBe('/admin');
    expect(await guard('sports')).toBeTrue();
  });

  it('lets a system admin open the modalities and plans routes', async () => {
    await setUp('system_admin');

    expect(await guard('tournament-modalities')).toBeTrue();
    expect(await guard('plans')).toBeTrue();
  });

  it('lists Resultados right after the draw planner for everyone with the draw tool (S2)', async () => {
    for (const role of ['admin', 'editor']) {
      TestBed.resetTestingModule();
      const layout = await setUp(role);
      const routes = menuRoutes(layout);

      expect(routes.indexOf('/admin/results')).withContext(role).toBe(routes.indexOf('/admin/draw-planner') + 1);
    }
  });

  it('shows Integraciones to organization and system administrators only (S2)', async () => {
    for (const [role, visible] of [['admin', true], ['system_admin', true], ['editor', false], ['user', false]] as const) {
      TestBed.resetTestingModule();
      const layout = await setUp(role);

      expect(menuRoutes(layout).includes('/admin/system/integrations')).withContext(role).toBe(visible);
    }
  });
});

/** S1: the guided tour never starts for a real system administrator, also while impersonating; admins keep it. */
describe('AdminLayoutComponent guided tour', () => {
  function setUp(realRole: string, effectiveRole = realRole): AdminLayoutComponent {
    // Change detection runs the tour effect; the tour opens 600 ms after it is pending.
    localStorage.setItem('zh_onboarding_progress', JSON.stringify({
      userId: 'user-1', wizardCompleted: true, wizardStep: 0, tourCompleted: false, tourStep: 0,
      createdTournament: false, organizationCreated: false
    }));
    const settings = jasmine.createSpyObj<ApiSystemSettingRepository>('ApiSystemSettingRepository', ['getUserSetting', 'upsertUserSetting']);
    settings.getUserSetting.and.resolveTo(null);

    TestBed.configureTestingModule({
      imports: [AdminLayoutComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            realUser: signal({ id: 'user-1', role: realRole }),
            currentUser: signal({ id: 'user-1', role: effectiveRole, fullName: 'Ana Paz' }),
            userRole: signal(effectiveRole),
            isSystemAdmin: signal(effectiveRole === 'system_admin'),
            logout: () => undefined
          }
        },
        { provide: ApiSystemSettingRepository, useValue: settings },
        { provide: PermissionService, useValue: { hasTool: () => true, ensureLoaded: () => Promise.resolve() } },
        { provide: ActiveOrganizationService, useValue: { activeOrganizationId: signal(null) } },
        { provide: SessionTimeoutService, useValue: jasmine.createSpyObj('SessionTimeoutService', ['startMonitoring', 'stopMonitoring']) },
        { provide: UserPreferencesService, useValue: { effective: signal({ showChatbot: false }), applyEffectiveSettings: () => undefined } },
        { provide: SportContextService, useValue: { hasTeamModality: signal(true) } },
        { provide: ImpersonationService, useValue: {} },
        { provide: NotificationService, useValue: jasmine.createSpyObj('NotificationService', ['success', 'error']) }
      ]
    }).overrideComponent(AdminLayoutComponent, { set: { template: '', imports: [] } });

    const fixture = TestBed.createComponent(AdminLayoutComponent);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  const tourShown = (layout: AdminLayoutComponent): boolean =>
    (layout as unknown as { showTour: () => boolean }).showTour();

  afterEach(() => localStorage.removeItem('zh_onboarding_progress'));

  it('does not start the tour for a system administrator', fakeAsync(() => {
    const layout = setUp('system_admin');
    tick(1000);

    expect(tourShown(layout)).toBeFalse();
  }));

  it('does not start the tour for a system administrator impersonating an organization admin', fakeAsync(() => {
    const layout = setUp('system_admin', 'admin');
    tick(1000);

    expect(tourShown(layout)).toBeFalse();
  }));

  it('starts the pending tour for an organization administrator', fakeAsync(() => {
    const layout = setUp('admin');
    tick(1000);

    expect(tourShown(layout)).toBeTrue();
  }));
});
