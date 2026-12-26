import { Component, computed, inject, input, output } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../pipes/translate.pipe';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { DrawMatchView, DrawSideView } from '../draw-view.model';
import { DrawSetScoresComponent } from '../draw-set-scores/draw-set-scores.component';
import { MatchScheduleLabel, formatMatchSchedule, spokenMatchSchedule } from '../match-schedule.format';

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

/**
 * One draw match: two participant rows (team name, or pair surnames on one line) with the winner check, then one row
 * per set below them (round 4 S9) or one goals figure per side, BYE and pending placeholders, and the day, time and
 * court line when the match is scheduled (match scheduling S5).
 */
@Component({
  selector: 'app-draw-match-card',
  standalone: true,
  imports: [NgTemplateOutlet, MatIcon, TranslatePipe, DrawSetScoresComponent],
  templateUrl: './draw-match-card.component.html',
  styleUrl: './draw-match-card.component.scss'
})
export class DrawMatchCardComponent {
  private readonly i18n = inject(I18nService);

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
  /** `Sáb 27/12 · 18:30 · Cancha 2` in the active locale; null when the match is not scheduled. */
  readonly schedule = computed<MatchScheduleLabel | null>(() => {
    const schedule = this.match().schedule;
    return schedule ? formatMatchSchedule(schedule, this.i18n.locale()) : null;
  });
  readonly spokenSchedule = computed(() => {
    const schedule = this.schedule();
    return schedule
      ? spokenMatchSchedule(schedule, this.i18n.translate('bracket.schedule.ariaLabel'), this.i18n.translate('bracket.schedule.ariaCourt'))
      : null;
  });
  /** The result's court, unless the schedule line already names that court. */
  readonly resultCourt = computed(() => {
    const court = this.match().courtName;
    return court && court !== this.schedule()?.court ? court : null;
  });
  readonly ariaLabel = computed(() => {
    const entryKey = this.entryLabelKey();
    return [this.match().ariaLabel, this.spokenSchedule(), entryKey ? this.i18n.translate(entryKey) : null]
      .filter(Boolean)
      .join('. ');
  });

  activate(event: Event): void {
    this.activated.emit(event.currentTarget as HTMLElement);
  }
}
