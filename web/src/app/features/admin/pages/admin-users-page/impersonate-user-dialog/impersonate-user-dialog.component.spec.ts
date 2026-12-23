import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ImpersonateUserDialogComponent } from './impersonate-user-dialog.component';
import { I18nService } from '../../../../../core/i18n/i18n.service';

/** S6: "Ingresar como" asks for a reason before the impersonation session starts. */
describe('ImpersonateUserDialogComponent', () => {
  let fixture: ComponentFixture<ImpersonateUserDialogComponent>;
  let component: ImpersonateUserDialogComponent;
  let i18n: I18nService;
  const host = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const confirmButton = () => host().querySelector('[data-testid="impersonate-confirm"] button') as HTMLButtonElement;
  const cancelButton = () => host().querySelector('[data-testid="impersonate-cancel"] button') as HTMLButtonElement;
  const textarea = () => host().querySelector('textarea') as HTMLTextAreaElement;

  function type(value: string): void {
    textarea().value = value;
    textarea().dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [ImpersonateUserDialogComponent] });
    i18n = TestBed.inject(I18nService);
    fixture = TestBed.createComponent(ImpersonateUserDialogComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('targetName', 'Ana Paz');
    fixture.componentRef.setInput('roleLabel', 'Administrador');
    fixture.componentRef.setInput('organizationName', 'Padel Zonar Hub');
    fixture.detectChanges();
  });

  it('names the target, role, organization and session length in an accessible dialog', () => {
    const dialog = host().querySelector('[role="dialog"]')!;
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(host().querySelector('#impersonate-dialog-title')?.textContent).toContain(i18n.translate('admin.impersonation.confirmTitle'));

    const message = host().querySelector('[data-testid="impersonate-message"]')!.textContent!;
    expect(message).toContain('Ana Paz');
    expect(message).toContain('Administrador');
    expect(message).toContain('Padel Zonar Hub');
    expect(message).toContain('30');
    expect(message).not.toContain('{{');
    expect(document.activeElement).toBe(textarea());
  });

  it('keeps confirm disabled until a non-blank reason is typed', () => {
    expect(confirmButton().disabled).toBeTrue();

    type('   ');
    expect(confirmButton().disabled).toBeTrue();

    type('Diagnóstico del ticket 42');
    expect(confirmButton().disabled).toBeFalse();
  });

  it('shows the required error once the field is left empty', () => {
    expect(host().querySelector('[data-testid="impersonate-reason-error"]')!.textContent!.trim()).toBe('');

    textarea().dispatchEvent(new Event('blur'));
    fixture.detectChanges();

    expect(host().querySelector('[data-testid="impersonate-reason-error"]')!.textContent).toContain(i18n.translate('common.required'));
  });

  it('rejects a reason longer than the 500 characters the API accepts', () => {
    type('x'.repeat(501));
    textarea().dispatchEvent(new Event('blur'));
    fixture.detectChanges();

    expect(confirmButton().disabled).toBeTrue();
    expect(host().querySelector('[data-testid="impersonate-reason-error"]')!.textContent)
      .toContain(i18n.translate('admin.impersonation.errors.reasonTooLong'));
  });

  it('emits the trimmed reason once on confirm', () => {
    const reasons: string[] = [];
    component.confirmed.subscribe(reason => reasons.push(reason));

    type('  Soporte al usuario  ');
    confirmButton().click();

    expect(reasons).toEqual(['Soporte al usuario']);
  });

  it('cancels from the outline button and the backdrop, but not while starting', () => {
    let cancels = 0;
    component.cancelled.subscribe(() => cancels++);

    cancelButton().click();
    (host().querySelector('.impersonate-overlay') as HTMLElement).click();
    expect(cancels).toBe(2);
    expect(cancelButton().classList).toContain('async-btn--outline');

    fixture.componentRef.setInput('loading', true);
    fixture.detectChanges();
    (host().querySelector('.impersonate-overlay') as HTMLElement).click();
    expect(cancels).toBe(2);
    expect(cancelButton().disabled).toBeTrue();
  });
});
