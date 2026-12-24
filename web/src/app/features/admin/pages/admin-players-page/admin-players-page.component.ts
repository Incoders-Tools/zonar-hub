import { Component, inject, signal, OnDestroy, computed, ElementRef, viewChild, effect, untracked } from '@angular/core';
import { trigger, transition, style, animate } from '@angular/animations';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { FormatDatePipe } from '../../../../shared/pipes/format-date.pipe';
import { DataTableColumn, DataTableSort } from '../../../../shared/components/data-table/data-table.component';
import { sortRows } from '../../../../shared/components/data-table/data-table-sort';
import { ZhCollectionRowAction, ZhCollectionViewComponent } from '../../../../shared/components/zh-collection-view/zh-collection-view.component';
import { ZH_LIST_CARD } from '../../../../shared/components/zh-list-card/zh-list-card.component';
import { FilterPanelComponent, FilterField, SortOption, SortRule } from '../../../../shared/components/filter-panel/filter-panel.component';
import { ConfirmDialogComponent } from '../../../../shared/components/confirm-dialog/confirm-dialog.component';
import { AsyncButtonComponent } from '../../../../shared/components/async-button/async-button.component';
import { FileImporterComponent } from '../../../../shared/components/file-importer/file-importer.component';
import { HelpButtonComponent, HelpSection } from '../../../../shared/components/help-button/help-button.component';
import { ChatbotBubbleComponent, ChatbotMode } from '../../../../shared/components/chatbot-bubble/chatbot-bubble.component';
import { PLAYER_STATUS_FILTERS, PlayerFacadeService, PlayerReviewDecision, PlayerStatusFilter } from './player-facade.service';
import { PlayerFormPanelComponent } from './player-form-panel/player-form-panel.component';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TournamentService } from '../../../../core/services/tournament.service';
import { Player, PlayerStatus } from '../../../../core/models';

export type AdminPlayersTab = 'list' | 'agent' | 'importer';

export interface PlayerRow extends Record<string, unknown> {
  id: string;
  name: string;
  firstName: string;
  lastName: string;
  email: string;
  documentId: string;
  categoryName: string;
  genderLabel: string;
  club: string;
  birthDate: string;
  isActive: boolean;
  /** Review state (registration-experience S2). */
  reviewStatus: PlayerStatus;
  /** When a pending player arrived (ISO); empty for every other player. */
  pendingSince: string;
  statusLabel: string;
  statusVariant: string;
}

/** Pending approval or rejected wins over active/inactive in the status pill. */
const REVIEW_PILLS: Partial<Record<PlayerStatus, { label: string; variant: string }>> = {
  pending_approval: { label: 'admin.players.review.pending', variant: 'warning' },
  rejected: { label: 'admin.players.review.rejected', variant: 'danger' }
};

@Component({
  selector: 'app-admin-players-page',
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
    FileImporterComponent,
    PlayerFormPanelComponent,
    HelpButtonComponent,
    ChatbotBubbleComponent
  ],
  providers: [PlayerFacadeService],
  templateUrl: './admin-players-page.component.html',
  styleUrl: './admin-players-page.component.scss',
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
export class AdminPlayersPageComponent implements OnDestroy {
  readonly facade = inject(PlayerFacadeService);
  private readonly activeOrg = inject(ActiveOrganizationService);
  private readonly notifications = inject(NotificationService);
  private readonly i18n = inject(I18nService);
  private readonly tournamentService = inject(TournamentService);

  constructor() {
    // Single owner of list loads: once on init and once per active organization change
    effect(() => {
      this.activeOrg.organizationChanged();
      untracked(() => {
        this.showFormPanel.set(false);
        this.showDeactivateDialog.set(false);
        this.showBulkDeactivateDialog.set(false);
        this.reviewRequest.set(null);
        this.editingPlayer.set(null);
        this.selectedPlayers.set([]);
        this.facade.goToPage(1);
      });
    });
  }

  // Tabs
  readonly activeTab = signal<AdminPlayersTab>('list');

  // Embedded chatbot state
  readonly showEmbeddedChat = signal(false);
  readonly chatbotMode = signal<ChatbotMode>('floating');

  // Importer state
  readonly importerFile = signal<File | null>(null);
  readonly importerFileName = signal('');
  readonly importerProcessing = signal(false);
  readonly importerImporting = signal(false);
  readonly importerPreview = signal<Record<string, unknown>[]>([]);
  readonly importerDone = signal(false);
  readonly importerTournamentId = signal('');
  readonly importerError = signal('');

  readonly tournamentOptions = computed(() =>
    this.tournamentService.tournaments().map(t => ({ value: t.id, label: t.name }))
  );

  readonly showFormPanel = signal(false);
  readonly showDeactivateDialog = signal(false);
  readonly showBulkDeactivateDialog = signal(false);
  readonly editingPlayer = signal<Player | null>(null);
  readonly deactivatingId = signal<string | null>(null);
  readonly selectedPlayers = signal<PlayerRow[]>([]);
  readonly formPanelRef = viewChild<ElementRef>('formPanel');

  /** Approve or reject waiting for its confirmation (registration-experience S2). */
  readonly reviewRequest = signal<{ decision: PlayerReviewDecision; row: PlayerRow } | null>(null);
  readonly statusFilters = PLAYER_STATUS_FILTERS;

  /**
   * The API orders each page by last name and first name. Sortable headers and the filter panel's sort builder reorder
   * the rows of the visible page only, in the browser (S11): no request, and the order stays on the next page.
   */
  readonly columns: DataTableColumn[] = [
    { key: 'name', labelKey: 'admin.players.column.name', sortable: true },
    { key: 'email', labelKey: 'admin.players.column.email', sortable: true },
    { key: 'documentId', labelKey: 'admin.players.column.documentId', sortable: true },
    { key: 'categoryName', labelKey: 'admin.players.column.category', sortable: true },
    { key: 'genderLabel', labelKey: 'admin.players.column.gender', sortable: true },
    { key: 'club', labelKey: 'admin.players.column.club', sortable: true },
    { key: 'birthDate', labelKey: 'admin.players.column.birthDate', renderType: 'date', sortable: true },
    { key: 'statusLabel', labelKey: 'admin.players.column.status', renderType: 'pill', translate: true, pillVariantKey: 'statusVariant' },
    { key: 'pendingSince', labelKey: 'admin.players.column.pendingSince', renderType: 'date', sortable: true }
  ];

  /** Criteria of the sort builder: the sortable columns plus first and last name on their own. */
  readonly sortFields: SortOption[] = [
    { key: 'name', labelKey: 'admin.players.column.name' },
    { key: 'lastName', labelKey: 'admin.players.form.lastName' },
    { key: 'firstName', labelKey: 'admin.players.form.firstName' },
    { key: 'email', labelKey: 'admin.players.column.email' },
    { key: 'documentId', labelKey: 'admin.players.column.documentId' },
    { key: 'categoryName', labelKey: 'admin.players.column.category' },
    { key: 'genderLabel', labelKey: 'admin.players.column.gender' },
    { key: 'club', labelKey: 'admin.players.column.club' },
    { key: 'birthDate', labelKey: 'admin.players.column.birthDate' }
  ];

  /** Client-side order of the visible page; empty keeps the server order. */
  readonly sortRules = signal<SortRule[]>([]);

  /** The header arrow follows the first criterion when it is a column. */
  readonly tableSort = computed<DataTableSort | null>(() => {
    const first = this.sortRules()[0];
    return first ? { key: first.field, direction: first.dir } : null;
  });

  private readonly editAction: ZhCollectionRowAction = { icon: 'edit', labelKey: 'common.edit', action: 'edit', variant: 'primary' };
  private readonly deactivateAction: ZhCollectionRowAction = { icon: 'person_off', labelKey: 'admin.players.action.deactivate', action: 'deactivate', variant: 'danger' };
  private readonly reactivateAction: ZhCollectionRowAction = { icon: 'person_add', labelKey: 'admin.players.action.reactivate', action: 'reactivate', variant: 'default' };

  private readonly approveAction: ZhCollectionRowAction = { icon: 'how_to_reg', labelKey: 'admin.players.action.approve', action: 'approve', variant: 'primary' };
  private readonly rejectAction: ZhCollectionRowAction = { icon: 'person_remove', labelKey: 'admin.players.action.reject', action: 'reject', variant: 'danger' };

  /** Every action a row may show; `playerRowActionsFilter` narrows them to the row's status. */
  readonly playerRowActions = [this.editAction, this.approveAction, this.rejectAction, this.deactivateAction, this.reactivateAction];

  /** A pending player can be edited, approved or rejected; a rejected one only edited; the rest deactivated or reactivated. */
  readonly playerRowActionsFilter = (row: PlayerRow): ZhCollectionRowAction[] => {
    if (row.reviewStatus === 'pending_approval') return [this.editAction, this.approveAction, this.rejectAction];
    if (row.reviewStatus === 'rejected') return [this.editAction];
    return [this.editAction, row.isActive ? this.deactivateAction : this.reactivateAction];
  };

  readonly filterFields: FilterField[] = [
    { key: 'search', labelKey: 'admin.players.filter.search', type: 'text' },
    {
      key: 'isActive', labelKey: 'admin.players.filter.status', type: 'select',
      options: [
        { value: 'true', labelKey: 'admin.players.status.active' },
        { value: 'false', labelKey: 'admin.players.status.inactive' }
      ]
    }
  ];

  readonly tableData = computed<PlayerRow[]>(() =>
    sortRows(this.facade.players().map(p => this.toRow(p)), this.sortRules(), this.i18n.locale())
  );

  private toRow(p: Player): PlayerRow {
    const reviewStatus = p.status ?? 'active';
    const reviewPill = REVIEW_PILLS[reviewStatus];
    return {
      id: p.id,
      name: `${p.firstName} ${p.lastName}`,
      firstName: p.firstName,
      lastName: p.lastName,
      email: p.email,
      documentId: p.documentId ?? '',
      categoryName: p.categoryName,
      genderLabel: p.genderLabel,
      club: p.club ?? '',
      birthDate: p.birthDate ?? '',
      isActive: p.isActive,
      reviewStatus,
      pendingSince: reviewStatus === 'pending_approval' ? p.pendingSince ?? '' : '',
      statusLabel: reviewPill?.label ?? (p.isActive ? 'admin.players.status.active' : 'admin.players.status.inactive'),
      statusVariant: reviewPill?.variant ?? (p.isActive ? 'active' : 'inactive')
    };
  }

  /** Bulk deactivation is for active players; pending ones are approved or rejected one by one. */
  readonly hasActiveSelection = computed(() =>
    this.selectedPlayers().some(r => r.isActive && r.reviewStatus === 'active'));

  readonly helpSections: HelpSection[] = [
    { titleKey: 'admin.players.help.whatTitle', contentKey: 'admin.players.help.whatDescription' },
    { titleKey: 'admin.players.help.fieldsTitle', contentKey: 'admin.players.help.fieldsDescription' },
    { titleKey: 'admin.players.help.eligibilityTitle', contentKey: 'admin.players.help.eligibilityDescription' },
    { titleKey: 'admin.players.help.managementTitle', contentKey: 'admin.players.help.managementDescription' },
    { titleKey: 'admin.players.help.pendingTitle', contentKey: 'admin.players.help.pendingDescription' }
  ];

  ngOnDestroy(): void {
    if (this.chatbotMode() === 'embedded') {
      window.dispatchEvent(new CustomEvent('zh-switch-chatbot-mode', { detail: { mode: 'floating' } }));
    }
  }

  onFiltersApplied(filters: Record<string, string>): void {
    this.selectedPlayers.set([]);
    this.facade.applyFilters({
      search: filters['search']?.trim() || undefined,
      isActive: filters['isActive'] || undefined
    });
  }

  onFiltersCleared(): void {
    this.selectedPlayers.set([]);
    this.facade.clearFilters();
  }

  /** Builder rules, in priority order; `[]` (the panel's clear) goes back to the server order. */
  onSortRulesChanged(rules: SortRule[]): void {
    this.sortRules.set(rules);
  }

  /** A header click sorts by that column alone, like a spreadsheet. */
  onSorted(event: { key: string; direction: 'asc' | 'desc' }): void {
    this.sortRules.set([{ field: event.key, dir: event.direction }]);
  }

  resetSort(): void {
    this.sortRules.set([]);
  }

  selectStatus(status: PlayerStatusFilter): void {
    this.selectedPlayers.set([]);
    this.facade.selectStatus(status);
  }

  onPageChange(page: number): void {
    this.selectedPlayers.set([]);
    this.facade.goToPage(page);
  }

  onRowActionClicked(event: { action: string; row: PlayerRow }): void {
    if (event.action === 'edit') {
      this.openEdit(event.row);
    } else if (event.action === 'deactivate') {
      this.confirmDeactivate(event.row);
    } else if (event.action === 'reactivate') {
      void this.facade.setActive([event.row.id], true);
    } else if (event.action === 'approve' || event.action === 'reject') {
      this.reviewRequest.set({ decision: event.action, row: event.row });
    }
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

  openCreate(): void {
    this.editingPlayer.set(null);
    this.showFormPanel.set(true);
    this.scrollToFormPanel();
  }

  openEdit(row: PlayerRow): void {
    const player = this.facade.players().find(p => p.id === row.id);
    if (player) {
      this.editingPlayer.set(player);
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
    this.editingPlayer.set(null);
  }

  confirmDeactivate(row: PlayerRow): void {
    this.deactivatingId.set(row.id);
    this.showDeactivateDialog.set(true);
  }

  async executeDeactivate(): Promise<void> {
    const id = this.deactivatingId();
    if (id && await this.facade.setActive([id], false)) {
      this.showDeactivateDialog.set(false);
      this.deactivatingId.set(null);
    }
  }

  cancelDeactivate(): void {
    this.showDeactivateDialog.set(false);
    this.deactivatingId.set(null);
  }

  onSelectionChanged(rows: PlayerRow[]): void {
    this.selectedPlayers.set(rows);
  }

  openBulkDeactivate(): void {
    if (this.hasActiveSelection()) {
      this.showBulkDeactivateDialog.set(true);
    }
  }

  async executeBulkDeactivate(): Promise<void> {
    const ids = this.selectedPlayers().filter(r => r.isActive && r.reviewStatus === 'active').map(r => r.id);
    if (await this.facade.setActive(ids, false)) {
      this.showBulkDeactivateDialog.set(false);
      this.selectedPlayers.set([]);
    }
  }

  cancelBulkDeactivate(): void {
    this.showBulkDeactivateDialog.set(false);
  }

  setTab(tab: AdminPlayersTab): void {
    this.activeTab.set(tab);
    if (tab !== 'agent') {
      this.showEmbeddedChat.set(false);
      if (this.chatbotMode() === 'embedded') {
        this.chatbotMode.set('floating');
        window.dispatchEvent(new CustomEvent('zh-switch-chatbot-mode', { detail: { mode: 'floating' } }));
      }
    }
  }

  openEmbeddedChat(): void {
    this.showEmbeddedChat.set(true);
    this.chatbotMode.set('embedded');
    window.dispatchEvent(new CustomEvent('zh-switch-chatbot-mode', { detail: { mode: 'embedded' } }));
  }

  onChatbotModeChanged(mode: ChatbotMode): void {
    if (mode === 'floating') {
      this.showEmbeddedChat.set(false);
      this.chatbotMode.set('floating');
      window.dispatchEvent(new CustomEvent('zh-switch-chatbot-mode', { detail: { mode: 'floating' } }));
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
    if (!this.importerFile() || this.importerProcessing()) return;

    this.importerProcessing.set(true);
    this.importerError.set('');
    this.importerPreview.set([]);

    try {
      // Simulate parse stage before applying import.
      await new Promise(resolve => setTimeout(resolve, 1200));
      this.importerPreview.set([
        { firstName: 'Ana', lastName: 'García', email: 'ana@example.com', phone: '+54911000001', sport: 'Pádel', category: 'A', gender: 'Femenino' },
        { firstName: 'Carlos', lastName: 'López', email: 'carlos@example.com', phone: '+54911000002', sport: 'Pádel', category: 'B', gender: 'Masculino' }
      ]);
    } catch {
      this.importerError.set('players.importer.error');
    } finally {
      this.importerProcessing.set(false);
    }
  }

  downloadPlayerTemplate(): void {
    // Build CSV template
    const headers = ['Nombre', 'Apellido', 'Email', 'Teléfono', 'Fecha de nacimiento (YYYY-MM-DD)', 'Deporte', 'Categoría', 'Género'];
    const example = ['María', 'González', 'maria@ejemplo.com', '+5491100000000', '1990-05-20', 'Pádel', 'A', 'Femenino'];
    const csv = [headers, example].map(row => row.join(',')).join('\n');
    const blob = new Blob([csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'plantilla_jugadores.csv';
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
      this.notifications.success(this.i18n.translate('players.importer.success'));
      await this.facade.load();
    } catch {
      this.importerError.set('players.importer.error');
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
