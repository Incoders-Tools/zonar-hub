import { Component, computed, inject, input } from '@angular/core';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PublicTournamentStatus, publicTournamentStatusVariant } from '../../../../core/models';
import { publicTournamentStatusLabel } from '../../public-tournament-status';

/**
 * Status of a public tournament as a lit signal (round 4 S3), for the dark public surfaces (hero, card media): a dot
 * in the state colour and the translated label, never the raw catalog key. Open registration and play in progress
 * pulse their dot unless the user prefers reduced motion.
 */
@Component({
  selector: 'app-public-status-chip',
  standalone: true,
  template: `<span class="status-chip__dot" aria-hidden="true"></span>{{ label() }}`,
  styleUrl: './public-status-chip.component.scss',
  host: {
    '[attr.data-status]': 'variant()',
    '[class.status-chip--live]': 'live()'
  }
})
export class PublicStatusChipComponent {
  private readonly i18n = inject(I18nService);

  readonly status = input.required<PublicTournamentStatus>();

  readonly variant = computed(() => publicTournamentStatusVariant(this.status().key));
  readonly label = computed(() => publicTournamentStatusLabel(this.status(), this.i18n.locale(), key => this.i18n.translate(key)));
  readonly live = computed(() => this.variant() === 'open' || this.variant() === 'in-progress');
}
