import { Component, computed, effect, inject, input, untracked, viewChild } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PublicDrawLiveService } from '../../../../core/services/public-draw-live.service';
import { LoadingStateComponent } from '../../../../shared/components/loading-state/loading-state.component';
import { ErrorStateComponent } from '../../../../shared/components/error-state/error-state.component';
import {
  DrawViewMode,
  TournamentBracketComponent
} from '../../../../shared/components/tournament-bracket/tournament-bracket.component';

/**
 * Public draw area (D10): renders the live draw of the `PublicDrawLiveService` provided by the host page with the
 * shared, non-interactive bracket view. Loading and error states cover the first load only; refreshes keep the
 * last draw and show a discreet note with a retry. When there is no published draw, the host's projected content
 * (its empty or coming-soon state) is shown.
 * Every visit opens in the Cuadro mode (round 4 S4): a mode remembered in this browser is never restored here, so
 * Completo, and Pantalla completa inside it, only show when the visitor picks them during the visit.
 */
@Component({
  selector: 'app-public-draw-panel',
  standalone: true,
  imports: [MatIcon, TranslatePipe, LoadingStateComponent, ErrorStateComponent, TournamentBracketComponent],
  templateUrl: './public-draw-panel.component.html',
  styleUrl: './public-draw-panel.component.scss'
})
export class PublicDrawPanelComponent {
  private readonly i18n = inject(I18nService);
  readonly live = inject(PublicDrawLiveService);

  /**
   * View the host imposes for its context (`list` on the results tab), applied whenever it changes; `null` shows the
   * mode the visitor picked during this visit, Cuadro until they pick another one (round 4 S4).
   */
  readonly mode = input<DrawViewMode | null>(null);
  /** Shows "Estadísticas del torneo" below the draw (standings statistics S2); the results tab turns it on. */
  readonly showStatistics = input(false);

  private readonly bracket = viewChild(TournamentBracketComponent);
  /** Mode of the free view (`mode` = null) in this visit; saved when the host imposes another one. */
  private visitMode: DrawViewMode = 'bracket';
  private imposedMode: DrawViewMode | null = null;
  /** Bracket the modes were last applied to: a new one starts on the remembered mode, which is not the visitor's pick. */
  private appliedTo: TournamentBracketComponent | null = null;

  readonly updatedAtLabel = computed(() => {
    const updatedAt = this.live.updatedAt();
    if (!updatedAt) return null;
    const time = `${String(updatedAt.getHours()).padStart(2, '0')}:${String(updatedAt.getMinutes()).padStart(2, '0')}`;
    // `translate` reads the locale signal, so the label follows language changes.
    return this.i18n.translate('publicTournaments.draw.updatedAt').replace('{time}', time);
  });

  constructor() {
    effect(() => {
      const bracket = this.bracket();
      const mode = this.mode();
      if (!bracket) return;
      untracked(() => {
        // Leaving the free view: keep what the visitor was looking at, to show it again when the host lets go.
        if (mode && !this.imposedMode && bracket === this.appliedTo) this.visitMode = bracket.mode();
        this.appliedTo = bracket;
        this.imposedMode = mode;
        bracket.showMode(mode ?? this.visitMode);
      });
    });
  }

  retry(): void {
    this.live.retry();
  }
}
