import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { TournamentsFormComponent } from './tournaments-form.component';
import { TournamentsFacadeService } from '../tournaments-facade.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { NotificationService } from '../../../../../core/services/notification.service';
import { Tournament, TournamentRule } from '../../../../../core/models';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { provideEagerTranslations } from '../../../../../core/i18n/i18n.testing';
import { zhSelectOptions, zhSelectTrigger } from '../../../../../shared/components/zh-select/zh-select.testing';

const baseTournament: Tournament = {
  id: 't-1', organizationId: 'org-1', name: 'Copa Verano', complexId: 'c-1', complexName: 'Arena', categoryId: '',
  categoryName: '', genderId: 'g-1', genderLabel: 'Mixto', tournamentTypeId: '', tournamentTypeName: '', sportId: 's-1',
  sportName: 'Pádel', modalityId: 'm-1', statusId: 'upcoming', statusLabel: 'upcoming', startDate: '2030-12-01',
  endDate: '2030-12-03', registrationStartDate: '', registrationEndDate: '', maxPairs: 16, description: '', rules: '',
  createdAt: '2026-01-01T00:00:00Z', key: 'copa_verano', isActive: true, selectedCourtIds: []
};

function createFacadeStub() {
  return {
    complexes: signal([{ id: 'c-1', name: 'Arena' }]),
    sports: signal([{ id: 's-1', name: 'Pádel', isActive: true }]),
    genders: signal([{ id: 'g-1', name: 'Mixto' }]),
    categories: signal([]),
    ruleSets: signal<TournamentRule[]>([]),
    modalities: signal([{ id: 'm-1', key: 'doubles', nameEs: 'Dobles', nameEn: 'Doubles', namePt: 'Duplas' }]),
    courtsForComplex: signal([]),
    loadingCourts: signal(false),
    getModalitiesForSport: () => [{ id: 'm-1', key: 'doubles', nameEs: 'Dobles', nameEn: 'Doubles', namePt: 'Duplas' }],
    getNextSortOrder: () => 1,
    computeStatus: () => ({ key: 'upcoming', labelKey: 'admin.tournaments.status.upcoming' }),
    loadCourtsForComplexes: jasmine.createSpy('loadCourtsForComplexes').and.resolveTo(),
    checkKeyExists: jasmine.createSpy('checkKeyExists').and.resolveTo(false),
    checkNameExists: jasmine.createSpy('checkNameExists').and.resolveTo(false),
    getComplexNames: () => 'Arena',
    getSportName: () => 'Pádel',
    getModalityName: () => 'Dobles',
    getRuleSetDescription: () => '',
    getGenderLabel: () => 'Mixto',
    getCategoryName: () => '',
    saveTournament: jasmine.createSpy('saveTournament').and.resolveTo(true),
    error: signal<string | null>(null),
    eligibilityProfiles: signal([
      { id: 'ep-1', name: 'Damas', key: '', description: null, sortOrder: null, isActive: true, createdAt: '', updatedAt: '' },
      { id: 'ep-2', name: 'Mixto', key: '', description: null, sortOrder: null, isActive: false, createdAt: '', updatedAt: '' }
    ]),
    loadEligibilityProfileId: jasmine.createSpy('loadEligibilityProfileId').and.resolveTo(null)
  };
}

describe('TournamentsFormComponent public visibility', () => {
  let fixture: ComponentFixture<TournamentsFormComponent>;
  let facade: ReturnType<typeof createFacadeStub>;
  let notification: jasmine.SpyObj<NotificationService>;

  async function render(tournament: Tournament | null, configure?: (stub: ReturnType<typeof createFacadeStub>) => void): Promise<void> {
    facade = createFacadeStub();
    configure?.(facade);
    notification = jasmine.createSpyObj<NotificationService>('NotificationService', ['success', 'error']);
    await TestBed.configureTestingModule({
      imports: [TournamentsFormComponent],
      providers: [
        { provide: TournamentsFacadeService, useValue: facade },
        { provide: AuthService, useValue: { isSystemAdmin: signal(false) } },
        { provide: NotificationService, useValue: notification },
        provideEagerTranslations()
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(TournamentsFormComponent);
    fixture.componentRef.setInput('tournament', tournament);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const host = () => fixture.nativeElement as HTMLElement;
  const visibilityToggle = () => host().querySelector<HTMLInputElement>('.tournaments-form__visibility input[type="checkbox"]')!;
  const shareLink = () => host().querySelector<HTMLAnchorElement>('.tournaments-form__share-link');
  const sharePending = () => host().querySelector<HTMLElement>('.tournaments-form__share-pending');
  const copyButton = () => host().querySelector<HTMLButtonElement>('.tournaments-form__share-copy');
  const expectedUrl = (slug: string) => `${window.location.origin}/tournaments/${slug}`;

  function toggleVisibility(): void {
    visibilityToggle().click();
    fixture.detectChanges();
  }

  async function submit(): Promise<void> {
    host().querySelector<HTMLButtonElement>('[data-action="save"] button')!.click();
    await fixture.whenStable();
  }

  it('renders the visibility toggle off for a new tournament with translated business help and no share link', async () => {
    await render(null);

    expect(visibilityToggle()).toBeTruthy();
    expect(visibilityToggle().checked).toBeFalse();
    const help = host().querySelector<HTMLElement>('.tournaments-form__visibility-help')!;
    expect(help.textContent!.trim().length).toBeGreaterThan(0);
    expect(help.textContent).not.toContain('admin.tournaments');
    expect(shareLink()).toBeNull();
    expect(sharePending()).toBeNull();
  });

  it('explains that the link is generated on save when a new tournament is turned public', async () => {
    await render(null);

    toggleVisibility();

    expect(visibilityToggle().checked).toBeTrue();
    expect(sharePending()).toBeTruthy();
    expect(sharePending()!.textContent).not.toContain('admin.tournaments');
    expect(shareLink()).toBeNull();
  });

  it('shows the exact share URL for a saved public tournament with a slug', async () => {
    await render({ ...baseTournament, isPublic: true, publicSlug: 'copa-verano-a1b2c3' });

    expect(visibilityToggle().checked).toBeTrue();
    expect(shareLink()!.textContent!.trim()).toBe(expectedUrl('copa-verano-a1b2c3'));
    expect(shareLink()!.getAttribute('href')).toBe(expectedUrl('copa-verano-a1b2c3'));
    expect(shareLink()!.getAttribute('rel')).toBe('noopener noreferrer');
    expect(sharePending()).toBeNull();
  });

  it('invites to share the link so competitors can register and follow the tournament live (S8)', async () => {
    await render({ ...baseTournament, isPublic: true, publicSlug: 'copa-verano-a1b2c3' });
    const i18n = TestBed.inject(I18nService);
    const hint = () => host().querySelector('.tournaments-form__share .field-hint__text')?.textContent?.trim();

    expect(hint()).toBe('Compartilo con los competidores: pueden ver el torneo, inscribirse mientras las inscripciones estén abiertas y seguir cuadros y resultados en vivo.');

    await i18n.setLocale('en');
    fixture.detectChanges();
    expect(hint()).toBe('Share it with competitors: they can see the tournament, register while registration is open and follow draws and results live.');

    await i18n.setLocale('pt');
    fixture.detectChanges();
    expect(hint()).toBe('Compartilhe com os competidores: eles podem ver o torneio, se inscrever enquanto as inscrições estiverem abertas e acompanhar chaves e resultados ao vivo.');
    await i18n.setLocale('es');
  });

  it('shows the generated-on-save note for a public tournament that has no slug yet', async () => {
    await render({ ...baseTournament, isPublic: true });

    expect(sharePending()).toBeTruthy();
    expect(shareLink()).toBeNull();
  });

  it('shows nothing for a private tournament and the same link again when it is turned public', async () => {
    await render({ ...baseTournament, isPublic: false, publicSlug: 'copa-verano-a1b2c3' });

    expect(shareLink()).toBeNull();
    expect(sharePending()).toBeNull();

    toggleVisibility();

    expect(shareLink()!.textContent!.trim()).toBe(expectedUrl('copa-verano-a1b2c3'));
  });

  it('copies the share URL to the clipboard and confirms success', async () => {
    await render({ ...baseTournament, isPublic: true, publicSlug: 'copa-verano-a1b2c3' });
    const writeText = spyOn(navigator.clipboard, 'writeText').and.resolveTo();

    copyButton()!.click();
    await fixture.whenStable();

    expect(writeText).toHaveBeenCalledOnceWith(expectedUrl('copa-verano-a1b2c3'));
    expect(notification.success).toHaveBeenCalledOnceWith('admin.tournaments.share.copySuccess');
  });

  it('reports an error when the clipboard is unavailable', async () => {
    await render({ ...baseTournament, isPublic: true, publicSlug: 'copa-verano-a1b2c3' });
    spyOn(navigator.clipboard, 'writeText').and.rejectWith(new Error('denied'));

    copyButton()!.click();
    await fixture.whenStable();

    expect(notification.error).toHaveBeenCalledOnceWith('admin.tournaments.share.copyError');
    expect(notification.success).not.toHaveBeenCalled();
  });

  it('submits isPublic true after the operator turns visibility on', async () => {
    await render({ ...baseTournament, isPublic: false });

    toggleVisibility();
    await submit();

    expect(facade.saveTournament).toHaveBeenCalledTimes(1);
    expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ id: 't-1', isPublic: true }));
  });

  it('submits isPublic false after the operator turns visibility off', async () => {
    await render({ ...baseTournament, isPublic: true, publicSlug: 'copa-verano-a1b2c3' });

    toggleVisibility();
    await submit();

    const payload = facade.saveTournament.calls.mostRecent().args[0];
    expect(payload.isPublic).toBeFalse();
  });

  describe('rule set selector (S14)', () => {
    const proSet: TournamentRule = {
      id: 'rule-pro-set', name: 'Pro Set 9 games',
      nameEs: 'Pro set a 9 juegos', nameEn: 'Pro Set 9 games', namePt: 'Pro set de 9 games',
      descriptionEs: 'Un set largo', descriptionEn: 'A pro set', descriptionPt: 'Um pro set',
      sortOrder: 2, isActive: true, createdAt: '2026-12-19', updatedAt: '2026-12-19'
    };

    it('names and describes each active rule set in the user language', async () => {
      await render(null, stub => stub.ruleSets.set([proSet, { ...proSet, id: 'rule-off', isActive: false }]));
      const component = fixture.componentInstance;

      expect(component.ruleSetOptions()).toEqual([{ value: 'rule-pro-set', label: 'Pro set a 9 juegos', description: 'Un set largo' }]);
      await TestBed.inject(I18nService).setLocale('pt');
      expect(component.ruleSetOptions()).toEqual([{ value: 'rule-pro-set', label: 'Pro set de 9 games', description: 'Um pro set' }]);
    });
  });

  describe('category tolerance (registration-experience S4)', () => {
    const toleranceField = () => host().querySelector<HTMLElement>('.tournaments-form__category-tolerance')!;

    it('offers 0 to 3 next to the category, starts a new tournament at 0 and explains the rule', async () => {
      await render(null);
      const component = fixture.componentInstance;
      const i18n = TestBed.inject(I18nService);

      expect(component.form.get('categoryTolerance')!.value).toBe('0');
      expect(component.categoryToleranceOptions().map(o => o.value)).toEqual(['0', '1', '2', '3']);
      expect(component.categoryToleranceOptions()[0].label).toBe(i18n.translate('admin.tournaments.form.categoryTolerance.option0'));
      expect(component.categoryToleranceOptions().every(o => !o.label.includes('admin.tournaments'))).toBeTrue();
      expect(toleranceField()).toBeTruthy();
      expect(toleranceField().textContent).toContain(i18n.translate('admin.tournaments.form.categoryTolerance'));
      expect(toleranceField().querySelector('app-field-hint')!.textContent)
        .toContain(i18n.translate('admin.tournaments.form.categoryTolerance.hint'));
      // Right after the category select
      const category = host().querySelector('zh-select[formcontrolname="categoryId"]')!;
      expect(category.nextElementSibling).toBe(toleranceField());
    });

    it('shows the stored tolerance of an edited tournament and saves it as a number', async () => {
      await render({ ...baseTournament, categoryTolerance: 2 });
      const control = fixture.componentInstance.form.get('categoryTolerance')!;
      expect(control.value).toBe('2');

      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ categoryTolerance: 2 }));

      control.setValue('1');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ categoryTolerance: 1 }));
    });

    it('reads a tournament without tolerance as 0 and saves 0', async () => {
      await render({ ...baseTournament });
      expect(fixture.componentInstance.form.get('categoryTolerance')!.value).toBe('0');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ categoryTolerance: 0 }));
    });

    it('refuses a value outside 0–3 and sends nothing', async () => {
      await render({ ...baseTournament });
      fixture.componentInstance.form.get('categoryTolerance')!.setValue('4');
      await submit();
      expect(facade.saveTournament).not.toHaveBeenCalled();
    });
  });

  describe('team size (teams S4)', () => {
    const teams = { id: 'm-teams', key: 'teams', nameEs: 'Equipos', nameEn: 'Teams', namePt: 'Equipes' };
    const withTeams = (stub: ReturnType<typeof createFacadeStub>) => {
      stub.modalities.set([teams]);
      stub.getModalitiesForSport = () => [teams];
    };
    const teamTournament = { ...baseTournament, modalityId: 'm-teams', teamMinMembers: 5, teamMaxMembers: 12 };
    const minInput = () => host().querySelector<HTMLInputElement>('#tournament-team-min-members');
    const maxInput = () => host().querySelector<HTMLInputElement>('#tournament-team-max-members');
    const sizeError = () => host().querySelector('[data-error="team-size"]')?.textContent?.trim();
    const type = (input: HTMLInputElement, value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };

    it('hides the fields for other modalities and sends no team size', async () => {
      await render({ ...baseTournament, teamMinMembers: 4, teamMaxMembers: 6 });
      expect(minInput()).toBeNull();
      expect(maxInput()).toBeNull();
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ teamMinMembers: null, teamMaxMembers: null }));
    });

    it('shows "Integrantes mínimos" and "Integrantes máximos" for the teams modality with the stored values and saves them as numbers', async () => {
      await render(teamTournament, withTeams);
      const i18n = TestBed.inject(I18nService);
      expect(host().querySelector('label[for="tournament-team-min-members"]')?.textContent?.trim()).toBe(i18n.translate('admin.tournaments.form.teamMinMembers'));
      expect(host().querySelector('label[for="tournament-team-max-members"]')?.textContent?.trim()).toBe(i18n.translate('admin.tournaments.form.teamMaxMembers'));
      expect([minInput()!.value, maxInput()!.value]).toEqual(['5', '12']);
      expect(host().querySelector('[data-field="team-min-members"] app-field-hint')?.textContent).toContain(i18n.translate('admin.tournaments.form.teamSize.hint'));

      type(maxInput()!, '7');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ teamMinMembers: 5, teamMaxMembers: 7 }));
    });

    it('leaves both optional: empty fields save no limit', async () => {
      await render({ ...teamTournament, teamMinMembers: null, teamMaxMembers: null }, withTeams);
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ teamMinMembers: null, teamMaxMembers: null }));
    });

    it('refuses a bound outside 1–50 and a minimum above the maximum, and sends nothing', async () => {
      await render(teamTournament, withTeams);
      const i18n = TestBed.inject(I18nService);

      type(minInput()!, '0');
      await submit();
      fixture.detectChanges();
      expect(sizeError()).toBe(i18n.translate('admin.tournaments.error.teamSizeRange'));

      type(minInput()!, '51');
      fixture.detectChanges();
      expect(sizeError()).toBe(i18n.translate('admin.tournaments.error.teamSizeRange'));

      type(minInput()!, '13');
      await submit();
      fixture.detectChanges();
      expect(sizeError()).toBe(i18n.translate('admin.tournaments.error.teamSizeOrder'));
      expect(facade.saveTournament).not.toHaveBeenCalled();
    });
  });

  describe('match duration (match scheduling)', () => {
    const durationInput = () => host().querySelector<HTMLInputElement>('#tournament-match-duration');
    const durationError = () => host().querySelector('[data-error="match-duration"]')?.textContent?.trim();
    const type = (value: string) => {
      durationInput()!.value = value;
      durationInput()!.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };

    it('starts a new tournament at 90 minutes with its translated label and hint, and saves it as a number', async () => {
      await render(null);
      const i18n = TestBed.inject(I18nService);
      expect(host().querySelector('label[for="tournament-match-duration"]')?.textContent?.trim()).toBe(i18n.translate('admin.tournaments.form.matchDuration'));
      expect(host().querySelector('[data-field="match-duration"] app-field-hint')?.textContent).toContain(i18n.translate('admin.tournaments.form.matchDuration.hint'));
      expect(durationInput()!.value).toBe('90');
    });

    it('shows the stored duration, a stored tournament without one as 90, and saves the edited value', async () => {
      await render({ ...baseTournament, matchDurationMinutes: 60 });
      expect(durationInput()!.value).toBe('60');
      type('75');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ matchDurationMinutes: 75 }));
    });

    it('reads a stored tournament without a duration as 90', async () => {
      await render(baseTournament);
      expect(durationInput()!.value).toBe('90');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ matchDurationMinutes: 90 }));
    });

    for (const value of ['14', '301', '', '45.5']) {
      it(`refuses "${value}" with the translated range message and sends nothing`, async () => {
        await render(baseTournament);
        type(value);
        await submit();
        fixture.detectChanges();
        expect(durationError()).toBe(TestBed.inject(I18nService).translate('admin.tournaments.error.matchDurationRange'));
        expect(facade.saveTournament).not.toHaveBeenCalled();
      });
    }

    it('accepts both bounds, 15 and 300', async () => {
      await render(baseTournament);
      type('15');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ matchDurationMinutes: 15 }));
      type('300');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ matchDurationMinutes: 300 }));
      expect(durationError()).toBeUndefined();
    });
  });

  describe('plan month limit (round 4 S6)', () => {
    const planError = () => host().querySelector('[data-error="plan-month-limit"]')?.textContent?.trim();
    const refuseMonth = (stub: ReturnType<typeof createFacadeStub>) => {
      stub.saveTournament.and.callFake(async () => {
        stub.error.set('tournaments.errors.plan_month_limit');
        return false;
      });
    };

    it('shows the plan message in the form when the save is refused for the month, and keeps the form open', async () => {
      await render(baseTournament, refuseMonth);
      const saved = jasmine.createSpy('saved');
      fixture.componentInstance.saved.subscribe(saved);

      await submit();
      fixture.detectChanges();

      expect(planError()).toBe('Tu plan permite 1 torneo por mes y ese mes ya tiene un torneo.');
      expect(host().querySelector('[data-error="plan-month-limit"]')?.getAttribute('role')).toBe('alert');
      expect(saved).not.toHaveBeenCalled();
    });

    it('translates the plan message in English and Portuguese', async () => {
      await render(baseTournament, refuseMonth);
      const i18n = TestBed.inject(I18nService);
      await submit();

      i18n.setLocale('en');
      fixture.detectChanges();
      expect(planError()).toBe('Your plan allows 1 tournament per month and that month already has one.');

      i18n.setLocale('pt');
      fixture.detectChanges();
      expect(planError()).toBe('Seu plano permite 1 torneio por mês e esse mês já tem um torneio.');
      i18n.setLocale('es');
    });

    it('shows nothing before a save, nor for another refusal', async () => {
      await render(baseTournament, stub => stub.error.set('tournaments.errors.plan_month_limit'));
      expect(planError()).toBeUndefined();

      facade.saveTournament.and.callFake(async () => {
        facade.error.set('tournaments.errors.invalid_team_size');
        return false;
      });
      await submit();
      fixture.detectChanges();
      expect(planError()).toBeUndefined();
    });
  });

  describe('eligibility profile picker (R2b, L8)', () => {
    it('lists the organization profiles, marks inactive ones and explains the inactive fallback', async () => {
      await render(null);
      const component = fixture.componentInstance;
      expect(component.eligibilityProfileOptions().map(o => o.value)).toEqual(['ep-1', 'ep-2']);
      expect(component.eligibilityProfileOptions()[0].label).toBe('Damas');
      expect(component.eligibilityProfileOptions()[1].label).not.toBe('Mixto');
      expect(host().querySelector('.tournaments-form__eligibility-profile zh-select')).toBeTruthy();
      expect(facade.loadEligibilityProfileId).not.toHaveBeenCalled();
    });

    it('loads the assigned profile of an existing tournament', async () => {
      await render({ ...baseTournament }, stub => stub.loadEligibilityProfileId.and.resolveTo('ep-1'));
      expect(facade.loadEligibilityProfileId).toHaveBeenCalledOnceWith('t-1');
      expect(fixture.componentInstance.eligibilityProfileControl.enabled).toBeTrue();
      expect(fixture.componentInstance.eligibilityProfileControl.value).toBe('ep-1');
    });

    it('sends no profile change when the choice is untouched', async () => {
      await render({ ...baseTournament }, stub => stub.loadEligibilityProfileId.and.resolveTo('ep-1'));
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[1]).toBeUndefined();
    });

    it('sends the new profile, or null to clear it, when the choice changed', async () => {
      await render({ ...baseTournament }, stub => stub.loadEligibilityProfileId.and.resolveTo('ep-1'));
      fixture.componentInstance.eligibilityProfileControl.setValue('ep-2');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[1]).toBe('ep-2');

      fixture.componentInstance.eligibilityProfileControl.setValue('');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[1]).toBeNull();
    });

    it('keeps the picker disabled and never clears the assignment when it cannot be read', async () => {
      await render({ ...baseTournament },
        stub => stub.loadEligibilityProfileId.and.rejectWith(new Error('tournaments.errors.not_found')));
      const component = fixture.componentInstance;
      expect(component.eligibilityProfileControl.disabled).toBeTrue();
      expect(component.eligibilityProfileLoadError()).toBe('tournaments.errors.not_found');
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[1]).toBeUndefined();
    });
  });

  describe('complex selector (S7)', () => {
    const complexCards = () => Array.from(host().querySelectorAll<HTMLElement>('.tournaments-form__complex-grid .zh-option-card'));
    const withTwoComplexes = (stub: ReturnType<typeof createFacadeStub>) => stub.complexes.set([
      { id: 'c-1', name: 'Arena' },
      { id: 'c-2', name: 'Norte', address: 'Av. 9 de Julio 100', cityName: 'Rosario' } as { id: string; name: string }
    ]);

    it('renders the complexes as selectable cards with their address', async () => {
      await render(null, withTwoComplexes);

      const [arena, norte] = complexCards();
      expect(arena.querySelector('input')?.type).toBe('checkbox');
      expect(arena.querySelector('.zh-option-card__description')).toBeNull();
      expect(norte.querySelector('.zh-option-card__description')?.textContent?.trim()).toBe('Av. 9 de Julio 100 · Rosario');
      expect(host().querySelector('.tournaments-form__complex-grid .zh-option-cards')?.getAttribute('aria-labelledby'))
        .toBe('tournament-complexes-label');
    });

    it('restores the stored complexes as selected when editing', async () => {
      await render({ ...baseTournament, complexIds: ['c-2', 'c-1'] }, withTwoComplexes);

      expect(complexCards().map(card => card.classList.contains('zh-option-card--selected'))).toEqual([true, true]);
      expect(fixture.componentInstance.selectedComplexIds()).toEqual(['c-2', 'c-1']);
    });

    it('loads the courts of the selected complexes in selection order and keeps the first as primary', async () => {
      await render({ ...baseTournament, complexId: '', complexIds: [] }, withTwoComplexes);
      facade.loadCourtsForComplexes.calls.reset();

      complexCards()[1].querySelector('input')!.click();
      complexCards()[0].querySelector('input')!.click();
      fixture.detectChanges();

      expect(fixture.componentInstance.selectedComplexIds()).toEqual(['c-2', 'c-1']);
      expect(facade.loadCourtsForComplexes.calls.mostRecent().args[0]).toEqual(['c-2', 'c-1']);
      await submit();
      expect(facade.saveTournament.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ complexId: 'c-2', complexIds: ['c-2', 'c-1'] }));
    });

    it('marks the selector invalid when saving without a complex', async () => {
      await render({ ...baseTournament, complexId: '', complexIds: [] });

      await submit();
      fixture.detectChanges();

      expect(host().querySelector('.tournaments-form__complex-grid .zh-option-cards')?.getAttribute('aria-invalid')).toBe('true');
      expect(host().querySelector('.tournaments-form__error')).toBeTruthy();
      expect(facade.saveTournament).not.toHaveBeenCalled();
    });
  });

  describe('gender options (S4)', () => {
    const scoped = [
      { id: 'g-f', name: 'Damas', key: 'female', appliesToPlayers: true, appliesToTournaments: true },
      { id: 'g-x', name: 'Mixto', key: 'mixed', appliesToPlayers: false, appliesToTournaments: true },
      { id: 'g-u', name: 'Sin definir', key: 'unspecified', appliesToPlayers: true, appliesToTournaments: false }
    ];
    const configure = (stub: ReturnType<typeof createFacadeStub>) => stub.genders.set(scoped as never);
    const genderSelectOptions = () => zhSelectOptions(fixture, zhSelectTrigger(
      Array.from(host().querySelectorAll('zh-select')).find(select => select.textContent!.includes('Género'))!, 'button'));

    it('offers only the genders that apply to tournaments: "Mixto" yes, "Sin definir" no', async () => {
      await render(null, configure);

      expect(fixture.componentInstance.genderOptions().map(o => o.label)).toEqual(['Damas', 'Mixto']);
      expect(genderSelectOptions().map(o => o.label).slice(1)).toEqual(['Damas', 'Mixto']);
    });

    it('still shows the stored gender of an edited tournament that no longer applies to tournaments', async () => {
      await render({ ...baseTournament, genderId: 'g-u' }, configure);

      expect(fixture.componentInstance.genderOptions().map(o => o.value)).toEqual(['g-f', 'g-x', 'g-u']);
    });
  });

  describe('field hints and alignment (S10)', () => {
    /** Global tokens are not loaded in unit tests: set the ones the form geometry depends on. */
    const tokens: Record<string, string> = {
      '--zh-space-2xs': '2px', '--zh-space-xs': '4px', '--zh-space-sm': '8px', '--zh-space-md': '16px',
      '--zh-space-lg': '24px', '--zh-space-xl': '32px', '--zh-font-size-xs': '0.75rem', '--zh-font-size-sm': '0.875rem',
      '--zh-font-size-md': '1rem', '--zh-radius-sm': '6px', '--zh-control-height': '40px', '--zh-control-radius': '6px',
      '--zh-control-font-size': '0.875rem', '--zh-control-padding-inline': '16px'
    };

    async function renderWide(width: number): Promise<void> {
      await render({ ...baseTournament, isPublic: true, publicSlug: 'copa-verano-a1b2c3' });
      await resize(width);
    }

    async function resize(width: number): Promise<void> {
      host().style.display = 'block';
      host().style.width = `${width}px`;
      Object.entries(tokens).forEach(([name, value]) => host().style.setProperty(name, value));
      for (let i = 0; i < 3; i++) {
        fixture.detectChanges();
        await new Promise(resolve => requestAnimationFrame(() => setTimeout(resolve)));
      }
      fixture.detectChanges();
    }

    /** Tops of the given element in each cell of the main grid that has one, grouped by grid row. */
    function topsByRow(selector: string): number[][] {
      const grid = host().querySelector('.tournaments-form__grid')!;
      const rows = new Map<number, number[]>();
      Array.from(grid.children).forEach(cell => {
        const control = cell.querySelector(selector);
        if (!control) return;
        const rowTop = Math.round(cell.getBoundingClientRect().top);
        rows.set(rowTop, [...(rows.get(rowTop) ?? []), control.getBoundingClientRect().top]);
      });
      return Array.from(rows.values());
    }

    it('lines the controls of each row up whatever the length of their hints', async () => {
      await renderWide(1100);
      for (const width of [1100, 820]) {
        await resize(width);
        const controls = topsByRow('select, .zh-select__trigger, input[type="text"], input[type="number"]').filter(row => row.length > 1);
        expect(controls.length).withContext(`${width}px`).toBeGreaterThan(0);
        controls.forEach(row => row.forEach(top => expect(top).withContext(`${width}px controls`).toBeCloseTo(row[0], 0)));
        const hints = topsByRow('app-field-hint').filter(row => row.length > 1);
        expect(hints.length).withContext(`${width}px`).toBeGreaterThan(0);
        hints.forEach(row => row.forEach(top => expect(top).withContext(`${width}px hints`).toBeCloseTo(row[0], 0)));
      }
    });

    it('gives every select and native input of the main grid the same height, radius and type, filling its cell (S6)', async () => {
      await renderWide(1100);
      const grid = host().querySelector('.tournaments-form__grid')!;
      const controls = Array.from(grid.children).flatMap(cell =>
        Array.from(cell.querySelectorAll<HTMLElement>('select, .zh-select__trigger, input[type="text"], input[type="number"]'))
          .filter(control => !control.closest('app-date-input'))
          .map(control => ({ control, cell: cell as HTMLElement })));
      const selects = controls.filter(({ control }) => control.tagName === 'SELECT' || control.matches('.zh-select__trigger'));
      const inputs = controls.filter(({ control }) => control.tagName === 'INPUT');
      expect(selects.length).toBeGreaterThan(2);
      expect(inputs.map(({ control }) => control.getAttribute('formcontrolname'))).toEqual(['name', 'maxPairs', 'matchDurationMinutes']);

      for (const { control, cell } of controls) {
        const style = getComputedStyle(control);
        const name = control.getAttribute('formcontrolname') ?? control.id;
        expect(control.getBoundingClientRect().height).withContext(`${name} height`).toBeCloseTo(40, 0);
        expect(style.borderTopLeftRadius).withContext(`${name} radius`).toBe('6px');
        expect(style.fontSize).withContext(`${name} font size`).toBe(getComputedStyle(selects[0].control).fontSize);
        expect(style.fontFamily).withContext(`${name} font family`).toBe(getComputedStyle(selects[0].control).fontFamily);
        expect(control.getBoundingClientRect().width).withContext(`${name} width`).toBeCloseTo(cell.getBoundingClientRect().width, 0);
      }
    });

    it('shows every hint through the shared field hint, the long ones behind a closed "i" toggle', async () => {
      await renderWide(1100);

      expect(host().querySelector('span.tournaments-form__hint:not([role])')).toBeNull();
      const eligibility = host().querySelector('.tournaments-form__eligibility-profile app-field-hint')!;
      const eligibilityToggle = eligibility.querySelector<HTMLButtonElement>('.field-hint__toggle')!;
      expect(eligibilityToggle.getAttribute('aria-expanded')).toBe('false');
      expect(eligibility.querySelector('.field-hint__text')!.textContent!.trim())
        .toBe(TestBed.inject(I18nService).translate('admin.tournaments.form.eligibilityProfileHint'));

      const visibilityHelp = host().querySelector('.tournaments-form__visibility-help')!;
      expect(visibilityHelp.tagName.toLowerCase()).toBe('app-field-hint');
      expect(visibilityHelp.querySelector('.field-hint__toggle')!.getAttribute('aria-expanded')).toBe('false');

      eligibilityToggle.click();
      fixture.detectChanges();
      expect(eligibilityToggle.getAttribute('aria-expanded')).toBe('true');
    });

    it('separates the public link box from the visibility help', async () => {
      await renderWide(1100);

      const help = host().querySelector('.tournaments-form__visibility-help')!.getBoundingClientRect();
      const share = host().querySelector<HTMLElement>('.tournaments-form__share')!;
      // Its own margin, so the space does not depend on the paragraph margins of the global reset
      expect(parseFloat(getComputedStyle(share).marginTop)).toBeGreaterThanOrEqual(16);
      expect(share.getBoundingClientRect().top - help.bottom).toBeGreaterThanOrEqual(16);
    });
  });
});
