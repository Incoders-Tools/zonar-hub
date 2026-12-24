# AdminIntegrationsPageComponent

## Purpose

Integrations page (S2) at `/admin/system/integrations`: the API keys of the active organization. A key lets an external system (a WhatsApp bot, an audio transcriber) read the organization's tournaments and record match results through the integration API v1 (`/api/integrations/v1`, header `X-Api-Key`), so results reach the draw, the database and the public page without the admin panel. The technical reference lives in `api/docs/api/integrations.md`; the page only names that path.

## Access

- Route guarded by `adminGuard` (roles `admin` and `system_admin`); the menu item under SISTEMA uses `adminOnly` in `AdminLayoutComponent` (not a tool permission, so the API's permission catalog needs no new key).
- The organization is the active one (`ActiveOrganizationService.activeOrganizationId`), else the user's own `organizationId`; the page reloads when it changes. The API enforces AdminOrAbove and the organization access again.

## API contract (L3, mocked in tests)

| Call | Endpoint |
| --- | --- |
| List | `GET /api/admin/organizations/{organizationId}/api-keys` → `{ items: [ { id, name, prefix, scopes, createdAtUtc, lastUsedAtUtc, revokedAtUtc, createdBy } ] }` |
| Create | `POST …/api-keys` `{ name, scopes }` → 201 with the same fields plus `key` (the only time it is returned) |
| Revoke | `POST …/api-keys/{id}/revoke` → 204, idempotent |

Scopes: `tournaments:read`, `results:write`. `createdBy` is read as a name, or as a user object (`fullName`, `name`, `email`).

## Dependencies

- `OrganizationApiKeysService` (provided by the page, `core/services/`): keys, loading, error, creating and revoking state; drops answers of an organization no longer shown; stores created keys without the secret (`withoutApiKeySecret`).
- `ApiOrganizationApiKeyRepository` (`core/repositories/api/`): HTTP and error mapping (`organizationApiKeyErrorKey`: `common.*` keys, otherwise `adminIntegrations.errors.unexpected`).
- `ApiKeyCreateDialogComponent` (`./api-key-create-dialog/`): create form and one-time key display.
- Shared: `ZhCollectionViewComponent` + `ZH_LIST_CARD` (list, table ↔ cards), `ConfirmDialogComponent` (revoke), `AsyncButtonComponent`, `HelpButtonComponent`, `EmptyStateComponent`, `FormatDatePipe`.

## Behaviour

- List: name, prefix, scopes (translated labels), created, last used ("Nunca" in cards), status pill (Activa / Revocada), revoked date and creator in cards. Revoked keys have no action; active keys offer "Revocar".
- Create: "Nueva clave" opens the dialog; on success the dialog switches to the full key with a warning and a copy button, and the list gains the key with its prefix only. Closing the dialog ("Ya la guardé") drops the secret for good. A failed create keeps the form open with the translated error.
- Revoke: confirm dialog (danger) → API → the key turns "Revocada"; cancel calls nothing; a failure shows an error toast and leaves the key active.

## States

Loading, error with retry (collection view), empty ("Todavía no hay claves de API"), list; no organization (empty state, no create action); creating; revoking.

## Business help

Intro panel: what the integration API is for, the `X-Api-Key` header, the docs path and the organization the keys belong to. Hint under the list: the full key is shown once; a lost key is revoked and replaced. The help button covers the overview, how calls work (header, scopes, idempotency key, organization limit, rate limit, last use, audit origin), security and documentation.

## Accessibility notes

- Header actions are real buttons; card actions have translated `aria-label`s and tooltips (collection view).
- Dialog semantics are described in `api-key-create-dialog.component.md`.

## i18n notes

Keys under `adminIntegrations.*` and `admin.integrations` (menu) in es, en and pt. Scope labels use `adminIntegrations.scopes.<scope>.label`; an unknown scope from the API is shown as its raw value.

## Theming notes

Only `--zh-*` semantic tokens (surfaces, borders, text, `--zh-font-mono` for the code fragments).

## Reuse guidance

Keep HTTP in the repository and state in `OrganizationApiKeysService`; never put the secret into the list state, a log or storage.
