import { Component, computed, inject, signal, OnInit, OnDestroy, effect } from '@angular/core';
import { Router, RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';
import { AuthService } from '../../core/auth/auth.service';
import { PermissionService } from '../../core/auth/permission.service';
import { SessionTimeoutService } from '../../core/auth/session-timeout.service';
import { UserPreferencesService } from '../../core/services/user-preferences.service';
import { OnboardingStateService } from '../../core/services/onboarding-state.service';
import { ActiveOrganizationService } from '../../core/services/active-organization.service';
import { SportContextService } from '../../core/services/sport-context.service';
import { GuidedTourComponent, TourStep } from '../../shared/components/guided-tour/guided-tour.component';
import { ChatbotBubbleComponent } from '../../shared/components/chatbot-bubble/chatbot-bubble.component';
import { OrgSelectorComponent } from '../../shared/components/org-selector/org-selector.component';
import { SessionTimeoutDialogComponent } from '../../shared/components/session-timeout-dialog/session-timeout-dialog.component';
import { ProgressBarComponent } from '../../shared/components/progress-bar/progress-bar.component';
import { ImpersonationService } from '../../core/impersonation/impersonation.service';
import { NotificationService } from '../../core/services/notification.service';
import { ZhImpersonationBannerComponent } from '../../shared/components/zh-impersonation-banner/zh-impersonation-banner.component';

interface AdminNavItem {
  labelKey: string;
  route?: string;
  icon: string;
  toolKey?: string;
  /** Shown to organization administrators and system administrators only (not a tool permission). */
  adminOnly?: boolean;
  children?: AdminNavItem[];
  isSubMenu?: boolean;
  expanded?: boolean;
}

interface AdminNavGroup {
  labelKey: string;
  icon: string;
  items: AdminNavItem[];
  expanded: boolean;
  module?: string;
}

@Component({
  selector: 'app-admin-layout',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslatePipe, GuidedTourComponent, ChatbotBubbleComponent, OrgSelectorComponent, SessionTimeoutDialogComponent, ProgressBarComponent, ZhImpersonationBannerComponent],
  templateUrl: './admin-layout.component.html',
  styleUrl: './admin-layout.component.scss'
})
export class AdminLayoutComponent implements OnInit, OnDestroy {
  protected readonly auth = inject(AuthService);
  protected readonly permissions = inject(PermissionService);
  protected readonly sessionTimeout = inject(SessionTimeoutService);
  private readonly router = inject(Router);
  protected readonly imp = inject(ImpersonationService);
  private readonly notifications = inject(NotificationService);
  protected readonly onboarding = inject(OnboardingStateService);
  private readonly userPrefs = inject(UserPreferencesService);
  protected readonly activeOrg = inject(ActiveOrganizationService);
  private readonly sportContext = inject(SportContextService);
  protected readonly sidebarCollapsed = signal(false);
  protected readonly mobileSidebarOpen = signal(false);
  protected readonly showTour = signal(false);
  protected readonly chatbotEmbedded = signal(false);
  protected readonly showChatbot = computed(() => 
    this.userPrefs.effective().showChatbot && !this.chatbotEmbedded()
  );

  private readonly switchChatbotModeHandler = (e: Event) => this.handleSwitchChatbotMode(e as CustomEvent);

  constructor() {
    // Watch for tour state changes reactively (handles skip-onboarding → tour trigger)
    effect(() => {
      if (this.onboarding.needsTour() && !this.showTour()) {
        setTimeout(() => this.showTour.set(true), 600);
      }
    });
  }

  ngOnInit(): void {
    const user = this.auth.currentUser();
    if (user) {
      this.userPrefs.applyEffectiveSettings();
      this.onboarding.loadExisting(user.id);
    }

    this.sessionTimeout.startMonitoring();
    window.addEventListener('zh-switch-chatbot-mode', this.switchChatbotModeHandler);
  }

  ngOnDestroy(): void {
    this.sessionTimeout.stopMonitoring();
    window.removeEventListener('zh-switch-chatbot-mode', this.switchChatbotModeHandler);
  }

  private handleSwitchChatbotMode(event: CustomEvent): void {
    const { mode } = event.detail || {};
    this.chatbotEmbedded.set(mode === 'embedded');
  }

  readonly tourSteps: TourStep[] = [
    { targetSelector: '.admin-sidebar__link[href="/admin"]', titleKey: 'tour.dashboard.title', descriptionKey: 'tour.dashboard.description', position: 'right' },
    { targetSelector: '.org-selector', titleKey: 'tour.orgSelector.title', descriptionKey: 'tour.orgSelector.description', position: 'right' },
    { targetSelector: '.admin-sidebar__group:first-of-type', titleKey: 'tour.circuitOps.title', descriptionKey: 'tour.circuitOps.description', position: 'right' },
    { targetSelector: '.admin-sidebar__user', titleKey: 'tour.profile.title', descriptionKey: 'tour.profile.description', position: 'top' },
    { targetSelector: '.admin-sidebar__header', titleKey: 'tour.mainArea.title', descriptionKey: 'tour.mainArea.description', position: 'right' }
  ];

  protected readonly userInitials = computed(() => {
    const name = this.auth.currentUser()?.fullName ?? '';
    const parts = name.trim().split(/\s+/);
    if (parts.length >= 2) {
      return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
    }
    return name.substring(0, 2).toUpperCase() || '??';
  });

  protected readonly userRoleLabelKey = computed(() => {
    const role = this.auth.currentUser()?.role;
    const map: Record<string, string> = {
      system_admin: 'admin.profile.role.systemAdmin',
      admin: 'admin.profile.role.admin',
      editor: 'admin.profile.role.editor',
      player: 'admin.profile.role.player',
      viewer: 'admin.profile.role.viewer'
    };
    return role ? (map[role] ?? 'admin.profile.role.unknown') : 'admin.profile.role.unknown';
  });

  readonly dashboardItem: AdminNavItem = {
    labelKey: 'admin.dashboard', route: '/admin', icon: '📊'
  };

  readonly navGroups: AdminNavGroup[] = [
    {
      labelKey: 'admin.nav.circuitOps',
      icon: '🏆',
      expanded: true,
      module: 'circuit',
      items: [
        {
          labelKey: 'admin.tournaments', route: '/admin/tournaments', icon: '🏆', toolKey: 'tournaments',
          expanded: false,
          children: [

            { labelKey: 'admin.tournamentEligibilityProfiles', route: '/admin/catalogs/tournament-eligibility-profiles', icon: '✅', toolKey: 'tournament-eligibility-profiles' },
            { labelKey: 'admin.tournamentRuleSets', route: '/admin/catalogs/tournament-rules', icon: '📜', toolKey: 'tournament-rules' }
          ]
        },
        { labelKey: 'admin.registrations', route: '/admin/registrations', icon: '📝', toolKey: 'registrations' },
        { labelKey: 'admin.players', route: '/admin/players', icon: '👤', toolKey: 'players' },
        { labelKey: 'admin.teams', route: '/admin/teams', icon: '🫂', toolKey: 'teams' },
        { labelKey: 'admin.drawPlanner', route: '/admin/draw-planner', icon: '🎯', toolKey: 'draw-planner' },
        { labelKey: 'admin.results', route: '/admin/results', icon: '🥇', toolKey: 'draw-planner' }
      ]
    },
    {
      labelKey: 'admin.nav.catalog',
      icon: '📋',
      expanded: false,
      module: 'catalog',
      items: [
        { labelKey: 'admin.complexes', route: '/admin/catalogs/complexes', icon: '🏟️', toolKey: 'complexes' },
        {
          labelKey: 'admin.nav.auxiliaryEntities',
          icon: '📂',
          isSubMenu: true,
          expanded: false,
          children: [
            { labelKey: 'admin.categories', route: '/admin/catalogs/categories', icon: '🏷️', toolKey: 'categories' },
            { labelKey: 'admin.genders', route: '/admin/catalogs/genders', icon: '⚧', toolKey: 'genders' },
            { labelKey: 'admin.sports', route: '/admin/catalogs/sports', icon: '🏅', toolKey: 'sports' },
            { labelKey: 'admin.tournamentModalities', route: '/admin/catalogs/tournament-modalities', icon: '🎯', toolKey: 'tournament-modalities' },
            { labelKey: 'admin.flyerBackgrounds', route: '/admin/flyer-backgrounds', icon: '🖼️', toolKey: 'flyer-backgrounds' },
            { labelKey: 'admin.tournamentStatuses', route: '/admin/catalogs/tournament-statuses', icon: '📊', toolKey: 'tournament-statuses' }
          ]
        }
      ]
    },
    {
      labelKey: 'admin.nav.system',
      icon: '⚙️',
      expanded: false,
      module: 'system',
      items: [
        { labelKey: 'admin.users', route: '/admin/system/users', icon: '🔑', toolKey: 'users' },
        { labelKey: 'admin.roles', route: '/admin/system/roles', icon: '🛡️', toolKey: 'roles' },
        { labelKey: 'admin.organizations', route: '/admin/system/organizations', icon: '🏛️', toolKey: 'organizations' },
        { labelKey: 'admin.plans', route: '/admin/system/plans', icon: '💳', toolKey: 'plans' },
        { labelKey: 'admin.nav.actions', route: '/admin/system/actions', icon: '⚡', toolKey: 'actions' },
        { labelKey: 'admin.audit', route: '/admin/system/audit', icon: '📜', toolKey: 'audit' },
        { labelKey: 'admin.appLogs', route: '/admin/system/logs', icon: '📋', toolKey: 'app-logs' },
        { labelKey: 'admin.security', route: '/admin/system/security', icon: '🛡️', toolKey: 'security' },
        { labelKey: 'admin.settings', route: '/admin/system/settings', icon: '⚙️', toolKey: 'settings' },
        { labelKey: 'admin.integrations', route: '/admin/system/integrations', icon: '🔌', adminOnly: true },
        { labelKey: 'admin.emailTemplates', route: '/admin/system/email-templates', icon: '✉️', toolKey: 'email-templates' },
        { labelKey: 'admin.billing', route: '/admin/billing', icon: '💰', toolKey: 'billing' }
      ]
    }
  ];

  /** Nav groups filtered by current user's permissions and org sport configuration */
  readonly filteredNavGroups = computed<AdminNavGroup[]>(() => {
    const allowed = new Set(this.permissions.allowedTools());
    const hasTeamModality = this.sportContext.hasTeamModality();
    const role = this.auth.currentUser()?.role;
    const isAdmin = role === 'admin' || role === 'system_admin';

    return this.navGroups
      .map(group => {
        const filteredItems = group.items
          .map(item => {
            // Hide teams nav item when org has no team-modality sport
            if (item.toolKey === 'teams' && !hasTeamModality) return null;

            // Sub-menu: filter children
            if (item.isSubMenu && item.children) {
              const filteredChildren = item.children.filter(child =>
                !child.toolKey || allowed.has(child.toolKey)
              );
              if (filteredChildren.length === 0) return null;
              return { ...item, children: filteredChildren };
            }
            // Regular item with children
            if (item.children) {
              const filteredChildren = item.children.filter(child =>
                !child.toolKey || allowed.has(child.toolKey)
              );
              // Show parent if parent tool is allowed, even if no children
              if (item.toolKey && allowed.has(item.toolKey)) {
                return { ...item, children: filteredChildren };
              }
              return null;
            }
            // Simple item
            if (item.adminOnly && !isAdmin) return null;
            if (item.toolKey && !allowed.has(item.toolKey)) return null;
            return item;
          })
          .filter((item): item is AdminNavItem => item !== null);

        if (filteredItems.length === 0) return null;
        return { ...group, items: filteredItems };
      })
      .filter((group): group is AdminNavGroup => group !== null);
  });

  toggleSidebar(): void {
    this.sidebarCollapsed.update(v => !v);
  }

  toggleMobileSidebar(): void {
    this.mobileSidebarOpen.update(v => !v);
  }

  onTourCompleted(): void {
    this.onboarding.completeTour();
    this.showTour.set(false);
  }

  onTourCancelled(): void {
    this.onboarding.skipTour();
    this.showTour.set(false);
  }

  toggleGroup(group: AdminNavGroup): void {
    group.expanded = !group.expanded;
  }

  toggleItemChildren(item: AdminNavItem): void {
    item.expanded = !item.expanded;
  }

  /**
   * Handles the exit-impersonation action triggered from the banner.
   * Design §5.6, §6.3, REQ-IMP-020 – REQ-IMP-022.
   */
  async onExitImpersonation(): Promise<void> {
    try {
      await this.imp.stop();
      await this.router.navigate(['/admin']);
      this.notifications.success('admin.impersonation.toastStopped');
    } catch {
      // stop() swallows API errors internally; this catch handles navigation errors.
      this.notifications.error('admin.impersonation.errors.sensitiveBlocked');
    }
  }

  logout(): void {
    this.auth.logout();
    this.router.navigate(['/']);
  }

  toggleChatbot(): void {
    const current = this.userPrefs.effective().showChatbot;
    this.userPrefs.updateCurrentUserPrefs({ showChatbot: !current });
  }
}
