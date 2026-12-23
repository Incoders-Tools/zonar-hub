# Auth sessions API

How a client signs in and keeps its session alive.
Code: `ZonarHub.ApiService/Endpoints/Auth/MapAuthEndpoints.cs`, `ZonarHub.Application/Features/Auth/` (`Login/`, `Register/`, `RefreshToken/`, `AuthSessionResponseBuilder.cs`), `ZonarHub.Infrastructure/Auth/JwtTokenService.cs`.

## Endpoints

| Route | Result |
| --- | --- |
| `POST /api/auth/login` | `200` with `AuthResponse`, or `400` problem (`user.invalid_credentials`, `user.inactive`, `user.email_not_verified`) |
| `POST /api/auth/register` | `201` with `AuthResponse` |
| `POST /api/auth/refresh` | `200` with `AuthResponse`, or `401` problem (`user.invalid_refresh_token`, `user.inactive`) |

- All three are anonymous and share the `anonymous-auth` rate limit (`429` when exceeded).
- The access token is a JWT that lives `Authentication:Jwt:AccessTokenMinutes` (30 by default). `expiresAtUtc` in the response is its expiry.
- The refresh token is an opaque random value stored on the user row. It lives 7 days from the moment it is issued.

## Refresh

Request body:

```json
{ "refreshToken": "<refreshToken from the latest login, register or refresh response>" }
```

- A valid token returns a new access token and a **new refresh token**. The presented refresh token is rotated: it stops working immediately, so a client must store the new one.
- Unknown, revoked or expired tokens (including a token already rotated by a previous refresh) return `401` with `code: user.invalid_refresh_token` (message key `users.errors.invalid_refresh_token`).
- An inactive user returns `401` with `code: user.inactive`; the stored token is left unchanged.
- The response has the same `AuthResponse` shape as login: user, tenant and the organization ids the user manages.
- Each user holds one refresh token, so a new login on another device replaces it, and a client that refreshes after that receives `401`.
- Impersonation tokens (`POST /api/admin/impersonation/start`) are not renewed here; they keep their absolute lifetime.

## AuthResponse

```json
{
  "accessToken": "<jwt>",
  "refreshToken": "<opaque>",
  "tokenType": "Bearer",
  "expiresAtUtc": "2026-12-22T22:38:00Z",
  "user": { "id": "…", "email": "…", "role": "admin", "organizationId": "… | null", "tenantIds": ["…"] },
  "tenant": { "id": "…", "name": "…", "key": "…", "planType": "starter" }
}
```
