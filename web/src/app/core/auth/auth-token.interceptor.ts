import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { ImpersonationService } from '../impersonation/impersonation.service';
import { resolveActiveToken, resolveActiveTenantId } from '../impersonation/impersonation-token.interceptor';
import { PUBLIC_REQUEST } from '../http/public-request.context';
import { AuthService } from './auth.service';

/**
 * Anonymous auth endpoints: a 401 from them is a real answer (wrong password, rotated refresh
 * token), never an expired session, so it is not renewed or retried. Authenticated routes under
 * `/auth/` (such as `/auth/me/effective-permissions`) still renew.
 */
const ANONYMOUS_AUTH_PATHS = [
  '/auth/login',
  '/auth/register',
  '/auth/refresh',
  '/auth/send-verification-code',
  '/auth/check-code',
  '/auth/check-email',
  '/auth/check-phone',
  '/auth/forgot-password',
  '/auth/reset-password'
];

function isAnonymousAuthRequest(url: string): boolean {
  const path = url.split('?')[0];
  return ANONYMOUS_AUTH_PATHS.some(authPath => path.endsWith(authPath));
}

function withCredentials<T>(req: HttpRequest<T>, token: string, tenantId: string | null): HttpRequest<T> {
  const headers: Record<string, string> = {
    Authorization: `Bearer ${token}`
  };

  if (tenantId) {
    headers['X-Tenant-Id'] = tenantId;
  }

  return req.clone({ setHeaders: headers });
}

export const authTokenInterceptor: HttpInterceptorFn = (req, next) => {
  if (req.context.get(PUBLIC_REQUEST)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const imp = inject(ImpersonationService);
  const router = inject(Router);

  const session = auth.session();
  const realToken = session?.token;

  // Resolve which token and tenant to use (impersonation takes priority).
  const token = resolveActiveToken(imp, realToken);
  const tenantId = resolveActiveTenantId(imp, session?.user?.tenantId);

  if (!token || req.headers.has('Authorization')) {
    return next(req);
  }

  return next(withCredentials(req, token, tenantId)).pipe(
    catchError((err: unknown) => {
      if (!(err instanceof HttpErrorResponse) || err.status !== 401) {
        return throwError(() => err);
      }

      // On 401 while impersonating: force-stop the session.
      // The server has determined the impersonation token is invalid/revoked.
      if (imp.active()) {
        imp.forceStop();
        return throwError(() => err);
      }

      if (isAnonymousAuthRequest(req.url)) {
        return throwError(() => err);
      }

      // Another request already renewed the session after this one was sent: retry with the new token.
      const currentToken = auth.session()?.token;
      if (currentToken && currentToken !== token) {
        return next(withCredentials(req, currentToken, auth.session()?.user?.tenantId ?? null));
      }

      return from(auth.refreshSession()).pipe(
        switchMap(renewed => {
          const renewedSession = auth.session();
          if (renewed && renewedSession) {
            return next(withCredentials(req, renewedSession.token, renewedSession.user?.tenantId ?? null));
          }

          // Concurrent failures share one renewal; only the first one still sees the session.
          if (auth.session()) {
            auth.logout();
            void router.navigate(['/login']);
          }
          return throwError(() => err);
        })
      );
    })
  );
};
