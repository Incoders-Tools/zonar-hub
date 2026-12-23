import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../config/api-base-url.token';
import { ImpersonationService } from './impersonation.service';
import { provideImpersonation } from './impersonation.providers';

describe('provideImpersonation', () => {
  beforeEach(() => sessionStorage.removeItem('zh_impersonation_session'));
  afterEach(() => sessionStorage.removeItem('zh_impersonation_session'));

  it('connects ImpersonationService to the API at startup so start reaches the start endpoint', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideImpersonation()]
    });
    await TestBed.inject(ApplicationInitStatus).donePromise;
    const http = TestBed.inject(HttpTestingController);
    const service = TestBed.inject(ImpersonationService);

    const started = service.start('user-7', 'Soporte');
    const request = http.expectOne(`${TestBed.inject(API_BASE_URL)}/admin/impersonation/start`);
    expect(request.request.body).toEqual({ userId: 'user-7', reason: 'Soporte' });
    request.flush({
      token: 'imp-token', tokenType: 'Bearer', expiresAt: new Date(Date.now() + 60_000).toISOString(), sessionId: 's-1',
      target: { id: 'user-7', fullName: 'Ana Paz', email: 'ana@example.com', role: 'admin', tenantId: 'org-1' }
    });
    await started;

    expect(service.active()).toBeTrue();
    http.verify();
  });

  it('leaves the service without a repository when it is not provided', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });

    await expectAsync(TestBed.inject(ImpersonationService).start('user-7', 'Soporte'))
      .toBeRejectedWithError('ImpersonationRepository not injected');
  });
});
