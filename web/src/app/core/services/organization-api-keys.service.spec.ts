import { TestBed } from '@angular/core/testing';
import { OrganizationApiKeysService } from './organization-api-keys.service';
import { ApiOrganizationApiKeyRepository } from '../repositories/api/api-organization-api-key.repository';
import { CreatedOrganizationApiKey, OrganizationApiKey } from '../models';

const stored: OrganizationApiKey = {
  id: 'key-1', name: 'Bot', prefix: 'ab12', scopes: ['tournaments:read'], createdAtUtc: '2026-12-20T10:00:00Z',
  lastUsedAtUtc: null, revokedAtUtc: null, createdBy: null
};
const created: CreatedOrganizationApiKey = { ...stored, id: 'key-2', prefix: 'cd34', key: 'zhk_cd34_secret' };

describe('OrganizationApiKeysService', () => {
  let service: OrganizationApiKeysService;
  let repository: jasmine.SpyObj<ApiOrganizationApiKeyRepository>;

  beforeEach(() => {
    repository = jasmine.createSpyObj<ApiOrganizationApiKeyRepository>('ApiOrganizationApiKeyRepository', ['list', 'create', 'revoke']);
    TestBed.configureTestingModule({
      providers: [OrganizationApiKeysService, { provide: ApiOrganizationApiKeyRepository, useValue: repository }]
    });
    service = TestBed.inject(OrganizationApiKeysService);
  });

  it('loads the keys and exposes the loading and error states', async () => {
    repository.list.and.resolveTo([stored]);
    const loading = service.load('org-1');
    expect(service.loading()).toBeTrue();
    await loading;
    expect(service.keys()).toEqual([stored]);
    expect(service.loading()).toBeFalse();

    repository.list.and.rejectWith(new Error('common.forbidden'));
    await service.load('org-1');
    expect(service.keys()).toEqual([]);
    expect(service.error()).toBe('common.forbidden');
  });

  it('drops the answer of an organization that is no longer shown', async () => {
    let resolveFirst!: (keys: OrganizationApiKey[]) => void;
    repository.list.and.returnValues(new Promise(resolve => (resolveFirst = resolve)), Promise.resolve([]));

    const first = service.load('org-1');
    await service.load('org-2');
    resolveFirst([stored]);
    await first;

    expect(service.keys()).toEqual([]);
  });

  it('returns the created key with its secret but lists it without the secret', async () => {
    repository.list.and.resolveTo([stored]);
    repository.create.and.resolveTo(created);
    await service.load('org-1');

    const result = await service.create('org-1', { name: 'Bot', scopes: ['tournaments:read'] });

    expect(result.key).toBe('zhk_cd34_secret');
    expect(service.keys().map(key => key.id)).toEqual(['key-2', 'key-1']);
    expect(service.keys().some(key => 'key' in key)).toBeFalse();
    expect(JSON.stringify(service.keys())).not.toContain('zhk_cd34_secret');
    expect(service.creating()).toBeFalse();
  });

  it('marks a revoked key and leaves the list unchanged when revoking fails', async () => {
    repository.list.and.resolveTo([stored]);
    await service.load('org-1');

    repository.revoke.and.rejectWith(new Error('common.notFound'));
    await expectAsync(service.revoke('org-1', 'key-1')).toBeRejectedWithError('common.notFound');
    expect(service.keys()[0].revokedAtUtc).toBeNull();
    expect(service.revokingId()).toBeNull();

    repository.revoke.and.resolveTo();
    await service.revoke('org-1', 'key-1');
    expect(repository.revoke).toHaveBeenCalledWith('org-1', 'key-1');
    expect(service.keys()[0].revokedAtUtc).not.toBeNull();
  });
});
