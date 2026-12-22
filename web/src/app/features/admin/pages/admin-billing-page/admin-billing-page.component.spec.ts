import { computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AdminBillingPageComponent } from './admin-billing-page.component';
import { TenantContextService } from '../../../../core/services/tenant-context.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { PlanType } from '../../../../core/models';

class TenantContextServiceStub {
  readonly tenantName = signal('Patricio Montes');
  readonly planType = signal<PlanType | null>('starter');
  readonly isActive = signal(true);
}

class ActiveOrganizationServiceStub {
  readonly organizationName = signal('Club Pádel Norte');
  readonly activeOrganizationName = computed(() => this.organizationName());
}

describe('AdminBillingPageComponent', () => {
  let activeOrg: ActiveOrganizationServiceStub;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [AdminBillingPageComponent],
      providers: [
        { provide: TenantContextService, useClass: TenantContextServiceStub },
        { provide: ActiveOrganizationService, useClass: ActiveOrganizationServiceStub }
      ]
    });

    activeOrg = TestBed.inject(ActiveOrganizationService) as unknown as ActiveOrganizationServiceStub;
  });

  function render(): HTMLElement {
    const fixture = TestBed.createComponent(AdminBillingPageComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function field(root: HTMLElement, testId: string): HTMLElement {
    return root.querySelector(`[data-testid="${testId}"]`) as HTMLElement;
  }

  it('shows the account holder and the active organization as separate labelled fields', () => {
    const root = render();

    const holder = field(root, 'billing-account-holder');
    const organization = field(root, 'billing-active-organization');
    expect(holder.textContent?.trim()).toBe('Patricio Montes');
    expect(organization.textContent?.trim()).toBe('Club Pádel Norte');
    expect(holder.previousElementSibling?.textContent?.trim()).toBe('Titular de la cuenta');
    expect(organization.previousElementSibling?.textContent?.trim()).toBe('Organización activa');
  });

  it('says there is no active organization when none is selected', () => {
    activeOrg.organizationName.set('');

    const root = render();

    expect(field(root, 'billing-active-organization').textContent?.trim()).toBe('Sin organización');
    expect(field(root, 'billing-account-holder').textContent?.trim()).toBe('Patricio Montes');
  });
});
