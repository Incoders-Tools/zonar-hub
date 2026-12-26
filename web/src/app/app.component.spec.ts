import { computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AppComponent } from './app.component';
import { AuthService } from './core/auth/auth.service';
import { I18nService } from './core/i18n/i18n.service';
import { provideEagerTranslations } from './core/i18n/i18n.testing';
import { User } from './core/models';
import { ApiSystemSettingRepository } from './core/repositories/api/api-system-setting.repository';
import { AppUpdateService } from './core/services/app-update.service';

class AuthServiceStub {
  readonly user = signal<User | null>(null);
  readonly currentUser = computed(() => this.user());
}

class ApiSystemSettingRepositoryStub {
  getTenantSetting = jasmine.createSpy('getTenantSetting').and.resolveTo(null);
  getUserSetting = jasmine.createSpy('getUserSetting').and.resolveTo(null);
}

describe('AppComponent', () => {
  let auth: AuthServiceStub;

  beforeEach(() => {
    localStorage.clear();
    spyOnProperty(navigator, 'language', 'get').and.returnValue('en-US');

    TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [
        provideRouter([]),
        provideEagerTranslations(),
        { provide: AuthService, useClass: AuthServiceStub },
        { provide: ApiSystemSettingRepository, useClass: ApiSystemSettingRepositoryStub }
      ]
    });

    auth = TestBed.inject(AuthService) as unknown as AuthServiceStub;
  });

  afterEach(() => localStorage.clear());

  it('starts in Spanish even when the browser language is English', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();

    expect(TestBed.inject(I18nService).locale()).toBe('es');
    expect(document.documentElement.lang).toBe('es');
  });

  it('starts the new-version check and hosts its banner', () => {
    const start = spyOn(TestBed.inject(AppUpdateService), 'start');
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();

    expect(start).toHaveBeenCalledTimes(1);
    expect(fixture.nativeElement.querySelector('app-update-banner')).not.toBeNull();
  });

  it('applies the signed-in user saved locale preference', () => {
    localStorage.setItem('zh_user_preferences', JSON.stringify({
      'user-1': { locale: 'en', theme: null, dateFormat: null, timezone: null, showChatbot: null }
    }));
    auth.user.set(buildUser('user-1'));

    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();

    expect(TestBed.inject(I18nService).locale()).toBe('en');
  });
});

function buildUser(id: string): User {
  return {
    id,
    fullName: 'Test User',
    email: 'test@example.com',
    role: 'admin',
    roleId: 'role-1',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z'
  } as User;
}
