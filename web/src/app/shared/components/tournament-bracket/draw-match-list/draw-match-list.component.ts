import { Component, input, output } from '@angular/core';
import { DrawMatchCardComponent } from '../draw-match-card/draw-match-card.component';
import { DrawMatchView } from '../draw-view.model';

/** One headed group of the list: a round, a group matchday or the third-place match. */
export interface DrawMatchListGroup {
  key: string;
  title: string;
  /** Spoken title when it differs from the visible one (`Ronda de 16` for `R16`). */
  spokenTitle?: string | null;
  matches: DrawMatchView[];
}

export interface DrawMatchActivation {
  match: DrawMatchView;
  trigger: HTMLElement;
}

/**
 * List renderer of draw matches (S1): headed groups of match cards. The list mode of `app-tournament-bracket` and the
 * admin results screen both render through it, so there is a single list layout.
 */
@Component({
  selector: 'app-draw-match-list',
  standalone: true,
  imports: [DrawMatchCardComponent],
  templateUrl: './draw-match-list.component.html',
  styleUrl: './draw-match-list.component.scss'
})
export class DrawMatchListComponent {
  readonly groups = input.required<DrawMatchListGroup[]>();
  /** Prefix of the heading ids; must be unique in the page. */
  readonly idPrefix = input.required<string>();
  /** Admin result entry: every card states whether a result can be entered, edited or must wait. */
  readonly resultEntry = input(false);
  /** Shows the number of matches next to each heading (admin results, where filters change it). */
  readonly showCount = input(false);

  readonly matchActivated = output<DrawMatchActivation>();

  activate(match: DrawMatchView, trigger: HTMLElement): void {
    this.matchActivated.emit({ match, trigger });
  }
}
