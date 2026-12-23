import { EnvironmentProviders, inject, provideAppInitializer } from '@angular/core';
import { ApiImpersonationRepository } from '../repositories/api/api-impersonation.repository';

/**
 * Wires the impersonation API at startup. ImpersonationService gets its repository when ApiImpersonationRepository is
 * created (the repository registers itself), and nothing else creates it: without this, starting a session failed
 * and stopping one, also after a reload, never reached the API.
 */
export function provideImpersonation(): EnvironmentProviders {
  return provideAppInitializer(() => {
    inject(ApiImpersonationRepository);
  });
}
