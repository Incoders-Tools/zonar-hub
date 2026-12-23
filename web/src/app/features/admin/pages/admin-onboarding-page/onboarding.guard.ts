import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { OnboardingStateService } from '../../../../core/services/onboarding-state.service';

/** A real system administrator never sees the onboarding wizard, also while impersonating; they go to the dashboard. */
export const onboardingGuard: CanActivateFn = () =>
  inject(OnboardingStateService).isExempt() ? inject(Router).createUrlTree(['/admin']) : true;
