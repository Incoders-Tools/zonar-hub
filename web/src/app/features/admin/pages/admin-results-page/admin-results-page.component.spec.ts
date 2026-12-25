import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, ParamMap, Router, convertToParamMap, provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { By } from '@angular/platform-browser';
import { BehaviorSubject } from 'rxjs';
import { AdminResultsPageComponent } from './admin-results-page.component';
import { ApiTournamentDrawRepository } from '../../../../core/repositories/api/api-tournament-draw.repository';
import { ApiTournamentAdminRepository } from '../../../../core/repositories/api/api-tournament-admin.repository';
import { ApiRegistrationRepository } from '../../../../core/repositories/api/api-registration.repository';
import { TournamentService } from '../../../../core/services/tournament.service';
import { TournamentDisplayNamesService } from '../../../../core/services/tournament-display-names.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { Tournament, TournamentDraw, TournamentDrawMatchResultRequest } from '../../../../core/models';
import { buildEightPairKnockoutDraw, buildMatchResult, sets, withResults } from '../../../../core/models/tournament-draw.testing';
import { MatchResultDialogComponent } from '../admin-draw-planner-page/match-result-dialog/match-result-dialog.component';

const base = {
  organizationId: 'org-1', complexId: 'c-1', complexName: 'Arena', categoryId: '', categoryName: '', genderId: '',
  genderLabel: '', tournamentTypeId: '', tournamentTypeName: '', sportId: 's-1', sportName: '', statusId: 'upcoming',
  statusLabel: '', registrationStartDate: '', registrationEndDate: '', maxPairs: 16, description: '', rules: '',
  createdAt: '2026-01-01T00:00:00Z', isActive: true, isPublic: true, publicSlug: 'copa-verano', modalityKey: 'doubles'
};
const running = { ...base, id: 't-run', name: 'Copa Verano', startDate: '2000-01-01', endDate: '2999-12-31' } as Tournament;
const future = { ...base, id: 't-next', name: 'Copa Otoño', startDate: '2998-01-01', endDate: '2998-01-02' } as Tournament;

function publishedDraw(): TournamentDraw {
  return { ...buildEightPairKnockoutDraw(), status: 'published' };
}

const settle = async (fixture: ComponentFixture<unknown>) => {
  for (let i = 0; i < 4; i++) {
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }
};

describe('AdminResultsPageComponent (S2)', () => {
  let fixture: ComponentFixture<AdminResultsPageComponent>;
  let component: AdminResultsPageComponent;
  let element: HTMLElement;
  let drawRepo: jasmine.SpyObj<ApiTournamentDrawRepository>;
  let tournamentRepo: { getById: jasmine.Spy };
  let notifications: jasmine.SpyObj<NotificationService>;
  let params: BehaviorSubject<ParamMap>;
  let tournamentService: { tournaments: ReturnType<typeof signal<Tournament[]>>; loading: ReturnType<typeof signal<boolean>>; loadTournaments: jasmine.Spy };
  let router: Router;

  beforeEach(async () => {
    drawRepo = jasmine.createSpyObj<ApiTournamentDrawRepository>('ApiTournamentDrawRepository', ['get', 'saveMatchResult', 'getCourts']);
    drawRepo.get.and.resolveTo(publishedDraw());
    drawRepo.getCourts.and.resolveTo([{ id: 'court-1', name: 'Central' }]);
    tournamentRepo = { getById: jasmine.createSpy('getById').and.callFake((id: string) => Promise.resolve(id === future.id ? future : running)) };
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'warning', 'info']);
    params = new BehaviorSubject(convertToParamMap({ tournamentId: 't-run' }));
    tournamentService = {
      tournaments: signal<Tournament[]>([future, running]),
      loading: signal(false),
      loadTournaments: jasmine.createSpy('loadTournaments').and.resolveTo()
    };

    await TestBed.configureTestingModule({
      imports: [AdminResultsPageComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { paramMap: params.asObservable() } },
        { provide: ApiTournamentDrawRepository, useValue: drawRepo },
        { provide: ApiTournamentAdminRepository, useValue: tournamentRepo },
        { provide: ApiRegistrationRepository, useValue: {} },
        { provide: TournamentService, useValue: tournamentService },
        { provide: TournamentDisplayNamesService, useValue: { loadLookups: () => Promise.resolve({}) } },
        { provide: NotificationService, useValue: notifications }
      ]
    }).compileComponents();
    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.resolveTo(true);
  });

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(AdminResultsPageComponent);
    component = fixture.componentInstance;
    element = fixture.nativeElement;
    fixture.detectChanges();
    await settle(fixture);
  }

  const cardIds = () => Array.from(element.querySelectorAll('.results-admin__rounds [data-match-id]'))
    .filter(node => node.tagName === 'BUTTON')
    .map(node => node.getAttribute('data-match-id'));
  const roundKeys = () => Array.from(element.querySelectorAll('[data-round]')).map(node => node.getAttribute('data-round'));
  const chips = () => Array.from(element.querySelectorAll<HTMLInputElement>('[data-field="status-filter"] input'));
  const chipLabels = () => Array.from(element.querySelectorAll('[data-field="status-filter"] .zh-option-card__label'))
    .map(node => node.textContent?.trim());

  async function search(text: string): Promise<void> {
    const input = element.querySelector('[data-field="search"]') as HTMLInputElement;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    await settle(fixture);
  }

  async function pickFilter(index: number): Promise<void> {
    chips()[index].click();
    await settle(fixture);
  }

  function card(id: string): HTMLButtonElement {
    return element.querySelector(`.results-admin__rounds button[data-match-id="${id}"]`) as HTMLButtonElement;
  }

  it('opens the most recent active tournament when the address has none', async () => {
    params.next(convertToParamMap({}));
    await render();

    expect(tournamentService.loadTournaments).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/admin/results', 't-run'], { replaceUrl: true });
  });

  it('lists the pending matches grouped by round by default, with the count of every filter', async () => {
    await render();

    expect(roundKeys()).toEqual(['KO-R1', 'KO-R2', 'KO-R3', 'KO-third']);
    expect(cardIds()).toEqual(['KO-R1-M3', 'KO-R2-M1', 'KO-R2-M2', 'KO-R3-M1', 'KO-R3-M2']);
    expect(chipLabels()).toEqual(['Pendientes (5)', 'Jugados (3)', 'Todos (8)']);
    expect(card('KO-R2-M1').getAttribute('data-entry')).toBe('enter');
  });

  it('renders the rounds through the shared draw list, with the match count of each round (S1)', async () => {
    await render();

    const list = element.querySelector('app-draw-match-list.results-admin__rounds') as HTMLElement;
    expect(list).not.toBeNull();
    expect(list.querySelectorAll('.draw-list__round').length).toBe(4);
    expect(Array.from(list.querySelectorAll('.draw-list__count')).map(node => node.textContent?.trim())).toEqual(['1', '2', '1', '1']);
    expect(list.querySelector('#results-admin-round-KO-R1')?.tagName).toBe('H3');
  });

  it('filters by played and all matches', async () => {
    await render();

    await pickFilter(1);
    expect(cardIds()).toEqual(['KO-R1-M1', 'KO-R1-M2', 'KO-R1-M4']);
    expect(roundKeys()).toEqual(['KO-R1']);

    await pickFilter(2);
    expect(cardIds().length).toBe(8);
  });

  it('searches participants ignoring accents and case, and offers to clear a search without matches', async () => {
    await render();
    await pickFilter(2);

    await search('PEREZ');
    expect(cardIds()).toEqual(['KO-R1-M1', 'KO-R2-M1']);
    expect(chipLabels()).toEqual(['Pendientes (1)', 'Jugados (1)', 'Todos (2)']);

    await search('nadie');
    expect(element.querySelector('[data-state="no-filter-matches"]')).not.toBeNull();
    (element.querySelector('[data-action="clear-search"]') as HTMLButtonElement).click();
    await settle(fixture);
    expect(cardIds().length).toBe(8);
  });

  it('enters a result with the same dialog and API call as the draw page, then refreshes the list', async () => {
    // The API answers with the re-resolved draw: the semifinal is played and its winner reaches the final.
    const saved = withResults(publishedDraw(), {
      'KO-R2-M1': buildMatchResult({ status: 'completed', sets: sets([6, 4], [6, 4]), winnerSide: 'home' })
    });
    drawRepo.saveMatchResult.and.resolveTo(saved);
    await render();

    card('KO-R2-M1').click();
    await settle(fixture);
    const dialog = fixture.debugElement.query(By.directive(MatchResultDialogComponent));
    expect(dialog).not.toBeNull();
    expect(drawRepo.getCourts).toHaveBeenCalledWith('t-run');

    const body: TournamentDrawMatchResultRequest = {
      status: 'completed', sets: sets([6, 4], [6, 4]), winnerSide: 'home', courtName: null, scheduledAt: null, startedAt: null, finishedAt: null
    };
    (dialog.componentInstance as MatchResultDialogComponent).submitted.emit(body);
    await settle(fixture);

    expect(drawRepo.saveMatchResult).toHaveBeenCalledWith('t-run', 'KO-R2-M1', body);
    expect(notifications.success).toHaveBeenCalledWith('adminDraw.resultDialog.messages.saved');
    expect(element.querySelector('app-match-result-dialog')).toBeNull();
    expect(cardIds()).not.toContain('KO-R2-M1');
    expect(chipLabels()).toEqual(['Pendientes (4)', 'Jugados (4)', 'Todos (8)']);
  });

  it('keeps the dialog open with the API error, and reloads the draw on a concurrent change', async () => {
    await render();
    card('KO-R2-M1').click();
    await settle(fixture);
    const dialog = () => fixture.debugElement.query(By.directive(MatchResultDialogComponent));
    const body = { status: 'scheduled', sets: [], winnerSide: null, scheduledAt: null, startedAt: null, finishedAt: null } as TournamentDrawMatchResultRequest;

    drawRepo.saveMatchResult.and.rejectWith(new Error('draws.errors.results.invalid_set'));
    (dialog().componentInstance as MatchResultDialogComponent).submitted.emit(body);
    await settle(fixture);
    expect((dialog().componentInstance as MatchResultDialogComponent).errorKey()).toBe('draws.errors.results.invalid_set');

    drawRepo.get.calls.reset();
    drawRepo.saveMatchResult.and.rejectWith(new Error('draws.errors.concurrent_modification'));
    (dialog().componentInstance as MatchResultDialogComponent).submitted.emit(body);
    await settle(fixture);
    expect(dialog()).toBeNull();
    expect(notifications.warning).toHaveBeenCalledWith('draws.errors.concurrent_modification');
    expect(drawRepo.get).toHaveBeenCalledWith('t-run');
  });

  it('explains why a match waiting for its participants cannot take a result', async () => {
    await render();

    card('KO-R2-M2').click();
    await settle(fixture);

    expect(element.querySelector('app-match-result-dialog')).toBeNull();
    expect(notifications.warning).toHaveBeenCalledWith('draws.errors.results.participants_pending');
  });

  it('reads the draw again on refresh, keeping the list on screen', async () => {
    await render();
    drawRepo.get.calls.reset();

    (element.querySelector('[data-action="refresh"] button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(cardIds().length).toBeGreaterThan(0);
    await settle(fixture);

    expect(drawRepo.get).toHaveBeenCalledWith('t-run');
  });

  it('links to the public draw of a published draw of a public tournament', async () => {
    await render();

    expect((element.querySelector('[data-action="open-public"]') as HTMLAnchorElement).href).toContain('/tournaments/copa-verano');
    expect(element.querySelector('[data-hint="not-public"]')).toBeNull();
  });

  it('explains a draft draw and has no public link for it', async () => {
    drawRepo.get.and.resolveTo({ ...publishedDraw(), status: 'draft', publishedAt: null });
    await render();

    expect(element.querySelector('[data-hint="draft"]')).not.toBeNull();
    expect(element.querySelector('[data-action="open-public"]')).toBeNull();
    expect(element.querySelector('[data-hint="not-public"]')).not.toBeNull();
  });

  it('shows an empty state with a link to the planner when the tournament has no saved draw', async () => {
    drawRepo.get.and.resolveTo(null);
    await render();

    expect(element.querySelector('[data-state="no-draw"]')).not.toBeNull();
    expect(element.querySelector('[data-state="no-draw"] [data-action="open-planner"]')?.getAttribute('href')).toBe('/admin/tournaments/t-run/draw');
    expect(element.querySelector('[data-field="status-filter"]')).toBeNull();
  });

  it('shows the error state and retries the load', async () => {
    drawRepo.get.and.rejectWith(new Error('common.networkUnavailable'));
    await render();

    expect(element.querySelector('app-error-state')).not.toBeNull();
    drawRepo.get.and.resolveTo(publishedDraw());
    await component.refresh();
    await settle(fixture);
    expect(cardIds().length).toBe(5);
  });

  it('shows the tournament statistics of the same draw below the match list (standings statistics S2)', async () => {
    await render();

    const table = element.querySelector('app-draw-statistics-table.results-admin__statistics') as HTMLElement;
    expect(table).not.toBeNull();
    expect(table.querySelector('.draw-statistics__title')?.textContent?.trim()).toBe('Estadísticas del torneo');
    const list = element.querySelector('app-draw-match-list.results-admin__rounds')!;
    expect(list.compareDocumentPosition(table) & Node.DOCUMENT_POSITION_FOLLOWING).withContext('below the list').toBeTruthy();

    await pickFilter(1);
    await search('nadie');
    expect(element.querySelector('app-draw-statistics-table')).withContext('filters narrow the list only').not.toBeNull();
  });

  it('opens another tournament from the picker', async () => {
    await render();

    component.pickerControl.setValue('t-next');

    expect(router.navigate).toHaveBeenCalledWith(['/admin/results', 't-next']);
  });
});
