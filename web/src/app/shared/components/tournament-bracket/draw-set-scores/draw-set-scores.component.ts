import { Component, input } from '@angular/core';
import { TranslatePipe } from '../../../pipes/translate.pipe';
import { DrawScoreRowView } from '../draw-view.model';

/**
 * Set-per-row score block (production review round 4 S9): `Set 1   7 – 6  (12–10)`, one row per set, home – away like
 * the names above it. Shared by the match card (list, bracket, overview) and the match detail, so they read the same.
 * Phrasing content only (spans with list roles), so it can sit inside a card button.
 */
@Component({
  selector: 'app-draw-set-scores',
  standalone: true,
  imports: [TranslatePipe],
  templateUrl: './draw-set-scores.component.html',
  styleUrl: './draw-set-scores.component.scss'
})
export class DrawSetScoresComponent {
  /** Rows from `DrawMatchView.scoreRows` (already translated). Renders nothing when empty. */
  readonly rows = input.required<DrawScoreRowView[]>();
  /** Overview card: smaller type and tighter rows. */
  readonly compact = input(false);
  /** Accessible name of the list (for example "Resultado por set"); omitted when empty. */
  readonly label = input('');
}
