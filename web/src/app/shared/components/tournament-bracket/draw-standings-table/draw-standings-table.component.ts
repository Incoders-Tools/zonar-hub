import { Component, computed, input } from '@angular/core';
import { TranslatePipe } from '../../../pipes/translate.pipe';
import { DrawParticipationFormat, DrawScoringKind } from '../../../../core/models/tournament-draw.model';
import { DrawStandingRowView } from '../draw-view.model';

const PARTICIPANT_KEYS: Record<DrawParticipationFormat, string> = {
  individual: 'bracket.standings.player',
  pair: 'bracket.standings.pair',
  team: 'bracket.standings.team'
};

/**
 * Read-only standings of a group or round robin, rendered in the order the API resolver gives. Sets draws show sets and
 * games for, against and difference; goals draws show drawn matches, goals and points (standings statistics S1, S3).
 */
@Component({
  selector: 'app-draw-standings-table',
  standalone: true,
  imports: [TranslatePipe],
  templateUrl: './draw-standings-table.component.html',
  styleUrl: './draw-standings-table.component.scss'
})
export class DrawStandingsTableComponent {
  readonly rows = input.required<DrawStandingRowView[]>();
  /** Already translated table caption (for example "Posiciones del Grupo A"). */
  readonly caption = input.required<string>();
  readonly scoringKind = input<DrawScoringKind>('sets');
  /** Names the participant column: Jugador, Pareja or Equipo (goals draws always say Equipo). */
  readonly participationFormat = input<DrawParticipationFormat>('pair');
  /** `position`: the standings position; `rank`: the place in the tournament statistics (S2). */
  readonly numbering = input<'position' | 'rank'>('position');

  readonly participantKey = computed(() =>
    this.scoringKind() === 'goals' ? PARTICIPANT_KEYS.team : PARTICIPANT_KEYS[this.participationFormat()]);
  readonly numberTitleKey = computed(() =>
    this.numbering() === 'rank' ? 'bracket.statistics.rank' : 'bracket.standings.position');
}
