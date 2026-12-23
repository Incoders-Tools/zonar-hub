import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { OnboardingStateService } from '../../../../core/services/onboarding-state.service';
import { onboardingGuard } from './onboarding.guard';

describe('onboardingGuard', () => {
  function run(isExempt: boolean): boolean | string {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: OnboardingStateService, useValue: { isExempt: signal(isExempt) } }]
    });
    const result = TestBed.runInInjectionContext(() =>
      onboardingGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot)) as boolean | UrlTree;
    return result instanceof UrlTree ? TestBed.inject(Router).serializeUrl(result) : result;
  }

  it('sends a real system administrator to the dashboard instead of the wizard', () => {
    expect(run(true)).toBe('/admin');
  });

  it('lets an organization administrator open the wizard', () => {
    expect(run(false)).toBeTrue();
  });
});
