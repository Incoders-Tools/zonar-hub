import { Component, inject, signal, computed, OnDestroy, effect, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { TranslatePluralPipe } from '../../../../shared/pipes/translate-plural.pipe';
import { MatIcon } from '@angular/material/icon';
import { DataTableColumn } from '../../../../shared/components/data-table/data-table.component';
import { ZhCollectionRowAction, ZhCollectionViewComponent } from '../../../../shared/components/zh-collection-view/zh-collection-view.component';
import { ZH_LIST_CARD } from '../../../../shared/components/zh-list-card/zh-list-card.component';
import { FilterPanelComponent, FilterField, SortOption } from '../../../../shared/components/filter-panel/filter-panel.component';
import { ConfirmDialogComponent } from '../../../../shared/components/confirm-dialog/confirm-dialog.component';
import { AsyncButtonComponent } from '../../../../shared/components/async-button/async-button.component';
import { ZhFormActionsComponent } from '../../../../shared/components/zh-form-actions/zh-form-actions.component';
import { FileImporterComponent } from '../../../../shared/components/file-importer/file-importer.component';
import { HelpButtonComponent, HelpSection } from '../../../../shared/components/help-button/help-button.component';
import { ZhTournamentPickerComponent } from '../../../../shared/components/zh-tournament-picker/zh-tournament-picker.component';
import { EmptyStateComponent } from '../../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../../shared/components/status-badge/status-badge.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { FormatDatePipe } from '../../../../shared/pipes/format-date.pipe';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { AdminTournamentSelectionService } from '../../../../core/services/admin-tournament-selection.service';
import { SportService } from '../../../../core/services/sport.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { PublicTournamentLinkService, publicConfirmedPairsPath } from '../../../../core/services/public-tournament-link.service';
import {
  DRAW_IMPORT_CONFIRMED,
  DRAW_IMPORT_QUERY_PARAM,
  DRAW_MIN_PARTICIPANTS
} from '../../../../core/services/draw-participant-entries';
import {
  REGISTRATION_STATUS_GROUPS,
  RegistrationFacadeService,
  RegistrationStatusGroup
} from './registration-facade.service';
import { RegistrationFormPanelComponent } from './registration-form-panel/registration-form-panel.component';
import {
  RegistrationPaymentStatus,
  RegistrationSeedAssignment,
  RegistrationSeedIssue,
  RegistrationUnit,
  RegistrationWindowStatus,
  TeamMember,
  TournamentRegistration,
  TournamentRegistrationStatus,
  allowedManualPayments,
  allowedRegistrationTransitions,
  registrationSeedIssues,
  registrationUnitOf,
  registrationWindowStatus
} from '../../../../core/models';
import {
  ParticipantAvailability,
  RegistrationAvailabilityWindow,
  availabilityCompactText,
  availabilityWeekday,
  isWholeDayWindow
} from '../../../../core/models/registration-availability.model';
import { TournamentService } from '../../../../core/services/tournament.service';
import { SocialSharePreviewComponent, SocialSharePayload } from '../../../../shared/components/social-share-preview/social-share-preview.component';
import { ChatbotBubbleComponent, ChatbotMode } from '../../../../shared/components/chatbot-bubble/chatbot-bubble.component';

/** Tabs of the workspace; the in-memory registration tokens tab was removed (S1). */
export type AdminRegistrationsTab = 'list' | 'seeds' | 'importer' | 'agent';

/** Tabs of the main work, before the secondary assistant tab. */
const PRIMARY_TABS: AdminRegistrationsTab[] = ['list', 'seeds', 'importer'];
const TABS: AdminRegistrationsTab[] = [...PRIMARY_TABS, 'agent'];

/** Scope of the remembered tournament (`AdminTournamentSelectionService`). */
export const REGISTRATIONS_SELECTION_SCOPE = 'registrations';

/**
 * Row actions of the list: the registration detail, the D2 transitions (cancel is "Dar de baja la pareja", S3), the
 * manual payment marks, the explanation of a full tournament and share.
 */
export type RegistrationRowAction =
  'details' | 'confirm' | 'confirmBlocked' | 'waitlist' | 'reject' | 'cancel' | 'markPaid' | 'markRefunded' | 'share';

/** Actions that cannot be undone from this screen; they run only after the confirm-dialog. */
export type DestructiveRegistrationAction = 'reject' | 'cancel' | 'markRefunded';

/** Tournament-level actions of the header (S1); each runs only after its confirm-dialog. */
export type WorkspaceAction = 'makePublic' | 'close' | 'reopen' | 'generateDraw';

const DESTRUCTIVE_ACTIONS: ReadonlySet<string> = new Set<DestructiveRegistrationAction>(['reject', 'cancel', 'markRefunded']);

const PAYMENT_STATUSES: RegistrationPaymentStatus[] = ['notRequired', 'pending', 'paid', 'refunded', 'failed'];

/** Shared pill variants (`data-table` pills and the `zh-list-card` status pill). */
const STATUS_VARIANTS: Record<TournamentRegistrationStatus, string> = {
  pending: 'warning', confirmed: 'active', waitlisted: 'info', rejected: 'danger', cancelled: 'inactive'
};
const PAYMENT_VARIANTS: Record<RegistrationPaymentStatus, string> = {
  notRequired: 'inactive', pending: 'warning', paid: 'active', refunded: 'info', failed: 'danger'
};

/** `app-status-badge` statuses of the detail chips. */
const STATUS_BADGES: Record<TournamentRegistrationStatus, string> = {
  pending: 'warning', confirmed: 'success', waitlisted: 'info', rejected: 'danger', cancelled: 'draft'
};
const PAYMENT_BADGES: Record<RegistrationPaymentStatus, string> = {
  notRequired: 'draft', pending: 'warning', paid: 'success', refunded: 'info', failed: 'danger'
};

/** Columns of the list; a teams tournament replaces the participants with the team columns. */
const BASE_LIST_COLUMNS: DataTableColumn[] = [
  { key: 'participantsDisplay', labelKey: 'registrations.column.participants', sortable: true },
  { key: 'statusLabel', labelKey: 'registrations.column.status', sortable: true, renderType: 'pill', translate: true, pillVariantKey: 'statusVariant' },
  { key: 'paymentLabel', labelKey: 'registrations.column.payment', sortable: true, renderType: 'pill', translate: true, pillVariantKey: 'paymentVariant' },
  { key: 'genderReviewLabel', labelKey: 'registrations.column.review', renderType: 'pill', translate: true, pillVariantKey: 'genderReviewVariant' },
  { key: 'pendingPlayersLabel', labelKey: 'registrations.column.pendingPlayers', renderType: 'pill', translate: true, pillVariantKey: 'pendingPlayersVariant' },
  { key: 'availabilityDisplay', labelKey: 'registrations.column.availability' },
  { key: 'seedDisplay', labelKey: 'registrations.column.seed', sortable: true },
  { key: 'sourceLabel', labelKey: 'registrations.column.source', sortable: true, translate: true },
  { key: 'createdAt', labelKey: 'registrations.column.registeredAt', sortable: true, renderType: 'date' }
];

/** `app-status-badge` statuses of the registration window chip. */
const WINDOW_BADGES: Record<RegistrationWindowStatus, string> = {
  open: 'success', notStarted: 'info', ended: 'draft', closed: 'danger'
};

interface RegistrationRow extends Record<string, unknown> {
  id: string;
  /** The players of the registration, or the team name in a teams tournament. */
  participantsDisplay: string;
  /** "7 integrantes" for a team registration, else empty. */
  teamMembersDisplay: string;
  /** `registrations.team.pendingBadge` while the team is pending approval (teams S1), else empty. */
  teamPendingLabel: string;
  teamPendingVariant: string;
  clubs: string;
  status: TournamentRegistrationStatus;
  statusLabel: string;
  statusVariant: string;
  paymentStatus: RegistrationPaymentStatus;
  paymentLabel: string;
  paymentVariant: string;
  /** `registrations.genderReview.badge` when the API holds the registration for a gender review (S4), else empty. */
  genderReviewLabel: string;
  genderReviewVariant: string;
  /** `registrations.pendingPlayer.badge` when a participant is still pending approval (registration-experience S2), else empty. */
  pendingPlayersLabel: string;
  pendingPlayersVariant: string;
  /** Names of the participants pending approval, joined like `participantsDisplay`. */
  pendingPlayerNames: string;
  /** "Disponibles: Vie 18–23, Sáb 9–13", "No pueden: Dom" or "Sin indicar" (S5). */
  availabilityDisplay: string;
  /** `event_available`, `event_busy` or `event` for the card fact. */
  availabilityIcon: string;
  sourceLabel: string;
  seedDisplay: string;
  contactEmail: string;
  notes: string;
  createdAt: string;
}

type SeedRow = FormGroup<{ registrationId: FormControl<string>; seedRank: FormControl<number | null> }>;

function interpolate(template: string, params: Record<string, string | number>): string {
  return template.replace(/\{(\w+)\}/g, (match, name: string) => (name in params ? String(params[name]) : match));
}

/** Empty input or a number: what a number input gives the form control. */
function toRank(value: unknown): number | null {
  return value == null || value === '' ? null : Number(value);
}

/**
 * Registrations workspace of one tournament (S1, S4). A compact header shows the tournament, its registration window,
 * places and public state with the tournament actions: new registration (side sheet), close or reopen public sign-ups,
 * make it public and share its registration link, and generate the draw. Below, the list split in status segments with
 * the D2 transitions and D5 payment marks per row, then the seeds of the confirmed registrations, the importer and the
 * assistant. Destructive and tournament-level actions run only after the confirm-dialog.
 *
 * Registration-and-admin-polish S9, S10: the tournament is chosen with the shared search picker at the top (the last
 * one is remembered per organization), its header sits right under it and the tabs appear once a tournament is
 * chosen, the assistant last and secondary. S3: "Dar de baja la pareja" (the cancel transition) frees the players.
 * S5: each registration shows its availability, in full in the detail side sheet.
 *
 * Teams S1: a teams tournament lists teams (name, member count, a badge while the team is pending approval) instead of
 * players, and the detail side sheet reads the team's members; the admin create picks a team.
 */
@Component({
  selector: 'app-admin-registrations-page',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    TranslatePipe,
    TranslatePluralPipe,
    MatIcon,
    ZhCollectionViewComponent,
    ...ZH_LIST_CARD,
    FormatDatePipe,
    FilterPanelComponent,
    ConfirmDialogComponent,
    AsyncButtonComponent,
    ZhFormActionsComponent,
    FileImporterComponent,
    HelpButtonComponent,
    ZhTournamentPickerComponent,
    EmptyStateComponent,
    StatusBadgeComponent,
    RegistrationFormPanelComponent,
    SocialSharePreviewComponent,
    ChatbotBubbleComponent
  ],
  providers: [RegistrationFacadeService],
  templateUrl: './admin-registrations-page.component.html',
  styleUrl: './admin-registrations-page.component.scss'
})
export class AdminRegistrationsPageComponent implements OnDestroy {
  readonly facade = inject(RegistrationFacadeService);
  private readonly tournamentService = inject(TournamentService);
  private readonly activeOrg = inject(ActiveOrganizationService);
  private readonly selectionMemory = inject(AdminTournamentSelectionService);
  private readonly sportService = inject(SportService);
  private readonly notifications = inject(NotificationService);
  private readonly i18n = inject(I18nService);
  private readonly publicLink = inject(PublicTournamentLinkService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  /** Formats the share-image date with the user's date format. */
  private readonly formatDate = new FormatDatePipe();
  /** UTC calendar day the API compares the registration window with. */
  private readonly today = new Date().toISOString().slice(0, 10);

  /** Tournament whose registrations are shown. */
  readonly tournamentControl = new FormControl('', { nonNullable: true });

  /** Seed rank inputs, one per confirmed registration. */
  readonly seedsForm = new FormArray<SeedRow>([]);
  private readonly seedValues = signal<RegistrationSeedAssignment[]>([]);
  /** The remembered tournament of the organization is still to be restored once the tournaments are read. */
  private readonly restorePending = signal(true);

  constructor() {
    this.tournamentControl.valueChanges.pipe(takeUntilDestroyed()).subscribe(id => {
      this.closeForm();
      this.closeDetail();
      this.pendingAction.set(null);
      this.pendingWorkspaceAction.set(null);
      // A file or preview of the importer belongs to the previous tournament
      this.resetImporter();
      this.facade.clearSeedsError();
      void this.facade.selectTournament(id || null);
    });

    // The tournament belongs to the organization: a new organization starts without a selection
    effect(() => {
      this.activeOrg.organizationChanged();
      untracked(() => {
        this.closeForm();
        this.closeDetail();
        this.pendingAction.set(null);
        this.pendingWorkspaceAction.set(null);
        if (this.tournamentService.tournaments().length === 0) void this.tournamentService.loadTournaments();
        if (this.sportService.sports().length === 0) void this.sportService.loadSports().catch(() => undefined);
        if (this.tournamentControl.value) {
          this.tournamentControl.setValue('');
        } else {
          void this.facade.selectTournament(null);
        }
        this.restorePending.set(true);
      });
    });

    // The organization's last chosen tournament opens again once its tournaments are read (S10)
    effect(() => {
      const tournaments = this.tournaments();
      if (!this.restorePending() || tournaments.length === 0) return;
      untracked(() => {
        this.restorePending.set(false);
        // A link that names the tournament (e.g. from the dashboard) wins over the remembered one
        const linked = this.route.snapshot.queryParamMap.get('tournamentId');
        const remembered = this.selectionMemory.remembered(REGISTRATIONS_SELECTION_SCOPE, this.activeOrg.activeOrganizationId());
        const wanted = [linked, remembered].find(id => !!id && tournaments.some(t => t.id === id));
        if (wanted && !this.tournamentControl.value) {
          this.tournamentControl.setValue(wanted);
        }
      });
    });

    // The seed inputs follow the stored seeds of the confirmed registrations (after every load)
    effect(() => {
      const confirmed = this.facade.confirmedRegistrations();
      untracked(() => this.resetSeeds(confirmed));
    });
    this.seedsForm.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.syncSeedValues());
  }

  /** Tournaments of the active organization (every loaded tournament without one). */
  readonly tournaments = computed(() => {
    const activeOrgId = this.activeOrg.activeOrganizationId();
    const all = this.tournamentService.tournaments();
    return activeOrgId ? all.filter(t => t.organizationId === activeOrgId) : all;
  });

  readonly sports = this.sportService.sports;
  readonly tournamentsLoading = computed(() => !!this.tournamentService.loading?.() && this.tournaments().length === 0);

  readonly selectedTournament = computed(() => {
    const id = this.facade.tournamentId();
    return id ? this.tournaments().find(t => t.id === id) ?? null : null;
  });

  /** Registrations still holding their players, shown next to the chosen tournament in the picker. */
  readonly registrationCounts = computed<Record<string, number>>(() => {
    const id = this.facade.tournamentId();
    const capacity = this.facade.capacity();
    return id && capacity ? { [id]: capacity.confirmed + capacity.pending + capacity.waitlisted } : {};
  });

  /** Player, pair or team: names the "Dar de baja" action and its confirmation. */
  readonly registrationUnit = computed<RegistrationUnit>(() => registrationUnitOf(this.selectedTournament()));

  readonly primaryTabs = PRIMARY_TABS;
  readonly statusBadges = STATUS_BADGES;
  readonly paymentBadges = PAYMENT_BADGES;
  readonly activeTab = signal<AdminRegistrationsTab>('list');
  readonly showFormPanel = signal(false);
  /** Registration shown in the detail side sheet. */
  readonly detailId = signal<string | null>(null);
  readonly detailRegistration = computed(() => {
    const id = this.detailId();
    return id ? this.facade.registrations().find(r => r.id === id) ?? null : null;
  });
  /** Destructive row action waiting for the confirm-dialog. */
  readonly pendingAction = signal<{ action: DestructiveRegistrationAction; registrationId: string } | null>(null);
  /** Tournament action waiting for the confirm-dialog. */
  readonly pendingWorkspaceAction = signal<WorkspaceAction | null>(null);
  /** The tournament is being made public. */
  readonly publishing = signal(false);
  readonly sharePayload = signal<SocialSharePayload | null>(null);

  // ---- Tournament header ----

  /** Category, gender and modality of the tournament, the ones it has. */
  readonly tournamentFacts = computed(() => {
    const tournament = this.selectedTournament();
    return tournament
      ? [tournament.categoryName, tournament.genderLabel, tournament.modalityName].filter((fact): fact is string => !!fact)
      : [];
  });

  readonly windowStatus = computed<RegistrationWindowStatus | null>(() => {
    const tournament = this.selectedTournament();
    return tournament ? registrationWindowStatus(tournament, this.today) : null;
  });

  readonly windowBadge = computed(() => WINDOW_BADGES[this.windowStatus() ?? 'open']);

  /** Public sign-ups no longer arrive: closed by hand or past the last registration day. */
  readonly registrationsClosed = computed(() => this.windowStatus() === 'closed' || this.windowStatus() === 'ended');

  /** "3 / 8" or "3" without a limit; empty until the list is read. */
  readonly confirmedText = computed(() => {
    const capacity = this.facade.capacity();
    if (!capacity) return '';
    return capacity.maxPairs == null ? String(capacity.confirmed) : `${capacity.confirmed} / ${capacity.maxPairs}`;
  });

  readonly isPublic = computed(() => !!this.selectedTournament()?.isPublic);

  /** Public registration link; null while the tournament is private or the API has not assigned its slug yet. */
  readonly registrationUrl = computed(() => {
    const tournament = this.selectedTournament();
    return tournament?.isPublic && tournament.publicSlug ? this.publicLink.registrationUrl(tournament.publicSlug) : null;
  });

  readonly confirmedPairsPath = computed(() => {
    const tournament = this.selectedTournament();
    return tournament?.isPublic && tournament.publicSlug ? publicConfirmedPairsPath(tournament.publicSlug) : null;
  });

  /** The draw needs at least two confirmed registrations. */
  readonly canGenerateDraw = computed(() => this.facade.confirmedRegistrations().length >= DRAW_MIN_PARTICIPANTS);

  readonly pendingWorkspaceKeys = computed(() => {
    const action = this.pendingWorkspaceAction();
    if (!action) return null;
    const base = `registrations.workspace.confirm.${action}`;
    return {
      title: `${base}.title`,
      message: `${base}.message`,
      warning: `${base}.warning`,
      confirm: `registrations.workspace.action.${action}`
    };
  });

  // ---- Importer state ----
  readonly importerFile = signal<File | null>(null);
  readonly importerFileName = signal('');
  readonly importerProcessing = signal(false);
  readonly importerImporting = signal(false);
  readonly importerPreview = signal<Record<string, unknown>[]>([]);
  readonly importerDone = signal(false);
  /** The importer works on the page's tournament; it has no selector of its own. */
  readonly importerTournamentId = computed(() => this.selectedTournament()?.id ?? '');
  readonly importerError = signal('');

  // ---- Agent tab state ----
  readonly showEmbeddedChat = signal(false);
  readonly chatbotMode = signal<ChatbotMode>('floating');

  readonly helpSections: HelpSection[] = [
    { titleKey: 'registrations.help.section1Title', contentKey: 'registrations.help.section1Text' },
    { titleKey: 'registrations.help.publicTitle', contentKey: 'registrations.help.publicText' },
    { titleKey: 'registrations.help.statusesTitle', contentKey: 'registrations.help.statusesText' },
    { titleKey: 'registrations.help.capacityTitle', contentKey: 'registrations.help.capacityText' },
    { titleKey: 'registrations.help.seedsTitle', contentKey: 'registrations.help.seedsText' },
    { titleKey: 'registrations.help.drawTitle', contentKey: 'registrations.help.drawText' },
    { titleKey: 'registrations.help.paymentTitle', contentKey: 'registrations.help.paymentText' },
    { titleKey: 'registrations.help.genderReviewTitle', contentKey: 'registrations.help.genderReviewText' },
    { titleKey: 'registrations.help.pendingPlayersTitle', contentKey: 'registrations.help.pendingPlayersText' },
    { titleKey: 'registrations.help.withdrawTitle', contentKey: 'registrations.help.withdrawText' },
    { titleKey: 'registrations.help.availabilityTitle', contentKey: 'registrations.help.availabilityText' },
    { titleKey: 'registrations.help.teamsTitle', contentKey: 'registrations.help.teamsText' },
    { titleKey: 'registrations.help.concurrencyTitle', contentKey: 'registrations.help.concurrencyText' },
    { titleKey: 'registrations.help.section2Title', contentKey: 'registrations.help.section2Text' }
  ];

  // ---- List ----

  readonly statusGroups = REGISTRATION_STATUS_GROUPS;

  /** Teams tournaments name the team, count its members and mark a team still pending approval (teams S1). */
  readonly isTeamTournament = computed(() => this.registrationUnit() === 'team');

  readonly listColumns = computed<DataTableColumn[]>(() => this.isTeamTournament()
    ? [
      { key: 'participantsDisplay', labelKey: 'registrations.column.team', sortable: true },
      { key: 'teamMembersDisplay', labelKey: 'registrations.column.members' },
      { key: 'teamPendingLabel', labelKey: 'registrations.column.teamReview', renderType: 'pill', translate: true, pillVariantKey: 'teamPendingVariant' },
      ...BASE_LIST_COLUMNS.slice(1)
    ]
    : BASE_LIST_COLUMNS);

  private readonly actions: Record<RegistrationRowAction, ZhCollectionRowAction> = {
    details: { icon: 'visibility', labelKey: 'registrations.action.details', action: 'details', variant: 'default' },
    confirm: { icon: 'check_circle', labelKey: 'registrations.action.confirm', action: 'confirm', variant: 'primary' },
    confirmBlocked: { icon: 'block', labelKey: 'registrations.action.confirmFull', action: 'confirmBlocked', variant: 'default' },
    waitlist: { icon: 'hourglass_top', labelKey: 'registrations.action.waitlist', action: 'waitlist', variant: 'default' },
    reject: { icon: 'thumb_down', labelKey: 'registrations.action.reject', action: 'reject', variant: 'danger' },
    cancel: { icon: 'person_remove', labelKey: 'registrations.action.withdraw.pair', action: 'cancel', variant: 'danger' },
    markPaid: { icon: 'payments', labelKey: 'registrations.action.markPaid', action: 'markPaid', variant: 'default' },
    markRefunded: { icon: 'undo', labelKey: 'registrations.action.markRefunded', action: 'markRefunded', variant: 'warn' },
    share: { icon: 'share', labelKey: 'share.label', action: 'share', variant: 'default' }
  };

  /** "Dar de baja la pareja", "... al jugador" or "... al equipo" (S3). */
  private readonly withdrawAction = computed<ZhCollectionRowAction>(() =>
    ({ ...this.actions.cancel, labelKey: `registrations.action.withdraw.${this.registrationUnit()}` }));

  /** Every action a row may show; `listRowActionsFilter` narrows them to the row's status and payment. */
  readonly listRowActions = computed(() => Object.values({ ...this.actions, cancel: this.withdrawAction() }));

  /** Detail, D2 transitions of the status (confirm becomes its explanation while full), the D5 payment marks, share. */
  readonly listRowActionsFilter = (row: Pick<RegistrationRow, 'status' | 'paymentStatus'>): ZhCollectionRowAction[] =>
    [this.actions.details, ...this.registrationActions(row), this.actions.share];

  /** Transitions and payment marks the registration allows, the ones the detail side sheet offers too. */
  registrationActions(row: Pick<RegistrationRow, 'status' | 'paymentStatus'>): ZhCollectionRowAction[] {
    const transitions = allowedRegistrationTransitions(row.status).map(t =>
      t === 'confirm' && this.facade.capacityFull() ? this.actions.confirmBlocked
        : t === 'cancel' ? this.withdrawAction() : this.actions[t]);
    const payments = allowedManualPayments(row.paymentStatus).map(p =>
      p === 'paid' ? this.actions.markPaid : this.actions.markRefunded);
    return [...transitions, ...payments];
  }

  /** Status lives in the segments above the list; the panel keeps the search and the payment. */
  readonly filterFields: FilterField[] = [
    { key: 'search', labelKey: 'registrations.filter.search', type: 'text' },
    {
      key: 'paymentStatus', labelKey: 'registrations.filter.payment', type: 'select',
      options: PAYMENT_STATUSES.map(value => ({ value, labelKey: `registrations.payment.${value}` }))
    }
  ];

  readonly listSortOptions: SortOption[] = [
    { key: 'participantsDisplay', labelKey: 'registrations.column.participants' },
    { key: 'createdAt', labelKey: 'registrations.column.registeredAt' },
    { key: 'statusLabel', labelKey: 'registrations.column.status' },
    { key: 'paymentLabel', labelKey: 'registrations.column.payment' }
  ];

  readonly tableData = computed<RegistrationRow[]>(() =>
    this.facade.filteredRegistrations().map(r => {
      const pendingPlayers = this.facade.pendingParticipants(r);
      return {
        id: r.id,
        participantsDisplay: participantsOf(r),
        teamMembersDisplay: r.team ? this.i18n.plural('registrations.team.memberCount', r.team.memberCount) : '',
        teamPendingLabel: r.team?.status === 'pending_approval' ? 'registrations.team.pendingBadge' : '',
        teamPendingVariant: 'warning',
        clubs: [...new Set(r.participants.map(p => p.club).filter((club): club is string => !!club))].join(', '),
        status: r.status,
        statusLabel: `registrations.status.${r.status}`,
        statusVariant: STATUS_VARIANTS[r.status] ?? 'neutral',
        paymentStatus: r.paymentStatus,
        paymentLabel: `registrations.payment.${r.paymentStatus}`,
        paymentVariant: PAYMENT_VARIANTS[r.paymentStatus] ?? 'neutral',
        genderReviewLabel: r.requiresGenderReview ? 'registrations.genderReview.badge' : '',
        genderReviewVariant: 'warning',
        pendingPlayersLabel: pendingPlayers.length ? 'registrations.pendingPlayer.badge' : '',
        pendingPlayersVariant: 'info',
        pendingPlayerNames: pendingPlayers.map(p => p.displayName).join(' / '),
        availabilityDisplay: this.availabilityText(r.availability),
        availabilityIcon: r.availability ? (r.availability.kind === 'available' ? 'event_available' : 'event_busy') : 'event',
        sourceLabel: `registrations.source.${r.source}`,
        seedDisplay: r.seedRank == null ? '' : `#${r.seedRank}`,
        contactEmail: r.contactEmail ?? '',
        notes: r.notes ?? '',
        createdAt: r.createdAt
      };
    })
  );

  /** Some listed registration still has a player pending approval: confirming it approves that player. */
  readonly hasPendingPlayers = computed(() => this.tableData().some(row => !!row.pendingPlayersLabel));

  readonly pendingActionKeys = computed(() => {
    const pending = this.pendingAction();
    if (!pending) return null;
    if (pending.action === 'cancel') {
      // "Dar de baja la pareja": names the participants and explains that they are freed (S3)
      const unit = this.registrationUnit();
      const base = `registrations.confirmAction.withdraw.${unit}`;
      const registration = this.findRegistration(pending.registrationId);
      return {
        title: `${base}.title`,
        message: interpolate(this.i18n.translate(`${base}.message`), { names: registration ? participantsOf(registration) : '' }),
        warning: 'registrations.confirmAction.withdraw.warning',
        confirm: `registrations.action.withdraw.${unit}`
      };
    }
    const base = `registrations.confirmAction.${pending.action}`;
    return {
      title: `${base}.title`,
      message: `${base}.message`,
      warning: `${base}.warning`,
      confirm: `registrations.action.${pending.action}`
    };
  });

  // ---- Seeds ----

  /** Issues of the typed ranks against the seeds rules of the API, by registration id. */
  readonly seedIssues = computed<Record<string, RegistrationSeedIssue>>(() =>
    registrationSeedIssues(this.seedValues(), this.facade.confirmedRegistrations().length));

  /** Typed ranks differ from the stored ones. */
  readonly seedsDirty = computed(() => {
    const stored = new Map(this.facade.confirmedRegistrations().map(r => [r.id, r.seedRank]));
    return this.seedValues().some(seed => (stored.get(seed.registrationId) ?? null) !== seed.seedRank);
  });

  readonly canSaveSeeds = computed(() =>
    this.seedsDirty() && Object.keys(this.seedIssues()).length === 0 && !this.facade.seedsSaving());

  readonly hasSeeds = computed(() => this.seedValues().some(seed => seed.seedRank != null));

  ngOnDestroy(): void {
    if (this.chatbotMode() === 'embedded') {
      window.dispatchEvent(new CustomEvent('zh-switch-chatbot-mode', {
        detail: { mode: 'floating', source: 'registrations' }
      }));
    }
  }

  /** Arrow keys, Home and End move between the tabs (WAI-ARIA tabs with automatic activation). */
  onTabKeydown(event: KeyboardEvent): void {
    const index = TABS.indexOf(this.activeTab());
    const next = event.key === 'ArrowRight' ? (index + 1) % TABS.length
      : event.key === 'ArrowLeft' ? (index - 1 + TABS.length) % TABS.length
        : event.key === 'Home' ? 0
          : event.key === 'End' ? TABS.length - 1 : -1;
    if (next < 0) return;
    event.preventDefault();
    this.setTab(TABS[next]);
    const list = (event.currentTarget as HTMLElement | null);
    list?.querySelector<HTMLElement>(`[data-tab="${TABS[next]}"]`)?.focus();
  }

  /** The picker chose a tournament: the page shows it and remembers it for the organization (S10). */
  onTournamentPicked(tournamentId: string): void {
    this.selectionMemory.remember(REGISTRATIONS_SELECTION_SCOPE, this.activeOrg.activeOrganizationId(), tournamentId);
    if (this.tournamentControl.value !== tournamentId) this.tournamentControl.setValue(tournamentId);
  }

  setTab(tab: AdminRegistrationsTab): void {
    this.activeTab.set(tab);
    if (tab !== 'agent') {
      this.showEmbeddedChat.set(false);
      if (this.chatbotMode() === 'embedded') {
        this.chatbotMode.set('floating');
        window.dispatchEvent(new CustomEvent('zh-switch-chatbot-mode', {
          detail: { mode: 'floating', source: 'registrations' }
        }));
      }
    }
  }

  selectStatusGroup(group: RegistrationStatusGroup): void {
    this.facade.selectStatusGroup(group);
  }

  onFiltersApplied(filters: Record<string, string>): void {
    void this.facade.applyFilters({
      search: filters['search']?.trim() || undefined,
      paymentStatus: (filters['paymentStatus'] || undefined) as RegistrationPaymentStatus | undefined
    });
  }

  onFiltersCleared(): void {
    void this.facade.clearFilters();
  }

  onRowActionClicked(event: { action: string; row: RegistrationRow }): void {
    this.runAction(event.action as RegistrationRowAction, event.row.id);
  }

  /** A row action or the same action from the detail side sheet. */
  runAction(action: RegistrationRowAction, registrationId: string): void {
    const registration = this.findRegistration(registrationId);
    if (!registration) return;
    if (action === 'details') {
      this.detailId.set(registration.id);
      // The registration names its team; the members are read from the team (teams S1)
      if (registration.team) {
        void this.facade.loadTeamDetail(registration.team.id);
      } else {
        this.facade.clearTeamDetail();
      }
    } else if (DESTRUCTIVE_ACTIONS.has(action)) {
      this.pendingAction.set({ action: action as DestructiveRegistrationAction, registrationId: registration.id });
    } else if (action === 'confirm' || action === 'waitlist') {
      void this.facade.transition(registration, action);
    } else if (action === 'markPaid') {
      void this.facade.setPayment(registration, 'paid');
    } else if (action === 'confirmBlocked') {
      this.notifications.warning(this.i18n.translate('registrations.capacity.fullExplanation'));
    } else if (action === 'share') {
      const row = this.tableData().find(r => r.id === registration.id);
      if (row) this.openShare(row);
    }
  }

  closeDetail(): void {
    this.detailId.set(null);
    this.facade.clearTeamDetail();
  }

  /** Members of the team of the open registration, once read for that team. */
  teamMembersOf(registration: TournamentRegistration): TeamMember[] | null {
    const detail = this.facade.teamDetail();
    return registration.team && detail?.teamId === registration.team.id ? detail.members : null;
  }

  teamMembersLoading(registration: TournamentRegistration): boolean {
    const detail = this.facade.teamDetail();
    return !!registration.team && detail?.teamId === registration.team.id && detail.loading;
  }

  // ---- Availability (S5) ----

  /** "Disponibles: Vie 18–23, Sáb 9–13", "No pueden: Dom", or "Sin indicar" without availability. */
  availabilityText(availability: ParticipantAvailability | null): string {
    if (!availability || availability.windows.length === 0) return this.i18n.translate('registrations.availability.none');
    const days = availabilityCompactText(availability.windows, day => this.i18n.translate(`availability.weekday.short.${day}`));
    return `${this.i18n.translate(`registrations.availability.${availability.kind}`)}: ${days}`;
  }

  /** Day and hours of one window for the detail: "Viernes 06/12 · 18:00–23:00" or "Domingo 08/12 · Todo el día". */
  availabilityWindowText(window: RegistrationAvailabilityWindow): string {
    const day = `${this.i18n.translate(`availability.weekday.long.${availabilityWeekday(window.date)}`)} ${window.date.slice(8, 10)}/${window.date.slice(5, 7)}`;
    const hours = isWholeDayWindow(window) ? this.i18n.translate('registrations.availability.wholeDay') : `${window.start}–${window.end}`;
    return `${day} · ${hours}`;
  }

  sortedWindows(availability: ParticipantAvailability): RegistrationAvailabilityWindow[] {
    return [...availability.windows].sort((a, b) => a.date.localeCompare(b.date) || a.start.localeCompare(b.start));
  }

  participantsText(registration: TournamentRegistration): string {
    return participantsOf(registration);
  }

  isPendingPlayer(playerId: string): boolean {
    return this.facade.pendingPlayerIds().has(playerId);
  }

  async onPendingActionConfirmed(): Promise<void> {
    const pending = this.pendingAction();
    const registration = pending ? this.findRegistration(pending.registrationId) : undefined;
    if (!pending || !registration) {
      this.pendingAction.set(null);
      return;
    }
    if (pending.action === 'markRefunded') {
      await this.facade.setPayment(registration, 'refunded');
    } else if (await this.facade.transition(registration, pending.action)) {
      // A rejected or withdrawn registration leaves the detail: nothing is left to act on
      this.closeDetail();
    }
    this.pendingAction.set(null);
  }

  onPendingActionCancelled(): void {
    this.pendingAction.set(null);
  }

  openCreate(): void {
    if (!this.selectedTournament()) return;
    this.closeDetail();
    this.showFormPanel.set(true);
  }

  closeForm(): void {
    this.showFormPanel.set(false);
  }

  onFormSaved(): void {
    this.closeForm();
  }

  // ---- Tournament actions ----

  requestWorkspaceAction(action: WorkspaceAction): void {
    if (!this.selectedTournament()) return;
    // A tournament whose sign-ups are over goes straight to the draw
    if (action === 'generateDraw' && this.registrationsClosed()) {
      if (this.canGenerateDraw()) void this.goToDraw();
      return;
    }
    this.pendingWorkspaceAction.set(action);
  }

  async onWorkspaceActionConfirmed(): Promise<void> {
    const action = this.pendingWorkspaceAction();
    if (!action) return;
    if (action === 'makePublic') {
      await this.makePublic();
    } else if (action === 'close' || action === 'reopen') {
      await this.changeWindow(action);
    } else {
      await this.goToDraw();
    }
    this.pendingWorkspaceAction.set(null);
  }

  onWorkspaceActionCancelled(): void {
    this.pendingWorkspaceAction.set(null);
  }

  copyRegistrationLink(): void {
    const slug = this.selectedTournament()?.publicSlug;
    if (slug) void this.publicLink.copyRegistrationUrl(slug);
  }

  private async makePublic(): Promise<void> {
    const tournament = this.selectedTournament();
    if (!tournament || tournament.isPublic || this.publishing()) return;
    this.publishing.set(true);
    try {
      await this.tournamentService.saveTournament({ id: tournament.id, isPublic: true });
      this.notifications.success(this.i18n.translate('registrations.public.feedback.published'));
    } catch (error) {
      this.notifications.error(this.i18n.translate(errorKey(error)));
    } finally {
      this.publishing.set(false);
    }
  }

  private async changeWindow(action: 'close' | 'reopen'): Promise<void> {
    const tournament = this.selectedTournament();
    if (!tournament) return;
    const changed = action === 'close'
      ? await this.facade.closeRegistrations()
      : await this.facade.reopenRegistrations();
    if (!changed) return;
    try {
      await this.tournamentService.refreshTournament(tournament.id);
    } catch (error) {
      this.notifications.error(this.i18n.translate(errorKey(error)));
    }
  }

  /** Opens the draw planner of the tournament, which imports the confirmed registrations with their seeds. */
  private async goToDraw(): Promise<void> {
    const tournament = this.selectedTournament();
    if (!tournament || !this.canGenerateDraw()) return;
    await this.router.navigate(['/admin/tournaments', tournament.id, 'draw'], {
      queryParams: { [DRAW_IMPORT_QUERY_PARAM]: DRAW_IMPORT_CONFIRMED }
    });
  }

  // ---- Seeds ----

  seedRows(): SeedRow[] {
    return this.seedsForm.controls;
  }

  seedRegistrationName(registrationId: string): string {
    const registration = this.findRegistration(registrationId);
    return registration ? participantsOf(registration) : '';
  }

  seedIssueText(registrationId: string): string {
    const issue = this.seedIssues()[registrationId];
    return issue
      ? interpolate(this.i18n.translate(`registrations.seeds.issues.${issue}`), { max: this.facade.confirmedRegistrations().length })
      : '';
  }

  seedsHintText(): string {
    return interpolate(this.i18n.translate('registrations.seeds.hint'), { max: this.facade.confirmedRegistrations().length });
  }

  clearSeeds(): void {
    this.seedsForm.controls.forEach(row => row.controls.seedRank.setValue(null));
    this.seedsForm.markAsDirty();
  }

  discardSeeds(): void {
    this.facade.clearSeedsError();
    this.resetSeeds(this.facade.confirmedRegistrations());
  }

  async saveSeeds(): Promise<void> {
    if (!this.canSaveSeeds()) return;
    await this.facade.saveSeeds(this.seedValues());
  }

  private resetSeeds(confirmed: TournamentRegistration[]): void {
    // Seeded first in rank order, then the rest in registration order
    const ordered = [...confirmed].sort((a, b) =>
      (a.seedRank ?? Number.MAX_SAFE_INTEGER) - (b.seedRank ?? Number.MAX_SAFE_INTEGER));
    this.seedsForm.clear({ emitEvent: false });
    ordered.forEach(registration => this.seedsForm.push(new FormGroup({
      registrationId: new FormControl(registration.id, { nonNullable: true }),
      seedRank: new FormControl<number | null>(registration.seedRank)
    }), { emitEvent: false }));
    this.seedsForm.markAsPristine();
    this.syncSeedValues();
  }

  private syncSeedValues(): void {
    this.seedValues.set(this.seedsForm.getRawValue().map(row => ({
      registrationId: row.registrationId,
      seedRank: toRank(row.seedRank)
    })));
  }

  // ---- Share ----

  openShare(row: RegistrationRow): void {
    this.sharePayload.set({
      type: 'registration',
      title: row.participantsDisplay,
      subtitle: this.selectedTournament()?.name ?? '',
      details: [
        { label: this.i18n.translate('share.detail.status'), value: this.i18n.translate(row.statusLabel) },
        { label: this.i18n.translate('share.detail.registeredAt'), value: this.formatDate.transform(row.createdAt) }
      ]
    });
  }

  closeSharePreview(): void {
    this.sharePayload.set(null);
  }

  private findRegistration(id: string): TournamentRegistration | undefined {
    return this.facade.registrations().find(r => r.id === id);
  }

  // ---- Agent tab ----

  openEmbeddedChat(): void {
    this.showEmbeddedChat.set(true);
    this.chatbotMode.set('embedded');

    // Get reference to the main chatbot instance (if visible) and hide it
    window.dispatchEvent(new CustomEvent('zh-switch-chatbot-mode', {
      detail: { mode: 'embedded', source: 'registrations' }
    }));
  }

  /** The tournament chosen in the assistant (S12) becomes the page's tournament too. */
  onAssistantTournamentSelected(tournamentId: string): void {
    if (this.tournaments().some(t => t.id === tournamentId) && this.tournamentControl.value !== tournamentId) {
      this.onTournamentPicked(tournamentId);
    }
  }

  onChatbotModeChanged(mode: ChatbotMode): void {
    if (mode === 'floating') {
      // User closed the embedded chat
      this.showEmbeddedChat.set(false);
      this.chatbotMode.set('floating');

      // Notify main chatbot to restore
      window.dispatchEvent(new CustomEvent('zh-switch-chatbot-mode', {
        detail: { mode: 'floating', source: 'registrations' }
      }));
    }
  }

  // ---- Importer ----

  onImporterFileChange(file: File | null): void {
    this.importerFile.set(file);
    this.importerFileName.set(file?.name ?? '');
    this.importerError.set('');
    this.importerDone.set(false);
    this.importerProcessing.set(false);
    this.importerPreview.set([]);
  }

  async processImporterFile(): Promise<void> {
    if (!this.importerFile() || !this.importerTournamentId() || this.importerProcessing()) return;

    this.importerProcessing.set(true);
    this.importerError.set('');
    this.importerPreview.set([]);

    try {
      // Simulate parsing stage before import confirmation.
      await new Promise(resolve => setTimeout(resolve, 1200));
      this.importerPreview.set([
        { participants: 'García Ana / López Carlos', phone: '+54911000001', availability: 'Sábados y Domingos - Mañana' },
        { participants: 'Martínez Sofía / Rodríguez Juan', phone: '+54911000002', availability: 'Sábados - Todo el día' }
      ]);
    } catch {
      this.importerError.set('registrations.importer.error');
    } finally {
      this.importerProcessing.set(false);
    }
  }

  downloadRegistrationTemplate(): void {
    const tournamentId = this.importerTournamentId();
    const tournament = this.tournamentService.getTournamentById(tournamentId);
    const tournamentName = tournament?.name ?? 'torneo';

    // Build CSV with headers matching registration fields (excluding tournament)
    const headers = ['Jugador 1 - Nombre', 'Jugador 1 - Apellido', 'Jugador 1 - Email', 'Jugador 1 - Teléfono',
                     'Jugador 2 - Nombre', 'Jugador 2 - Apellido', 'Jugador 2 - Email', 'Jugador 2 - Teléfono',
                     'Disponibilidad (días)', 'Disponibilidad (horario)'];
    const example = ['María', 'González', 'maria@ejemplo.com', '+5491100000001',
                     'Carlos', 'López', 'carlos@ejemplo.com', '+5491100000002',
                     'Sábado,Domingo', 'Mañana'];
    const csv = [headers, example].map(row => row.join(',')).join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `plantilla_inscripciones_${tournamentName.toLowerCase().replace(/\s+/g, '_')}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }

  async confirmImport(): Promise<void> {
    if (!this.importerFile() || this.importerPreview().length === 0 || this.importerImporting()) return;
    this.importerImporting.set(true);
    this.importerError.set('');
    try {
      await new Promise(resolve => setTimeout(resolve, 2000));
      this.importerDone.set(true);
      await this.facade.load();
    } catch {
      this.importerError.set('registrations.importer.error');
    } finally {
      this.importerImporting.set(false);
    }
  }

  resetImporter(): void {
    this.importerFile.set(null);
    this.importerFileName.set('');
    this.importerProcessing.set(false);
    this.importerPreview.set([]);
    this.importerDone.set(false);
    this.importerError.set('');
  }
}

/** The team name of a team registration, else its players in slot order. */
function participantsOf(registration: TournamentRegistration): string {
  return registration.team?.name ?? registration.participants.map(p => p.displayName).join(' / ');
}

function errorKey(error: unknown): string {
  return error instanceof Error && error.message ? error.message : 'common.unexpectedError';
}
