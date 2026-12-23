import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthService } from './auth.service';
import { ImpersonationService } from '../impersonation/impersonation.service';
import { buildImpersonationTarget } from '../../testing/helpers/build-impersonation-session';
import { API_BASE_URL } from '../config/api-base-url.token';

function makeImpersonationStub(active = false) {
  const target = active ? buildImpersonationTarget() : null;
  return {
    active: jasmine.createSpy('active').and.returnValue(active),
    target: jasmine.createSpy('target').and.returnValue(target),
    session: jasmine.createSpy('session').and.returnValue(null),
    expiresAt: jasmine.createSpy('expiresAt').and.returnValue(null),
    token: jasmine.createSpy('token').and.returnValue(active ? 'imp-token' : null),
    start: jasmine.createSpy('start').and.resolveTo(undefined),
    stop: jasmine.createSpy('stop').and.resolveTo(undefined),
    forceStop: jasmine.createSpy('forceStop'),
    checkAvailability: jasmine.createSpy('checkAvailability').and.resolveTo({ enabled: true }),
    setRepository: jasmine.createSpy('setRepository')
  };
}

describe('AuthService', () => {
  let service: AuthService;
  let impStub: ReturnType<typeof makeImpersonationStub>;

  function setup(impersonationActive = false): void {
    impStub = makeImpersonationStub(impersonationActive);
    localStorage.clear();
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        AuthService,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ImpersonationService, useValue: impStub }
      ]
    });
    service = TestBed.inject(AuthService);
  }

  afterEach(() => localStorage.clear());

  // ---------------------------------------------------------------------------
  // Baseline (non-impersonation) — existing behaviour must be unchanged
  // ---------------------------------------------------------------------------

  it('logout ends an active impersonation: asks the API to stop it and clears it locally at once', () => {
    setup(true);

    service.logout();

    expect(impStub.stop).toHaveBeenCalledTimes(1);
    expect(impStub.forceStop).toHaveBeenCalledTimes(1);
  });

  it('logout removes the stored assistant conversations of every user and keeps unrelated storage (S2)', () => {
    setup(false);
    localStorage.setItem('zh.chatbot.v1.user-1.registrations', '{"messages":[]}');
    localStorage.setItem('zh.chatbot.v1.user-2.players', '{"messages":[]}');
    localStorage.setItem('zh.collection-view.mode.admin-registrations', 'grid');

    service.logout();

    expect(localStorage.getItem('zh.chatbot.v1.user-1.registrations')).toBeNull();
    expect(localStorage.getItem('zh.chatbot.v1.user-2.players')).toBeNull();
    expect(localStorage.getItem('zh.collection-view.mode.admin-registrations')).toBe('grid');
  });

  it('logout without an impersonation does not call the impersonation API', () => {
    setup(false);

    service.logout();

    expect(impStub.stop).not.toHaveBeenCalled();
  });

  it('logout leaves no impersonation session behind for the next sign-in in the tab', async () => {
    sessionStorage.clear();
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }]
    });
    const imp = TestBed.inject(ImpersonationService);
    const stop = jasmine.createSpy('stop').and.resolveTo(undefined);
    imp.setRepository({
      start: async () => ({
        token: 'imp-token', tokenType: 'Bearer', expiresAt: new Date(Date.now() + 600000).toISOString(), sessionId: 's1',
        target: { id: 'u7', fullName: 'Ana', email: 'a@x.com', role: 'admin', tenantId: 'org-1' }
      }),
      stop,
      health: async () => ({ enabled: true })
    } as never);
    const auth = TestBed.inject(AuthService);
    await imp.start('u7', 'Soporte');

    auth.logout();

    expect(stop).toHaveBeenCalledTimes(1);
    expect(imp.active()).toBeFalse();
    expect(sessionStorage.getItem('zh_impersonation_session')).toBeNull();
  });

  it('should be created', () => {
    setup();
    expect(service).toBeTruthy();
  });

  it('currentUser() should return null when not authenticated and not impersonating', () => {
    setup();
    expect(service.currentUser()).toBeNull();
  });

  it('isAuthenticated() should be false when no session', () => {
    setup();
    expect(service.isAuthenticated()).toBeFalse();
  });

  it('realUser() should return null when not authenticated', () => {
    setup();
    expect(service.realUser()).toBeNull();
  });

  it('isImpersonating() should be false when ImpersonationService.active() is false', () => {
    setup(false);
    expect(service.isImpersonating()).toBeFalse();
  });

  // ---------------------------------------------------------------------------
  // Impersonation-mode variants — new behaviour
  // ---------------------------------------------------------------------------

  it('currentUser() should return the impersonation target when active() is true', () => {
    setup(true);
    const target = buildImpersonationTarget();
    // currentUser() should reflect the effective (impersonated) user
    const effective = service.currentUser();
    expect(effective).toBeTruthy();
    expect(effective!.id).toBe(target.id);
    expect(effective!.email).toBe(target.email);
    expect(effective!.role as string).toBe(target.role);
  });

  it('isImpersonating() should mirror ImpersonationService.active()', () => {
    setup(true);
    expect(service.isImpersonating()).toBeTrue();
  });

  it('realUser() should return the real sysadmin user when NOT impersonating', () => {
    // setup() calls localStorage.clear() internally, so we seed AFTER setup
    setup(false);
    const fakeSession = {
      user: {
        id: 'sysadmin-001',
        email: 'sysadmin@zonarhub.dev',
        fullName: 'System Admin',
        role: 'system_admin',
        roleId: 'role001',
        isActive: true,
        createdAt: '2026-01-01T00:00:00Z'
      },
      token: 'real-token',
      expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString()
    };
    // Simulate a login by directly calling the private-enough method via login
    // — instead, poke the session via the login flow using the fake token from localStorage.
    // Easiest: re-create service after seeding (setup calls clear, so we must set after and re-inject)
    localStorage.setItem('zh_auth_session', JSON.stringify(fakeSession));
    // Re-inject causes a new instance which re-reads localStorage
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        AuthService,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ImpersonationService, useValue: makeImpersonationStub(false) }
      ]
    });
    service = TestBed.inject(AuthService);
    expect(service.realUser()).toBeTruthy();
    expect(service.realUser()!.id).toBe('sysadmin-001');
  });

  it('realUser() should always return the real sysadmin even when impersonating', () => {
    const fakeSession = {
      user: {
        id: 'sysadmin-001',
        email: 'sysadmin@zonarhub.dev',
        fullName: 'System Admin',
        role: 'system_admin',
        roleId: 'role001',
        isActive: true,
        createdAt: '2026-01-01T00:00:00Z'
      },
      token: 'real-token',
      expiresAt: new Date(Date.now() + 60 * 60 * 1000).toISOString()
    };
    // Seed BEFORE creating service so the constructor restores it
    localStorage.setItem('zh_auth_session', JSON.stringify(fakeSession));
    // setup() calls localStorage.clear() so we must pass the session after the reset
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        AuthService,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ImpersonationService, useValue: makeImpersonationStub(true) } // impersonation active
      ]
    });
    service = TestBed.inject(AuthService);
    // realUser() must always be the sysadmin, not the target
    expect(service.realUser()!.id).toBe('sysadmin-001');
    // currentUser() must be the target
    const target = buildImpersonationTarget();
    expect(service.currentUser()!.id).toBe(target.id);
  });

  it('isSystemAdmin() should be false while impersonating a non-sysadmin target', () => {
    setup(true);
    // target.role = 'player' → effective user is not system_admin
    expect(service.isSystemAdmin()).toBeFalse();
  });

  // ---------------------------------------------------------------------------
  // Session renewal
  // ---------------------------------------------------------------------------

  const apiAuthResponse = (accessToken: string, refreshToken: string) => ({
    accessToken,
    refreshToken,
    tokenType: 'Bearer',
    expiresAtUtc: '2026-05-01T10:00:00Z',
    user: {
      id: 'user-1',
      email: 'admin@zonarhub.dev',
      fullName: 'Admin',
      roleId: 'role002',
      role: 'admin',
      isActive: true,
      createdAt: '2026-01-01T00:00:00Z'
    },
    tenant: null
  });

  it('login() keeps the refresh token in the stored session', async () => {
    setup();
    const controller = TestBed.inject(HttpTestingController);
    const pending = service.login({ email: 'admin@zonarhub.dev', password: 'secret' });
    controller.expectOne('/api/auth/login').flush(apiAuthResponse('access-1', 'refresh-1'));
    await pending;

    expect(service.session()?.refreshToken).toBe('refresh-1');
    expect(JSON.parse(localStorage.getItem('zh_auth_session')!).refreshToken).toBe('refresh-1');
    controller.verify();
  });

  it('refreshSession() resolves false without a request when no session exists', async () => {
    setup();
    const controller = TestBed.inject(HttpTestingController);

    expect(await service.refreshSession()).toBeFalse();
    controller.expectNone('/api/auth/refresh');
  });

  it('refreshSession() adopts the session another tab renewed when its own refresh is rejected', async () => {
    setup();
    const controller = TestBed.inject(HttpTestingController);
    const login = service.login({ email: 'admin@zonarhub.dev', password: 'secret' });
    controller.expectOne('/api/auth/login').flush(apiAuthResponse('access-1', 'refresh-1'));
    await login;

    // Another tab rotated refresh-1 and stored its renewed session first.
    const renewedElsewhere = { ...JSON.parse(localStorage.getItem('zh_auth_session')!), token: 'access-2', refreshToken: 'refresh-2' };
    localStorage.setItem('zh_auth_session', JSON.stringify(renewedElsewhere));

    const pending = service.refreshSession();
    const refresh = controller.expectOne('/api/auth/refresh');
    expect(refresh.request.body).toEqual({ refreshToken: 'refresh-1' });
    refresh.flush({ code: 'user.invalid_refresh_token' }, { status: 401, statusText: 'Unauthorized' });

    expect(await pending).toBeTrue();
    expect(service.session()?.token).toBe('access-2');
    expect(service.session()?.refreshToken).toBe('refresh-2');
    controller.verify();
  });
});
