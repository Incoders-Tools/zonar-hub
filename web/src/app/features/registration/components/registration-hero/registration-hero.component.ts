import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIcon } from '@angular/material/icon';
import { PublicCourtBackdropComponent } from '../../../tournaments/components/public-court-backdrop/public-court-backdrop.component';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { FormatDatePipe } from '../../../../shared/pipes/format-date.pipe';
import { PublicTournament } from '../../../../core/models';

/** One player of the registration as filled so far; `name` is `''` while the slot is empty. */
export interface RegistrationLineupMember {
  slotNumber: number;
  label: string;
  name: string;
}

/**
 * The team a teams tournament registers (`odd/tasks/teams.md`, S2), as filled so far: `name` is `''` while none is
 * chosen or typed; `memberCountText` is the translated member count, null while there is no team.
 */
export interface RegistrationTeamSummary {
  name: string;
  memberCountText: string | null;
}

export type RegistrationStepState = 'done' | 'current' | 'upcoming';

export interface RegistrationStep {
  labelKey: string;
  state: RegistrationStepState;
}

/**
 * Hero of the public registration wizard (registration-experience S3): the floodlit court of the tournament page with
 * the tournament name, its facts, the places, who the registration carries so far, and the steps. Presentational:
 * the wizard computes every value.
 */
@Component({
  selector: 'app-registration-hero',
  standalone: true,
  imports: [RouterLink, MatIcon, PublicCourtBackdropComponent, TranslatePipe, FormatDatePipe],
  templateUrl: './registration-hero.component.html',
  styleUrl: './registration-hero.component.scss'
})
export class RegistrationHeroComponent {
  readonly tournament = input.required<PublicTournament>();
  readonly tournamentPath = input.required<string>();
  /** Formatted fee per pair; null without a fee. */
  readonly feeText = input<string | null>(null);
  /** "Quedan n lugares"; null without a limit. */
  readonly placesLeftText = input<string | null>(null);
  readonly waitlistOnly = input(false);
  readonly lineup = input<RegistrationLineupMember[]>([]);
  /** For a teams tournament the line-up names the team and its member count instead of the slot players. */
  readonly team = input<RegistrationTeamSummary | null>(null);
  readonly steps = input<RegistrationStep[]>([]);
  /** "Paso n de 3", announced politely when the step changes. */
  readonly stepText = input('');

  readonly tutorialRequested = output<void>();
}
