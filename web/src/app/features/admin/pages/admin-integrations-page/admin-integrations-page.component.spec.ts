import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { By } from '@angular/platform-browser';
import { AdminIntegrationsPageComponent } from './admin-integrations-page.component';
import { ApiKeyCreateDialogComponent } from './api-key-create-dialog/api-key-create-dialog.component';
import { ApiOrganizationApiKeyRepository } from '../../../../core/repositories/api/api-organization-api-key.repository';
import { AuthService } from '../../../../core/auth/auth.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { CreatedOrganizationApiKey, OrganizationApiKey } from '../../../../core/models';

const active: OrganizationApiKey = {
  id: 'key-1', name: 'Bot de WhatsApp', prefix: 'ab12', scopes: ['tournaments:read', 'results:write'],
  createdAtUtc: '2026-12-20T10:00:00Z', lastUsedAtUtc: '2026-12-22T18:30:00Z', revokedAtUtc: null, createdBy: 'Ana Paz'
};
const revoked: OrganizationApiKey = { ...active, id: 'key-0', name: 'Prueba vieja', prefix: 'zz99', revokedAtUtc: '2026-12-21T09:00:00Z' };
const created: CreatedOrganizationApiKey = {
  ...active, id: 'key-2', name: 'Transcriptor', prefix: 'cd34', scopes: ['results:write'], lastUsedAtUtc: null, key: 'zhk_cd34_topsecret'
};

const settle = async (fixture: ComponentFixture<unknown>) => {
  for (let i = 0; i < 4; i++) {
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }
};

describe('AdminIntegrationsPageComponent (S2)', () => {
  let fixture: ComponentFixture<AdminIntegrationsPageComponent>;
  let element: HTMLElement;
  let repository: jasmine.SpyObj<ApiOrganizationApiKeyRepository>;
  let notifications: jasmine.SpyObj<NotificationService>;
  let activeOrganizationId: ReturnType<typeof signal<string | null>>;
  let currentUser: ReturnType<typeof signal<{ id: string; role: string; organizationId: string | null }>>;

  beforeEach(async () => {
    localStorage.setItem('zh.collection-view.mode.admin-integrations-keys', 'cards');
    repository = jasmine.createSpyObj<ApiOrganizationApiKeyRepository>('ApiOrganizationApiKeyRepository', ['list', 'create', 'revoke']);
    repository.list.and.resolveTo([active, revoked]);
    repository.create.and.resolveTo(created);
    repository.revoke.and.resolveTo();
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'warning', 'info']);
    activeOrganizationId = signal<string | null>('org-1');
    currentUser = signal({ id: 'user-1', role: 'admin', organizationId: 'org-own' as string | null });

    await TestBed.configureTestingModule({
      imports: [AdminIntegrationsPageComponent, NoopAnimationsModule],
      providers: [
        { provide: ApiOrganizationApiKeyRepository, useValue: repository },
        { provide: AuthService, useValue: { currentUser } },
        { provide: ActiveOrganizationService, useValue: { activeOrganizationId, activeOrganizationName: signal('Circuito Norte') } },
        { provide: NotificationService, useValue: notifications }
      ]
    }).compileComponents();
  });

  afterEach(() => localStorage.removeItem('zh.collection-view.mode.admin-integrations-keys'));

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(AdminIntegrationsPageComponent);
    element = fixture.nativeElement;
    fixture.detectChanges();
    await settle(fixture);
  }

  const cards = () => Array.from(element.querySelectorAll('zh-list-card'));
  const cardText = (index: number) => cards()[index]?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const revokeButtons = () => Array.from(element.querySelectorAll<HTMLButtonElement>('button[aria-label="Revocar"]'));
  const dialog = () => fixture.debugElement.query(By.directive(ApiKeyCreateDialogComponent));

  it('lists the keys of the active organization with prefix, scopes, dates and status', async () => {
    await render();

    expect(repository.list).toHaveBeenCalledWith('org-1');
    expect(cards().length).toBe(2);
    expect(cardText(0)).toContain('Bot de WhatsApp');
    expect(cardText(0)).toContain('ab12');
    expect(cardText(0)).toContain('Consultar torneos, Cargar resultados');
    expect(cardText(0)).toContain('Activa');
    expect(cardText(0)).toContain('Ana Paz');
    expect(cardText(1)).toContain('Revocada');
    expect(element.querySelector('[data-field="organization"]')?.textContent).toContain('Circuito Norte');
    expect(element.querySelector('[data-hint="docs"]')?.textContent).toContain('api/docs/api/integrations.md');
  });

  it('offers revoke on active keys only', async () => {
    await render();

    expect(revokeButtons().length).toBe(1);
  });

  it('creates a key, shows the full key once and never lists it', async () => {
    await render();

    (element.querySelector('[data-action="create-key"] button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(dialog()).not.toBeNull();

    (dialog().componentInstance as ApiKeyCreateDialogComponent).submitted.emit({ name: 'Transcriptor', scopes: ['results:write'] });
    await settle(fixture);

    expect(repository.create).toHaveBeenCalledWith('org-1', { name: 'Transcriptor', scopes: ['results:write'] });
    expect(notifications.success).toHaveBeenCalledWith('adminIntegrations.messages.created');
    expect((element.querySelector('[data-field="secret"]') as HTMLInputElement).value).toBe('zhk_cd34_topsecret');
    expect(cards().length).toBe(3);
    expect(cards().map(card => card.textContent ?? '').join(' ')).not.toContain('zhk_cd34_topsecret');

    (element.querySelector('[data-action="secret-done"] button') as HTMLButtonElement).click();
    await settle(fixture);

    expect(dialog()).toBeNull();
    expect(element.textContent).not.toContain('zhk_cd34_topsecret');
    expect(cardText(0)).toContain('Transcriptor');
    expect(cardText(0)).toContain('cd34');
  });

  it('keeps the form open with the API error when creating fails', async () => {
    repository.create.and.rejectWith(new Error('common.forbidden'));
    await render();
    (element.querySelector('[data-action="create-key"] button') as HTMLButtonElement).click();
    fixture.detectChanges();

    (dialog().componentInstance as ApiKeyCreateDialogComponent).submitted.emit({ name: 'Bot', scopes: ['results:write'] });
    await settle(fixture);

    expect((dialog().componentInstance as ApiKeyCreateDialogComponent).errorKey()).toBe('common.forbidden');
    expect(element.querySelector('[data-field="secret"]')).toBeNull();
    expect(cards().length).toBe(2);
  });

  it('revokes only after the confirmation', async () => {
    await render();

    revokeButtons()[0].click();
    fixture.detectChanges();
    expect(element.querySelector('app-confirm-dialog')).not.toBeNull();
    (element.querySelector('app-confirm-dialog .confirm-dialog__cancel button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(repository.revoke).not.toHaveBeenCalled();

    revokeButtons()[0].click();
    fixture.detectChanges();
    (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
    await settle(fixture);

    expect(repository.revoke).toHaveBeenCalledWith('org-1', 'key-1');
    expect(notifications.success).toHaveBeenCalledWith('adminIntegrations.messages.revoked');
    expect(element.querySelector('app-confirm-dialog')).toBeNull();
    expect(cardText(0)).toContain('Revocada');
    expect(revokeButtons().length).toBe(0);
  });

  it('reports a failed revoke and keeps the key active', async () => {
    repository.revoke.and.rejectWith(new Error('common.networkUnavailable'));
    await render();

    revokeButtons()[0].click();
    fixture.detectChanges();
    (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
    await settle(fixture);

    expect(notifications.error).toHaveBeenCalledWith('common.networkUnavailable');
    expect(cardText(0)).toContain('Activa');
  });

  it('reloads the keys when the active organization changes', async () => {
    await render();
    repository.list.and.resolveTo([]);

    activeOrganizationId.set('org-2');
    await settle(fixture);

    expect(repository.list).toHaveBeenCalledWith('org-2');
    expect(element.textContent).toContain('Todavía no hay claves de API');
  });

  it('shows the error state of a failed load', async () => {
    repository.list.and.rejectWith(new Error('common.forbidden'));
    await render();

    expect(element.querySelector('app-error-state')).not.toBeNull();
  });

  it('falls back to the user organization, and asks to choose one when there is none', async () => {
    activeOrganizationId.set(null);
    await render();
    expect(repository.list).toHaveBeenCalledWith('org-own');

    currentUser.set({ id: 'user-1', role: 'system_admin', organizationId: null });
    await settle(fixture);

    expect(element.querySelector('[data-state="no-organization"]')).not.toBeNull();
    expect(element.querySelector('[data-action="create-key"]')).toBeNull();
  });
});
