import { Component, computed, inject, input } from '@angular/core';
import { TranslatePipe } from '../../../pipes/translate.pipe';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TournamentDraw, normalizeTournamentDraw } from '../../../../core/models/tournament-draw.model';
import { EmptyStateComponent } from '../../empty-state/empty-state.component';
import { DrawStandingsTableComponent } from '../draw-standings-table/draw-standings-table.component';
import { buildDrawStatistics } from '../draw-view.model';

let nextId = 0;

/**
 * "Estadísticas del torneo" (standings statistics S1, S2): one row per participant over every decided match of every
 * phase, knockout included, in the order the API gives, numbered by rank. Same columns as the standings of the draw's
 * scoring kind. Shown below the draw by `app-tournament-bracket` (`showStatistics`), or on its own with a draw.
 */
@Component({
  selector: 'app-draw-statistics-table',
  standalone: true,
  imports: [TranslatePipe, EmptyStateComponent, DrawStandingsTableComponent],
  templateUrl: './draw-statistics-table.component.html',
  styleUrl: './draw-statistics-table.component.scss'
})
export class DrawStatisticsTableComponent {
  private readonly i18n = inject(I18nService);

  /** The draw response (admin or public); normalised here, so a raw payload is fine. */
  readonly draw = input<TournamentDraw | null>(null);
  /** Draw-local participant id whose row is emphasised. */
  readonly highlightParticipantId = input<string | null>(null);

  readonly titleId = `draw-statistics-title-${nextId++}`;

  readonly statistics = computed(() => {
    const draw = this.draw();
    return buildDrawStatistics(draw ? normalizeTournamentDraw(draw) : null, key => this.i18n.translate(key), this.highlightParticipantId());
  });
}
