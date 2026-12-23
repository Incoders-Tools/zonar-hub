import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { ApiSystemSettingRepository } from '../repositories/api/api-system-setting.repository';
import { OnboardingProgress, OnboardingStateService } from './onboarding-state.service';

/**
 * S1: a real system administrator never gets the onboarding wizard or the guided tour, also while impersonating
 * an organization user; every other role keeps the onboarding flow.
 */
describe('OnboardingStateService', () => {
  const progress = (overrides: Partial<OnboardingProgress>): OnboardingProgress => ({
    userId: 'user-1',
    wizardCompleted: false,
    wizardStep: 0,
    tourCompleted: false,
    tourStep: 0,
    createdTournament: false,
    organizationCreated: false,
    ...overrides
  });

  function setUp(realRole: string | null, effectiveRole: string | null = realRole): OnboardingStateService {
    localStorage.removeItem('zh_onboarding_progress');
    const repository = jasmine.createSpyObj<ApiSystemSettingRepository>('ApiSystemSettingRepository', ['getUserSetting', 'upsertUserSetting']);
    repository.getUserSetting.and.resolveTo(null);
    repository.upsertUserSetting.and.resolveTo();
    TestBed.configureTestingModule({
      providers: [
        {
          provide: AuthService,
          useValue: {
            realUser: signal(realRole ? { id: 'user-1', role: realRole } : null),
            currentUser: signal(effectiveRole ? { id: 'user-1', role: effectiveRole } : null)
          }
        },
        { provide: ApiSystemSettingRepository, useValue: repository }
      ]
    });
    return TestBed.inject(OnboardingStateService);
  }

  afterEach(() => localStorage.removeItem('zh_onboarding_progress'));

  it('never asks a real system administrator for the wizard or the tour', () => {
    const service = setUp('system_admin');

    service.initForUser('user-1');
    expect(service.isExempt()).toBeTrue();
    expect(service.needsWizard()).toBeFalse();

    service.skipWizard();
    expect(service.needsTour()).toBeFalse();
  });

  it('keeps the exemption while the system administrator impersonates an organization admin', () => {
    const service = setUp('system_admin', 'admin');

    service.initForUser('user-1');

    expect(service.isExempt()).toBeTrue();
    expect(service.needsWizard()).toBeFalse();
  });

  it('keeps the wizard and then the tour for an organization administrator', () => {
    const service = setUp('admin');

    service.initForUser('user-1');
    expect(service.isExempt()).toBeFalse();
    expect(service.needsWizard()).toBeTrue();
    expect(service.needsTour()).toBeFalse();

    service.skipWizard();
    expect(service.needsWizard()).toBeFalse();
    expect(service.needsTour()).toBeTrue();
    expect(service.progress()).toEqual(progress({ wizardCompleted: true }));
  });

  it('does not exempt anyone when nobody is signed in', () => {
    const service = setUp(null);

    expect(service.isExempt()).toBeFalse();
  });
});
