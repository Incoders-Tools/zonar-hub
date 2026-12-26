import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { AppUpdateService } from '../../../core/services/app-update.service';

/**
 * Non-blocking notice of a newer deployed version (S10): "Hay una versión nueva — Actualizar". The button reloads now;
 * otherwise `AppUpdateService` reloads on the next router navigation. Hosted once in the app shell (`AppComponent`).
 */
@Component({
  selector: 'app-update-banner',
  standalone: true,
  imports: [MatIcon, TranslatePipe],
  templateUrl: './app-update-banner.component.html',
  styleUrl: './app-update-banner.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class AppUpdateBannerComponent {
  protected readonly update = inject(AppUpdateService);
}
