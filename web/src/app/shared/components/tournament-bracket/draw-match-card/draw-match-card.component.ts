import { Component, computed, input, output } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../pipes/translate.pipe';
import { DrawMatchView, DrawSideView } from '../draw-view.model';

/**
 * Result entry affordance of an admin card: `enter` (both participants known, nothing played yet), `edit` (a result
 * is recorded) or `waiting` (a participant is still to be decided, so no result can be entered).
 */
export type DrawMatchEntryState = 'enter' | 'edit' | 'waiting';

const ENTRY_LABEL_KEYS: Record<DrawMatchEntryState, string> = {
  enter: 'bracket.match.enterResult',
  edit: 'bracket.match.editResult',
  waiting: 'bracket.match.awaitingParticipants'
};

const ENTRY_ICONS: Record<DrawMatchEntryState, string> = {
  enter: 'add_circle',
  edit: 'edit',
  waiting: 'hourglass_empty'
};

/** One draw match: two pair rows with per-set games, winner check, BYE and pending placeholders. */
@Component({
  selector: 'app-draw-match-card',
  standalone: true,
  imports: [NgTemplateOutlet, MatIcon, TranslatePipe],
  templateUrl: './draw-match-card.component.html',
  styleUrl: './draw-match-card.component.scss'
})
export class DrawMatchCardComponent {
  readonly match = input.required<DrawMatchView>();
  /** Renders the card as a button that emits `activated`; bye matches are never activatable. */
  readonly activatable = input(true);
  /** Admin result entry (S2): the card says whether a result can be entered, edited or must wait. */
  readonly resultEntry = input(false);
  /** Overview card (S1): tighter rows, no status / court line; names keep a title tooltip and the score stays. */
  readonly compact = input(false);
  readonly activated = output<HTMLElement>();

  readonly isButton = computed(() => this.activatable() && !this.match().isBye);
  readonly entryState = computed<DrawMatchEntryState | null>(() => {
    const match = this.match();
    if (!this.resultEntry() || !this.isButton()) return null;
    if (match.home.state !== 'participant' || match.away.state !== 'participant') return 'waiting';
    return match.status === 'scheduled' ? 'enter' : 'edit';
  });
  readonly entryLabelKey = computed(() => {
    const state = this.entryState();
    return state ? ENTRY_LABEL_KEYS[state] : null;
  });
  readonly entryIcon = computed(() => {
    const state = this.entryState();
    return state ? ENTRY_ICONS[state] : null;
  });
  readonly sides = computed<DrawSideView[]>(() => [this.match().home, this.match().away]);
  readonly isHighlighted = computed(() => this.match().home.isHighlighted || this.match().away.isHighlighted);

  activate(event: Event): void {
    this.activated.emit(event.currentTarget as HTMLElement);
  }
}
