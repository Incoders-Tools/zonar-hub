import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL } from '../../config/api-base-url.token';
import {
  CreateOrganizationApiKeyRequest,
  CreatedOrganizationApiKey,
  OrganizationApiKey
} from '../../models/organization-api-key.model';
import { extractApiErrorCode } from './api-error.util';

/** Key as the API sends it; `createdBy` may be a name or a user object. */
interface OrganizationApiKeyDto {
  id: string;
  name: string;
  prefix: string;
  scopes?: string[] | null;
  createdAtUtc: string;
  lastUsedAtUtc?: string | null;
  revokedAtUtc?: string | null;
  createdBy?: string | { fullName?: string | null; name?: string | null; email?: string | null } | null;
  key?: string;
}

const UNEXPECTED_KEY = 'adminIntegrations.errors.unexpected';

/**
 * Translation key of an API keys failure: the shared `common.*` keys (network, 400, 401, 403, 404); any other problem
 * code is not translated by the web app, so it becomes the generic integrations error.
 */
export function organizationApiKeyErrorKey(error: unknown): string {
  const code = extractApiErrorCode(error, UNEXPECTED_KEY);
  if (code.startsWith('common.') || code === UNEXPECTED_KEY) return code;
  if (error instanceof HttpErrorResponse) {
    if (error.status === 400) return 'common.validationFailed';
    if (error.status === 403) return 'common.forbidden';
    if (error.status === 404) return 'common.notFound';
  }
  return UNEXPECTED_KEY;
}

function createdByName(value: OrganizationApiKeyDto['createdBy']): string | null {
  if (!value) return null;
  if (typeof value === 'string') return value.trim() || null;
  return value.fullName?.trim() || value.name?.trim() || value.email?.trim() || null;
}

function toApiKey(dto: OrganizationApiKeyDto): OrganizationApiKey {
  return {
    id: dto.id,
    name: dto.name,
    prefix: dto.prefix,
    scopes: [...(dto.scopes ?? [])],
    createdAtUtc: dto.createdAtUtc,
    lastUsedAtUtc: dto.lastUsedAtUtc ?? null,
    revokedAtUtc: dto.revokedAtUtc ?? null,
    createdBy: createdByName(dto.createdBy)
  };
}

/**
 * Admin API keys endpoints of one organization (contract L3): list, create (the only response with the full key) and
 * revoke (idempotent). Failures reject with an `Error` whose message is a translation key.
 */
@Injectable({ providedIn: 'root' })
export class ApiOrganizationApiKeyRepository {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private endpoint(organizationId: string): string {
    return `${this.apiBaseUrl}/admin/organizations/${encodeURIComponent(organizationId)}/api-keys`;
  }

  /** Keys of the organization, revoked ones included; never the secret, even if a response carried it. */
  async list(organizationId: string): Promise<OrganizationApiKey[]> {
    try {
      const response = await firstValueFrom(this.http.get<{ items?: OrganizationApiKeyDto[] | null } | null>(this.endpoint(organizationId)));
      return (response?.items ?? []).map(toApiKey);
    } catch (error) {
      throw new Error(organizationApiKeyErrorKey(error));
    }
  }

  async create(organizationId: string, request: CreateOrganizationApiKeyRequest): Promise<CreatedOrganizationApiKey> {
    let dto: OrganizationApiKeyDto;
    try {
      dto = await firstValueFrom(this.http.post<OrganizationApiKeyDto>(this.endpoint(organizationId), {
        name: request.name.trim(),
        scopes: [...request.scopes]
      }));
    } catch (error) {
      throw new Error(organizationApiKeyErrorKey(error));
    }
    if (!dto?.key) {
      throw new Error(UNEXPECTED_KEY);
    }
    return { ...toApiKey(dto), key: dto.key };
  }

  async revoke(organizationId: string, keyId: string): Promise<void> {
    try {
      await firstValueFrom(this.http.post<void>(`${this.endpoint(organizationId)}/${encodeURIComponent(keyId)}/revoke`, {}));
    } catch (error) {
      throw new Error(organizationApiKeyErrorKey(error));
    }
  }
}
