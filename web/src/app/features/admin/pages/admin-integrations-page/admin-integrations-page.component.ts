import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../../../shared/pipes/translate.pipe';
import { FormatDatePipe } from '../../../../shared/pipes/format-date.pipe';
import { AsyncButtonComponent } from '../../../../shared/components/async-button/async-button.component';
import { ConfirmDialogComponent } from '../../../../shared/components/confirm-dialog/confirm-dialog.component';
import { EmptyStateComponent } from '../../../../shared/components/empty-state/empty-state.component';
import { HelpButtonComponent, HelpSection } from '../../../../shared/components/help-button/help-button.component';
import { DataTableColumn } from '../../../../shared/components/data-table/data-table.component';
import { ZhCollectionRowAction, ZhCollectionViewComponent } from '../../../../shared/components/zh-collection-view/zh-collection-view.component';
import { ZH_LIST_CARD } from '../../../../shared/components/zh-list-card/zh-list-card.component';
import { ApiKeyCreateDialogComponent } from './api-key-create-dialog/api-key-create-dialog.component';
import { AuthService } from '../../../../core/auth/auth.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { OrganizationApiKeysService } from '../../../../core/services/organization-api-keys.service';
import {
  CreateOrganizationApiKeyRequest,
  CreatedOrganizationApiKey,
  OrganizationApiKey,
  isOrganizationApiKeyRevoked
} from '../../../../core/models';

/** Where the integration API is documented in the repository (help text only, no external link). */
export const INTEGRATIONS_DOCS_PATH = 'api/docs/api/integrations.md';

interface ApiKeyRow extends Record<string, unknown> {
  id: string;
  name: string;
  prefix: string;
  scopesLabel: string;
  createdAtUtc: string;
  lastUsedAtUtc: string;
  createdBy: string;
  statusLabel: string;
  statusVariant: 'active' | 'inactive';
  revoked: boolean;
  revokedAtUtc: string;
}

const REVOKE_ACTION: ZhCollectionRowAction = { icon: 'block', labelKey: 'adminIntegrations.actions.revoke', action: 'revoke', variant: 'danger' };

/**
 * Integrations page (S2) at `/admin/system/integrations`: the API keys of the active organization that let an
 * integration (a WhatsApp bot, an audio transcriber) read tournaments and record results through
 * `/api/integrations/v1`. List, create (the full key is shown once) and revoke with confirmation. Organization and
 * system administrators only (route `adminGuard`, menu `adminOnly`); the API checks the organization access again.
 */
@Component({
  selector: 'app-admin-integrations-page',
  standalone: true,
  imports: [
    MatIcon,
    TranslatePipe,
    FormatDatePipe,
    AsyncButtonComponent,
    ConfirmDialogComponent,
    EmptyStateComponent,
    HelpButtonComponent,
    ZhCollectionViewComponent,
    ...ZH_LIST_CARD,
    ApiKeyCreateDialogComponent
  ],
  providers: [OrganizationApiKeysService],
  templateUrl: './admin-integrations-page.component.html',
  styleUrl: './admin-integrations-page.component.scss'
})
export class AdminIntegrationsPageComponent {
  protected readonly service = inject(OrganizationApiKeysService);
  private readonly auth = inject(AuthService);
  private readonly activeOrganization = inject(ActiveOrganizationService);
  private readonly notifications = inject(NotificationService);
  private readonly i18n = inject(I18nService);

  readonly docsPath = INTEGRATIONS_DOCS_PATH;

  /** The active organization, else the user's own one. */
  readonly organizationId = computed(() =>
    this.activeOrganization.activeOrganizationId() ?? this.auth.currentUser()?.organizationId ?? null);
  readonly organizationName = computed(() => this.activeOrganization.activeOrganizationName());

  readonly showCreate = signal(false);
  readonly createErrorKey = signal<string | null>(null);
  /** The created key with its secret; held only while its dialog is open. */
  readonly createdKey = signal<CreatedOrganizationApiKey | null>(null);
  readonly revokeTarget = signal<ApiKeyRow | null>(null);

  readonly columns: DataTableColumn[] = [
    { key: 'name', labelKey: 'adminIntegrations.columns.name', sortable: true },
    { key: 'prefix', labelKey: 'adminIntegrations.columns.prefix' },
    { key: 'scopesLabel', labelKey: 'adminIntegrations.columns.scopes' },
    { key: 'createdAtUtc', labelKey: 'adminIntegrations.columns.created', renderType: 'date', sortable: true },
    { key: 'lastUsedAtUtc', labelKey: 'adminIntegrations.columns.lastUsed', renderType: 'date', sortable: true },
    { key: 'statusLabel', labelKey: 'adminIntegrations.columns.status', renderType: 'pill', translate: true, pillVariantKey: 'statusVariant' }
  ];
  readonly rowActions: ZhCollectionRowAction[] = [REVOKE_ACTION];
  /** A revoked key has no action left. */
  readonly rowActionsFilter = (row: ApiKeyRow): ZhCollectionRowAction[] => (row.revoked ? [] : [REVOKE_ACTION]);

  readonly rows = computed<ApiKeyRow[]>(() => this.service.keys().map(key => this.toRow(key)));

  readonly helpSections: HelpSection[] = [
    { titleKey: 'adminIntegrations.help.overview.title', contentKey: 'adminIntegrations.help.overview.content' },
    {
      titleKey: 'adminIntegrations.help.usage.title',
      items: ['adminIntegrations.help.usage.header', 'adminIntegrations.help.usage.scopes', 'adminIntegrations.help.usage.idempotency', 'adminIntegrations.help.usage.limits']
    },
    { titleKey: 'adminIntegrations.help.security.title', contentKey: 'adminIntegrations.help.security.content' },
    { titleKey: 'adminIntegrations.help.docs.title', contentKey: 'adminIntegrations.help.docs.content' }
  ];

  constructor() {
    effect(() => {
      const organizationId = this.organizationId();
      if (organizationId) untracked(() => void this.service.load(organizationId));
    });
  }

  reload(): void {
    const organizationId = this.organizationId();
    if (organizationId) void this.service.load(organizationId);
  }

  openCreate(): void {
    if (!this.organizationId()) return;
    this.createErrorKey.set(null);
    this.createdKey.set(null);
    this.showCreate.set(true);
  }

  async create(request: CreateOrganizationApiKeyRequest): Promise<void> {
    const organizationId = this.organizationId();
    if (!organizationId || this.service.creating()) return;
    this.createErrorKey.set(null);
    try {
      this.createdKey.set(await this.service.create(organizationId, request));
      this.notifications.success('adminIntegrations.messages.created');
    } catch (error) {
      this.createErrorKey.set(error instanceof Error ? error.message : 'common.unexpectedError');
    }
  }

  /** Closing the dialog drops the secret for good: the list only knows the prefix. */
  closeCreate(): void {
    if (this.service.creating()) return;
    this.createdKey.set(null);
    this.createErrorKey.set(null);
    this.showCreate.set(false);
  }

  onRowAction(event: { action: string; row: ApiKeyRow }): void {
    if (event.action === 'revoke' && !event.row.revoked) this.revokeTarget.set(event.row);
  }

  cancelRevoke(): void {
    if (!this.service.revokingId()) this.revokeTarget.set(null);
  }

  async confirmRevoke(): Promise<void> {
    const target = this.revokeTarget();
    const organizationId = this.organizationId();
    if (!target || !organizationId || this.service.revokingId()) return;
    try {
      await this.service.revoke(organizationId, target.id);
      this.notifications.success('adminIntegrations.messages.revoked');
    } catch (error) {
      this.notifications.error(error instanceof Error ? error.message : 'common.unexpectedError');
    } finally {
      this.revokeTarget.set(null);
    }
  }

  scopeLabel(scope: string): string {
    const key = `adminIntegrations.scopes.${scope}.label`;
    const label = this.i18n.translate(key);
    return label === key ? scope : label;
  }

  private toRow(key: OrganizationApiKey): ApiKeyRow {
    const revoked = isOrganizationApiKeyRevoked(key);
    return {
      id: key.id,
      name: key.name,
      prefix: key.prefix,
      scopesLabel: key.scopes.map(scope => this.scopeLabel(scope)).join(', '),
      createdAtUtc: key.createdAtUtc,
      lastUsedAtUtc: key.lastUsedAtUtc ?? '',
      createdBy: key.createdBy ?? '',
      statusLabel: revoked ? 'adminIntegrations.status.revoked' : 'adminIntegrations.status.active',
      statusVariant: revoked ? 'inactive' : 'active',
      revoked,
      revokedAtUtc: key.revokedAtUtc ?? ''
    };
  }
}
