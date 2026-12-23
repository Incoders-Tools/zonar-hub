import { Component, effect, inject, OnInit } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Title } from '@angular/platform-browser';
import { ToastContainerComponent } from './shared/components/toast-container/toast-container.component';
import { ThemeService } from './core/theme/theme.service';
import { I18nService } from './core/i18n/i18n.service';
import { AuthService } from './core/auth/auth.service';
import { UserPreferencesService } from './core/services/user-preferences.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, ToastContainerComponent],
  template: `
    <router-outlet></router-outlet>
    <app-toast-container />
  `
})
export class AppComponent implements OnInit {
  private readonly theme = inject(ThemeService);
  private readonly i18n = inject(I18nService);
  private readonly title = inject(Title);
  private readonly auth = inject(AuthService);
  private readonly userPrefs = inject(UserPreferencesService);

  constructor() {
    // A non-es locale renders es until its dictionary loads; `lang` follows the rendered locale.
    effect(() => {
      document.documentElement.lang = this.i18n.locale();
    });
  }

  ngOnInit(): void {
    this.theme.setTheme(this.theme.theme());
    this.applySavedLocale();
    this.title.setTitle(this.i18n.translate('common.appName'));
  }

  /**
   * The app starts in Spanish whatever the browser language is; only a signed-in user's
   * saved preferences (user over organization default) change the locale.
   */
  private applySavedLocale(): void {
    if (this.auth.currentUser()) {
      this.userPrefs.applyEffectiveSettings();
    }
  }
}
