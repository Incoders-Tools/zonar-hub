/**
 * Organization API keys (S2, contract L3 "API keys and integration API v1"): keys an organization gives to an
 * integration (for example a WhatsApp bot) to call `/api/integrations/v1` with the `X-Api-Key` header.
 * The full key (`zhk_<prefix>_<secret>`) is returned once, by the create call; lists only carry its prefix.
 */

export type OrganizationApiKeyScope = 'tournaments:read' | 'results:write';

/** Scopes in display order. */
export const ORGANIZATION_API_KEY_SCOPES: readonly OrganizationApiKeyScope[] = ['tournaments:read', 'results:write'];

export interface OrganizationApiKey {
  id: string;
  name: string;
  /** Public part of the key, shown so an admin can tell keys apart. */
  prefix: string;
  scopes: string[];
  createdAtUtc: string;
  lastUsedAtUtc: string | null;
  revokedAtUtc: string | null;
  /** Who created the key, as the API names them; null when unknown. */
  createdBy: string | null;
}

/** Create response: the stored key plus the full secret, which is never returned again. */
export interface CreatedOrganizationApiKey extends OrganizationApiKey {
  key: string;
}

export interface CreateOrganizationApiKeyRequest {
  name: string;
  scopes: OrganizationApiKeyScope[];
}

export const ORGANIZATION_API_KEY_NAME_MAX_LENGTH = 100;

export function isOrganizationApiKeyRevoked(key: Pick<OrganizationApiKey, 'revokedAtUtc'>): boolean {
  return !!key.revokedAtUtc;
}

/** The stored part of a created key: everything but the secret, which must not outlive the one-time dialog. */
export function withoutApiKeySecret(created: CreatedOrganizationApiKey): OrganizationApiKey {
  return {
    id: created.id,
    name: created.name,
    prefix: created.prefix,
    scopes: [...created.scopes],
    createdAtUtc: created.createdAtUtc,
    lastUsedAtUtc: created.lastUsedAtUtc,
    revokedAtUtc: created.revokedAtUtc,
    createdBy: created.createdBy
  };
}
