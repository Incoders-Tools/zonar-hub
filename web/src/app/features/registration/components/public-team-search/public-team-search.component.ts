import { Component, input, output } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { PublicTeamMatch } from '../../../../core/models';
import { PublicSearchCombobox, PublicSearchFn, PublicSearchMessages } from '../public-search-combobox/public-search-combobox';

/** Looks up circuit teams for a trimmed query of at least 3 characters; rejects with a translation key. */
export type PublicTeamSearchFn = PublicSearchFn<PublicTeamMatch>;

let nextId = 0;

/**
 * Team search of the public registration wizard for a teams tournament (`odd/tasks/teams.md`, S2): the delegate types
 * a name and picks an active, approved team of the tournament's organization and sport. The combobox behavior is the
 * shared `PublicSearchCombobox` of the player search; data access is the `search` input.
 */
@Component({
  selector: 'app-public-team-search',
  standalone: true,
  imports: [MatIcon, TranslatePipe],
  templateUrl: './public-team-search.component.html',
  styleUrls: ['../public-player-search/public-player-search.component.scss', './public-team-search.component.scss']
})
export class PublicTeamSearchComponent extends PublicSearchCombobox<PublicTeamMatch> {
  readonly inputId = input(`public-team-search-${nextId++}`);

  readonly selected = output<PublicTeamMatch>();
  /** "Crear equipo nuevo" in the empty result. */
  readonly createRequested = output<void>();

  protected readonly messages: PublicSearchMessages = {
    searching: 'registration.public.team.searching',
    noResults: 'registration.public.team.noResults',
    resultsOne: 'registration.public.team.resultsOne',
    resultsMany: 'registration.public.team.resultsMany'
  };

  /** "12 integrantes" / "1 integrante". */
  memberCountText(team: PublicTeamMatch): string {
    return teamMemberCountText(team.memberCount, key => this.i18n.translate(key));
  }

  /** A team already registered in this tournament is listed read-only. */
  isUnavailable(team: PublicTeamMatch): boolean {
    return team.alreadyRegistered === true;
  }

  protected emitSelected(team: PublicTeamMatch): void {
    this.selected.emit(team);
  }
}

/** Translated member count of a team, singular for one member. */
export function teamMemberCountText(count: number, translate: (key: string) => string): string {
  const key = count === 1 ? 'registration.public.team.memberCount.one' : 'registration.public.team.memberCount.other';
  return translate(key).replace('{count}', String(count));
}
