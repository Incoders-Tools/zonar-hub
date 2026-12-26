import { Component, DestroyRef, computed, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { FormatDatePipe } from '../../../../shared/pipes/format-date.pipe';
import { I18nService } from '../../../../core/i18n/i18n.service';
import {
  PublicRegistrationInfo,
  PublicTournament,
  isPublicTeamTournament,
  localizedPublicName,
  publicRegistrationClosedKey
} from '../../../../core/models';
import { PublicTournamentService } from '../../../../core/services/public-tournament.service';
import {
  PUBLIC_TOURNAMENTS_ROUTE,
  PUBLIC_TOURNAMENT_TAB_PARAM,
  publicTournamentPath
} from '../../../../core/services/public-tournament-link.service';
import { ApiPublicRegistrationRepository } from '../../../../core/repositories/api/api-public-registration.repository';
import { LoadingStateComponent } from '../../../../shared/components/loading-state/loading-state.component';
import { ErrorStateComponent } from '../../../../shared/components/error-state/error-state.component';
import { SportIconComponent } from '../../../../shared/components/sport-icon/sport-icon.component';
import { PublicOrganizationCardComponent } from '../../../../shared/components/public-organization-card/public-organization-card.component';
import { PublicDrawLiveService } from '../../../../core/services/public-draw-live.service';
import { PublicDrawPanelComponent } from '../../components/public-draw-panel/public-draw-panel.component';
import { PublicSchedulePanelComponent } from '../../components/public-schedule-panel/public-schedule-panel.component';
import { PublicCourtBackdropComponent } from '../../components/public-court-backdrop/public-court-backdrop.component';
import { PublicStatusChipComponent } from '../../components/public-status-chip/public-status-chip.component';
import { RegistrationDisputeNoticeComponent } from '../../../registration/components/registration-dispute-notice/registration-dispute-notice.component';

export type TournamentTab = 'bracket' | 'results' | 'schedule' | 'participants';

export type TournamentDetailState = 'loading' | 'loaded' | 'notFound' | 'error';

/** Days until the registration window closes (open) or opens (not started), as a translated phrase. */
export interface RegistrationCountdown {
  key: string;
  count: number;
}

const DAY_MS = 86_400_000;

/** Whole days from today (UTC, as the window of D2) to a `yyyy-MM-dd` date; null for a missing or invalid date. */
function daysUntil(date: string | null, now: Date): number | null {
  const match = date ? /^(\d{4})-(\d{2})-(\d{2})$/.exec(date) : null;
  if (!match) return null;
  const target = Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
  const today = Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate());
  return Math.round((target - today) / DAY_MS);
}

interface TournamentTabDefinition {
  id: TournamentTab;
  icon: string;
  labelKey: string;
  /** Label a phone shows instead, when the full one does not fit a quarter of 360 px (round 4 S3). */
  shortLabelKey?: string;
  comingSoonKey: string;
}

/**
 * Public tournament detail resolved by its share slug (`/tournaments/:slug`).
 * Once the tournament is loaded, its published draw is kept live by the page-scoped `PublicDrawLiveService`
 * (D10, S5): the draw tab shows the bracket and the results tab its list view. Without a published draw, and on
 * the participants tab (not public yet), a translated coming-soon state is shown instead of placeholder data. The
 * schedule tab lists the scheduled matches by day (match scheduling S5), refreshed with the live draw, and says the
 * schedule is not published yet while it has none.
 * The register call to action follows the public registration info (S2): a link to the wizard with the places left or
 * the waitlist hint while the window is open, the reason while it is closed, nothing when the info cannot be read; a
 * countdown says when the window closes or opens, and a link leads to the confirmed pairs (round 4 S3).
 * The `tab` query parameter (`?tab=bracket|results|schedule|participants`) selects the tab, so the published-draw link of the
 * backoffice lands on Cuadros; an unknown value keeps the current tab. Without it every visit opens on Cuadros in the
 * Cuadro mode (round 4 S4): Completo and Pantalla completa only on the visitor's click.
 */
@Component({
  selector: 'app-tournament-detail-page',
  standalone: true,
  imports: [
    RouterLink, MatIcon, DecimalPipe, NgTemplateOutlet, TranslatePipe, FormatDatePipe, LoadingStateComponent, ErrorStateComponent,
    SportIconComponent, PublicOrganizationCardComponent, PublicDrawPanelComponent, PublicSchedulePanelComponent, PublicCourtBackdropComponent,
    PublicStatusChipComponent, RegistrationDisputeNoticeComponent
  ],
  providers: [PublicDrawLiveService],
  templateUrl: './tournament-detail-page.component.html',
  styleUrl: './tournament-detail-page.component.scss'
})
export class TournamentDetailPageComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly i18n = inject(I18nService);
  private readonly publicTournaments = inject(PublicTournamentService);
  private readonly liveDraw = inject(PublicDrawLiveService);
  private readonly registrations = inject(ApiPublicRegistrationRepository);
  private slug = '';
  private requestId = 0;

  readonly listPath = `/${PUBLIC_TOURNAMENTS_ROUTE}`;
  /** Last live draw update: the schedule tab reloads with it, so results and moves show up without a reload. */
  readonly drawUpdatedAt = this.liveDraw.updatedAt;
  readonly tournament = signal<PublicTournament | null>(null);
  readonly state = signal<TournamentDetailState>('loading');
  readonly errorKey = signal('common.unexpectedError');
  readonly activeTab = signal<TournamentTab>('bracket');
  /** Registration info of the loaded tournament; null hides the register block. */
  readonly registration = signal<PublicRegistrationInfo | null>(null);
  readonly registerPath = computed(() => {
    const tournament = this.tournament();
    return tournament ? `${publicTournamentPath(tournament.slug)}/register` : null;
  });
  readonly placesLeftText = computed(() => {
    const placesLeft = this.registration()?.capacity.placesLeft;
    return placesLeft == null ? null : this.i18n.translate('registration.public.placesLeft').replace('{count}', String(placesLeft));
  });
  readonly registrationClosedKey = computed(() =>
    publicRegistrationClosedKey(this.registration()?.state ?? 'ended'));
  readonly confirmedPairsPath = computed(() => {
    const tournament = this.tournament();
    return tournament ? `${publicTournamentPath(tournament.slug)}/confirmed-pairs` : null;
  });
  /** "Closes in 5 days" while open, "Opens tomorrow" before the window; null without a date or once it ended. */
  readonly registrationCountdown = computed<RegistrationCountdown | null>(() => {
    const info = this.registration();
    if (!info) return null;
    if (info.isOpen) {
      const days = daysUntil(info.closesOn, new Date());
      if (days == null || days < 0) return null;
      if (days === 0) return { key: 'publicTournaments.registration.closesToday', count: 0 };
      if (days === 1) return { key: 'publicTournaments.registration.closesTomorrow', count: 1 };
      return { key: 'publicTournaments.registration.closesIn', count: days };
    }
    if (info.state === 'notStarted') {
      const days = daysUntil(info.opensOn, new Date());
      if (days == null || days < 1) return null;
      if (days === 1) return { key: 'publicTournaments.registration.opensTomorrow', count: 1 };
      return { key: 'publicTournaments.registration.opensIn', count: days };
    }
    return null;
  });
  readonly registrationCountdownText = computed(() => {
    const countdown = this.registrationCountdown();
    return countdown ? this.i18n.translate(countdown.key).replace('{count}', String(countdown.count)) : null;
  });

  readonly tabs: TournamentTabDefinition[] = [
    { id: 'bracket', icon: 'account_tree', labelKey: 'tournaments.tab.bracket', comingSoonKey: 'publicTournaments.comingSoon.bracket' },
    { id: 'results', icon: 'scoreboard', labelKey: 'tournaments.tab.results', comingSoonKey: 'publicTournaments.comingSoon.results' },
    {
      id: 'schedule', icon: 'event_note', labelKey: 'tournaments.tab.schedule', shortLabelKey: 'tournaments.tab.scheduleShort',
      comingSoonKey: 'publicTournaments.schedule.empty'
    },
    {
      id: 'participants', icon: 'groups', labelKey: 'tournaments.tab.participants', shortLabelKey: 'tournaments.tab.participantsShort',
      comingSoonKey: 'publicTournaments.comingSoon.participants'
    }
  ];

  readonly activeTabDefinition = computed(() => this.tabs.find(tab => tab.id === this.activeTab()) ?? this.tabs[0]);
  /** The draw and results tabs show the published draw; participants are not public yet. */
  readonly showsDraw = computed(() => this.activeTab() === 'bracket' || this.activeTab() === 'results');

  readonly modalityName = computed(() => {
    const modality = this.tournament()?.modality;
    return modality ? (localizedPublicName(modality, this.i18n.locale()) ?? modality.key) : null;
  });
  /** A teams tournament names its places, fee and confirmed list after teams (teams S1). */
  readonly isTeamTournament = computed(() => isPublicTeamTournament(this.tournament()));
  readonly heroImage = computed(() => this.tournament()?.coverImageUrl || this.tournament()?.imageUrl || null);

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      this.slug = params.get('slug') ?? '';
      this.liveDraw.stop();
      void this.load();
    });
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const tab = this.tabs.find(definition => definition.id === params.get(PUBLIC_TOURNAMENT_TAB_PARAM));
      if (tab) this.activeTab.set(tab.id);
    });
  }

  async load(): Promise<void> {
    const requestId = ++this.requestId;
    this.state.set('loading');
    this.registration.set(null);
    try {
      const tournament = await this.publicTournaments.getBySlug(this.slug);
      if (requestId !== this.requestId) return;
      this.tournament.set(tournament);
      this.state.set(tournament ? 'loaded' : 'notFound');
      if (tournament) {
        this.liveDraw.start(this.slug);
        void this.loadRegistration(requestId);
      }
    } catch (error) {
      if (requestId !== this.requestId) return;
      this.tournament.set(null);
      this.errorKey.set(error instanceof Error ? error.message : 'common.unexpectedError');
      this.state.set('error');
    }
  }

  /** The register block is optional: a failure only hides it. */
  private async loadRegistration(requestId: number): Promise<void> {
    try {
      const info = await this.registrations.getInfo(this.slug);
      if (requestId === this.requestId) this.registration.set(info);
    } catch {
      if (requestId === this.requestId) this.registration.set(null);
    }
  }

  setTab(tab: TournamentTab): void {
    this.activeTab.set(tab);
  }
}
