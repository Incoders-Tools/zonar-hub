import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, convertToParamMap, ParamMap, provideRouter, Router } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { BehaviorSubject } from 'rxjs';
import { AdminDrawPlannerPageComponent } from './admin-draw-planner-page.component';
import { ApiTournamentDrawRepository } from '../../../../core/repositories/api/api-tournament-draw.repository';
import { ApiTournamentAdminRepository } from '../../../../core/repositories/api/api-tournament-admin.repository';
import { ApiRegistrationRepository } from '../../../../core/repositories/api/api-registration.repository';
import { ApiTournamentScheduleRepository } from '../../../../core/repositories/api/api-tournament-schedule.repository';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TournamentService } from '../../../../core/services/tournament.service';
import { TournamentDisplayNamesService, TournamentNameLookups } from '../../../../core/services/tournament-display-names.service';
import { NotificationService } from '../../../../core/services/notification.service';
import { DrawParticipant, Tournament, TournamentDraw, TournamentDrawRequest } from '../../../../core/models';
import {
  buildDrawParticipants,
  buildEightPairKnockoutDraw,
  buildKnockoutDraw,
  buildMatchResult,
  sets,
  withResults
} from '../../../../core/models/tournament-draw.testing';
import { TournamentBracketComponent } from '../../../../shared/components/tournament-bracket/tournament-bracket.component';
import { DRAW_VIEW_MODE_STORAGE_KEY } from '../../../../shared/components/tournament-bracket/draw-overview.rules';
import { By } from '@angular/platform-browser';
import { zhSelectOptions, zhSelectTrigger } from '../../../../shared/components/zh-select/zh-select.testing';
import { DrawShuffleComponent, DrawShuffleRun } from '../../../../shared/components/draw-shuffle/draw-shuffle.component';

const tournament = {
  id: 't-1', organizationId: 'org-1', name: 'Copa Verano', complexId: 'c-1', complexName: 'Arena', categoryId: '',
  categoryName: '', genderId: '', genderLabel: '', tournamentTypeId: '', tournamentTypeName: '', sportId: 's-1',
  sportName: '', statusId: 'upcoming', statusLabel: '', startDate: '2030-12-01', endDate: '2030-12-03',
  registrationStartDate: '', registrationEndDate: '', maxPairs: 16, description: '', rules: '',
  createdAt: '2026-01-01T00:00:00Z', isActive: true, isPublic: true, modalityKey: 'doubles'
} as Tournament;

function draftDraw(): TournamentDraw {
  const draw = buildKnockoutDraw(4);
  draw.status = 'draft';
  draw.publishedAt = null;
  draw.options = { knockout: { thirdPlaceMatch: true }, scoring: { thirdSetSuperTiebreak: true } };
  draw.participants[1] = { ...draw.participants[1], separationKey: 'Club Norte' };
  return draw;
}

function publishedDraw(): TournamentDraw {
  return { ...draftDraw(), status: 'published', publishedAt: '2026-10-30T12:00:00Z' };
}

function draftWithResults(): TournamentDraw {
  return { ...buildEightPairKnockoutDraw(), status: 'draft', publishedAt: null };
}

const settle = async (fixture: ComponentFixture<unknown>) => {
  for (let i = 0; i < 4; i++) {
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
  }
};

describe('AdminDrawPlannerPageComponent', () => {
  let fixture: ComponentFixture<AdminDrawPlannerPageComponent>;
  let component: AdminDrawPlannerPageComponent;
  let element: HTMLElement;
  let drawRepo: jasmine.SpyObj<ApiTournamentDrawRepository>;
  let registrationRepo: jasmine.SpyObj<ApiRegistrationRepository>;
  let scheduleRepo: jasmine.SpyObj<ApiTournamentScheduleRepository>;
  let notifications: jasmine.SpyObj<NotificationService>;
  let params: BehaviorSubject<ParamMap>;
  let routeSnapshot: { queryParamMap: ParamMap };
  let tournamentService: { tournaments: ReturnType<typeof signal<Tournament[]>>; loading: ReturnType<typeof signal<boolean>>; loadTournaments: jasmine.Spy };
  let lookups: TournamentNameLookups;

  beforeEach(async () => {
    drawRepo = jasmine.createSpyObj<ApiTournamentDrawRepository>('ApiTournamentDrawRepository',
      ['get', 'preview', 'saveDraft', 'publish', 'unpublish', 'delete', 'saveMatchResult', 'getCourts']);
    drawRepo.get.and.resolveTo(null);
    drawRepo.getCourts.and.resolveTo([{ id: 'court-1', name: 'Central' }, { id: 'court-2', name: 'Lateral' }]);
    registrationRepo = jasmine.createSpyObj<ApiRegistrationRepository>('ApiRegistrationRepository', ['getDrawParticipants']);
    registrationRepo.getDrawParticipants.and.resolveTo([]);
    scheduleRepo = jasmine.createSpyObj<ApiTournamentScheduleRepository>('ApiTournamentScheduleRepository',
      ['getSlots', 'saveSlots', 'getSchedule', 'generate', 'updateMatch', 'unscheduleMatch']);
    scheduleRepo.getSlots.and.resolveTo([]);
    scheduleRepo.getSchedule.and.resolveTo({ items: [], unplaced: [] });
    notifications = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error', 'warning', 'info']);
    params = new BehaviorSubject(convertToParamMap({ tournamentId: 't-1' }));
    routeSnapshot = { queryParamMap: convertToParamMap({}) };
    tournamentService = {
      tournaments: signal<Tournament[]>([tournament, { ...tournament, id: 't-2', name: 'Copa Invierno' }]),
      loading: signal(false),
      loadTournaments: jasmine.createSpy('loadTournaments').and.resolveTo()
    };
    lookups = {};

    await TestBed.configureTestingModule({
      imports: [AdminDrawPlannerPageComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { paramMap: params.asObservable(), snapshot: routeSnapshot } },
        { provide: ApiTournamentDrawRepository, useValue: drawRepo },
        { provide: ApiRegistrationRepository, useValue: registrationRepo },
        { provide: ApiTournamentScheduleRepository, useValue: scheduleRepo },
        { provide: ApiTournamentAdminRepository, useValue: { getById: jasmine.createSpy('getById').and.resolveTo(tournament) } },
        { provide: TournamentService, useValue: tournamentService },
        { provide: TournamentDisplayNamesService, useValue: { loadLookups: () => Promise.resolve(lookups) } },
        { provide: NotificationService, useValue: notifications }
      ]
    }).compileComponents();
  });

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(AdminDrawPlannerPageComponent);
    component = fixture.componentInstance;
    element = fixture.nativeElement;
    fixture.detectChanges();
    await settle(fixture);
  }

  function action(name: string): HTMLButtonElement | null {
    return element.querySelector(`[data-action="${name}"] button, button[data-action="${name}"]`);
  }

  async function click(name: string): Promise<void> {
    const button = action(name);
    if (!button) throw new Error(`${name} action not rendered`);
    button.click();
    await settle(fixture);
  }

  function text(selector: string): string {
    return element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  }

  function headers(): string[] {
    return Array.from(element.querySelectorAll('.draw-admin__participants th'))
      .map(th => th.textContent?.replace('*', '').trim() ?? '')
      .filter(Boolean);
  }

  function fillPairs(names: Array<[string, string]>): void {
    component.replaceParticipants(names.map(([a, b]) => ({
      id: null, displayName: `${a} / ${b}`, members: [a, b], seedRank: null, separationKey: null
    })));
    fixture.detectChanges();
  }

  function lastRequest(spy: jasmine.Spy): TournamentDrawRequest {
    return spy.calls.mostRecent().args[1] as TournamentDrawRequest;
  }

  it('loads an existing draft into the form and shows it in the bracket', async () => {
    drawRepo.get.and.resolveTo(draftDraw());
    await render();

    expect(drawRepo.get).toHaveBeenCalledOnceWith('t-1');
    expect(text('.draw-admin__title')).toContain('Copa Verano');
    expect(text('.draw-admin__status')).toBe('Borrador');
    expect(component.participants.length).toBe(4);
    expect(component.form.controls.thirdPlaceMatch.value).toBeTrue();
    expect(text('.draw-admin__count')).toContain('4');
    expect(element.querySelector('.draw-admin__result app-tournament-bracket .match-card')).not.toBeNull();
    expect(action('publish')).not.toBeNull();
    expect(action('unpublish')).toBeNull();
  });

  it('loads a published draw with unpublish available and delete locked', async () => {
    drawRepo.get.and.resolveTo(publishedDraw());
    await render();

    expect(text('.draw-admin__status')).toBe('Publicada');
    expect(action('publish')).toBeNull();
    expect(action('unpublish')?.disabled).toBeFalse();
    expect(action('delete')?.disabled).toBeTrue();
    expect(element.querySelector('[data-hint="unpublish-to-delete"]')).not.toBeNull();
  });

  it('starts empty when the tournament has no draw and explains public visibility', async () => {
    await render();

    expect(text('.draw-admin__status')).toBe('Sin grilla');
    expect(component.participants.length).toBe(0);
    expect(element.querySelector('.draw-admin__result app-tournament-bracket')).toBeNull();
    expect(action('publish')).toBeNull();
    expect(action('preview')?.disabled).toBeTrue();
    expect(element.querySelector('[data-hint="public-visibility"]')).not.toBeNull();
  });

  it('blocks the preview while the participant list is invalid', async () => {
    await render();
    fillPairs([['Ana', 'Bea'], ['ana', 'bea']]);

    expect(action('preview')?.disabled).toBeTrue();
    expect(text('.draw-admin__issues')).toContain('Fila 2');
    action('preview')?.click();
    await settle(fixture);
    expect(drawRepo.preview).not.toHaveBeenCalled();
  });

  it('previews the draw with the D5 request and shows separation conflicts', async () => {
    const preview: TournamentDraw = {
      ...draftDraw(),
      separationConflicts: [{ key: 'Club Norte', participantIds: ['p1', 'p2'], kind: 'firstRoundMatch', locationId: 'KO-R1-M1' }]
    };
    drawRepo.preview.and.resolveTo(preview);
    await render();
    fillPairs([['Ana', 'Bea'], ['Caro', 'Dani'], ['Eva', 'Flor']]);
    component.participants.at(0).patchValue({ seedRank: 1, separationKey: 'Club Norte' });
    component.form.patchValue({ thirdPlaceMatch: true });
    fixture.detectChanges();

    await click('preview');

    expect(drawRepo.preview).toHaveBeenCalledTimes(1);
    const body = lastRequest(drawRepo.preview);
    expect(drawRepo.preview.calls.mostRecent().args[0]).toBe('t-1');
    expect(body.format).toBe('singleElimination');
    expect(body.participationFormat).toBe('pair');
    expect(body.randomization).toEqual({ mode: 'seeded' });
    expect(body.options).toEqual({ knockout: { thirdPlaceMatch: true }, scoring: { kind: 'sets', thirdSetSuperTiebreak: true } });
    expect(body.participants[0]).toEqual({
      id: 'p1', displayName: 'Ana / Bea', members: ['Ana', 'Bea'], seedRank: 1, separationKey: 'Club Norte'
    });
    expect(element.querySelector('.draw-admin__result app-tournament-bracket .match-card')).not.toBeNull();
    expect(text('.draw-admin__conflicts')).toContain('Club Norte');
    expect(text('.draw-admin__result-label')).toBe('Vista previa sin guardar');
  });

  it('saves the draft and updates the state', async () => {
    drawRepo.saveDraft.and.resolveTo(draftDraw());
    await render();
    fillPairs([['Ana', 'Bea'], ['Caro', 'Dani']]);
    component.form.patchValue({ seed: '12345' });
    fixture.detectChanges();

    await click('save');

    expect(drawRepo.saveDraft).toHaveBeenCalledTimes(1);
    expect(lastRequest(drawRepo.saveDraft).randomization).toEqual({ mode: 'seeded', seed: '12345' });
    expect(text('.draw-admin__status')).toBe('Borrador');
    expect(notifications.success).toHaveBeenCalledWith('adminDraw.messages.saved');
    expect(action('publish')?.disabled).toBeFalse();
  });

  it('publishes and unpublishes through the repository', async () => {
    drawRepo.get.and.resolveTo(draftDraw());
    drawRepo.publish.and.resolveTo(publishedDraw());
    drawRepo.unpublish.and.resolveTo(draftDraw());
    await render();

    await click('publish');
    expect(drawRepo.publish).toHaveBeenCalledOnceWith('t-1');
    expect(text('.draw-admin__status')).toBe('Publicada');
    expect(notifications.success).toHaveBeenCalledWith('adminDraw.messages.published');

    await click('unpublish');
    expect(drawRepo.unpublish).toHaveBeenCalledOnceWith('t-1');
    expect(text('.draw-admin__status')).toBe('Borrador');
  });

  it('deletes the draft only after confirmation', async () => {
    drawRepo.get.and.resolveTo(draftDraw());
    drawRepo.delete.and.resolveTo();
    await render();

    await click('delete');
    expect(element.querySelector('app-confirm-dialog')).not.toBeNull();
    (element.querySelector('.confirm-dialog__cancel button') as HTMLButtonElement).click();
    await settle(fixture);
    expect(drawRepo.delete).not.toHaveBeenCalled();

    await click('delete');
    (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
    await settle(fixture);

    expect(drawRepo.delete).toHaveBeenCalledOnceWith('t-1');
    expect(text('.draw-admin__status')).toBe('Sin grilla');
    expect(notifications.success).toHaveBeenCalledWith('adminDraw.messages.deleted');
    expect(component.participants.length).toBe(4);
  });

  it('locks regenerate, save and delete when matches have results', async () => {
    drawRepo.get.and.resolveTo(draftWithResults());
    await render();

    expect(action('regenerate')?.disabled).toBeTrue();
    expect(action('save')?.disabled).toBeTrue();
    expect(action('delete')?.disabled).toBeTrue();
    expect(element.querySelector('[data-hint="results-lock"]')).not.toBeNull();
  });

  it('regenerates with a fresh seed when the draft has no results', async () => {
    drawRepo.get.and.resolveTo({ ...draftDraw(), seed: '777' });
    drawRepo.preview.and.resolveTo(draftDraw());
    await render();
    expect(component.form.controls.seed.value).toBe('777');

    await click('regenerate');

    expect(lastRequest(drawRepo.preview).randomization).toEqual({ mode: 'seeded' });
    expect(component.form.controls.seed.value).toBe('20261031');
  });

  it('shows the API error key when an action fails', async () => {
    drawRepo.saveDraft.and.rejectWith(new Error('draws.errors.results_exist'));
    await render();
    fillPairs([['Ana', 'Bea'], ['Caro', 'Dani']]);

    await click('save');

    expect(notifications.error).toHaveBeenCalledWith('draws.errors.results_exist');
    expect(text('.draw-admin__status')).toBe('Sin grilla');
  });

  describe('concurrent modification (D12)', () => {
    it('reloads the draw and explains it when saving the draft conflicts', async () => {
      drawRepo.get.and.returnValues(Promise.resolve(draftDraw()), Promise.resolve(publishedDraw()));
      drawRepo.saveDraft.and.rejectWith(new Error('draws.errors.concurrent_modification'));
      await render();

      await click('save');

      expect(notifications.warning).toHaveBeenCalledWith('draws.errors.concurrent_modification');
      expect(notifications.error).not.toHaveBeenCalled();
      expect(drawRepo.get).toHaveBeenCalledTimes(2);
      expect(text('.draw-admin__status')).toBe('Publicada');
    });

    it('reloads the draw when publishing conflicts', async () => {
      drawRepo.get.and.returnValues(Promise.resolve(draftDraw()), Promise.resolve(null));
      drawRepo.publish.and.rejectWith(new Error('draws.errors.concurrent_modification'));
      await render();

      await click('publish');

      expect(notifications.warning).toHaveBeenCalledWith('draws.errors.concurrent_modification');
      expect(drawRepo.get).toHaveBeenCalledTimes(2);
      expect(text('.draw-admin__status')).toBe('Sin grilla');
    });

    it('closes the delete confirmation and reloads the draw when deleting conflicts', async () => {
      drawRepo.get.and.returnValues(Promise.resolve(draftDraw()), Promise.resolve(publishedDraw()));
      drawRepo.delete.and.rejectWith(new Error('draws.errors.concurrent_modification'));
      await render();

      await click('delete');
      (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(element.querySelector('app-confirm-dialog')).toBeNull();
      expect(notifications.warning).toHaveBeenCalledWith('draws.errors.concurrent_modification');
      expect(drawRepo.get).toHaveBeenCalledTimes(2);
      expect(text('.draw-admin__status')).toBe('Publicada');
    });
  });

  it('changes the member inputs with the participation format', async () => {
    await render();
    fillPairs([['Ana', 'Bea'], ['Caro', 'Dani']]);
    expect(headers()).toEqual(['Jugador 1', 'Jugador 2', 'Nombre visible (opcional)', 'Cabeza de serie', 'Club']);
    expect(element.querySelectorAll('.draw-admin__participants tbody tr:first-child input').length).toBe(5);

    component.form.controls.participationFormat.setValue('individual');
    fixture.detectChanges();
    expect(headers()).toEqual(['Jugador', 'Cabeza de serie', 'Club']);
    expect(element.querySelectorAll('.draw-admin__participants tbody tr:first-child input').length).toBe(3);

    component.form.controls.participationFormat.setValue('team');
    fixture.detectChanges();
    expect(headers()).toEqual(['Equipo', 'Integrantes (separados por /)', 'Cabeza de serie', 'Club']);
  });

  it('defaults the participation format from the tournament modality', async () => {
    const tournamentRepo = TestBed.inject(ApiTournamentAdminRepository) as unknown as { getById: jasmine.Spy };
    tournamentRepo.getById.and.resolveTo({ ...tournament, modalityKey: 'single' });
    await render();

    expect(component.form.controls.participationFormat.value).toBe('individual');
  });

  it('resolves the modality of a tournament read with ids only before picking the participation format', async () => {
    const tournamentRepo = TestBed.inject(ApiTournamentAdminRepository) as unknown as { getById: jasmine.Spy };
    tournamentRepo.getById.and.resolveTo({ ...tournament, modalityKey: undefined, modalityId: 'mod-single' });
    lookups = { modalities: [{ id: 'mod-single', key: 'single', nameEs: 'Singles' }] };
    await render();

    expect(component.form.controls.participationFormat.value).toBe('individual');
  });

  describe('animated draw (round 4 S5)', () => {
    function overlay(): HTMLElement | null {
      return element.querySelector('[data-draw-shuffle]');
    }

    function cardNames(): HTMLElement[] {
      return Array.from(element.querySelectorAll<HTMLElement>('.draw-admin__result app-tournament-bracket .match-card [title]'))
        .filter(name => draftDraw().participants.some(participant => participant.displayName === name.title));
    }

    async function previewFourPairs(): Promise<void> {
      drawRepo.preview.and.resolveTo(draftDraw());
      await render();
      fillPairs([['Ana', 'Bea'], ['Caro', 'Dani'], ['Eva', 'Flor'], ['Gala', 'Hebe']]);
      await click('preview');
    }

    it('draws the new preview paper by paper into the bracket slots, in slot order', async () => {
      const play = spyOn(DrawShuffleComponent.prototype, 'play').and.callThrough();
      await previewFourPairs();

      expect(play).toHaveBeenCalledTimes(1);
      const run = play.calls.mostRecent().args[0] as DrawShuffleRun;
      // 4-pair knockout in standard seeding order: 1 v 4, 2 v 3
      expect(run.papers.map(paper => paper.id)).toEqual(['p1', 'p4', 'p2', 'p3']);
      expect(run.papers.map(paper => paper.label)).toEqual(['Gómez / Pérez', 'Torres / Molina', 'Fernández / Ruiz', 'Sosa / Díaz']);
      expect(run.papers[1].announcement).toBe('Torres / Molina al partido 1');
      const slot = run.target(run.papers[0], new Set());
      expect(slot?.closest('.draw-admin__result app-tournament-bracket .match-card')).not.toBeNull();
      expect(slot?.title).toBe('Gómez / Pérez');

      expect(overlay()?.hidden).toBeFalse();
      expect(text('.zh-draw-shuffle__status')).toBe('Mezclando…');
      expect(cardNames().length).toBe(4);
      expect(cardNames().every(name => name.style.opacity === '0')).toBeTrue();
    });

    it('"Saltar" shows the final grid at once', async () => {
      await previewFourPairs();

      await click('skip-draw');

      expect(overlay()?.hidden).toBeTrue();
      expect(document.querySelectorAll('.zh-draw-shuffle__paper').length).toBe(0);
      expect(cardNames().every(name => name.style.opacity === '')).toBeTrue();
    });

    it('never blocks saving: saving while the draw plays ends the animation', async () => {
      drawRepo.saveDraft.and.resolveTo(draftDraw());
      await previewFourPairs();
      expect(overlay()?.hidden).toBeFalse();
      expect(action('save')?.disabled).toBeFalse();

      await click('save');

      expect(drawRepo.saveDraft).toHaveBeenCalledTimes(1);
      expect(overlay()?.hidden).toBeTrue();
      expect(cardNames().every(name => name.style.opacity === '')).toBeTrue();
    });

    it('"Ver sorteo" replays the draw', async () => {
      const play = spyOn(DrawShuffleComponent.prototype, 'play').and.callThrough();
      await previewFourPairs();
      await click('skip-draw');
      expect(action('replay-draw')?.textContent).toContain('Ver sorteo');

      await click('replay-draw');

      expect(play).toHaveBeenCalledTimes(2);
      expect(overlay()?.hidden).toBeFalse();
      expect(action('replay-draw')?.disabled).toBeTrue();
    });

    it('shows the final grid immediately under reduced motion and offers no replay', async () => {
      const realMatchMedia = window.matchMedia.bind(window);
      const noop = () => undefined;
      spyOn(window, 'matchMedia').and.callFake((query: string) => (query.includes('prefers-reduced-motion')
        ? ({ matches: true, media: query, addListener: noop, removeListener: noop, addEventListener: noop, removeEventListener: noop }) as unknown as MediaQueryList
        : realMatchMedia(query)));
      await previewFourPairs();

      expect(overlay()?.hidden).toBeTrue();
      expect(action('replay-draw')).toBeNull();
      expect(cardNames().length).toBe(4);
      expect(cardNames().every(name => name.style.opacity === '')).toBeTrue();
    });

    it('plays a saved draw on demand, without a preview', async () => {
      drawRepo.get.and.resolveTo(draftDraw());
      await render();
      expect(overlay()?.hidden).toBeTrue();

      await click('replay-draw');

      expect(overlay()?.hidden).toBeFalse();
    });
  });

  describe('action emphasis (S8)', () => {
    function variantOf(name: string): string {
      const button = action(name);
      if (!button) throw new Error(`${name} action not rendered`);
      return button.classList.contains('async-btn--primary') ? 'primary'
        : button.classList.contains('async-btn--secondary') ? 'secondary' : 'other';
    }

    it('makes "Replace participants" the primary paste action and the others secondary', async () => {
      await render();

      expect(variantOf('paste-replace')).toBe('primary');
      expect(variantOf('paste-check')).toBe('secondary');
      expect(variantOf('paste-append')).toBe('secondary');
      expect(text('[data-action="paste-replace"]')).toBe('Reemplazar participantes');
    });

    it('makes "Save draft" the primary action and the preview and regenerate secondary', async () => {
      drawRepo.get.and.resolveTo(draftDraw());
      await render();

      expect(variantOf('save')).toBe('primary');
      expect(variantOf('preview')).toBe('secondary');
      expect(variantOf('regenerate')).toBe('secondary');
    });
  });

  describe('participants section and draw options (round 3: S6, S7)', () => {
    const STORAGE_KEY = 'zh.adminDraw.participantsExpanded';
    const toggle = () => element.querySelector<HTMLButtonElement>('[data-action="toggle-participants"]')!;
    const body = () => element.querySelector<HTMLElement>('#draw-admin-participants-body')!;
    const switchInput = (name: string) =>
      element.querySelector<HTMLInputElement>(`zh-switch[formcontrolname="${name}"] input[role="switch"]`);
    const addButton = () => element.querySelector<HTMLButtonElement>('.draw-admin__participants .child-grid__btn-add');
    const rowInputs = (index: number) =>
      Array.from(element.querySelectorAll('.draw-admin__participants .child-grid__row')[index]?.querySelectorAll('input') ?? []);

    beforeEach(() => sessionStorage.removeItem(STORAGE_KEY));
    afterEach(() => sessionStorage.removeItem(STORAGE_KEY));

    it('collapses and expands the participants behind a heading button with the count badge, keeping the count status', async () => {
      drawRepo.get.and.resolveTo(draftDraw());
      await render();

      expect(toggle().closest('h3')?.id).toBe('draw-admin-participants-title');
      expect(toggle().getAttribute('aria-expanded')).toBe('true');
      expect(toggle().getAttribute('aria-controls')).toBe('draw-admin-participants-body');
      expect(text('.draw-admin__participants .draw-admin__section-header .draw-admin__count')).toContain('4 participantes');
      expect(body().hidden).toBeFalse();

      toggle().click();
      fixture.detectChanges();

      expect(toggle().getAttribute('aria-expanded')).toBe('false');
      expect(body().hidden).toBeTrue();
      expect(text('.draw-admin__count')).toContain('4');
      expect(component.participants.length).toBe(4);

      toggle().click();
      fixture.detectChanges();
      expect(body().hidden).toBeFalse();
    });

    it('remembers the collapsed state for the session', async () => {
      await render();
      toggle().click();
      fixture.detectChanges();
      expect(sessionStorage.getItem(STORAGE_KEY)).toBe('false');
      fixture.destroy();

      await render();

      expect(toggle().getAttribute('aria-expanded')).toBe('false');
      expect(body().hidden).toBeTrue();
    });

    it('focuses Jugador 1 of the participant row just added', async () => {
      await render();
      fillPairs([['Ana', 'Bea']]);

      addButton()!.click();
      await settle(fixture);

      expect(component.participants.length).toBe(2);
      expect(document.activeElement).toBe(rowInputs(1)[0]);
      expect(headers()[0]).toBe('Jugador 1');
    });

    it('expands the section when a participant row is added while it is collapsed', async () => {
      await render();
      toggle().click();
      fixture.detectChanges();

      component.onParticipantAdded();
      await settle(fixture);

      expect(toggle().getAttribute('aria-expanded')).toBe('true');
      expect(body().hidden).toBeFalse();
    });

    it('shows the third-place and super tie-break options as switches bound to the same form values', async () => {
      drawRepo.get.and.resolveTo(draftDraw());
      await render();

      expect(element.querySelector('.draw-admin__form input[type="checkbox"]:not([role="switch"])')).toBeNull();
      const thirdPlace = switchInput('thirdPlaceMatch')!;
      const superTiebreak = switchInput('thirdSetSuperTiebreak')!;
      expect(thirdPlace.checked).toBeTrue();
      expect(superTiebreak.checked).toBeTrue();
      expect(text('zh-switch[formcontrolname="thirdPlaceMatch"] .zh-switch__label')).toBe('Jugar partido por el tercer puesto');
      expect(text('zh-switch[formcontrolname="thirdSetSuperTiebreak"] .zh-switch__label')).toBe('Tercer set como super tie-break a 10');
      expect(text('zh-switch[formcontrolname="thirdSetSuperTiebreak"] .zh-switch__hint'))
        .toBe('Se aplica al cargar resultados: el tercer set se gana a 10 puntos con 2 de diferencia.');

      thirdPlace.click();
      superTiebreak.click();
      fixture.detectChanges();

      expect(component.form.controls.thirdPlaceMatch.value).toBeFalse();
      expect(component.form.controls.thirdSetSuperTiebreak.value).toBeFalse();
    });
  });

  describe('scoring kind (S3)', () => {
    function scoringCard(kind: 'sets' | 'goals'): HTMLInputElement {
      const input = element.querySelector<HTMLInputElement>(`[data-field="scoring-kind"] [data-value="${kind}"] input`);
      if (!input) throw new Error(`scoring kind ${kind} not rendered`);
      return input;
    }

    function superTiebreakSwitch(): HTMLInputElement | null {
      return element.querySelector<HTMLInputElement>('zh-switch[formcontrolname="thirdSetSuperTiebreak"] input');
    }

    it('defaults a new draw to the goals kind of the tournament sport, hides the super tie-break and sends the kind', async () => {
      lookups = { sports: [{ id: 's-1', name: 'Fútbol', scoringKind: 'goals' }] };
      drawRepo.preview.and.resolveTo(draftDraw());
      await render();

      expect(text('[data-field="scoring-kind"]')).toContain('Forma de puntuar');
      expect(scoringCard('goals').checked).toBeTrue();
      expect(scoringCard('sets').checked).toBeFalse();
      expect(superTiebreakSwitch()).toBeNull();

      fillPairs([['Ana', 'Bea'], ['Caro', 'Dani']]);
      await click('preview');

      expect(lastRequest(drawRepo.preview).options).toEqual({ knockout: { thirdPlaceMatch: false }, scoring: { kind: 'goals' } });
    });

    it('defaults to sets with the super tie-break when the sport scores by sets or is unknown', async () => {
      lookups = { sports: [{ id: 's-1', name: 'Pádel', scoringKind: 'sets' }] };
      drawRepo.saveDraft.and.resolveTo(draftDraw());
      await render();

      expect(scoringCard('sets').checked).toBeTrue();
      expect(superTiebreakSwitch()).not.toBeNull();
      fillPairs([['Ana', 'Bea'], ['Caro', 'Dani']]);
      await click('save');
      expect(lastRequest(drawRepo.saveDraft).options.scoring).toEqual({ kind: 'sets', thirdSetSuperTiebreak: true });
    });

    it('lets the admin switch the kind: goals hides the super tie-break and the request follows', async () => {
      drawRepo.preview.and.resolveTo(draftDraw());
      await render();
      expect(scoringCard('sets').checked).toBeTrue();

      scoringCard('goals').click();
      fixture.detectChanges();
      expect(superTiebreakSwitch()).toBeNull();

      fillPairs([['Ana', 'Bea'], ['Caro', 'Dani']]);
      await click('preview');
      expect(lastRequest(drawRepo.preview).options.scoring).toEqual({ kind: 'goals' });

      scoringCard('sets').click();
      fixture.detectChanges();
      expect(superTiebreakSwitch()).not.toBeNull();
    });

    it('loads the kind of a stored draw, and a stored draw without one as sets, whatever the sport says', async () => {
      lookups = { sports: [{ id: 's-1', name: 'Fútbol', scoringKind: 'goals' }] };
      drawRepo.get.and.resolveTo(draftDraw());
      await render();
      expect(scoringCard('sets').checked).toBeTrue();

      const goalsDraw = draftDraw();
      goalsDraw.options = { knockout: { thirdPlaceMatch: false }, scoring: { kind: 'goals', bestOf: 3, thirdSetSuperTiebreak: true } };
      lookups = { sports: [{ id: 's-1', name: 'Pádel', scoringKind: 'sets' }] };
      drawRepo.get.and.resolveTo(goalsDraw);
      await component.reload();
      fixture.detectChanges();
      expect(scoringCard('goals').checked).toBeTrue();
      expect(superTiebreakSwitch()).toBeNull();
    });
  });

  describe('public link of the published draw (S8)', () => {
    const publicTournament = { ...tournament, isPublic: true, publicSlug: 'copa-verano' } as Tournament;

    function useTournament(value: Tournament): void {
      const tournamentRepo = TestBed.inject(ApiTournamentAdminRepository) as unknown as { getById: jasmine.Spy };
      tournamentRepo.getById.and.resolveTo(value);
    }

    function linkUrl(): string | null {
      return element.querySelector('[data-state="public-link"] [data-field="public-draw-url"]')?.getAttribute('href') ?? null;
    }

    it('shows the tournament public URL right after publishing and opens it on the Cuadros tab (S5, L2)', async () => {
      useTournament(publicTournament);
      drawRepo.get.and.resolveTo(draftDraw());
      drawRepo.publish.and.resolveTo(publishedDraw());
      await render();
      expect(element.querySelector('[data-state="public-link"]')).toBeNull();

      await click('publish');

      // Same link as the tournament form's "Enlace público".
      const expected = `${window.location.origin}/tournaments/copa-verano`;
      expect(linkUrl()).toBe(expected);
      expect(text('[data-state="public-link"] [data-field="public-draw-url"]')).toBe(expected);
      const open = element.querySelector<HTMLAnchorElement>('[data-action="open-public-draw"]');
      expect(open?.getAttribute('href')).toBe(`${expected}?tab=bracket`);
      expect(open?.target).toBe('_blank');
      expect(open?.rel).toContain('noopener');
      expect(action('copy-public-draw')).not.toBeNull();
      expect(action('unpublish')?.disabled).toBeFalse();
    });

    it('copies the tournament public URL', async () => {
      useTournament(publicTournament);
      drawRepo.get.and.resolveTo(publishedDraw());
      const writeText = spyOn(navigator.clipboard, 'writeText').and.resolveTo();
      await render();

      await click('copy-public-draw');

      expect(writeText).toHaveBeenCalledOnceWith(`${window.location.origin}/tournaments/copa-verano`);
      expect(notifications.success).toHaveBeenCalledWith('admin.tournaments.share.copySuccess');
    });

    it('keeps the link while the draw is published and removes it after unpublishing', async () => {
      useTournament(publicTournament);
      drawRepo.get.and.resolveTo(publishedDraw());
      drawRepo.unpublish.and.resolveTo(draftDraw());
      await render();
      expect(linkUrl()).not.toBeNull();
      expect(element.querySelector('[data-hint="public-link-edit"]')).not.toBeNull();

      await click('unpublish');

      expect(element.querySelector('[data-state="public-link"]')).toBeNull();
      expect(action('publish')).not.toBeNull();
    });

    it('explains that a published draw of a private tournament is not public yet and how to fix it', async () => {
      useTournament({ ...tournament, isPublic: false, publicSlug: 'copa-verano' } as Tournament);
      drawRepo.get.and.resolveTo(publishedDraw());
      await render();

      expect(element.querySelector('[data-state="public-link"]')).toBeNull();
      // The text starts after the lock icon ligature.
      expect(text('[data-state="public-link-private"]'))
        .toContain('La grilla está publicada, pero la página del torneo es privada: nadie más puede verla. Para compartirla, editá el torneo en Torneos y activá "Mostrar públicamente".');
      expect(action('unpublish')?.disabled).toBeFalse();
    });

    it('shows no link while the draw is a draft', async () => {
      useTournament(publicTournament);
      drawRepo.get.and.resolveTo(draftDraw());
      await render();

      expect(element.querySelector('[data-state="public-link"]')).toBeNull();
      expect(element.querySelector('[data-state="public-link-private"]')).toBeNull();
    });
  });

  it('checks a pasted list and replaces the participants', async () => {
    await render();
    component.pasteControl.setValue('Ana / Bea [1] #Norte\nCaro / Dani\nEva');
    fixture.detectChanges();

    await click('paste-check');
    expect(text('.draw-admin__paste-issues')).toContain('Línea 3');
    expect(action('paste-replace')?.disabled).toBeTrue();

    component.pasteControl.setValue('Ana / Bea [1] #Norte\nCaro / Dani');
    fixture.detectChanges();
    await click('paste-check');
    expect(element.querySelectorAll('.draw-admin__paste-preview li').length).toBe(2);

    await click('paste-replace');
    expect(component.participants.length).toBe(2);
    expect(component.participants.at(0).value).toEqual(jasmine.objectContaining({
      member1: 'Ana', member2: 'Bea', seedRank: 1, separationKey: 'Norte'
    }));
    expect(text('.draw-admin__count')).toContain('2');
  });

  it('acts as a tournament picker without a tournament id', async () => {
    params.next(convertToParamMap({}));
    await render();
    const router = TestBed.inject(Router);
    const navigate = spyOn(router, 'navigate').and.resolveTo(true);

    expect(tournamentService.loadTournaments).toHaveBeenCalled();
    expect(drawRepo.get).not.toHaveBeenCalled();
    component.pickerControl.setValue('t-2');

    expect(navigate).toHaveBeenCalledOnceWith(['/admin/tournaments', 't-2', 'draw']);
  });

  it('shows the error state when the draw cannot be loaded', async () => {
    drawRepo.get.and.rejectWith(new Error('tournaments.errors.forbidden'));
    await render();

    expect(element.querySelector('app-error-state')).not.toBeNull();
    expect(text('app-error-state')).toContain('No tiene acceso a los torneos');
  });

  it('keeps participant ids of a loaded draw in the request', async () => {
    const draw = draftDraw();
    draw.participants = buildDrawParticipants(2).map((participant, index) => ({ ...participant, id: `x${index}` }));
    drawRepo.get.and.resolveTo(draw);
    drawRepo.preview.and.resolveTo(draw);
    await render();

    await click('preview');

    expect(lastRequest(drawRepo.preview).participants.map(participant => participant.id)).toEqual(['x0', 'x1']);
  });

  describe('import confirmed registrations (S4)', () => {
    const confirmed: DrawParticipant[] = [
      { id: 'r-1', displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], seedRank: null, separationKey: 'Norte' },
      { id: 'r-2', displayName: 'Caro Ruiz / Dani Sosa', members: ['Caro Ruiz', 'Dani Sosa'], seedRank: null, separationKey: null }
    ];

    function translated(key: string): string {
      return TestBed.inject(I18nService).translate(key);
    }

    it('fills an empty list at once with the confirmed registrations, keeping their ids', async () => {
      registrationRepo.getDrawParticipants.and.resolveTo(confirmed);
      drawRepo.preview.and.resolveTo(draftDraw());
      await render();

      await click('import-confirmed');

      expect(registrationRepo.getDrawParticipants).toHaveBeenCalledOnceWith('t-1');
      expect(element.querySelector('app-confirm-dialog')).toBeNull();
      expect(component.participants.length).toBe(2);
      expect(component.participants.at(0).value).toEqual(jasmine.objectContaining({
        member1: 'Ana Gil', member2: 'Bea Paz', displayName: '', separationKey: 'Norte', seedRank: null
      }));
      expect(notifications.success).toHaveBeenCalledWith(translated('adminDraw.import.done').replace('{count}', '2'));

      await click('preview');
      expect(lastRequest(drawRepo.preview).participants.map(p => [p.id, p.displayName])).toEqual([
        ['r-1', 'Ana Gil / Bea Paz'], ['r-2', 'Caro Ruiz / Dani Sosa']
      ]);
    });

    it('keeps the registration of each imported participant in the saved draw, and none for rows added by hand (match scheduling)', async () => {
      registrationRepo.getDrawParticipants.and.resolveTo(confirmed.map(participant => ({ ...participant, registrationId: participant.id })));
      drawRepo.saveDraft.and.resolveTo(draftDraw());
      await render();

      await click('import-confirmed');
      component.participants.push(component.createRow());
      component.participants.at(2).patchValue({ member1: 'Eva Luz', member2: 'Flor Mar' });
      fixture.detectChanges();
      await click('save');

      expect(lastRequest(drawRepo.saveDraft).participants.map(p => [p.displayName, p.registrationId ?? null])).toEqual([
        ['Ana Gil / Bea Paz', 'r-1'], ['Caro Ruiz / Dani Sosa', 'r-2'], ['Eva Luz / Flor Mar', null]
      ]);
    });

    it('keeps the registration of the participants of a stored draft when it is saved again (match scheduling)', async () => {
      const stored = draftDraw();
      stored.participants = stored.participants.map((participant, index) => index === 0 ? { ...participant, registrationId: 'r-9' } : participant);
      drawRepo.get.and.resolveTo(stored);
      drawRepo.saveDraft.and.resolveTo(stored);
      await render();

      await click('save');

      const sent = lastRequest(drawRepo.saveDraft).participants;
      expect(sent[0].registrationId).toBe('r-9');
      expect(sent.slice(1).every(p => p.registrationId === undefined)).toBeTrue();
    });

    it('asks before replacing existing rows and keeps them when cancelled', async () => {
      registrationRepo.getDrawParticipants.and.resolveTo(confirmed);
      await render();
      fillPairs([['Eva', 'Flor'], ['Gala', 'Hebe'], ['Iris', 'Juana']]);

      await click('import-confirmed');
      expect(element.querySelector('app-confirm-dialog')).not.toBeNull();
      expect(component.participants.length).toBe(3);

      (element.querySelector('app-confirm-dialog .confirm-dialog__cancel button') as HTMLButtonElement).click();
      await settle(fixture);
      expect(element.querySelector('app-confirm-dialog')).toBeNull();
      expect(component.participants.length).toBe(3);
      expect(component.participants.at(0).value.member1).toBe('Eva');
      expect(notifications.success).not.toHaveBeenCalled();
    });

    it('replaces the existing rows after confirmation', async () => {
      registrationRepo.getDrawParticipants.and.resolveTo(confirmed);
      await render();
      fillPairs([['Eva', 'Flor'], ['Gala', 'Hebe'], ['Iris', 'Juana']]);

      await click('import-confirmed');
      (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(element.querySelector('app-confirm-dialog')).toBeNull();
      expect(component.participants.length).toBe(2);
      expect(component.participants.at(1).value.member1).toBe('Caro Ruiz');
      expect(notifications.success).toHaveBeenCalledWith(translated('adminDraw.import.done').replace('{count}', '2'));
    });

    it('explains that there are no confirmed registrations yet and keeps the rows', async () => {
      await render();
      fillPairs([['Eva', 'Flor'], ['Gala', 'Hebe']]);

      await click('import-confirmed');

      expect(text('[data-state="import-empty"]')).toBe(translated('adminDraw.import.empty'));
      expect(element.querySelector('app-confirm-dialog')).toBeNull();
      expect(component.participants.length).toBe(2);
    });

    it('shows the translated error and keeps the rows when the registrations cannot be read', async () => {
      registrationRepo.getDrawParticipants.and.rejectWith(new Error('tournaments.errors.forbidden'));
      await render();
      fillPairs([['Eva', 'Flor'], ['Gala', 'Hebe']]);

      await click('import-confirmed');

      expect(text('[data-state="import-error"]')).toBe(translated('tournaments.errors.forbidden'));
      expect(component.participants.length).toBe(2);
      expect(element.querySelector('app-confirm-dialog')).toBeNull();
    });

    it('shows the loading state while the registrations are read', async () => {
      let resolve!: (participants: DrawParticipant[]) => void;
      registrationRepo.getDrawParticipants.and.returnValue(new Promise(r => (resolve = r)));
      await render();

      await click('import-confirmed');
      expect(element.querySelector('[data-state="import-loading"]')).not.toBeNull();
      expect(action('import-confirmed')?.disabled).toBeTrue();

      resolve(confirmed);
      await settle(fixture);
      expect(element.querySelector('[data-state="import-loading"]')).toBeNull();
      expect(component.participants.length).toBe(2);
    });

    it('is locked when the draw has results', async () => {
      drawRepo.get.and.resolveTo(draftWithResults());
      await render();

      expect(action('import-confirmed')?.disabled).toBeTrue();
      component.importConfirmed();
      await settle(fixture);
      expect(registrationRepo.getDrawParticipants).not.toHaveBeenCalled();
    });
  });

  describe('import from registrations (S1)', () => {
    const seeded: DrawParticipant[] = [
      { id: 'r-1', displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], seedRank: 2, separationKey: 'Norte' },
      { id: 'r-2', displayName: 'Caro Ruiz / Dani Sosa', members: ['Caro Ruiz', 'Dani Sosa'], seedRank: 1, separationKey: null },
      { id: 'r-3', displayName: 'Eva Luna / Flor Gil', members: ['Eva Luna', 'Flor Gil'], seedRank: null, separationKey: null }
    ];

    function openedFromRegistrations(): jasmine.Spy {
      routeSnapshot.queryParamMap = convertToParamMap({ import: 'confirmed' });
      return spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    }

    it('imports the confirmed registrations with their seeds when opened with ?import=confirmed', async () => {
      const navigate = openedFromRegistrations();
      registrationRepo.getDrawParticipants.and.resolveTo(seeded);
      drawRepo.preview.and.resolveTo(draftDraw());
      await render();

      expect(registrationRepo.getDrawParticipants).toHaveBeenCalledOnceWith('t-1');
      expect(component.participants.getRawValue().map(row => [row.member1, row.seedRank])).toEqual([
        ['Ana Gil', 2], ['Caro Ruiz', 1], ['Eva Luna', null]
      ]);
      expect(navigate).toHaveBeenCalledOnceWith(['/admin/tournaments', 't-1', 'draw'], { replaceUrl: true });

      await click('preview');
      expect(lastRequest(drawRepo.preview).participants.map(p => [p.id, p.seedRank])).toEqual([
        ['r-1', 2], ['r-2', 1], ['r-3', null]
      ]);
    });

    it('asks before replacing the rows of a stored draft', async () => {
      openedFromRegistrations();
      registrationRepo.getDrawParticipants.and.resolveTo(seeded);
      drawRepo.get.and.resolveTo(draftDraw());
      await render();

      expect(element.querySelector('app-confirm-dialog')).not.toBeNull();
      (element.querySelector('app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);
      expect(component.participants.getRawValue().map(row => row.seedRank)).toEqual([2, 1, null]);
    });

    it('warns and imports nothing when the draw already has results', async () => {
      openedFromRegistrations();
      drawRepo.get.and.resolveTo(draftWithResults());
      await render();

      expect(registrationRepo.getDrawParticipants).not.toHaveBeenCalled();
      expect(notifications.warning).toHaveBeenCalledWith(
        TestBed.inject(I18nService).translate('adminDraw.import.lockedByResults'));
    });

    it('imports nothing without the parameter', async () => {
      await render();

      expect(registrationRepo.getDrawParticipants).not.toHaveBeenCalled();
    });
  });

  describe('result entry (F3)', () => {
    // The Lista button stores the visitor's draw view mode; keep it from reaching later specs.
    afterEach(() => localStorage.removeItem(DRAW_VIEW_MODE_STORAGE_KEY));

    function matchCard(id: string): HTMLButtonElement | null {
      return element.querySelector(`.draw-admin__result button[data-match-id="${id}"]`);
    }

    function showList(): void {
      (element.querySelectorAll('.draw-admin__result .draw-view__mode-btn')[1] as HTMLButtonElement).click();
      fixture.detectChanges();
    }

    function selectMatch(id: string): void {
      const bracket = fixture.debugElement.query(By.directive(TournamentBracketComponent)).componentInstance as TournamentBracketComponent;
      const match = draftWithResults().phases.flatMap(phase => phase.rounds.flatMap(round => round.matches)).find(item => item.id === id)!;
      bracket.matchSelected.emit(match);
      fixture.detectChanges();
    }

    it('opens the result dialog when a resolvable match of the saved draw is activated', async () => {
      drawRepo.get.and.resolveTo(draftWithResults());
      await render();

      matchCard('KO-R1-M1')!.click();
      fixture.detectChanges();

      expect(element.querySelector('app-match-result-dialog')).not.toBeNull();
      expect(element.querySelector('[data-hint="result-entry"]')).not.toBeNull();
    });

    it('explains why a match without both participants cannot take a result', async () => {
      drawRepo.get.and.resolveTo(draftWithResults());
      await render();

      selectMatch('KO-R2-M2');

      expect(element.querySelector('app-match-result-dialog')).toBeNull();
      expect(notifications.warning).toHaveBeenCalledWith('draws.errors.results.participants_pending');
    });

    it('does not offer result entry on an unsaved preview', async () => {
      drawRepo.preview.and.resolveTo(draftDraw());
      await render();
      fillPairs([['Ana', 'Bea'], ['Caro', 'Dani']]);
      await click('preview');

      matchCard('KO-R1-M1')!.click();
      fixture.detectChanges();
      expect(element.querySelector('app-match-result-dialog')).toBeNull();
      expect(element.querySelector('[data-hint="result-entry-preview"]')).not.toBeNull();
      expect(element.querySelector('[data-hint="result-entry"]')).toBeNull();
      expect(element.querySelector('[data-entry]')).withContext('no result entry marks on a preview').toBeNull();
    });

    it('shows the tournament statistics below the bracket of the saved draw, not of a preview (standings statistics S2)', async () => {
      // A draft without results: a draw with results locks the preview.
      drawRepo.get.and.resolveTo(draftDraw());
      drawRepo.preview.and.resolveTo(draftDraw());
      await render();

      const bracket = () => fixture.debugElement.query(By.directive(TournamentBracketComponent)).componentInstance as TournamentBracketComponent;
      expect(bracket().showStatistics()).toBeTrue();
      expect(element.querySelector('.draw-admin__result app-draw-statistics-table')).not.toBeNull();

      fillPairs([['Ana', 'Bea'], ['Caro', 'Dani']]);
      await click('preview');
      expect(bracket().showStatistics()).toBeFalse();
      expect(element.querySelector('.draw-admin__result app-draw-statistics-table')).toBeNull();
    });

    it('marks the matches of the saved draw as result entry points (S2)', async () => {
      drawRepo.get.and.resolveTo(draftWithResults());
      await render();
      showList();

      expect(matchCard('KO-R1-M1')!.getAttribute('data-entry')).toBe('edit');
      expect(matchCard('KO-R2-M1')!.getAttribute('data-entry')).toBe('enter');
      expect(matchCard('KO-R2-M2')!.getAttribute('data-entry')).toBe('waiting');
    });

    it('saves the result and refreshes the bracket from the response (the winner reaches the next match)', async () => {
      const draw = withResults(draftDraw(), {});
      drawRepo.get.and.resolveTo(draw);
      const response = withResults(draw, {
        'KO-R1-M1': buildMatchResult({ status: 'completed', sets: sets([6, 4], [6, 3]), winnerSide: 'home' })
      });
      drawRepo.saveMatchResult.and.resolveTo(response);
      await render();

      matchCard('KO-R1-M1')!.click();
      fixture.detectChanges();
      const dialog = element.querySelector('app-match-result-dialog')!;
      (dialog.querySelector('[data-field="status"] input[value="walkover"]') as HTMLInputElement).click();
      fixture.detectChanges();
      (dialog.querySelector('[data-field="winner"] input[value="home"]') as HTMLInputElement).click();
      fixture.detectChanges();
      (dialog.querySelector('[data-action="save-result"] button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(drawRepo.saveMatchResult).toHaveBeenCalledOnceWith('t-1', 'KO-R1-M1', {
        status: 'walkover', sets: [], winnerSide: 'home', courtName: null, scheduledAt: null, startedAt: null, finishedAt: null
      });
      expect(element.querySelector('app-match-result-dialog')).toBeNull();
      expect(notifications.success).toHaveBeenCalledWith('adminDraw.resultDialog.messages.saved');
      showList();
      const final = element.querySelector('.draw-admin__result [data-match-id="KO-R2-M1"]')!;
      const winnerName = draw.participants[0].members[0].split(' ').pop()!.toUpperCase();
      expect(final.textContent).toContain(winnerName);
    });

    it('keeps the dialog open with the translated API error when saving fails', async () => {
      drawRepo.get.and.resolveTo(draftWithResults());
      drawRepo.saveMatchResult.and.rejectWith(new Error('draws.errors.results.locked_by_next_match'));
      await render();

      matchCard('KO-R1-M1')!.click();
      fixture.detectChanges();
      (element.querySelector('#match-result-court') as HTMLInputElement).value = 'Central';
      element.querySelector('#match-result-court')!.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      (element.querySelector('[data-action="save-result"] button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(element.querySelector('app-match-result-dialog')).not.toBeNull();
      expect(text('.match-result__api-error')).toBe('No se puede cambiar: el ganador ya jugó el partido siguiente.');
    });

    it('clears a result after confirmation and refreshes the draw', async () => {
      const draw = draftWithResults();
      drawRepo.get.and.resolveTo(draw);
      drawRepo.saveMatchResult.and.resolveTo(withResults(draw, { 'KO-R1-M3': buildMatchResult({ status: 'scheduled', courtName: 'Cancha 3' }) }));
      await render();

      selectMatch('KO-R1-M3');
      (element.querySelector('[data-action="clear-result"] button') as HTMLButtonElement).click();
      fixture.detectChanges();
      (element.querySelector('app-match-result-dialog app-confirm-dialog .confirm-dialog__confirm button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(drawRepo.saveMatchResult).toHaveBeenCalledOnceWith('t-1', 'KO-R1-M3', {
        status: 'scheduled', sets: [], winnerSide: null, courtName: 'Cancha 3', scheduledAt: null, startedAt: null, finishedAt: null
      });
      expect(notifications.success).toHaveBeenCalledWith('adminDraw.resultDialog.messages.cleared');
      expect(element.querySelector('app-match-result-dialog')).toBeNull();
    });

    it('loads the tournament courts once for every result dialog of the page', async () => {
      drawRepo.get.and.resolveTo(draftWithResults());
      await render();
      expect(drawRepo.getCourts).not.toHaveBeenCalled();

      matchCard('KO-R1-M1')!.click();
      await settle(fixture);
      const options = zhSelectOptions(fixture, zhSelectTrigger(element, '#match-result-court-choice')).map(option => option.label);
      expect(options).toEqual(['Sin cancha asignada', 'Central', 'Lateral', 'Otra cancha']);

      (element.querySelector('[data-action="cancel-result"] button') as HTMLButtonElement).click();
      await settle(fixture);
      matchCard('KO-R1-M2')!.click();
      await settle(fixture);

      expect(element.querySelector('app-match-result-dialog')).not.toBeNull();
      expect(drawRepo.getCourts).toHaveBeenCalledOnceWith('t-1');
    });

    it('retries the court list after a failure', async () => {
      drawRepo.get.and.resolveTo(draftWithResults());
      drawRepo.getCourts.and.rejectWith(new Error('common.networkUnavailable'));
      await render();

      matchCard('KO-R1-M1')!.click();
      await settle(fixture);
      expect(element.querySelector('[data-hint="courts-error"]')).not.toBeNull();

      drawRepo.getCourts.and.resolveTo([{ id: 'court-1', name: 'Central' }]);
      (element.querySelector('[data-action="retry-courts"]') as HTMLButtonElement).click();
      await settle(fixture);

      expect(drawRepo.getCourts).toHaveBeenCalledTimes(2);
      expect(element.querySelector('[data-hint="courts-error"]')).toBeNull();
      expect(zhSelectOptions(fixture, zhSelectTrigger(element, '#match-result-court-choice')).map(option => option.value))
        .toContain('court-1');
    });

    it('closes the dialog, explains and reloads the draw when someone else changed it meanwhile', async () => {
      const reloaded = withResults(draftWithResults(), {
        'KO-R1-M3': buildMatchResult({ status: 'walkover', winnerSide: 'away' })
      });
      drawRepo.get.and.returnValues(Promise.resolve(draftWithResults()), Promise.resolve(reloaded));
      drawRepo.saveMatchResult.and.rejectWith(new Error('draws.errors.concurrent_modification'));
      await render();

      selectMatch('KO-R1-M3');
      (element.querySelector('[data-action="save-result"] button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(element.querySelector('app-match-result-dialog')).toBeNull();
      expect(notifications.warning).toHaveBeenCalledWith('draws.errors.concurrent_modification');
      expect(drawRepo.get).toHaveBeenCalledTimes(2);
      expect(component.draw()).toEqual(reloaded);
      expect(drawRepo.getCourts).toHaveBeenCalledTimes(1);
    });

    it('lists the result rules and the lock rule in the page help', async () => {
      await render();
      expect(component.helpSections.some(section => section.titleKey === 'adminDraw.help.resultEntry.title')).toBeTrue();
    });
  });

  describe('schedule step (match scheduling)', () => {
    const tab = (name: string) => element.querySelector<HTMLButtonElement>(`[role="tab"][data-tab="${name}"]`)!;
    const translated = (key: string) => TestBed.inject(I18nService).translate(key);

    it('keeps "Cronograma" disabled until the draw is saved and explains why', async () => {
      await render();
      expect(tab('draw').getAttribute('aria-selected')).toBe('true');
      expect(tab('schedule').textContent?.trim()).toContain(translated('adminDraw.tabs.schedule'));
      expect(tab('schedule').getAttribute('aria-disabled')).toBe('true');
      expect(text('[data-hint="schedule-needs-draw"]')).toBe(translated('adminDraw.tabs.scheduleLocked'));

      tab('schedule').click();
      await settle(fixture);
      expect(tab('draw').getAttribute('aria-selected')).toBe('true');
      expect(element.querySelector('app-draw-schedule-panel')).toBeNull();
      expect(scheduleRepo.getSlots).not.toHaveBeenCalled();
    });

    it('opens the schedule of the saved draw with the tournament courts, and goes back to the draw', async () => {
      drawRepo.get.and.resolveTo(draftDraw());
      await render();
      expect(tab('schedule').getAttribute('aria-disabled')).toBeNull();
      expect(element.querySelector('[data-hint="schedule-needs-draw"]')).toBeNull();

      tab('schedule').click();
      await settle(fixture);
      expect(tab('schedule').getAttribute('aria-selected')).toBe('true');
      expect(element.querySelector('app-draw-schedule-panel')).not.toBeNull();
      expect(element.querySelector('app-tournament-bracket')).toBeNull();
      expect(drawRepo.getCourts).toHaveBeenCalledOnceWith('t-1');
      expect(scheduleRepo.getSchedule).toHaveBeenCalledOnceWith('t-1');
      expect(Array.from(element.querySelectorAll('.zcs__court-name')).map(node => node.textContent?.trim())).toEqual(['Central', 'Lateral']);

      tab('draw').click();
      await settle(fixture);
      expect(element.querySelector('app-draw-schedule-panel')).toBeNull();
      expect(element.querySelector('app-tournament-bracket')).not.toBeNull();
    });

    it('moves between the steps with the arrow keys', async () => {
      drawRepo.get.and.resolveTo(draftDraw());
      await render();
      const list = element.querySelector<HTMLElement>('[role="tablist"]')!;
      list.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
      await settle(fixture);
      expect(tab('schedule').getAttribute('aria-selected')).toBe('true');
      expect(document.activeElement).toBe(tab('schedule'));
      list.dispatchEvent(new KeyboardEvent('keydown', { key: 'Home', bubbles: true }));
      await settle(fixture);
      expect(tab('draw').getAttribute('aria-selected')).toBe('true');
    });

    it('returns to the draw when the draw is deleted while the schedule is open', async () => {
      drawRepo.get.and.resolveTo(draftDraw());
      drawRepo.delete.and.resolveTo();
      await render();
      component.setTab('schedule');
      await settle(fixture);
      await component.confirmDelete();
      await settle(fixture);
      expect(component.shownTab()).toBe('draw');
      expect(element.querySelector('app-draw-schedule-panel')).toBeNull();
    });

    it('explains the schedule in the page help', async () => {
      await render();
      expect(component.helpSections.find(section => section.titleKey === 'adminDraw.help.schedule.title')?.items?.length).toBe(5);
    });
  });
});
