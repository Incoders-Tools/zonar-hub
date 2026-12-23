import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LoginPageComponent } from './login-page.component';
import { Router, provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { AuthService } from '../../../../core/auth/auth.service';
import { ApiSystemSettingRepository } from '../../../../core/repositories/api/api-system-setting.repository';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';

describe('LoginPageComponent', () => {
  let component: LoginPageComponent;
  let fixture: ComponentFixture<LoginPageComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LoginPageComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    fixture = TestBed.createComponent(LoginPageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('should render login heading', () => {
    const heading = fixture.nativeElement.querySelector('h1');
    expect(heading).toBeTruthy();
  });

  it('should have email and password fields', () => {
    expect(component.form.contains('email')).toBeTrue();
    expect(component.form.contains('password')).toBeTrue();
  });

  it('should start with form invalid', () => {
    expect(component.formValid()).toBeFalse();
  });

  it('should become valid when email and password are filled', () => {
    component.form.patchValue({ email: 'test@example.com', password: 'password123' });
    expect(component.form.valid).toBeTrue();
  });

  it('should toggle password visibility', () => {
    expect(component.showPassword()).toBeFalse();
    component.togglePassword();
    expect(component.showPassword()).toBeTrue();
  });

  it('should disable submit when form is invalid', () => {
    const button = fixture.nativeElement.querySelector('button[type="submit"]');
    expect(button?.disabled).toBeTrue();
  });

  it('should not submit when blocked', async () => {
    component.isBlocked.set(true);
    component.form.patchValue({ email: 'test@example.com', password: 'pass' });
    await component.onSubmit();
    expect(component.submitting()).toBeFalse();
  });
});

/** S1: a system administrator lands on the dashboard and never gets the onboarding wizard. */
describe('LoginPageComponent onboarding redirect', () => {
  async function signIn(role: string): Promise<{ navigate: jasmine.Spy; settings: jasmine.SpyObj<ApiSystemSettingRepository> }> {
    localStorage.removeItem('zh_onboarding_progress');
    const realUser = signal<{ id: string; role: string } | null>(null);
    const settings = jasmine.createSpyObj<ApiSystemSettingRepository>('ApiSystemSettingRepository', ['getUserSetting', 'upsertUserSetting']);
    settings.getUserSetting.and.resolveTo(null);
    settings.upsertUserSetting.and.resolveTo();

    await TestBed.configureTestingModule({
      imports: [LoginPageComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: AuthService,
          useValue: {
            realUser,
            currentUser: realUser,
            login: async () => {
              realUser.set({ id: 'user-1', role });
              return { user: { id: 'user-1', role } };
            }
          }
        },
        { provide: ApiSystemSettingRepository, useValue: settings }
      ]
    }).compileComponents();

    const fixture = TestBed.createComponent(LoginPageComponent);
    const component = fixture.componentInstance;
    spyOn(component as unknown as { progressStage: () => Promise<void> }, 'progressStage').and.resolveTo();
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    fixture.detectChanges();

    component.form.patchValue({ email: 'ana@example.com', password: 'secret' });
    component.formValid.set(true);
    await component.onSubmit();
    return { navigate, settings };
  }

  afterEach(() => localStorage.removeItem('zh_onboarding_progress'));

  it('sends a system administrator to the dashboard without creating onboarding progress', async () => {
    const { navigate, settings } = await signIn('system_admin');

    expect(navigate).toHaveBeenCalledOnceWith(['/admin']);
    expect(settings.getUserSetting).not.toHaveBeenCalled();
    expect(settings.upsertUserSetting).not.toHaveBeenCalled();
  });

  it('still sends a new organization administrator to the onboarding wizard', async () => {
    const { navigate } = await signIn('admin');

    expect(navigate).toHaveBeenCalledOnceWith(['/admin/onboarding']);
  });
});
