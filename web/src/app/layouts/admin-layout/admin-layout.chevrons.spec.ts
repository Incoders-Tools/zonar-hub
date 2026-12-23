import { NO_ERRORS_SCHEMA, computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AdminLayoutComponent } from './admin-layout.component';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';
import { AuthService } from '../../core/auth/auth.service';
import { PermissionService } from '../../core/auth/permission.service';
import { SessionTimeoutService } from '../../core/auth/session-timeout.service';
import { ImpersonationService } from '../../core/impersonation/impersonation.service';
import { OnboardingStateService } from '../../core/services/onboarding-state.service';
import { UserPreferencesService } from '../../core/services/user-preferences.service';
import { ActiveOrganizationService } from '../../core/services/active-organization.service';
import { SportContextService } from '../../core/services/sport-context.service';

class AuthServiceStub {
  readonly currentUser = signal({ id: 'user-1', fullName: 'Ada Admin', email: 'ada@example.com', role: 'admin' });
  logout = jasmine.createSpy('logout');
}

class PermissionServiceStub {
  readonly allowedTools = signal(['tournaments', 'tournament-rules', 'registrations', 'complexes', 'sports', 'users']);
}

class SessionTimeoutServiceStub {
  readonly showWarning = signal(false);
  startMonitoring = jasmine.createSpy('startMonitoring');
  stopMonitoring = jasmine.createSpy('stopMonitoring');
}

class ImpersonationServiceStub {
  readonly active = signal(false);
  readonly target = signal(null);
  readonly expiresAt = signal(null);
}

class OnboardingStateServiceStub {
  readonly needsWizard = signal(false);
  readonly needsTour = signal(false);
  loadExisting = jasmine.createSpy('loadExisting');
}

class UserPreferencesServiceStub {
  readonly effective = computed(() => ({ showChatbot: false }));
  applyEffectiveSettings = jasmine.createSpy('applyEffectiveSettings');
}

class ActiveOrganizationServiceStub {
  readonly isSwitching = signal(false);
}

class SportContextServiceStub {
  readonly hasTeamModality = signal(false);
}

describe('AdminLayoutComponent navigation chevrons', () => {
  let fixture: ComponentFixture<AdminLayoutComponent>;
  let root: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [AdminLayoutComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useClass: AuthServiceStub },
        { provide: PermissionService, useClass: PermissionServiceStub },
        { provide: SessionTimeoutService, useClass: SessionTimeoutServiceStub },
        { provide: ImpersonationService, useClass: ImpersonationServiceStub },
        { provide: OnboardingStateService, useClass: OnboardingStateServiceStub },
        { provide: UserPreferencesService, useClass: UserPreferencesServiceStub },
        { provide: ActiveOrganizationService, useClass: ActiveOrganizationServiceStub },
        { provide: SportContextService, useClass: SportContextServiceStub }
      ]
    });
    TestBed.overrideComponent(AdminLayoutComponent, {
      set: { imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslatePipe], schemas: [NO_ERRORS_SCHEMA] }
    });

    fixture = TestBed.createComponent(AdminLayoutComponent);
    fixture.detectChanges();
    root = fixture.nativeElement as HTMLElement;
  });

  function groupHeader(label: string): HTMLButtonElement {
    return Array.from(root.querySelectorAll<HTMLButtonElement>('.admin-sidebar__group-header'))
      .find(button => button.textContent?.includes(label))!;
  }

  it('renders Material Symbols chevrons instead of text arrows', () => {
    const sidebar = root.querySelector('.admin-sidebar') as HTMLElement;
    expect(sidebar.textContent).not.toMatch(/[▸▶◀]/);

    const chevrons = root.querySelectorAll('.admin-sidebar__chevron');
    expect(chevrons.length).toBeGreaterThan(0);
    chevrons.forEach(chevron => {
      expect(chevron.classList).toContain('material-symbols-rounded');
      expect(chevron.getAttribute('aria-hidden')).toBe('true');
      expect(chevron.textContent?.trim()).toBe('expand_more');
    });

    const collapseIcon = root.querySelector('.admin-sidebar__collapse .admin-sidebar__collapse-icon') as HTMLElement;
    expect(collapseIcon.classList).toContain('material-symbols-rounded');
    expect(collapseIcon.textContent?.trim()).toBe('chevron_left');
  });

  it('reflects the group open state in aria-expanded and the chevron class', () => {
    const header = groupHeader('Catálogo');
    expect(header.getAttribute('aria-expanded')).toBe('false');
    expect(header.querySelector('.admin-sidebar__chevron--open')).toBeNull();

    header.click();
    fixture.detectChanges();

    const reopened = groupHeader('Catálogo');
    expect(reopened.getAttribute('aria-expanded')).toBe('true');
    expect(reopened.querySelector('.admin-sidebar__chevron--open')).not.toBeNull();
  });

  it('toggles a nav item sub-menu with its own button without following the link', () => {
    const toggle = root.querySelector('.admin-sidebar__item-toggle') as HTMLButtonElement;
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(toggle.getAttribute('aria-label')).toBe('Torneos — Submenú');
    expect(root.querySelector('.nav-child')).toBeNull();

    toggle.click();
    fixture.detectChanges();

    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(root.querySelector('.nav-child')).not.toBeNull();
  });

  describe('with Catálogo and Sistema open (S9)', () => {
    /** Global tokens are not loaded in unit tests: set the ones the sidebar geometry depends on. */
    const tokens: Record<string, string> = {
      '--zh-space-2xs': '2px', '--zh-space-xs': '4px', '--zh-space-sm': '8px', '--zh-space-md': '16px',
      '--zh-space-lg': '24px', '--zh-space-xl': '32px', '--zh-font-size-xs': '0.75rem', '--zh-font-size-sm': '0.875rem',
      '--zh-font-size-md': '1rem', '--zh-font-size-lg': '1.125rem', '--zh-sidebar-width': '260px'
    };

    function centerX(element: Element): number {
      const rect = element.getBoundingClientRect();
      return rect.left + rect.width / 2;
    }

    beforeEach(() => {
      Object.entries(tokens).forEach(([name, value]) => root.style.setProperty(name, value));
      groupHeader('Catálogo').click();
      fixture.detectChanges();
      groupHeader('Sistema').click();
      fixture.detectChanges();
      (root.querySelector('.admin-sidebar__link--submenu-header') as HTMLButtonElement).click();
      fixture.detectChanges();
      (root.querySelector('.admin-sidebar__item-toggle') as HTMLButtonElement).click();
      fixture.detectChanges();
    });

    it('keeps every label on one left-aligned line with an ellipsis and the full label as its title', () => {
      const labels = Array.from(root.querySelectorAll<HTMLElement>(
        '.admin-sidebar__nav .admin-sidebar__label, .admin-sidebar__nav .admin-sidebar__group-label'));
      expect(labels.map(label => label.textContent?.trim())).toContain('Entidades Auxiliares');

      labels.forEach(label => {
        const style = getComputedStyle(label);
        expect(style.whiteSpace).withContext(label.textContent!).toBe('nowrap');
        expect(style.overflow).withContext(label.textContent!).toBe('hidden');
        expect(style.textOverflow).withContext(label.textContent!).toBe('ellipsis');
        expect(['left', 'start']).withContext(label.textContent!).toContain(style.textAlign);
        expect(label.getAttribute('title')).toBe(label.textContent!.trim());
      });
    });

    it('starts the sub-menu header at the indentation of its sibling items, and its children at that of nested children', () => {
      const icon = (selector: string) => root.querySelector(`${selector} .admin-sidebar__icon`)!.getBoundingClientRect().left;

      expect(icon('.admin-sidebar__link--submenu-header')).toBe(icon('.admin-sidebar__link--nested[href="/admin/catalogs/complexes"]'));
      expect(icon('.admin-sidebar__link--submenu-child')).toBe(icon('.nav-child'));
      expect(icon('.admin-sidebar__link--submenu-child')).toBeGreaterThan(icon('.admin-sidebar__link--submenu-header'));
    });

    it('lines every chevron up in one column', () => {
      const centers = Array.from(root.querySelectorAll('.admin-sidebar__nav .admin-sidebar__chevron')).map(centerX);
      expect(centers.length).toBeGreaterThanOrEqual(5);
      centers.forEach(center => expect(center).toBeCloseTo(centers[0], 0));
    });

    it('reserves the scrollbar space so opening groups does not shift the items', () => {
      expect(getComputedStyle(root.querySelector('.admin-sidebar')!).scrollbarGutter).toBe('stable');
      expect(getComputedStyle(root.querySelector('.admin-sidebar__nav')!).scrollbarGutter).toBe('stable');
    });
  });

  it('marks the sidebar collapse button as expanded until the sidebar collapses', () => {
    const collapse = root.querySelector('.admin-sidebar__collapse') as HTMLButtonElement;
    expect(collapse.getAttribute('aria-expanded')).toBe('true');

    collapse.click();
    fixture.detectChanges();

    expect(collapse.getAttribute('aria-expanded')).toBe('false');
    expect(root.querySelector('.admin-sidebar__collapse-icon--collapsed')).not.toBeNull();
  });
});
