import { Component, inject, signal, computed, ElementRef, viewChild, effect, untracked } from '@angular/core';
import { trigger, transition, style, animate } from '@angular/animations';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { FormatDatePipe } from '../../../../shared/pipes/format-date.pipe';
import { DataTableColumn } from '../../../../shared/components/data-table/data-table.component';
import { ZhCollectionRowAction, ZhCollectionViewComponent } from '../../../../shared/components/zh-collection-view/zh-collection-view.component';
import { ZH_LIST_CARD } from '../../../../shared/components/zh-list-card/zh-list-card.component';
import { FilterPanelComponent, FilterField } from '../../../../shared/components/filter-panel/filter-panel.component';
import { ConfirmDialogComponent } from '../../../../shared/components/confirm-dialog/confirm-dialog.component';
import { AsyncButtonComponent } from '../../../../shared/components/async-button/async-button.component';
import { HelpButtonComponent, HelpSection } from '../../../../shared/components/help-button/help-button.component';
import { SportIconComponent } from '../../../../shared/components/sport-icon/sport-icon.component';
import { TEAM_STATUS_FILTERS, TeamFacadeService, TeamReviewDecision, TeamStatusFilter } from './team-facade.service';
import { TeamFormPanelComponent } from './team-form-panel/team-form-panel.component';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { SportIconSource, Team, TeamStatus } from '../../../../core/models';

export interface TeamRow extends Record<string, unknown> {
  id: string;
  name: string;
  sportName: string;
  sportIcon: string;
  sportIconSource: SportIconSource;
  categoryName: string;
  memberCount: number;
  captainName: string;
  isActive: boolean;
  /** Review state (teams S1). */
  reviewStatus: TeamStatus;
  /** When a pending team arrived (ISO); empty for every other team. */
  pendingSince: string;
  statusLabel: string;
  statusVariant: string;
}

/** Pending approval or rejected wins over active/inactive in the status pill. */
const REVIEW_PILLS: Partial<Record<TeamStatus, { label: string; variant: string }>> = {
  pending_approval: { label: 'admin.teams.review.pending', variant: 'warning' },
  rejected: { label: 'admin.teams.review.rejected', variant: 'danger' }
};

/**
 * Teams of the active organization (teams S1, S3): server-paged list with review-state segments, sport filter and
 * search; create and edit in the inline form; approve or reject a team that a public registration created; delete a
 * team that holds no active registration.
 */
@Component({
  selector: 'app-admin-teams-page',
  standalone: true,
  imports: [
    TranslatePipe,
    FormatDatePipe,
    MatIcon,
    ZhCollectionViewComponent,
    ...ZH_LIST_CARD,
    FilterPanelComponent,
    ConfirmDialogComponent,
    AsyncButtonComponent,
    TeamFormPanelComponent,
    HelpButtonComponent,
    SportIconComponent
  ],
  providers: [TeamFacadeService],
  templateUrl: './admin-teams-page.component.html',
  styleUrl: './admin-teams-page.component.scss',
  animations: [
    trigger('slideDown', [
      transition(':enter', [
        style({ height: 0, opacity: 0, overflow: 'hidden' }),
        animate('250ms ease-out', style({ height: '*', opacity: 1 }))
      ]),
      transition(':leave', [
        style({ overflow: 'hidden' }),
        animate('200ms ease-in', style({ height: 0, opacity: 0 }))
      ])
    ])
  ]
})
export class AdminTeamsPageComponent {
  readonly facade = inject(TeamFacadeService);
  private readonly activeOrg = inject(ActiveOrganizationService);

  readonly showFormPanel = signal(false);
  readonly editingTeam = signal<Team | null>(null);
  readonly deletingRow = signal<TeamRow | null>(null);
  /** Approve or reject waiting for its confirmation. */
  readonly reviewRequest = signal<{ decision: TeamReviewDecision; row: TeamRow } | null>(null);
  readonly formPanelRef = viewChild<ElementRef>('formPanel');
  readonly statusFilters = TEAM_STATUS_FILTERS;

  constructor() {
    // Single owner of list loads: once on init and once per active organization change
    effect(() => {
      this.activeOrg.organizationChanged();
      untracked(() => {
        this.closeFormPanel();
        this.deletingRow.set(null);
        this.reviewRequest.set(null);
        this.facade.reset();
      });
    });
  }

  readonly columns: DataTableColumn[] = [
    { key: 'name', labelKey: 'admin.teams.column.name' },
    { key: 'sportName', labelKey: 'admin.teams.column.sport' },
    { key: 'categoryName', labelKey: 'admin.teams.column.category' },
    { key: 'memberCount', labelKey: 'admin.teams.column.players' },
    { key: 'captainName', labelKey: 'admin.teams.column.captain' },
    { key: 'statusLabel', labelKey: 'admin.teams.column.status', renderType: 'pill', translate: true, pillVariantKey: 'statusVariant' },
    { key: 'pendingSince', labelKey: 'admin.teams.column.pendingSince', renderType: 'date' }
  ];

  private readonly editAction: ZhCollectionRowAction = { icon: 'edit', labelKey: 'common.edit', action: 'edit', variant: 'primary' };
  private readonly approveAction: ZhCollectionRowAction = { icon: 'how_to_reg', labelKey: 'admin.teams.action.approve', action: 'approve', variant: 'primary' };
  private readonly rejectAction: ZhCollectionRowAction = { icon: 'block', labelKey: 'admin.teams.action.reject', action: 'reject', variant: 'danger' };
  private readonly deleteAction: ZhCollectionRowAction = { icon: 'delete', labelKey: 'common.delete', action: 'delete', variant: 'danger' };

  /** Every action a row may show; `teamRowActionsFilter` narrows them to the row's status. */
  readonly teamRowActions = [this.editAction, this.approveAction, this.rejectAction, this.deleteAction];

  /** A pending team can be edited, approved, rejected or deleted; any other one edited or deleted. */
  readonly teamRowActionsFilter = (row: TeamRow): ZhCollectionRowAction[] =>
    row.reviewStatus === 'pending_approval'
      ? [this.editAction, this.approveAction, this.rejectAction, this.deleteAction]
      : [this.editAction, this.deleteAction];

  readonly filterFields = computed<FilterField[]>(() => [
    { key: 'search', labelKey: 'admin.teams.filter.search', type: 'text' },
    {
      key: 'sportId', labelKey: 'admin.teams.filter.sport', type: 'select',
      options: this.facade.sports().map(s => ({ value: s.id, labelKey: s.name }))
    }
  ]);

  readonly tableData = computed<TeamRow[]>(() => this.facade.teams().map(t => this.toRow(t)));

  private toRow(team: Team): TeamRow {
    const sport = this.facade.getSport(team.sportId);
    const reviewPill = REVIEW_PILLS[team.status];
    const captain = team.members.find(m => m.isCaptain || m.playerId === team.captainPlayerId);
    return {
      id: team.id,
      name: team.name,
      sportName: sport?.name ?? '',
      sportIcon: sport?.icon ?? '',
      sportIconSource: sport?.iconSource ?? 'unicode',
      categoryName: this.facade.getCategoryName(team.categoryId),
      memberCount: team.members.length,
      captainName: captain?.displayName ?? '',
      isActive: team.isActive,
      reviewStatus: team.status,
      pendingSince: team.status === 'pending_approval' ? team.pendingSince ?? '' : '',
      statusLabel: reviewPill?.label ?? (team.isActive ? 'admin.teams.status.active' : 'admin.teams.status.inactive'),
      statusVariant: reviewPill?.variant ?? (team.isActive ? 'active' : 'inactive')
    };
  }

  readonly helpSections: HelpSection[] = [
    { titleKey: 'admin.teams.help.whatTitle', contentKey: 'admin.teams.help.whatDescription' },
    { titleKey: 'admin.teams.help.fieldsTitle', contentKey: 'admin.teams.help.fieldsDescription' },
    { titleKey: 'admin.teams.help.membershipTitle', contentKey: 'admin.teams.help.membershipDescription' },
    { titleKey: 'admin.teams.help.pendingTitle', contentKey: 'admin.teams.help.pendingDescription' },
    { titleKey: 'admin.teams.help.managementTitle', contentKey: 'admin.teams.help.managementDescription' }
  ];

  onFiltersApplied(filters: Record<string, string>): void {
    this.facade.applyFilters({
      search: filters['search']?.trim() || undefined,
      sportId: filters['sportId'] || undefined
    });
  }

  onFiltersCleared(): void {
    this.facade.clearFilters();
  }

  selectStatus(status: TeamStatusFilter): void {
    this.facade.selectStatus(status);
  }

  onPageChange(page: number): void {
    this.facade.goToPage(page);
  }

  onRowActionClicked(event: { action: string; row: TeamRow }): void {
    if (event.action === 'edit') {
      this.openEdit(event.row);
    } else if (event.action === 'delete') {
      this.deletingRow.set(event.row);
    } else if (event.action === 'approve' || event.action === 'reject') {
      this.reviewRequest.set({ decision: event.action, row: event.row });
    }
  }

  openCreate(): void {
    this.editingTeam.set(null);
    this.showFormPanel.set(true);
    this.scrollToFormPanel();
  }

  openEdit(row: TeamRow): void {
    const team = this.facade.teams().find(t => t.id === row.id);
    if (team) {
      this.editingTeam.set(team);
      this.showFormPanel.set(true);
      this.scrollToFormPanel();
    }
  }

  private scrollToFormPanel(): void {
    setTimeout(() => {
      this.formPanelRef()?.nativeElement?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    });
  }

  closeFormPanel(): void {
    this.showFormPanel.set(false);
    this.editingTeam.set(null);
  }

  /** The dialog closes either way: a refusal (a team in use) is explained by the toast and would fail again. */
  async executeDelete(): Promise<void> {
    const row = this.deletingRow();
    if (!row) return;
    await this.facade.deleteTeam(row.id);
    this.deletingRow.set(null);
  }

  cancelDelete(): void {
    this.deletingRow.set(null);
  }

  async executeReview(): Promise<void> {
    const request = this.reviewRequest();
    if (request && await this.facade.review(request.row.id, request.decision)) {
      this.reviewRequest.set(null);
    }
  }

  cancelReview(): void {
    this.reviewRequest.set(null);
  }
}
