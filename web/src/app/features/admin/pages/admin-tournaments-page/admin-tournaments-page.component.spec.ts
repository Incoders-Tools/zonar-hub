import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Component, input, output, signal } from '@angular/core';
import { By } from '@angular/platform-browser';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { provideRouter, Router } from '@angular/router';
import { AdminTournamentsPageComponent } from './admin-tournaments-page.component';
import { TournamentsFacadeService } from './tournaments-facade.service';
import { AuthService } from '../../../../core/auth/auth.service';
import { TenantContextService } from '../../../../core/services/tenant-context.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { PermissionService } from '../../../../core/auth/permission.service';
import { ZhCollectionViewComponent } from '../../../../shared/components/zh-collection-view/zh-collection-view.component';
import { cardActionIcons } from '../../../../shared/components/zh-collection-view/zh-collection-view.testing';
import { Tournament } from '../../../../core/models';
import { TournamentsFormComponent } from './tournaments-form/tournaments-form.component';

/** The form has its own spec; this page only proves that it opens. */
@Component({ selector: 'app-tournaments-form', standalone: true, template: '' })
class TournamentsFormStubComponent {
  readonly tournament = input<Tournament | null>(null);
  readonly saving = input(false);
  readonly saved = output<void>();
  readonly cancelled = output<void>();
}

const base: Tournament = {
  id: 't-1', organizationId: 'org-1', name: 'Copa Pública', complexId: 'c-1', complexName: 'Arena', categoryId: '',
  categoryName: '', genderId: 'g-1', genderLabel: '', tournamentTypeId: '', tournamentTypeName: '', sportId: 's-1',
  sportName: '', statusId: 'upcoming', statusLabel: '', startDate: '2030-12-01', endDate: '2030-12-03',
  registrationStartDate: '', registrationEndDate: '', maxPairs: 16, description: '', rules: '',
  createdAt: '2026-01-01T00:00:00Z', isActive: true
};

const tournaments: Tournament[] = [
  { ...base, id: 't-1', name: 'Copa Pública', isPublic: true, publicSlug: 'copa-publica-a1b2c3' },
  { ...base, id: 't-2', name: 'Copa Privada', isPublic: false, publicSlug: 'copa-privada-z9y8x7' },
  { ...base, id: 't-3', name: 'Copa Sin Enlace', isPublic: true },
  {
    ...base, id: 't-4', name: 'Copa Completa', organizationName: 'Club Norte', modalityName: 'Dobles', categoryName: '4ta',
    maxPairs: null, startDate: '2030-12-05', endDate: '2030-12-05'
  }
];

describe('AdminTournamentsPageComponent public link action', () => {
  let fixture: ComponentFixture<AdminTournamentsPageComponent>;
  let notification: jasmine.SpyObj<NotificationService>;
  let allowedTools: string[];
  const planType = signal<string | null>('pro');

  beforeEach(async () => {
    localStorage.removeItem('zh.collection-view.mode.admin-tournaments');
    localStorage.removeItem('zh-date-format');
    allowedTools = ['tournaments', 'draw-planner'];
    planType.set('pro');
    notification = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error']);
    const facade = {
      load: jasmine.createSpy('load').and.resolveTo(),
      filteredTournaments: signal(tournaments),
      entities: signal(tournaments),
      loading: signal(false),
      error: signal<string | null>(null),
      saving: signal(false),
      deleting: signal(false),
      computeStatus: () => ({ key: 'upcoming', labelKey: 'admin.tournaments.status.upcoming' }),
      applyFilters: jasmine.createSpy('applyFilters'),
      clearFilters: jasmine.createSpy('clearFilters'),
      applySortOption: jasmine.createSpy('applySortOption'),
      applySortRules: jasmine.createSpy('applySortRules'),
      sports: signal([{ id: 's-1', key: 'padel', name: 'Pádel' }, { id: 's-2', key: 'tennis', name: 'Tenis' }])
    };

    await TestBed.configureTestingModule({
      imports: [AdminTournamentsPageComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isSystemAdmin: signal(false) } },
        { provide: TenantContextService, useValue: { planType } },
        {
          provide: ActiveOrganizationService,
          useValue: { organizationChanged: signal(0), activeOrganizationId: signal('org-1'), activeOrganizationName: signal('Organización Activa') }
        },
        { provide: NotificationService, useValue: notification },
        { provide: PermissionService, useValue: { hasTool: (key: string) => allowedTools.includes(key) } }
      ]
    })
      .overrideComponent(AdminTournamentsPageComponent, {
        set: { providers: [{ provide: TournamentsFacadeService, useValue: facade }] }
      })
      .overrideComponent(AdminTournamentsPageComponent, {
        remove: { imports: [TournamentsFormComponent] },
        add: { imports: [TournamentsFormStubComponent] }
      })
      .compileComponents();

    fixture = TestBed.createComponent(AdminTournamentsPageComponent);
  });

  afterEach(() => localStorage.removeItem('zh.collection-view.mode.admin-tournaments'));

  async function render(mode: 'table' | 'cards'): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.debugElement.query(By.directive(ZhCollectionViewComponent)).componentInstance.setMode(mode);
    fixture.detectChanges();
  }

  function container(name: string, mode: 'table' | 'cards'): HTMLElement {
    const selector = mode === 'table' ? 'tbody tr' : '.zh-collection-view__card';
    const found = (Array.from(fixture.nativeElement.querySelectorAll(selector)) as HTMLElement[])
      .find(el => el.textContent?.includes(name));
    if (!found) throw new Error(`${name} not rendered`);
    return found;
  }

  function actionIcons(el: HTMLElement): string[] {
    if (el.classList.contains('zh-collection-view__card')) return cardActionIcons(el, fixture);
    return Array.from(el.querySelectorAll('.data-table__action-btn mat-icon'))
      .map(icon => icon.textContent?.trim() ?? '');
  }

  function clickAction(el: HTMLElement, icon: string): void {
    const button = Array.from(el.querySelectorAll('button'))
      .find(b => b.querySelector('mat-icon')?.textContent?.trim() === icon);
    if (!button) throw new Error(`${icon} action not rendered`);
    button.click();
  }

  for (const mode of ['table', 'cards'] as const) {
    it(`offers the copy public link action only for public tournaments with a link (${mode})`, async () => {
      await render(mode);

      expect(actionIcons(container('Copa Pública', mode))).toEqual(['edit', 'account_tree', 'share', 'link', 'delete']);
      expect(actionIcons(container('Copa Privada', mode))).toEqual(['edit', 'account_tree', 'share', 'delete']);
      expect(actionIcons(container('Copa Sin Enlace', mode))).toEqual(['edit', 'account_tree', 'share', 'delete']);
    });
  }

  it('copies the public link of the row and confirms success', async () => {
    await render('table');
    const writeText = spyOn(navigator.clipboard, 'writeText').and.resolveTo();

    clickAction(container('Copa Pública', 'table'), 'link');
    await fixture.whenStable();

    expect(writeText).toHaveBeenCalledOnceWith(`${window.location.origin}/tournaments/copa-publica-a1b2c3`);
    expect(notification.success).toHaveBeenCalledOnceWith('admin.tournaments.share.copySuccess');
  });

  it('keeps the Instagram share preview action', async () => {
    await render('table');

    clickAction(container('Copa Privada', 'table'), 'share');
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('app-social-share-preview')).toBeTruthy();
  });

  it('shares the tournament with its organization, venue, localized dates and capacity, leaving empty facts blank', async () => {
    await render('table');

    clickAction(container('Copa Privada', 'table'), 'share');

    expect(fixture.componentInstance.sharePayload()).toEqual({
      type: 'tournament',
      title: 'Copa Privada',
      subtitle: 'Organización Activa',
      details: [
        { label: 'Sede', value: 'Arena' },
        { label: 'Fechas', value: '01/12/2030 – 03/12/2030' },
        { label: 'Modalidad', value: '' },
        { label: 'Cupo', value: '16 lugares' }
      ],
      sportKey: 'padel'
    });
  });

  it('shares the sport key of the tournament so padel gets its court lines (S5)', async () => {
    tournaments[1] = { ...tournaments[1], sportId: 's-2' };
    tournaments[2] = { ...tournaments[2], sportId: 'unknown' };
    try {
      await render('table');

      clickAction(container('Copa Privada', 'table'), 'share');
      expect(fixture.componentInstance.sharePayload()!.sportKey).toBe('tennis');

      clickAction(container('Copa Sin Enlace', 'table'), 'share');
      expect(fixture.componentInstance.sharePayload()!.sportKey).toBeNull();
    } finally {
      tournaments[1] = { ...tournaments[1], sportId: 's-1' };
      tournaments[2] = { ...tournaments[2], sportId: 's-1' };
    }
  });

  it('shares modality and category together, a single-day date and an unlimited capacity', async () => {
    await render('table');

    clickAction(container('Copa Completa', 'table'), 'share');

    const payload = fixture.componentInstance.sharePayload()!;
    expect(payload.subtitle).toBe('Club Norte');
    expect(payload.details.map(d => d.value)).toEqual(['Arena', '05/12/2030', 'Dobles · 4ta', 'Sin límite']);
  });

  it('lays out the card actions as Edit and Draw buttons, Share and Copy link in the more menu, and Delete apart', async () => {
    await render('cards');
    const card = container('Copa Pública', 'cards');

    const labelled = Array.from(card.querySelectorAll('.zh-collection-view__card-actions > .zh-collection-view__card-action'))
      .map(button => button.querySelector('mat-icon')?.textContent?.trim());
    expect(labelled).toEqual(['edit', 'account_tree']);
    expect(card.querySelector('.zh-collection-view__card-more')).not.toBeNull();
    expect(Array.from(card.querySelectorAll('.zh-collection-view__card-danger mat-icon')).map(i => i.textContent?.trim()))
      .toEqual(['delete']);
  });

  it('shows the card facts with the app date format instead of ISO dates', async () => {
    await render('cards');
    const card = container('Copa Pública', 'cards');
    const facts = Array.from(card.querySelectorAll('zh-list-card-fact')).map(fact => fact.textContent?.replace(/\s+/g, ' ').trim());

    expect(card.querySelector('.zh-list-card__title')?.textContent?.trim()).toBe('Copa Pública');
    expect(facts.some(text => text?.endsWith('Arena'))).toBeTrue();
    expect(facts.some(text => text?.endsWith('01/12/2030'))).toBeTrue();
    expect(facts.some(text => text?.endsWith('03/12/2030'))).toBeTrue();
    expect(facts.some(text => text?.endsWith('16'))).toBeTrue();
    expect(card.textContent).not.toContain('2030-12-01');
    expect(container('Copa Completa', 'cards').textContent).toContain('∞');
  });

  it('opens the draw page of the row from the draw action', async () => {
    await render('table');
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);

    clickAction(container('Copa Privada', 'table'), 'account_tree');

    expect(navigate).toHaveBeenCalledOnceWith(['/admin/tournaments', 't-2', 'draw']);
  });

  for (const plan of ['starter', null] as const) {
    it(`opens the create form for a tenant admin of a ${plan ?? 'planless'} tenant that already has tournaments (S6)`, async () => {
      planType.set(plan);
      await render('table');

      fixture.componentInstance.openCreate();
      fixture.detectChanges();

      expect(fixture.componentInstance.showFormPanel()).toBeTrue();
      expect(fixture.componentInstance.editingTournament()).toBeNull();
      expect(fixture.nativeElement.querySelector('.tournaments-page__form-panel app-tournaments-form')).not.toBeNull();
      expect(fixture.nativeElement.querySelector('app-confirm-dialog')).toBeNull();
    });
  }

  it('hides the draw action without the draw planner tool', async () => {
    allowedTools = ['tournaments'];
    await render('table');

    expect(actionIcons(container('Copa Pública', 'table'))).toEqual(['edit', 'share', 'link', 'delete']);
  });
});
