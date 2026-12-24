import { Injectable, inject, signal } from '@angular/core';
import {
  CreateOrganizationApiKeyRequest,
  CreatedOrganizationApiKey,
  OrganizationApiKey,
  withoutApiKeySecret
} from '../models/organization-api-key.model';
import { ApiOrganizationApiKeyRepository } from '../repositories/api/api-organization-api-key.repository';

/**
 * State of the integrations page (S2) for one organization: its API keys and the running create / revoke calls.
 * Provided by the page. The list never holds a secret: `create` returns the full key to the caller, which shows it once,
 * and stores the key without it.
 *
 * Write methods reject with an `Error` whose message is a translation key.
 */
@Injectable()
export class OrganizationApiKeysService {
  private readonly repository = inject(ApiOrganizationApiKeyRepository);

  private readonly keysState = signal<OrganizationApiKey[]>([]);
  private readonly loadingState = signal(false);
  private readonly errorState = signal<string | null>(null);
  private readonly creatingState = signal(false);
  private readonly revokingIdState = signal<string | null>(null);
  /** Organization of the last load: answers of a previous organization are dropped. */
  private organizationId: string | null = null;

  readonly keys = this.keysState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  /** Translation key of the last load failure, or null. */
  readonly error = this.errorState.asReadonly();
  readonly creating = this.creatingState.asReadonly();
  readonly revokingId = this.revokingIdState.asReadonly();

  async load(organizationId: string): Promise<void> {
    this.organizationId = organizationId;
    this.loadingState.set(true);
    this.errorState.set(null);
    try {
      const keys = await this.repository.list(organizationId);
      if (this.organizationId !== organizationId) return;
      this.keysState.set(keys);
    } catch (error) {
      if (this.organizationId !== organizationId) return;
      this.keysState.set([]);
      this.errorState.set(error instanceof Error ? error.message : 'common.unexpectedError');
    } finally {
      if (this.organizationId === organizationId) this.loadingState.set(false);
    }
  }

  /** Creates a key; the list gets it without the secret, the caller gets the full key to show once. */
  async create(organizationId: string, request: CreateOrganizationApiKeyRequest): Promise<CreatedOrganizationApiKey> {
    this.creatingState.set(true);
    try {
      const created = await this.repository.create(organizationId, request);
      const stored = withoutApiKeySecret(created);
      if (this.organizationId === organizationId) {
        this.keysState.update(keys => [stored, ...keys.filter(key => key.id !== stored.id)]);
      }
      return created;
    } finally {
      this.creatingState.set(false);
    }
  }

  /** Revokes a key (idempotent in the API) and marks it revoked in the list. */
  async revoke(organizationId: string, keyId: string): Promise<void> {
    this.revokingIdState.set(keyId);
    try {
      await this.repository.revoke(organizationId, keyId);
      const revokedAtUtc = new Date().toISOString();
      this.keysState.update(keys => keys.map(key =>
        key.id === keyId && !key.revokedAtUtc ? { ...key, revokedAtUtc } : key));
    } finally {
      this.revokingIdState.set(null);
    }
  }
}
