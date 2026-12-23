import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed, fakeAsync, flushMicrotasks } from '@angular/core/testing';
import { Router } from '@angular/router';
import { ImpersonationService } from '../impersonation/impersonation.service';
import { buildImpersonationTarget } from '../../testing/helpers/build-impersonation-session';
import { API_BASE_URL } from '../config/api-base-url.token';
import { publicRequestContext } from '../http/public-request.context';
import { AuthService } from './auth.service';
import { authTokenInterceptor } from './auth-token.interceptor';

const REAL_TOKEN = 'real-bearer-token';
const IMP_TOKEN = 'imp-bearer-token';

function makeAuthStub(token: string | null): Partial<AuthService> {
  return {
    session: jasmine.createSpy('session').and.returnValue(
      token ? { token, user: { tenantId: 'tenant-real', id: 'sa-001' } } : null
    ) as unknown as AuthService['session'],
    refreshSession: jasmine.createSpy('refreshSession').and.resolveTo(false),
    logout: jasmine.createSpy('logout')
  };
}

function makeImpStub(active: boolean, impToken = IMP_TOKEN) {
  const target = active ? buildImpersonationTarget() : null;
  return {
    token: jasmine.createSpy('token').and.returnValue(active ? impToken : null),
    active: jasmine.createSpy('active').and.returnValue(active),
    target: jasmine.createSpy('target').and.returnValue(target),
    forceStop: jasmine.createSpy('forceStop'),
    session: jasmine.createSpy('session').and.returnValue(null),
    expiresAt: jasmine.createSpy('expiresAt').and.returnValue(null),
    start: jasmine.createSpy('start').and.resolveTo(),
    stop: jasmine.createSpy('stop').and.resolveTo(),
    checkAvailability: jasmine.createSpy('checkAvailability').and.resolveTo({ enabled: true }),
    setRepository: jasmine.createSpy('setRepository')
  };
}

describe('authTokenInterceptor (impersonation variants)', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let authStub: Partial<AuthService>;
  let impStub: ReturnType<typeof makeImpStub>;

  function setup(impersonationActive: boolean): void {
    authStub = makeAuthStub(REAL_TOKEN);
    impStub = makeImpStub(impersonationActive);

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authTokenInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: AuthService, useValue: authStub },
        { provide: ImpersonationService, useValue: impStub },
        { provide: Router, useValue: jasmine.createSpyObj<Router>('Router', ['navigate']) }
      ]
    });

    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
  }

  afterEach(() => controller.verify());

  // ---------------------------------------------------------------------------
  // Baseline — non-impersonation path unchanged
  // ---------------------------------------------------------------------------

  it('attaches the real session token when impersonation is inactive', () => {
    setup(false);
    http.get('/api/resource').subscribe();
    const req = controller.expectOne('/api/resource');
    expect(req.request.headers.get('Authorization')).toBe(`Bearer ${REAL_TOKEN}`);
    req.flush({});
  });

  it('attaches the tenant id from session when impersonation is inactive', () => {
    setup(false);
    http.get('/api/resource').subscribe();
    const req = controller.expectOne('/api/resource');
    expect(req.request.headers.get('X-Tenant-Id')).toBe('tenant-real');
    req.flush({});
  });

  // ---------------------------------------------------------------------------
  // Public requests — anonymous endpoints never receive credentials
  // ---------------------------------------------------------------------------

  it('sends no Authorization or X-Tenant-Id on a public request even with a session', () => {
    setup(false);
    http.get('/api/public/tournaments', { context: publicRequestContext() }).subscribe();
    const req = controller.expectOne('/api/public/tournaments');
    expect(req.request.headers.has('Authorization')).toBeFalse();
    expect(req.request.headers.has('X-Tenant-Id')).toBeFalse();
    req.flush({});
  });

  it('sends no impersonation credentials on a public request', () => {
    setup(true);
    http.get('/api/public/tournaments', { context: publicRequestContext() }).subscribe();
    const req = controller.expectOne('/api/public/tournaments');
    expect(req.request.headers.has('Authorization')).toBeFalse();
    expect(req.request.headers.has('X-Tenant-Id')).toBeFalse();
    req.flush({});
  });

  // ---------------------------------------------------------------------------
  // Impersonation active — token swap
  // ---------------------------------------------------------------------------

  it('attaches the impersonation token when active() is true', () => {
    setup(true);
    http.get('/api/resource').subscribe();
    const req = controller.expectOne('/api/resource');
    expect(req.request.headers.get('Authorization')).toBe(`Bearer ${IMP_TOKEN}`);
    req.flush({});
  });

  it('attaches the target tenant id when impersonation is active', () => {
    setup(true);
    http.get('/api/resource').subscribe();
    const req = controller.expectOne('/api/resource');
    // target.tenantId is 'tenant-abc' from buildImpersonationTarget()
    expect(req.request.headers.get('X-Tenant-Id')).toBe('tenant-abc');
    req.flush({});
  });

  it('does not expose the real-user tenant when impersonating', () => {
    setup(true);
    http.get('/api/resource').subscribe();
    const req = controller.expectOne('/api/resource');
    expect(req.request.headers.get('X-Tenant-Id')).not.toBe('tenant-real');
    req.flush({});
  });

  // ---------------------------------------------------------------------------
  // forceStop on 401 under impersonation
  // ---------------------------------------------------------------------------

  it('calls ImpersonationService.forceStop() on 401 when impersonation is active', () => {
    setup(true);
    http.get('/api/resource').subscribe({ error: () => {} });
    const req = controller.expectOne('/api/resource');
    req.flush({ code: 'common.unauthorized' }, { status: 401, statusText: 'Unauthorized' });
    expect(impStub.forceStop).toHaveBeenCalledTimes(1);
  });

  it('does NOT renew the real session on 401 while impersonating', () => {
    setup(true);
    http.get('/api/resource').subscribe({ error: () => {} });
    controller.expectOne('/api/resource').flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(authStub.refreshSession).not.toHaveBeenCalled();
    expect(authStub.logout).not.toHaveBeenCalled();
  });

  it('does NOT call forceStop() on 401 when no impersonation is active', () => {
    setup(false);
    http.get('/api/resource').subscribe({ error: () => {} });
    const req = controller.expectOne('/api/resource');
    req.flush({ code: 'common.unauthorized' }, { status: 401, statusText: 'Unauthorized' });
    expect(impStub.forceStop).not.toHaveBeenCalled();
  });

  it('does NOT call forceStop() on non-401 errors under impersonation', () => {
    setup(true);
    http.get('/api/resource').subscribe({ error: () => {} });
    const req = controller.expectOne('/api/resource');
    req.flush({ code: 'common.forbidden' }, { status: 403, statusText: 'Forbidden' });
    expect(impStub.forceStop).not.toHaveBeenCalled();
  });

  it('does NOT call forceStop() on 401 from a public request under impersonation', () => {
    setup(true);
    http.get('/api/public/tournaments', { context: publicRequestContext() }).subscribe({ error: () => {} });
    const req = controller.expectOne('/api/public/tournaments');
    req.flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(impStub.forceStop).not.toHaveBeenCalled();
  });
});

// -----------------------------------------------------------------------------
// Session renewal — real AuthService, so the shared refresh request is observable
// -----------------------------------------------------------------------------

const SESSION_KEY = 'zh_auth_session';
const OLD_ACCESS = 'old-access';
const OLD_REFRESH = 'old-refresh';
const UNAUTHORIZED = { status: 401, statusText: 'Unauthorized' };

function seedSession(refreshToken: string | null = OLD_REFRESH): void {
  localStorage.setItem(SESSION_KEY, JSON.stringify({
    user: {
      id: 'user-1',
      email: 'admin@zonarhub.dev',
      fullName: 'Admin',
      role: 'admin',
      roleId: 'role002',
      isActive: true,
      tenantId: 'tenant-1',
      createdAt: '2026-01-01T00:00:00Z'
    },
    token: OLD_ACCESS,
    refreshToken: refreshToken ?? undefined,
    expiresAt: new Date(Date.now() - 60_000).toISOString(),
    organizationId: 'org-selected',
    organizationName: 'Selected Org'
  }));
}

function refreshResponse() {
  return {
    accessToken: 'new-access',
    refreshToken: 'new-refresh',
    tokenType: 'Bearer',
    expiresAtUtc: new Date(Date.now() + 30 * 60_000).toISOString(),
    user: {
      id: 'user-1',
      email: 'admin@zonarhub.dev',
      fullName: 'Admin',
      roleId: 'role002',
      role: 'admin',
      isActive: true,
      createdAt: '2026-01-01T00:00:00Z',
      tenantId: 'tenant-1',
      organizationId: 'org-primary'
    },
    tenant: null
  };
}

describe('authTokenInterceptor (session renewal)', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let auth: AuthService;
  let router: jasmine.SpyObj<Router>;

  function setup(): void {
    TestBed.resetTestingModule();
    router = jasmine.createSpyObj<Router>('Router', ['navigate']);
    router.navigate.and.resolveTo(true);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authTokenInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ImpersonationService, useValue: makeImpStub(false) },
        { provide: Router, useValue: router }
      ]
    });

    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  }

  beforeEach(() => {
    localStorage.clear();
    seedSession();
  });

  afterEach(() => {
    controller.verify();
    localStorage.clear();
  });

  it('renews the session once on 401 and retries the original request with the new token', fakeAsync(() => {
    setup();
    let body: unknown;
    http.get('/api/admin/sports').subscribe(value => (body = value));

    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);

    const refresh = controller.expectOne('/api/auth/refresh');
    expect(refresh.request.method).toBe('POST');
    expect(refresh.request.body).toEqual({ refreshToken: OLD_REFRESH });
    expect(refresh.request.headers.has('Authorization')).toBeFalse();
    refresh.flush(refreshResponse());
    flushMicrotasks();

    const retry = controller.expectOne('/api/admin/sports');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new-access');
    expect(retry.request.headers.get('X-Tenant-Id')).toBe('tenant-1');
    retry.flush([{ id: 'padel' }]);

    expect(body).toEqual([{ id: 'padel' }]);
    expect(auth.session()?.token).toBe('new-access');
    expect(auth.session()?.refreshToken).toBe('new-refresh');
    expect(JSON.parse(localStorage.getItem(SESSION_KEY)!).refreshToken).toBe('new-refresh');
    expect(router.navigate).not.toHaveBeenCalled();
  }));

  it('does not refresh again when the retried request returns 401', fakeAsync(() => {
    setup();
    let error: HttpErrorResponse | undefined;
    http.get('/api/admin/sports').subscribe({ error: e => (error = e) });
    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);
    controller.expectOne('/api/auth/refresh').flush(refreshResponse());
    flushMicrotasks();

    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);
    flushMicrotasks();

    controller.expectNone('/api/auth/refresh');
    controller.expectNone('/api/admin/sports');
    expect(error?.status).toBe(401);
  }));

  it('keeps the selected organization when the session is renewed', fakeAsync(() => {
    setup();
    http.get('/api/admin/sports').subscribe();
    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);
    controller.expectOne('/api/auth/refresh').flush(refreshResponse());
    flushMicrotasks();
    controller.expectOne('/api/admin/sports').flush([]);

    expect(auth.session()?.organizationId).toBe('org-selected');
    expect(auth.session()?.organizationName).toBe('Selected Org');
  }));

  it('shares one refresh between concurrent 401 responses and retries each request', fakeAsync(() => {
    setup();
    const results: unknown[] = [];
    http.get('/api/admin/sports').subscribe(value => results.push(value));
    http.get('/api/admin/tournaments').subscribe(value => results.push(value));

    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);
    controller.expectOne('/api/admin/tournaments').flush({}, UNAUTHORIZED);

    controller.expectOne('/api/auth/refresh').flush(refreshResponse());
    flushMicrotasks();

    const sports = controller.expectOne('/api/admin/sports');
    const tournaments = controller.expectOne('/api/admin/tournaments');
    expect(sports.request.headers.get('Authorization')).toBe('Bearer new-access');
    expect(tournaments.request.headers.get('Authorization')).toBe('Bearer new-access');
    sports.flush('sports');
    tournaments.flush('tournaments');

    expect(results).toEqual(['sports', 'tournaments']);
  }));

  it('retries without refreshing again when the session was renewed after the request was sent', fakeAsync(() => {
    setup();
    http.get('/api/admin/sports').subscribe();
    http.get('/api/admin/tournaments').subscribe();
    const tournamentsWithOldToken = controller.expectOne('/api/admin/tournaments');

    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);
    controller.expectOne('/api/auth/refresh').flush(refreshResponse());
    flushMicrotasks();
    controller.expectOne('/api/admin/sports').flush([]);

    tournamentsWithOldToken.flush({}, UNAUTHORIZED);
    flushMicrotasks();

    controller.expectNone('/api/auth/refresh');
    const retry = controller.expectOne('/api/admin/tournaments');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new-access');
    retry.flush([]);
  }));

  it('logs out and navigates to /login when the refresh is rejected', fakeAsync(() => {
    setup();
    let status = 0;
    http.get('/api/admin/sports').subscribe({ error: (err: { status: number }) => (status = err.status) });

    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);
    controller.expectOne('/api/auth/refresh').flush({ code: 'user.invalid_refresh_token' }, UNAUTHORIZED);
    flushMicrotasks();

    expect(status).toBe(401);
    expect(auth.session()).toBeNull();
    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
    expect(router.navigate).toHaveBeenCalledOnceWith(['/login']);
  }));

  it('navigates to /login only once when concurrent requests fail to renew', fakeAsync(() => {
    setup();
    let failures = 0;
    http.get('/api/admin/sports').subscribe({ error: () => failures++ });
    http.get('/api/admin/tournaments').subscribe({ error: () => failures++ });

    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);
    controller.expectOne('/api/admin/tournaments').flush({}, UNAUTHORIZED);
    controller.expectOne('/api/auth/refresh').flush({}, UNAUTHORIZED);
    flushMicrotasks();

    expect(failures).toBe(2);
    expect(router.navigate).toHaveBeenCalledOnceWith(['/login']);
  }));

  it('logs out without calling the API when the stored session has no refresh token', fakeAsync(() => {
    localStorage.clear();
    seedSession(null);
    setup();
    http.get('/api/admin/sports').subscribe({ error: () => {} });

    controller.expectOne('/api/admin/sports').flush({}, UNAUTHORIZED);
    flushMicrotasks();

    controller.expectNone('/api/auth/refresh');
    expect(auth.session()).toBeNull();
    expect(router.navigate).toHaveBeenCalledOnceWith(['/login']);
  }));

  for (const url of [
    '/api/auth/login',
    '/api/auth/register',
    '/api/auth/refresh',
    '/api/auth/forgot-password',
    '/api/auth/reset-password'
  ]) {
    it(`does not renew or retry a 401 from ${url}`, fakeAsync(() => {
      setup();
      let status = 0;
      http.post(url, {}).subscribe({ error: (err: { status: number }) => (status = err.status) });

      controller.expectOne(url).flush({}, UNAUTHORIZED);
      flushMicrotasks();

      controller.expectNone('/api/auth/refresh');
      expect(status).toBe(401);
      expect(auth.session()?.token).toBe(OLD_ACCESS);
      expect(router.navigate).not.toHaveBeenCalled();
    }));
  }

  it('does not renew on errors other than 401', fakeAsync(() => {
    setup();
    let status = 0;
    http.get('/api/admin/sports').subscribe({ error: (err: { status: number }) => (status = err.status) });

    controller.expectOne('/api/admin/sports').flush({}, { status: 403, statusText: 'Forbidden' });
    flushMicrotasks();

    controller.expectNone('/api/auth/refresh');
    expect(status).toBe(403);
    expect(auth.session()?.token).toBe(OLD_ACCESS);
  }));

  it('does not renew a 401 from a public request', fakeAsync(() => {
    setup();
    http.get('/api/public/tournaments', { context: publicRequestContext() }).subscribe({ error: () => {} });

    controller.expectOne('/api/public/tournaments').flush({}, UNAUTHORIZED);
    flushMicrotasks();

    controller.expectNone('/api/auth/refresh');
    expect(router.navigate).not.toHaveBeenCalled();
  }));
});
