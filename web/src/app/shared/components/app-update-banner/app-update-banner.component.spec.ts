import { computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AppUpdateBannerComponent } from './app-update-banner.component';
import { AppUpdateService } from '../../../core/services/app-update.service';
import { provideEagerTranslations } from '../../../core/i18n/i18n.testing';
import { I18nService } from '../../../core/i18n/i18n.service';

class AppUpdateServiceStub {
  readonly available = signal(false);
  readonly dismissed = signal(false);
  readonly visible = computed(() => this.available() && !this.dismissed());
  reloadNow = jasmine.createSpy('reloadNow');
  dismiss = jasmine.createSpy('dismiss').and.callFake(() => this.dismissed.set(true));
}

describe('AppUpdateBannerComponent', () => {
  let fixture: ComponentFixture<AppUpdateBannerComponent>;
  let service: AppUpdateServiceStub;
  let element: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [AppUpdateBannerComponent],
      providers: [provideEagerTranslations(), { provide: AppUpdateService, useClass: AppUpdateServiceStub }]
    });
    service = TestBed.inject(AppUpdateService) as unknown as AppUpdateServiceStub;
    fixture = TestBed.createComponent(AppUpdateBannerComponent);
    element = fixture.nativeElement;
    fixture.detectChanges();
  });

  function text(): string {
    return element.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  it('renders nothing while the running version is current', () => {
    expect(element.querySelector('.app-update-banner')).toBeNull();
  });

  it('announces a new version without blocking the page and reloads from its button', () => {
    service.available.set(true);
    fixture.detectChanges();

    const banner = element.querySelector<HTMLElement>('.app-update-banner')!;
    expect(banner.getAttribute('role')).toBe('status');
    expect(banner.getAttribute('aria-modal')).toBeNull();
    expect(text()).toContain('Hay una versión nueva');

    const update = element.querySelector<HTMLButtonElement>('[data-action="app-update-reload"]')!;
    expect(update.textContent!.trim()).toBe('Actualizar');
    update.click();
    expect(service.reloadNow).toHaveBeenCalledTimes(1);
  });

  it('can be dismissed', () => {
    service.available.set(true);
    fixture.detectChanges();

    const close = element.querySelector<HTMLButtonElement>('[data-action="app-update-dismiss"]')!;
    expect(close.getAttribute('aria-label')).toBe('Cerrar aviso de versión nueva');
    close.click();
    fixture.detectChanges();
    expect(service.dismiss).toHaveBeenCalled();
    expect(element.querySelector('.app-update-banner')).toBeNull();
  });

  it('translates the notice', async () => {
    service.available.set(true);
    const i18n = TestBed.inject(I18nService);
    await i18n.setLocale('en');
    fixture.detectChanges();
    expect(text()).toContain('A new version is available');
    expect(element.querySelector('[data-action="app-update-reload"]')!.textContent!.trim()).toBe('Update');
  });
});
