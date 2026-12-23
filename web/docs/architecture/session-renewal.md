# Session renewal

The API access token lives 30 minutes. The web renews it with the refresh token instead of letting every call fail with `401` while the UI still looks signed in.
API contract: [`api/docs/api/auth-sessions.md`](../../../api/docs/api/auth-sessions.md).
Code: `src/app/core/auth/auth.service.ts` (`refreshSession`), `src/app/core/auth/auth-token.interceptor.ts`.

## Stored session

- Login, register and refresh store the session in `localStorage` (`zh_auth_session`) with `token`, `expiresAt` and `refreshToken`.
- A renewal replaces the token, refresh token, user and tenant, but keeps the organization the user selected.
- A session stored before this change has no refresh token; its first `401` logs the user out.

## On a 401

`authTokenInterceptor` handles a `401` for an authenticated request this way:

1. While impersonating, it stops the impersonation (`ImpersonationService.forceStop()`) and does not renew. The real session is untouched.
2. A `401` from an anonymous auth endpoint (`/auth/login`, `/auth/register`, `/auth/refresh`, verification, password reset, email and phone checks) is returned as is. Authenticated routes under `/auth/`, such as `/auth/me/effective-permissions`, do renew.
3. If another request already renewed the session after this one was sent, the request is retried with the current token.
4. Otherwise it calls `AuthService.refreshSession()` and retries the request once with the new token. Concurrent `401` responses share one refresh request.
5. If renewal fails, it logs out and navigates to `/login` once, and the original `401` reaches the caller.

Public requests (`publicRequestContext()`) never carry credentials, so they are never renewed. The refresh request itself is sent as a public request.

## Several tabs

Tabs share one stored session, and the API rotates the refresh token on each use. When a tab's refresh is rejected because another tab rotated the token first, the tab adopts the renewed session from storage instead of logging out.
