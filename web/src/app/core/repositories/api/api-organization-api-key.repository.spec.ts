import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { ApiOrganizationApiKeyRepository } from './api-organization-api-key.repository';

const ENDPOINT = '/api/admin/organizations/org%2F1/api-keys';

const listed = {
  id: 'key-1', name: 'Bot de WhatsApp', prefix: 'ab12cd', scopes: ['tournaments:read', 'results:write'],
  createdAtUtc: '2026-12-20T10:00:00Z', lastUsedAtUtc: '2026-12-22T18:30:00Z', revokedAtUtc: null, createdBy: 'Ana Paz'
};

describe('ApiOrganizationApiKeyRepository (contract L3)', () => {
  let repository: ApiOrganizationApiKeyRepository;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }]
    });
    repository = TestBed.inject(ApiOrganizationApiKeyRepository);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('lists the keys of the organization from `items`, never keeping a secret', async () => {
    const result = repository.list('org/1');
    const request = http.expectOne(ENDPOINT);
    expect(request.request.method).toBe('GET');
    request.flush({
      items: [
        listed,
        { ...listed, id: 'key-2', prefix: 'zz99', scopes: null, lastUsedAtUtc: undefined, revokedAtUtc: '2026-12-23T08:00:00Z', createdBy: { fullName: 'Luis Vega' }, key: 'zhk_zz99_leaked' }
      ]
    });

    const keys = await result;
    expect(keys[0]).toEqual(listed);
    expect(keys[1]).toEqual({
      id: 'key-2', name: 'Bot de WhatsApp', prefix: 'zz99', scopes: [], createdAtUtc: '2026-12-20T10:00:00Z',
      lastUsedAtUtc: null, revokedAtUtc: '2026-12-23T08:00:00Z', createdBy: 'Luis Vega'
    });
    expect('key' in keys[1]).toBeFalse();
  });

  it('reads an empty answer as no keys', async () => {
    const result = repository.list('org/1');
    http.expectOne(ENDPOINT).flush(null);

    expect(await result).toEqual([]);
  });

  it('creates a key with the trimmed name and the scopes, and returns the full key once', async () => {
    const result = repository.create('org/1', { name: '  Bot de WhatsApp ', scopes: ['results:write'] });
    const request = http.expectOne(ENDPOINT);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ name: 'Bot de WhatsApp', scopes: ['results:write'] });
    request.flush({ ...listed, scopes: ['results:write'], lastUsedAtUtc: null, createdBy: undefined, key: 'zhk_ab12cd_secret' }, { status: 201, statusText: 'Created' });

    expect(await result).toEqual({
      ...listed, scopes: ['results:write'], lastUsedAtUtc: null, createdBy: null, key: 'zhk_ab12cd_secret'
    });
  });

  it('rejects a create answer without the key', async () => {
    const result = repository.create('org/1', { name: 'Bot', scopes: ['results:write'] });
    http.expectOne(ENDPOINT).flush(listed, { status: 201, statusText: 'Created' });

    await expectAsync(result).toBeRejectedWithError('adminIntegrations.errors.unexpected');
  });

  it('revokes with POST {id}/revoke and an empty body', async () => {
    const result = repository.revoke('org/1', 'key 1');
    const request = http.expectOne(`${ENDPOINT}/key%201/revoke`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({});
    request.flush(null, { status: 204, statusText: 'No Content' });

    await expectAsync(result).toBeResolved();
  });

  it('maps failures to translation keys', async () => {
    const cases: Array<[number, { code: string } | null, string]> = [
      [403, null, 'common.forbidden'],
      [404, null, 'common.notFound'],
      [400, { code: 'apiKeys.invalid_scope' }, 'common.validationFailed'],
      [0, null, 'common.networkUnavailable'],
      [500, { code: 'apiKeys.something' }, 'adminIntegrations.errors.unexpected'],
      [500, null, 'adminIntegrations.errors.unexpected']
    ];
    for (const [status, body, key] of cases) {
      const result = repository.list('org/1');
      http.expectOne(ENDPOINT).flush(body, { status, statusText: 'Error' });
      await expectAsync(result).withContext(`${status}`).toBeRejectedWithError(key);
    }
  });
});
