import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ApiKeyCreateDialogComponent } from './api-key-create-dialog.component';
import { NotificationService } from '../../../../../core/services/notification.service';
import { CreateOrganizationApiKeyRequest, CreatedOrganizationApiKey } from '../../../../../core/models';

const created: CreatedOrganizationApiKey = {
  id: 'key-1', name: 'Bot de WhatsApp', prefix: 'ab12', scopes: ['results:write'], createdAtUtc: '2026-12-23T10:00:00Z',
  lastUsedAtUtc: null, revokedAtUtc: null, createdBy: null, key: 'zhk_ab12_secret'
};

describe('ApiKeyCreateDialogComponent', () => {
  let fixture: ComponentFixture<ApiKeyCreateDialogComponent>;
  let element: HTMLElement;
  let notifications: jasmine.SpyObj<NotificationService>;
  let submitted: CreateOrganizationApiKeyRequest[];
  let closed: number;

  beforeEach(async () => {
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error']);
    await TestBed.configureTestingModule({
      imports: [ApiKeyCreateDialogComponent],
      providers: [{ provide: NotificationService, useValue: notifications }]
    }).compileComponents();
    fixture = TestBed.createComponent(ApiKeyCreateDialogComponent);
    element = fixture.nativeElement;
    submitted = [];
    closed = 0;
    fixture.componentInstance.submitted.subscribe(request => submitted.push(request));
    fixture.componentInstance.closed.subscribe(() => closed++);
    fixture.detectChanges();
  });

  const submitButton = () => element.querySelector('[data-action="submit-create"] button') as HTMLButtonElement;
  const scopeInputs = () => Array.from(element.querySelectorAll<HTMLInputElement>('[data-field="scopes"] input'));

  function typeName(value: string): void {
    const input = element.querySelector('[data-field="name"]') as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    fixture.detectChanges();
  }

  it('starts with both scopes as option cards and the create action disabled until a name is typed', () => {
    expect(scopeInputs().map(input => input.checked)).toEqual([true, true]);
    expect(submitButton().disabled).toBeTrue();

    typeName('   ');
    expect(submitButton().disabled).toBeTrue();
    expect(element.querySelector('[data-error="name"]')).not.toBeNull();

    typeName('Bot de WhatsApp');
    expect(submitButton().disabled).toBeFalse();
  });

  it('needs at least one scope', () => {
    typeName('Bot');
    scopeInputs().forEach(input => input.click());
    fixture.detectChanges();

    expect(submitButton().disabled).toBeTrue();
    expect(element.querySelector('[data-error="scopes"]')).not.toBeNull();
  });

  it('emits the trimmed name and the chosen scopes', () => {
    typeName('  Bot de WhatsApp  ');
    scopeInputs()[0].click();
    fixture.detectChanges();

    submitButton().click();

    expect(submitted).toEqual([{ name: 'Bot de WhatsApp', scopes: ['results:write'] }]);
  });

  it('locks the form while saving and shows the API error', () => {
    typeName('Bot');
    fixture.componentRef.setInput('saving', true);
    fixture.componentRef.setInput('errorKey', 'common.forbidden');
    fixture.detectChanges();

    expect(submitButton().disabled).toBeTrue();
    expect(element.querySelector('[data-state="create-error"]')?.textContent).toContain('No tenés permisos suficientes.');
    (element.querySelector('.api-key-dialog__overlay') as HTMLElement).click();
    expect(closed).toBe(0);
  });

  it('cancels from the button or by clicking outside while the form shows', () => {
    (element.querySelector('[data-action="cancel-create"] button') as HTMLButtonElement).click();
    (element.querySelector('.api-key-dialog__overlay') as HTMLElement).click();

    expect(closed).toBe(2);
  });

  describe('one-time key display', () => {
    beforeEach(() => {
      fixture.componentRef.setInput('created', created);
      fixture.detectChanges();
    });

    it('shows the full key with the warning, instead of the form', () => {
      expect((element.querySelector('[data-field="secret"]') as HTMLInputElement).value).toBe('zhk_ab12_secret');
      expect(element.querySelector('[data-hint="secret-once"]')?.getAttribute('role')).toBe('alert');
      expect(element.querySelector('form')).toBeNull();
    });

    it('copies the key to the clipboard and confirms it', async () => {
      const clipboard = spyOn(navigator.clipboard, 'writeText').and.resolveTo();

      (element.querySelector('[data-action="copy-secret"] button') as HTMLButtonElement).click();
      await fixture.whenStable();
      fixture.detectChanges();

      expect(clipboard).toHaveBeenCalledWith('zhk_ab12_secret');
      expect(notifications.success).toHaveBeenCalledWith('adminIntegrations.secret.copied');
      expect(element.querySelector('[data-action="copy-secret"]')?.textContent).toContain('Copiada');
    });

    it('reports a failed copy', async () => {
      spyOn(navigator.clipboard, 'writeText').and.rejectWith(new Error('denied'));

      (element.querySelector('[data-action="copy-secret"] button') as HTMLButtonElement).click();
      await fixture.whenStable();

      expect(notifications.error).toHaveBeenCalledWith('adminIntegrations.secret.copyError');
    });

    it('closes only through the explicit button, never by a stray click or Escape', () => {
      (element.querySelector('.api-key-dialog__overlay') as HTMLElement).click();
      element.querySelector('[role="dialog"]')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      expect(closed).toBe(0);

      (element.querySelector('[data-action="secret-done"] button') as HTMLButtonElement).click();
      expect(closed).toBe(1);
    });
  });
});
