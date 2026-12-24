import { ComponentFixture, TestBed, discardPeriodicTasks, fakeAsync, flush, tick } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { RegistrationWizardPageComponent } from './registration-wizard-page.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { PublicTournamentService } from '../../../../core/services/public-tournament.service';
import {
  ApiPublicRegistrationRepository,
  PUBLIC_REGISTRATION_ERRORS
} from '../../../../core/repositories/api/api-public-registration.repository';
import { ApiCategoryRepository } from '../../../../core/repositories/api/api-category.repository';
import { ApiGenderRepository } from '../../../../core/repositories/api/api-gender.repository';
import {
  Category,
  Gender,
  PublicPlayerMatch,
  PublicRegistrationInfo,
  PublicRegistrationResult,
  PublicTournament
} from '../../../../core/models';
import { buildPublicTournament } from '../../../../core/models/public-tournament.testing';
import { buildPublicRegistrationInfo } from '../../../../core/models/public-registration.testing';
import { PLAYER_SEARCH_DEBOUNCE_MS } from '../../components/public-player-search/public-player-search.component';
import { chooseZhSelectOption, zhSelectTrigger } from '../../../../shared/components/zh-select/zh-select.testing';

const cuarta: Category = { id: 'c-cuarta', name: 'Cuarta', shortName: '4ta', key: 'cuarta', level: 4, isActive: true, sortOrder: 4, createdAt: '', updatedAt: '' };
const genders: Gender[] = [
  { id: 'g-female', name: 'Femenino', key: 'female', isActive: true, sortOrder: 1, appliesToPlayers: true, appliesToTournaments: true, createdAt: '', updatedAt: '' },
  { id: 'g-male', name: 'Masculino', key: 'male', isActive: true, sortOrder: 2, appliesToPlayers: true, appliesToTournaments: true, createdAt: '', updatedAt: '' },
  { id: 'g-mixed', name: 'Mixto', key: 'mixed', isActive: true, sortOrder: 3, appliesToPlayers: false, appliesToTournaments: true, createdAt: '', updatedAt: '' },
  { id: 'g-unspecified', name: 'Sin definir', key: 'unspecified', isActive: true, sortOrder: 4, appliesToPlayers: true, appliesToTournaments: false, createdAt: '', updatedAt: '' }
];
const es = (key: string) => ES_TRANSLATIONS[key];
const juana: PublicPlayerMatch = { id: 'p-juana', displayName: 'Juana Pérez', clubName: 'Club Norte', categoryName: 'Cuarta', genderKey: 'female' };
const rosa: PublicPlayerMatch = { id: 'p-rosa', displayName: 'Rosa Gil', clubName: null, categoryName: 'Cuarta', genderKey: 'female' };

describe('RegistrationWizardPageComponent', () => {
  let fixture: ComponentFixture<RegistrationWizardPageComponent>;
  let element: HTMLElement;
  let repository: jasmine.SpyObj<ApiPublicRegistrationRepository>;
  let tournament: PublicTournament | null;
  let info: PublicRegistrationInfo;
  let categories: Category[];
  let submitted: PublicRegistrationResult;

  /** fakeAsync that destroys the page (stopping the resend countdown) and drains the focus timers of the code input. */
  const scenario = (body: () => void) => fakeAsync(() => {
    body();
    fixture?.destroy();
    flush();
    discardPeriodicTasks();
  });

  const text = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const render = () => { tick(); fixture.detectChanges(); };
  const button = (selector: string) => element.querySelector<HTMLButtonElement>(`${selector} button`)!;
  const type = (selector: string, value: string, event = 'input') => {
    const field = element.querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
    field.value = value;
    field.dispatchEvent(new Event(event));
    fixture.detectChanges();
  };
  /** Opens "Cargar manualmente" on a slot. */
  const manual = (slot: number) => {
    element.querySelector<HTMLButtonElement>(`[data-slot="${slot}"] .rw-player__manual button`)!.click();
    fixture.detectChanges();
    render();
  };
  /** Picks a gender or category card of a manually typed slot. */
  const pick = (slot: number, field: 'genderId' | 'categoryId', value: string) => {
    element.querySelector<HTMLInputElement>(`[data-field="slot-${slot}-${field}"] input[value="${value}"]`)!.click();
    fixture.detectChanges();
  };
  const fillSlot = (slot: number, firstName: string, lastName: string, genderId = 'g-female', email = '') => {
    if (!element.querySelector(`#slot-${slot}-firstName`)) manual(slot);
    type(`#slot-${slot}-firstName`, firstName);
    type(`#slot-${slot}-lastName`, lastName);
    if (email) type(`#slot-${slot}-email`, email);
    if (genderId) pick(slot, 'genderId', genderId);
  };
  /** Types in the circuit search of a slot and lets the debounce and the answer through. */
  const search = (slot: number, query: string) => {
    type(`#slot-${slot}-search`, query);
    tick(PLAYER_SEARCH_DEBOUNCE_MS);
    fixture.detectChanges();
    render();
  };
  const optionsOf = (slot: number) => Array.from(element.querySelectorAll<HTMLElement>(`[data-slot="${slot}"] [role="option"]`));
  const next = () => {
    button('.rw-step--participants .rw-sheet__foot app-async-button').click();
    fixture.detectChanges();
    render();
  };
  /** Leaves the availability step as it is (optional, polish S5). */
  const skipAvailability = () => {
    button('.rw-step--availability .rw-next').click();
    fixture.detectChanges();
    render();
  };
  const typeCode = (code: string) => {
    element.querySelectorAll<HTMLInputElement>('.otp-input__digit').forEach((digit, i) => {
      digit.value = code[i] ?? '';
      digit.dispatchEvent(new Event('input'));
    });
    fixture.detectChanges();
  };
  const create = () => {
    fixture = TestBed.createComponent(RegistrationWizardPageComponent);
    element = fixture.nativeElement as HTMLElement;
    document.body.appendChild(element);
    fixture.detectChanges();
    render();
  };
  const toVerification = (emails: [string, string] = ['', '']) => {
    fillSlot(1, 'Ana', 'Gil', 'g-female', emails[0]);
    fillSlot(2, 'Bea', 'Paz', 'g-female', emails[1]);
    next();
    skipAvailability();
  };
  /** Checked card of a gender or category field, or the value of the shared select when there are many choices. */
  const shownValue = (field: string) => {
    const select = element.querySelector<HTMLSelectElement>(`select#${field}`);
    if (select) return select.value;
    // zh-select renders a trigger button that mirrors its value in data-value
    const trigger = element.querySelector<HTMLElement>(`[data-field="${field}"] .zh-select__trigger`);
    if (trigger) return trigger.getAttribute('data-value') ?? '';
    return element.querySelector<HTMLInputElement>(`[data-field="${field}"] input:checked`)?.value ?? '';
  };
  const offered = (field: string) => {
    const select = element.querySelector<HTMLSelectElement>(`select#${field}`);
    return select ? Array.from(select.options).map(o => o.value).filter(v => v !== '')
      : Array.from(element.querySelectorAll<HTMLInputElement>(`[data-field="${field}"] input`)).map(i => i.value);
  };
  const contactCards = () => Array.from(element.querySelectorAll<HTMLElement>('.rw-contact .zh-option-card'));
  const contactRadio = (value: string) =>
    element.querySelector<HTMLInputElement>(`.rw-contact .zh-option-card[data-value="${value}"] input`)!;
  const sendCode = () => {
    type('#contact-email', 'contact@club.test');
    button('.rw-verification__send').click();
    render();
  };
  const toSubmit = () => {
    toVerification();
    sendCode();
    typeCode('123456');
  };

  beforeEach(async () => {
    tournament = buildPublicTournament();
    info = buildPublicRegistrationInfo();
    categories = [cuarta];
    submitted = { reference: 'reg-42', status: 'pending', payment: { status: 'pending', amount: 20000 } };
    repository = jasmine.createSpyObj<ApiPublicRegistrationRepository>('ApiPublicRegistrationRepository',
      ['getInfo', 'requestCode', 'submit', 'getConfirmedPairs', 'searchPlayers', 'searchTeams']);
    repository.getInfo.and.callFake(() => Promise.resolve(info));
    repository.requestCode.and.resolveTo({ expiresInSeconds: 900, resendAfterSeconds: 60 });
    repository.submit.and.callFake(() => Promise.resolve(submitted));
    repository.searchPlayers.and.resolveTo([juana, rosa]);
    repository.searchTeams.and.resolveTo([]);

    await TestBed.configureTestingModule({
      imports: [RegistrationWizardPageComponent],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'open-norte-abc123' }) } } },
        { provide: PublicTournamentService, useValue: { getBySlug: () => Promise.resolve(tournament) } },
        { provide: ApiPublicRegistrationRepository, useValue: repository },
        { provide: ApiCategoryRepository, useValue: { getAll: () => Promise.resolve(categories) } },
        { provide: ApiGenderRepository, useValue: { getAll: () => Promise.resolve(genders) } }
      ]
    }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
  });

  afterEach(() => {
    fixture?.destroy();
    element?.remove();
  });

  describe('participants step', () => {
    it('loads by slug and shows the tournament hero, the steps and one player card per slot with a circuit search', scenario(() => {
      create();

      expect(repository.getInfo).toHaveBeenCalledWith('open-norte-abc123');
      expect(text('.rw__tournament-name')).toBe('Open Norte');
      expect(text('.rw-facts')).toContain('Complejo Norte');
      expect(element.querySelector('.rw-steps [aria-current="step"]')?.textContent).toContain(es('registration.step.participants'));
      expect(element.querySelectorAll('.rw-player').length).toBe(2);
      expect(element.querySelector('#slot-1-search')?.getAttribute('role')).toBe('combobox');
      expect(text('label[for="slot-1-search"]')).toBe(es('registration.public.player.searchLabel'));
      expect(text('[data-slot="1"] .rw-slot__rules')).toContain(es('registration.public.rules.gender').replace('{name}', 'Femenino'));
      expect(text('[data-slot="1"] .rw-slot__rules')).toContain('Cuarta');
      expect(element.querySelector('#slot-1-firstName')).toBeNull();
      expect(text('.rw-lineup')).toContain(es('registration.public.lineup.empty'));
    }));

    it('shows the places left and the waitlist hint from the registration info', scenario(() => {
      info = buildPublicRegistrationInfo({ capacity: { maxPairs: 16, placesLeft: 0, waitlistOnly: true } });
      create();

      expect(text('.rw__capacity')).toContain(es('registration.public.waitlistOnly'));
    }));

    it('opens the manual form with the review note and every field of a player', scenario(() => {
      create();
      manual(1);

      expect(text('[data-slot="1"] .rw-player__note span')).toBe(es('registration.public.player.manualNote'));
      for (const id of ['firstName', 'lastName', 'email', 'documentId', 'club']) {
        expect(element.querySelector(`#slot-1-${id}`)).withContext(id).not.toBeNull();
      }
      expect(element.querySelector('[data-field="slot-1-birthDate"] app-date-input')).not.toBeNull();
      expect(element.querySelector('[data-slot="1"] app-phone-input')).not.toBeNull();
      expect(document.activeElement?.id).toBe('slot-1-firstName');
    }));

    it('fills the line-up as names are typed', scenario(() => {
      create();
      fillSlot(1, 'Ana', 'Gil');

      expect(text('.rw-lineup__member--filled')).toContain('Ana Gil');
    }));
  });

  describe('validation timing (S5)', () => {
    it('shows no requirement message before the visitor does anything', scenario(() => {
      create();
      manual(1);
      manual(2);

      expect(element.querySelector('#rw-next-hint')).toBeNull();
      expect(element.querySelector('.rw-field__error')).toBeNull();
      expect(element.querySelector('[data-slot-errors]')).toBeNull();
      expect(button('.rw-step--participants .rw-sheet__foot app-async-button').disabled).toBeFalse();
    }));

    it('keeps a required name quiet when the focus only passes through, and flags it once typed and cleared', scenario(() => {
      create();
      manual(1);
      element.querySelector<HTMLInputElement>('#slot-1-firstName')!.dispatchEvent(new Event('blur'));
      fixture.detectChanges();
      expect(element.querySelector('[data-slot="1"] .rw-field__error')).toBeNull();

      type('#slot-1-firstName', 'A');
      type('#slot-1-firstName', '');

      expect(text('[data-slot="1"] .rw-field__error')).toBe(es('common.required'));
      expect(element.querySelector('[data-slot="2"] .rw-field__error')).toBeNull();
      expect(element.querySelector('#rw-next-hint')).toBeNull();
    }));

    it('shows the footer hint and every problem after a failed "Siguiente", and focuses the first slot to fix', scenario(() => {
      create();
      fillSlot(2, 'Bea', 'Paz');
      next();

      expect(element.querySelector('.rw-step--participants')).not.toBeNull();
      expect(text('#rw-next-hint span')).toBe(es('registration.public.participants.nextHint'));
      expect(element.querySelector('#rw-next-hint')?.getAttribute('role')).toBe('alert');
      expect(text('[data-slot="1"] .rw-player__missing')).toBe(es('registration.public.player.required'));
      expect(element.querySelector('[data-slot="1"]')?.classList).toContain('rw-player--invalid');
      expect(element.querySelector('[data-slot="2"]')?.classList).not.toContain('rw-player--invalid');
      expect(document.activeElement?.id).toBe('slot-1-search');
    }));

    it('flags the empty names of a manual slot after "Siguiente" and continues once they are typed', scenario(() => {
      create();
      manual(1);
      fillSlot(2, 'Bea', 'Paz');
      next();
      expect(element.querySelectorAll('[data-slot="1"] .rw-field__error').length).toBe(2);
      expect(document.activeElement?.id).toBe('slot-1-firstName');

      type('#slot-1-firstName', 'Ana');
      type('#slot-1-lastName', 'Gil');
      expect(element.querySelector('#rw-next-hint')).toBeNull();
      next();
      expect(element.querySelector('.rw-step--availability')).not.toBeNull();
      expect(element.querySelector('.rw-steps [aria-current="step"]')?.textContent).toContain(es('registration.step.availability'));
    }));
  });

  describe('circuit player search (S2)', () => {
    it('searches after 3 characters and the debounce, and lists name, club and category', scenario(() => {
      create();
      type('#slot-1-search', 'ju');
      tick(PLAYER_SEARCH_DEBOUNCE_MS);
      expect(repository.searchPlayers).not.toHaveBeenCalled();

      search(1, 'jua');
      expect(repository.searchPlayers).toHaveBeenCalledOnceWith('open-norte-abc123', 'jua');
      const rows = optionsOf(1).map(o =>
        ['.pps__name', '.pps__club', '.pps__tag'].map(part => o.querySelector(part)?.textContent?.trim() ?? null));
      expect(rows).toEqual([['Juana Pérez', 'Club Norte', 'Cuarta'], ['Rosa Gil', null, 'Cuarta']]);
    }));

    it('loads the chosen player as a compact card, fills the line-up and sends only its id', scenario(() => {
      create();
      search(1, 'jua');
      element.querySelector<HTMLInputElement>('#slot-1-search')!
        .dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true }));
      fixture.detectChanges();
      render();

      expect(text('[data-slot="1"] .rw-chosen__name')).toBe('Juana Pérez');
      expect(text('[data-slot="1"] .rw-chosen')).toContain('Club Norte');
      expect(element.querySelector('#slot-1-search')).toBeNull();
      expect(text('.rw-lineup')).toContain('Juana Pérez');
      expect(document.activeElement?.classList).toContain('rw-chosen__change');

      fillSlot(2, 'Bea', 'Paz');
      next();
      skipAvailability();
      sendCode();
      typeCode('123456');
      button('.rw-verification__submit').click();
      render();

      expect(repository.submit.calls.mostRecent().args[1].participants).toEqual([
        { slotNumber: 1, playerId: 'p-juana' },
        jasmine.objectContaining({ slotNumber: 2, firstName: 'Bea', lastName: 'Paz', genderId: 'g-female', categoryId: 'c-cuarta' })
      ]);
      tick(60_000);
    }));

    it('changes a chosen player back to the search and keeps that player out of the other slot', scenario(() => {
      create();
      search(1, 'jua');
      optionsOf(1)[0].click();
      fixture.detectChanges();

      search(2, 'jua');
      expect(optionsOf(2)[0].getAttribute('aria-disabled')).toBe('true');

      element.querySelector<HTMLButtonElement>('[data-slot="1"] .rw-chosen__change')!.click();
      fixture.detectChanges();
      render();
      expect(element.querySelector('[data-slot="1"] .rw-chosen')).toBeNull();
      expect(document.activeElement?.id).toBe('slot-1-search');
    }));

    it('names the "Cambiar" button after the player it replaces', scenario(() => {
      create();
      search(1, 'ros');
      optionsOf(1)[1].click();
      fixture.detectChanges();

      expect(element.querySelector('[data-slot="1"] .rw-chosen__change')?.getAttribute('aria-label'))
        .toBe(es('registration.public.player.changeLabel').replace('{name}', 'Rosa Gil'));
    }));

    it('flags a chosen player who breaks the slot gender rule', scenario(() => {
      repository.searchPlayers.and.resolveTo([{ ...rosa, genderKey: 'male' }]);
      create();
      search(1, 'ros');
      optionsOf(1)[0].click();
      fixture.detectChanges();

      expect(text('[data-slot-errors="1"]')).toBe(es('validation.eligibility.genderMismatch'));
    }));

    it('offers the manual entry when nobody matches, and goes back to the search keeping the typed data unsent', scenario(() => {
      repository.searchPlayers.and.resolveTo([]);
      create();
      search(1, 'zzz');
      element.querySelector<HTMLButtonElement>('[data-slot="1"] [data-state="empty"] button')!.click();
      fixture.detectChanges();
      type('#slot-1-firstName', 'Ana');
      expect(text('.rw-lineup')).toContain('Ana');

      element.querySelector<HTMLButtonElement>('[data-slot="1"] .rw-player__switch')!.click();
      fixture.detectChanges();
      expect(element.querySelector('#slot-1-search')).not.toBeNull();
      expect(text('.rw-lineup')).not.toContain('Ana');

      manual(1);
      expect(element.querySelector<HTMLInputElement>('#slot-1-firstName')!.value).toBe('Ana');
    }));

    it('shows the search error as an alert', scenario(() => {
      repository.searchPlayers.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.tooManyRequests));
      create();
      search(1, 'jua');

      expect(text('[data-slot="1"] [data-state="error"]')).toContain(es('public_registrations.errors.too_many_requests'));
    }));
  });

  describe('tournament defaults and gender options (S1)', () => {
    it('preselects the gender and category the slots require, so typed names are enough to continue', scenario(() => {
      create();
      manual(1);
      manual(2);

      expect([shownValue('slot-1-genderId'), shownValue('slot-1-categoryId')]).toEqual(['g-female', 'c-cuarta']);
      expect([shownValue('slot-2-genderId'), shownValue('slot-2-categoryId')]).toEqual(['g-female', 'c-cuarta']);

      type('#slot-1-firstName', 'Ana');
      type('#slot-1-lastName', 'Gil');
      type('#slot-2-firstName', 'Bea');
      type('#slot-2-lastName', 'Paz');
      next();
      expect(element.querySelector('.rw-step--availability')).not.toBeNull();
    }));

    it('preselects the tournament gender and category when the slots carry no rule', scenario(() => {
      tournament = buildPublicTournament({ gender: { key: 'male', name: 'Caballeros' }, category: { key: 'cuarta', name: 'Cuarta', shortName: '4ta' } });
      info = buildPublicRegistrationInfo({ slots: [1, 2].map(slotNumber =>
        ({ slotNumber, label: null, required: true, genderId: null, categoryId: null, minAge: null, maxAge: null })) });
      create();
      manual(1);

      expect([shownValue('slot-1-genderId'), shownValue('slot-1-categoryId')]).toEqual(['g-male', 'c-cuarta']);
      expect(offered('slot-1-genderId')).toEqual(['g-female', 'g-male', 'g-unspecified']);
    }));

    it('uses the shared select when a slot admits many categories, still preselected', scenario(() => {
      categories = [cuarta, ...[5, 6, 7, 8].map(level => ({ ...cuarta, id: `c-${level}`, name: `${level}ª`, key: `l${level}`, level }))];
      tournament = buildPublicTournament({ category: { key: 'cuarta', name: 'Cuarta', shortName: '4ta' } });
      info = buildPublicRegistrationInfo({ slots: [1, 2].map(slotNumber =>
        ({ slotNumber, label: null, required: true, genderId: 'g-female', categoryId: null, minAge: null, maxAge: null })) });
      create();
      manual(1);

      expect(element.querySelector('[data-field="slot-1-categoryId"] zh-select')).not.toBeNull();
      expect(fixture.componentInstance.slotForm(0).controls.categoryId.value).toBe('c-cuarta');
      expect(shownValue('slot-1-categoryId')).toBe('c-cuarta');
    }));

    it('offers the slot gender and "Sin definir" only, never the tournament-only Mixto', scenario(() => {
      create();
      manual(1);

      expect(offered('slot-1-genderId')).toEqual(['g-female', 'g-unspecified']);
    }));

    it('shows a neutral review notice when an unspecified player registers for a female tournament', scenario(() => {
      create();
      fillSlot(1, 'Ana', 'Gil', 'g-unspecified');
      fillSlot(2, 'Bea', 'Paz');

      expect(text('[data-gender-review="1"]')).toBe(es('registration.public.genderReviewNotice'));
      expect(element.querySelector('[data-gender-review="1"]')?.getAttribute('role')).toBe('status');
      expect(element.querySelector('[data-gender-review="2"]')).toBeNull();
      expect(element.querySelector('[data-slot-errors="1"]')).toBeNull();
    }));
  });

  describe('contact email (S8)', () => {
    it('offers the participant emails as cards with the first one chosen and sends the code there', scenario(() => {
      create();
      toVerification(['ana@club.test', 'bea@club.test']);

      expect(contactCards().map(card => card.getAttribute('data-value'))).toEqual(['ana@club.test', 'bea@club.test', '__other__']);
      expect(element.querySelector('.rw-contact .zh-option-cards')?.getAttribute('role')).toBe('radiogroup');
      expect(contactRadio('ana@club.test').checked).toBeTrue();
      expect(contactCards()[0].textContent).toContain('Ana Gil');
      expect(element.querySelector('#contact-email')).toBeNull();
      expect(button('.rw-verification__send').disabled).toBeFalse();

      contactRadio('bea@club.test').click();
      fixture.detectChanges();
      button('.rw-verification__send').click();
      render();

      expect(repository.requestCode).toHaveBeenCalledOnceWith('open-norte-abc123', { contactEmail: 'bea@club.test' });
    }));

    it('reveals an email input for another address and keeps the email validation', scenario(() => {
      create();
      toVerification(['ana@club.test', '']);
      expect(contactCards().length).toBe(2);

      contactRadio('__other__').click();
      fixture.detectChanges();
      const input = element.querySelector<HTMLInputElement>('#contact-email')!;
      expect(input.value).toBe('');
      expect(button('.rw-verification__send').disabled).toBeTrue();

      type('#contact-email', 'not-an-email');
      input.dispatchEvent(new Event('blur'));
      fixture.detectChanges();
      expect(text('.rw-contact .rw-field__error')).toBe(es('common.invalidEmail'));
      expect(button('.rw-verification__send').disabled).toBeTrue();

      type('#contact-email', 'tutor@club.test');
      button('.rw-verification__send').click();
      render();
      expect(repository.requestCode).toHaveBeenCalledOnceWith('open-norte-abc123', { contactEmail: 'tutor@club.test' });
    }));

    it('keeps the typed address when switching back and forth, and shows the input alone without participant emails', scenario(() => {
      create();
      toVerification(['ana@club.test', '']);
      contactRadio('__other__').click();
      fixture.detectChanges();
      type('#contact-email', 'tutor@club.test');

      contactRadio('ana@club.test').click();
      fixture.detectChanges();
      expect(element.querySelector('#contact-email')).toBeNull();
      contactRadio('__other__').click();
      fixture.detectChanges();
      expect(element.querySelector<HTMLInputElement>('#contact-email')!.value).toBe('tutor@club.test');

      element.querySelector<HTMLButtonElement>('.rw-step--verification .rw-back')!.click();
      fixture.detectChanges();
      element.querySelector<HTMLButtonElement>('.rw-step--availability .rw-back')!.click();
      fixture.detectChanges();
      type('#slot-1-email', '');
      next();
      skipAvailability();
      expect(contactCards().length).toBe(0);
      expect(element.querySelector('#contact-email')).not.toBeNull();
    }));
  });

  describe('verification step', () => {
    it('sends the code to a valid contact email and counts down before another can be requested', scenario(() => {
      create();
      toVerification();
      expect(button('.rw-verification__send').disabled).toBeTrue();

      sendCode();

      expect(repository.requestCode).toHaveBeenCalledOnceWith('open-norte-abc123', { contactEmail: 'contact@club.test' });
      expect(text('.rw-verification__sent')).toContain('contact@club.test');
      expect(text('.rw-verification__countdown')).toContain('60');
      expect(button('.rw-verification__send').disabled).toBeTrue();
      tick(60_000);
      fixture.detectChanges();
      expect(element.querySelector('.rw-verification__countdown')).toBeNull();
      expect(button('.rw-verification__send').disabled).toBeFalse();
    }));

    it('shows the cooldown message and countdown on 429 code_cooldown', scenario(() => {
      repository.requestCode.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.codeCooldown));
      create();
      toVerification();
      sendCode();

      expect(text('.rw-verification__code-error')).toBe(es('public_registrations.errors.code_cooldown'));
      expect(text('.rw-verification__countdown')).toContain('60');
      tick(60_000);
    }));

    it('shows the closed state with a link back to the tournament on 409 closed', scenario(() => {
      repository.requestCode.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.closed));
      create();
      toVerification();
      sendCode();

      expect(text('.rw__state')).toContain(es('public_registrations.errors.closed'));
      expect(element.querySelector('.rw__state a')?.getAttribute('href')).toBe('/tournaments/open-norte-abc123');
    }));

    it('keeps submit disabled until the code has 6 digits and renders the consent text from the API key', scenario(() => {
      create();
      toVerification();
      sendCode();
      const submit = () => button('.rw-verification__submit');

      expect(text('.rw-verification__consent')).toBe(es('public_registrations.consent.public_name'));
      typeCode('123');
      expect(submit().disabled).toBeTrue();
      typeCode('123456');
      expect(submit().disabled).toBeFalse();
    }));

    it('submits once with the consent choice and disables the button while submitting', scenario(() => {
      let resolve!: (value: PublicRegistrationResult) => void;
      repository.submit.and.returnValue(new Promise(r => (resolve = r)));
      create();
      toSubmit();
      element.querySelector<HTMLInputElement>('.rw-verification__consent-row input')!.click();
      fixture.detectChanges();

      button('.rw-verification__submit').click();
      fixture.detectChanges();
      expect(button('.rw-verification__submit').disabled).toBeTrue();
      button('.rw-verification__submit').click();

      expect(repository.submit).toHaveBeenCalledTimes(1);
      expect(repository.submit.calls.mostRecent().args[1]).toEqual(jasmine.objectContaining({
        contactEmail: 'contact@club.test', code: '123456', publicNameConsent: true
      }));
      resolve(submitted);
      render();
    }));

    const refusals = [
      'public_registrations.errors.participant_unavailable',
      'public_registrations.errors.invalid_code',
      'registrations.errors.category_out_of_range',
      'players.errors.unknown_gender'
    ];
    for (const key of refusals) {
      it(`shows the translated refusal ${key} and keeps the entered data`, scenario(() => {
        repository.submit.and.rejectWith(new Error(key));
        create();
        toSubmit();
        button('.rw-verification__submit').click();
        render();

        expect(text('.rw-verification__submit-error')).toBe(es(key));
        expect(element.querySelector('.rw-step--verification')).not.toBeNull();
        tick(60_000);
      }));
    }

    it('shows the L9 text for participant_unavailable', scenario(() => {
      repository.submit.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.participantUnavailable));
      create();
      toSubmit();
      button('.rw-verification__submit').click();
      render();

      expect(text('.rw-verification__submit-error')).toBe('Uno de los participantes no puede inscribirse; contactá al organizador');
      tick(60_000);
    }));
  });

  describe('result', () => {
    const submitAndRender = () => {
      create();
      toSubmit();
      button('.rw-verification__submit').click();
      render();
    };

    it('shows the reference, the pending explanation, the fee due and a link to the confirmed pairs', scenario(() => {
      submitAndRender();

      expect(text('.rw-result__reference')).toContain('reg-42');
      expect(text('.rw-result__status')).toBe(es('registration.public.result.pending'));
      expect(text('.rw-result__payment')).toContain('20.000');
      expect(element.querySelector('.rw-result a[href="/tournaments/open-norte-abc123/confirmed-pairs"]')).not.toBeNull();
      expect(document.activeElement?.id).toBe('rw-result-title');
      expect(element.querySelectorAll('.rw-steps__step--done').length).toBe(4);
      tick(60_000);
    }));

    it('tells a player registered without agreeing to contact the organizer, with its public email and WhatsApp (polish S3)', scenario(() => {
      submitAndRender();

      expect(text('.rw-result app-registration-dispute-notice')).toContain(es('registration.public.dispute.title'));
      expect(text('.rw-result app-registration-dispute-notice')).toContain('Contactá al organizador (Club Norte)');
      expect(element.querySelector('.rw-result [data-contact="email"]')?.getAttribute('href')).toBe('mailto:hola@clubnorte.example.com');
      expect(element.querySelector('.rw-result [data-contact="whatsapp"]')?.getAttribute('href')).toBe('https://wa.me/5491122334455');
      tick(60_000);
    }));

    it('keeps the advice without contact links when the organization has no public profile', scenario(() => {
      tournament = buildPublicTournament({ organization: null });
      submitAndRender();

      expect(text('.rw-result app-registration-dispute-notice')).toContain(es('registration.public.dispute.text'));
      expect(element.querySelector('.rw-result [data-contact]')).toBeNull();
      tick(60_000);
    }));

    it('explains the waiting list and a tournament without fee', scenario(() => {
      submitted = { reference: 'reg-43', status: 'waitlisted', payment: { status: 'notRequired', amount: null } };
      submitAndRender();

      expect(text('.rw-result__status')).toBe(es('registration.public.result.waitlisted'));
      expect(text('.rw-result__payment')).toContain(es('registration.public.result.paymentNotRequired'));
      tick(60_000);
    }));
  });

  describe('players already registered (polish S2)', () => {
    it('lists a registered player read-only with the legend, so it cannot be chosen', scenario(() => {
      repository.searchPlayers.and.resolveTo([{ ...juana, alreadyRegistered: true }, rosa]);
      create();
      search(1, 'jua');

      expect(optionsOf(1)[0].getAttribute('aria-disabled')).toBe('true');
      expect(optionsOf(1)[0].textContent).toContain('Ya inscripto en este torneo');
      optionsOf(1)[0].click();
      fixture.detectChanges();
      expect(element.querySelector('[data-slot="1"] .rw-chosen')).toBeNull();

      element.querySelector<HTMLInputElement>('#slot-1-search')!
        .dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true }));
      fixture.detectChanges();
      expect(text('[data-slot="1"] .rw-chosen__name')).toBe('Rosa Gil');
    }));
  });

  describe('contact from a chosen player (polish S4)', () => {
    const masked = 'j•••@gmail.com';
    const toVerificationWithChosen = () => {
      repository.searchPlayers.and.resolveTo([{ ...juana, maskedEmail: masked }, rosa]);
      create();
      search(1, 'jua');
      optionsOf(1)[0].click();
      fixture.detectChanges();
      fillSlot(2, 'Bea', 'Paz', 'g-female', 'bea@club.test');
      next();
      skipAvailability();
    };

    it('offers the chosen player by name and masked email first, sends the code by player id and submits contactPlayerId', scenario(() => {
      toVerificationWithChosen();

      expect(contactCards().map(card => card.getAttribute('data-value'))).toEqual(['player:p-juana', 'bea@club.test', '__other__']);
      expect(contactRadio('player:p-juana').checked).toBeTrue();
      expect(contactCards()[0].textContent).toContain('Usar el email de Juana Pérez');
      expect(contactCards()[0].textContent).toContain(masked);
      expect(element.querySelector('#contact-email')).toBeNull();

      button('.rw-verification__send').click();
      render();
      expect(repository.requestCode).toHaveBeenCalledOnceWith('open-norte-abc123', { playerId: 'p-juana' });
      expect(text('.rw-verification__sent')).toContain(masked);

      typeCode('123456');
      button('.rw-verification__submit').click();
      render();
      const body = repository.submit.calls.mostRecent().args[1];
      expect(body).toEqual(jasmine.objectContaining({ contactPlayerId: 'p-juana', code: '123456' }));
      expect('contactEmail' in body).toBeFalse();
      tick(60_000);
    }));

    it('asks for a new code after switching from the player to a typed email', scenario(() => {
      toVerificationWithChosen();
      button('.rw-verification__send').click();
      render();

      contactRadio('bea@club.test').click();
      fixture.detectChanges();
      expect(text('.rw-verification__email-changed')).toBe(es('registration.public.emailChanged'));
      tick(60_000);
    }));

    it('falls back to another email when the API refuses the player as contact (409 contact_player_unavailable)', scenario(() => {
      repository.requestCode.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.contactPlayerUnavailable));
      toVerificationWithChosen();
      button('.rw-verification__send').click();
      render();
      fixture.detectChanges();

      expect(text('.rw-verification__code-error')).toBe(es('public_registrations.errors.contact_player_unavailable'));
      expect(contactCards().map(card => card.getAttribute('data-value'))).toEqual(['bea@club.test', '__other__']);
      expect(contactRadio('__other__').checked).toBeTrue();
      expect(element.querySelector<HTMLInputElement>('#contact-email')?.value).toBe('');
      expect(document.activeElement?.id).toBe('contact-email');

      repository.requestCode.and.resolveTo({ expiresInSeconds: 900, resendAfterSeconds: 60 });
      type('#contact-email', 'tutor@club.test');
      button('.rw-verification__send').click();
      render();
      expect(repository.requestCode.calls.mostRecent().args[1]).toEqual({ contactEmail: 'tutor@club.test' });
      tick(60_000);
    }));
  });

  describe('availability (polish S5)', () => {
    const toAvailability = () => {
      create();
      fillSlot(1, 'Ana', 'Gil');
      fillSlot(2, 'Bea', 'Paz');
      next();
    };
    const dayChip = (date: string) =>
      element.querySelector<HTMLInputElement>(`.ra__days .zh-option-card[data-value="${date}"] input`)!;
    const submitNow = () => {
      sendCode();
      typeCode('123456');
      button('.rw-verification__submit').click();
      render();
    };

    it('comes after the participants as an optional step offering the tournament days', scenario(() => {
      toAvailability();

      expect(element.querySelector('.rw-steps [aria-current="step"]')?.textContent).toContain(es('registration.step.availability'));
      expect(element.querySelectorAll('.rw-steps li').length).toBe(4);
      expect(text('.rw-step--availability .rw-sheet__desc')).toBe(es('registration.public.availability.description'));
      expect(Array.from(element.querySelectorAll('.ra__days .zh-option-card')).map(c => c.getAttribute('data-value')))
        .toEqual(['2099-11-20', '2099-11-21', '2099-11-22']);
      expect(text('.rw-step--availability .rw-next')).toBe(es('registration.public.availability.skip'));
      expect(document.activeElement?.id).toBe('rw-availability-title');
    }));

    it('submits the windows of a preset on the chosen days with the chosen kind', scenario(() => {
      toAvailability();
      element.querySelector<HTMLInputElement>('.ra__kind .zh-option-card[data-value="unavailable"] input')!.click();
      dayChip('2099-11-21').click();
      dayChip('2099-11-20').click();
      fixture.detectChanges();
      element.querySelector<HTMLButtonElement>('[data-preset="morning"]')!.click();
      fixture.detectChanges();

      expect(element.querySelectorAll('.ra__window').length).toBe(2);
      expect(text('.rw-step--availability .rw-next')).toBe(es('common.next'));
      skipAvailability();
      submitNow();

      expect(repository.submit.calls.mostRecent().args[1].availability).toEqual({
        kind: 'unavailable',
        windows: [{ date: '2099-11-20', start: '08:00', end: '12:00' }, { date: '2099-11-21', start: '08:00', end: '12:00' }]
      });
      tick(60_000);
    }));

    it('keeps the windows when going back to the participants and forward again', scenario(() => {
      toAvailability();
      dayChip('2099-11-22').click();
      fixture.detectChanges();
      element.querySelector<HTMLButtonElement>('[data-preset="night"]')!.click();
      fixture.detectChanges();

      element.querySelector<HTMLButtonElement>('.rw-step--availability .rw-back')!.click();
      fixture.detectChanges();
      expect(element.querySelector('.rw-step--participants')).not.toBeNull();
      next();
      expect(element.querySelectorAll('.ra__window').length).toBe(1);
    }));

    it('sends no availability when the step is skipped', scenario(() => {
      toAvailability();
      skipAvailability();
      submitNow();

      expect(repository.submit.calls.mostRecent().args[1].availability).toBeNull();
      tick(60_000);
    }));

    it('has no availability step when the registration info does not ask for it', scenario(() => {
      info = buildPublicRegistrationInfo({ availabilityRequested: false });
      create();
      fillSlot(1, 'Ana', 'Gil');
      fillSlot(2, 'Bea', 'Paz');
      next();

      expect(element.querySelector('.rw-step--verification')).not.toBeNull();
      expect(element.querySelectorAll('.rw-steps li').length).toBe(3);
      submitNow();
      expect(repository.submit.calls.mostRecent().args[1].availability).toBeNull();
      tick(60_000);
    }));
  });

  describe('teams tournament (teams S2)', () => {
    const pumas = { id: 't-1', name: 'Los Pumas', memberCount: 12, alreadyRegistered: false };
    const tigres = { id: 't-2', name: 'Los Tigres', memberCount: 10, alreadyRegistered: true };
    const juanaWithEmail: PublicPlayerMatch = { ...juana, maskedEmail: 'j•••@gmail.com' };

    beforeEach(() => {
      tournament = buildPublicTournament({ modality: { key: 'teams', nameEs: 'Equipos', nameEn: 'Teams', namePt: 'Equipes' } });
      info = buildPublicRegistrationInfo({ slots: [], teamMinMembers: 2, teamMaxMembers: 3 });
      repository.searchTeams.and.resolveTo([pumas, tigres]);
      repository.searchPlayers.and.resolveTo([juanaWithEmail, rosa]);
    });

    const typeIn = (selector: string, query: string) => {
      type(selector, query);
      tick(PLAYER_SEARCH_DEBOUNCE_MS);
      fixture.detectChanges();
      render();
    };
    const options = (scope: string) => Array.from(element.querySelectorAll<HTMLElement>(`${scope} [role="option"]`));
    const mode = (value: 'search' | 'create') => {
      element.querySelector<HTMLInputElement>(`.rw-team__modes .zh-option-card[data-value="${value}"] input`)!.click();
      fixture.detectChanges();
      render();
    };
    const click = (selector: string) => {
      element.querySelector<HTMLButtonElement>(selector)!.click();
      fixture.detectChanges();
      render();
    };
    const addCircuitMember = (index: number) => {
      typeIn('#team-member-search', 'jua');
      options('.rw-team__adder')[index].click();
      fixture.detectChanges();
      render();
    };
    const addTypedMember = (firstName: string, lastName: string, email = '') => {
      click('.rw-team__manual');
      type('#team-member-firstName', firstName);
      type('#team-member-lastName', lastName);
      if (email) type('#team-member-email', email);
      click('.rw-team__add');
    };
    const toVerificationWith = () => {
      next();
      skipAvailability();
    };

    it('names the first step "Equipo" and offers the team search or a new team instead of the slot players', scenario(() => {
      create();

      expect(element.querySelector('.rw-steps [aria-current="step"]')?.textContent).toContain(es('registration.step.team'));
      expect(text('#rw-participants-title')).toBe(es('registration.public.team.title'));
      expect(element.querySelector('.rw-player.rw-slot')).toBeNull();
      expect(text('.rw-team__modes')).toContain(es('registration.public.team.modeSearch'));
      expect(text('.rw-team__modes')).toContain(es('registration.public.team.modeCreate'));
      expect(element.querySelector('#team-search')?.getAttribute('role')).toBe('combobox');
      expect(text('.rw-lineup')).toContain(es('registration.public.team.title'));
      expect(text('.rw-lineup')).toContain(es('registration.public.lineup.empty'));
      expect(text('.rw-facts')).toContain(es('publicTournaments.field.registrationFeePerTeam'));
    }));

    it('keeps "Siguiente" from moving on without a team and says why', scenario(() => {
      create();
      next();

      expect(element.querySelector('.rw-step--participants')).not.toBeNull();
      expect(text('.rw-team__errors')).toContain(es('registration.public.team.errors.missing'));
    }));

    it('chooses a circuit team, lists a registered one read-only, and submits team { teamId } with a typed contact', scenario(() => {
      create();
      typeIn('#team-search', 'los');

      const [first, registered] = options('.rw-team');
      expect(first.textContent).toContain('Los Pumas');
      expect(first.textContent).toContain(es('registration.public.team.memberCount.other').replace('{count}', '12'));
      expect(registered.getAttribute('aria-disabled')).toBe('true');
      expect(registered.textContent).toContain(es('registration.public.player.alreadyRegistered'));
      first.click();
      fixture.detectChanges();
      render();

      expect(text('.rw-team .rw-chosen__name')).toBe('Los Pumas');
      expect(text('.rw-team .rw-chosen__change')).toBe(es('registration.public.player.change'));
      expect(text('.rw-lineup')).toContain('Los Pumas');
      expect(text('.rw-lineup')).toContain(es('registration.public.team.memberCount.other').replace('{count}', '12'));

      toVerificationWith();
      // A circuit team lists no members publicly: the contact is a typed address.
      expect(contactCards().length).toBe(0);
      sendCode();
      typeCode('123456');
      button('.rw-verification__submit').click();
      render();

      const [slug, body] = repository.submit.calls.mostRecent().args;
      expect(slug).toBe('open-norte-abc123');
      expect(body).toEqual(jasmine.objectContaining({
        contactEmail: 'contact@club.test', participants: [], team: { teamId: 't-1' }
      }));
      expect(element.querySelector('.rw-result .rw-cta')?.textContent).toContain(es('registration.public.result.confirmedTeams'));
    }));

    it('goes back to the team search with "Cambiar"', scenario(() => {
      create();
      typeIn('#team-search', 'los');
      options('.rw-team')[0].click();
      fixture.detectChanges();
      render();

      click('.rw-team .rw-chosen__change');
      expect(element.querySelector('#team-search')).not.toBeNull();
      expect(text('.rw-lineup')).toContain(es('registration.public.lineup.empty'));
    }));

    it('creates a new team with circuit and typed members, counting them within the tournament limits', scenario(() => {
      create();
      mode('create');

      expect(text('.rw-team__counter')).toBe('0 de 2–3 integrantes');
      expect(text('.rw-team__review span')).toBe(es('registration.public.team.reviewNote'));
      type('#team-name', 'Los Pumas');
      addCircuitMember(0);
      expect(text('.rw-team__counter')).toBe('1 de 2–3 integrantes');
      expect(text('[data-member="1"]')).toContain('Juana Pérez');

      // The chosen player is listed read-only in the next search.
      typeIn('#team-member-search', 'jua');
      expect(options('.rw-team__adder')[0].getAttribute('aria-disabled')).toBe('true');

      addTypedMember('Bea', 'Paz', 'bea@club.test');
      addTypedMember('Ana', 'Gil');
      expect(text('.rw-team__counter')).toBe('3 de 2–3 integrantes');
      // At the maximum the member search is gone.
      expect(element.querySelector('#team-member-search')).toBeNull();
      expect(text('.rw-team__full span')).toBe(es('registration.public.team.full'));
      expect(text('.rw-lineup')).toContain('Los Pumas');
      expect(text('.rw-lineup')).toContain('3 de 2–3 integrantes');

      click('[data-member="3"] .rw-team__remove');
      expect(text('.rw-team__counter')).toBe('2 de 2–3 integrantes');
      expect(element.querySelector('#team-member-search')).not.toBeNull();
    }));

    it('does not add a typed member without both names', scenario(() => {
      create();
      mode('create');
      click('.rw-team__manual');
      type('#team-member-firstName', 'Bea');
      click('.rw-team__add');

      expect(element.querySelectorAll('.rw-team__member').length).toBe(0);
      expect(element.querySelector('#team-member-lastName')?.getAttribute('aria-invalid')).toBe('true');
    }));

    it('stays on the step below the minimum or without a name, with the reason', scenario(() => {
      create();
      mode('create');
      addTypedMember('Bea', 'Paz');
      next();

      expect(element.querySelector('.rw-step--participants')).not.toBeNull();
      expect(text('.rw-team__errors')).toContain(es('registration.public.team.errors.nameRequired'));
      expect(text('.rw-team__errors')).toContain(es('registration.public.team.errors.team_size_out_of_range'));
    }));

    it('offers the members as contacts and submits team { name, members } with contactPlayerId of a member', scenario(() => {
      create();
      mode('create');
      type('#team-name', 'Los Pumas');
      addCircuitMember(0);
      click('.rw-team__manual');
      type('#team-member-firstName', 'Bea');
      type('#team-member-lastName', 'Paz');
      type('#team-member-email', 'bea@club.test');
      chooseZhSelectOption(fixture, zhSelectTrigger(element, '[data-field="team-member-genderId"]'), 'g-female');
      click('.rw-team__add');
      toVerificationWith();

      expect(contactCards().map(card => card.getAttribute('data-value')))
        .toEqual(['player:p-juana', 'bea@club.test', '__other__']);
      expect(text('.rw-contact')).toContain('j•••@gmail.com');
      button('.rw-verification__send').click();
      render();
      expect(repository.requestCode).toHaveBeenCalledWith('open-norte-abc123', { playerId: 'p-juana' });
      typeCode('123456');
      button('.rw-verification__submit').click();
      render();

      const body = repository.submit.calls.mostRecent().args[1];
      expect(body).toEqual(jasmine.objectContaining({ contactPlayerId: 'p-juana', participants: [] }));
      expect(body.team).toEqual({
        name: 'Los Pumas',
        members: [
          { playerId: 'p-juana' },
          { slotNumber: 2, firstName: 'Bea', lastName: 'Paz', email: 'bea@club.test', phone: null, documentId: null,
            birthDate: null, genderId: 'g-female', categoryId: null, club: null }
        ]
      });
    }));

    it('keeps the new team when going back from the verification step', scenario(() => {
      create();
      mode('create');
      type('#team-name', 'Los Pumas');
      addTypedMember('Bea', 'Paz');
      addTypedMember('Ana', 'Gil');
      toVerificationWith();

      click('.rw-step--verification .rw-back');
      click('.rw-step--availability .rw-back');
      expect((element.querySelector('#team-name') as HTMLInputElement).value).toBe('Los Pumas');
      expect(element.querySelectorAll('.rw-team__member').length).toBe(2);
    }));
  });

  describe('page states', () => {
    it('shows the window reason and a link back to the tournament when registration is closed', scenario(() => {
      info = buildPublicRegistrationInfo({ state: 'ended', isOpen: false });
      create();

      expect(text('.rw__state')).toContain(es('registration.public.closed.ended'));
      expect(element.querySelector('.rw__state a')?.getAttribute('href')).toBe('/tournaments/open-norte-abc123');
      expect(element.querySelector('.rw-player')).toBeNull();
    }));

    it('shows the not-found state with a link back when the tournament is not public', scenario(() => {
      tournament = null;
      create();

      expect(text('.rw__state')).toContain(es('publicTournaments.detail.notFound.title'));
      expect(element.querySelector('.rw__state a')?.getAttribute('href')).toBe('/tournaments/open-norte-abc123');
    }));

    it('shows the load error with a retry', scenario(() => {
      repository.getInfo.and.rejectWith(new Error('common.networkUnavailable'));
      create();
      expect(element.querySelector('app-error-state')).not.toBeNull();

      repository.getInfo.and.callFake(() => Promise.resolve(info));
      element.querySelector<HTMLButtonElement>('app-error-state button')!.click();
      render();
      expect(element.querySelectorAll('.rw-player').length).toBe(2);
    }));
  });
});
