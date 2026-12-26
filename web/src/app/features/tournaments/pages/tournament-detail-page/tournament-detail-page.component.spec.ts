import { ComponentFixture, TestBed, discardPeriodicTasks, fakeAsync, flush, tick } from '@angular/core/testing';
import { ActivatedRoute, ParamMap, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject } from 'rxjs';
import { API_BASE_URL } from '../../../../core/config/api-base-url.token';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { buildPublicTournament } from '../../../../core/models/public-tournament.testing';
import { buildPublicRegistrationInfo } from '../../../../core/models/public-registration.testing';
import { PublicRegistrationInfo } from '../../../../core/models';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { PUBLIC_REQUEST } from '../../../../core/http/public-request.context';
import { buildEightPairKnockoutDraw, buildGoalsKnockoutDraw } from '../../../../core/models/tournament-draw.testing';
import { TournamentDraw } from '../../../../core/models/tournament-draw.model';
import { DRAW_VIEW_MODE_STORAGE_KEY } from '../../../../shared/components/tournament-bracket/draw-overview.rules';
import { TournamentDetailPageComponent } from './tournament-detail-page.component';

describe('TournamentDetailPageComponent', () => {
  let fixture: ComponentFixture<TournamentDetailPageComponent>;
  let component: TournamentDetailPageComponent;
  let element: HTMLElement;
  let http: HttpTestingController;
  let paramMap$: BehaviorSubject<ParamMap>;
  let queryParamMap$: BehaviorSubject<ParamMap>;
  let visibility: DocumentVisibilityState;

  const slug = 'open-norte-abc123';
  const detailUrl = `/api/public/tournaments/${slug}`;
  const drawUrl = `${detailUrl}/draw`;
  const REFRESH_MS = 30_000;
  const text = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  /** Counts as an expectation, unlike `expectNone`. */
  const expectNoDrawRequest = () => expect(http.match(drawUrl).length).withContext('pending draw requests').toBe(0);
  const notFound = (code: string) => [{ code }, { status: 404, statusText: 'Not Found' }] as const;

  const settle = async () => {
    await new Promise<void>(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();
  };

  const create = () => {
    fixture = TestBed.createComponent(TournamentDetailPageComponent);
    component = fixture.componentInstance;
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  };

  const setVisibility = (state: DocumentVisibilityState) => {
    visibility = state;
    document.dispatchEvent(new Event('visibilitychange'));
  };

  /** fakeAsync: flushes the tournament detail and lets the draw request start. */
  const loadTournament = () => {
    http.expectOne(detailUrl).flush(buildPublicTournament());
    tick();
    fixture.detectChanges();
  };

  const respondDraw = (draw: TournamentDraw | null) => {
    const request = http.expectOne(drawUrl);
    if (draw) {
      request.flush(draw);
    } else {
      request.flush(...notFound('public_draws.not_found'));
    }
    tick();
    fixture.detectChanges();
  };

  const failDraw = () => {
    http.expectOne(drawUrl).flush(null, { status: 503, statusText: 'Service Unavailable' });
    tick();
    fixture.detectChanges();
  };

  const drawWithFinalWinner = (): TournamentDraw => {
    const draw = buildEightPairKnockoutDraw();
    draw.participants[0] = { ...draw.participants[0], displayName: 'Refreshed / Pair', members: ['Ana Refreshed', 'Bea Pair'] };
    return draw;
  };

  beforeEach(async () => {
    // A remembered draw view mode is never restored (round 4 S4); start without one, whatever ran before.
    localStorage.removeItem(DRAW_VIEW_MODE_STORAGE_KEY);
    visibility = 'visible';
    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => visibility });
    paramMap$ = new BehaviorSubject<ParamMap>(convertToParamMap({ slug }));
    queryParamMap$ = new BehaviorSubject<ParamMap>(convertToParamMap({}));
    await TestBed.configureTestingModule({
      imports: [TournamentDetailPageComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: paramMap$.value }, paramMap: paramMap$, queryParamMap: queryParamMap$ }
        }
      ]
    }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    // The registration info feeds only the register CTA, covered in its own describe.
    http.match(request => request.url.endsWith('/registration'));
    http.verify();
    delete (document as unknown as Record<string, unknown>)['visibilityState'];
    localStorage.removeItem(DRAW_VIEW_MODE_STORAGE_KEY);
  });

  describe('tournament information', () => {
    beforeEach(() => create());

    it('shows the loading state while the tournament is requested by its slug', () => {
      expect(element.querySelector('app-loading-state')).not.toBeNull();
      http.expectOne(detailUrl).flush(buildPublicTournament());
    });

    it('renders the tournament information loaded from the public endpoint', async () => {
      http.expectNone(req => req.url.includes('/admin/'));
      http.expectOne(detailUrl).flush(buildPublicTournament());
      await settle();
      http.expectOne(drawUrl).flush(...notFound('public_draws.not_found'));

      expect(text('h1')).toBe('Open Norte');
      expect(text('.tournament-detail__status')).toBe('Inscripción abierta');
      expect(element.querySelector<HTMLImageElement>('app-sport-icon img')?.getAttribute('src')).toBe('uploads/sports-icons/padel.svg');
      expect(text('.tournament-detail__info')).toContain('Complejo Norte');
      expect(text('.tournament-detail__info')).toContain('Cuarta categoría');
      expect(text('.tournament-detail__info')).toContain('Parejas');
      expect(text('.tournament-detail__description')).toContain('Torneo abierto de la zona norte');
    });

    it('translates a status the catalog sends without names instead of showing its raw key (round 4 S3)', async () => {
      http.expectOne(detailUrl).flush(buildPublicTournament({ status: { key: 'upcoming', nameEs: null, nameEn: null, namePt: null } }));
      await settle();
      http.expectOne(drawUrl).flush(...notFound('public_draws.not_found'));

      expect(text('.tournament-detail__status')).toBe('Próximo');
      expect(element.querySelector('.tournament-detail__status')?.getAttribute('data-status')).toBe('upcoming');

      TestBed.inject(I18nService).setLocale('en');
      fixture.detectChanges();
      expect(text('.tournament-detail__status')).toBe('Upcoming');
    });

    it('shows the hero with the court backdrop, the facts strip with labelled facts and no status when there is none', async () => {
      http.expectOne(detailUrl).flush(buildPublicTournament({ status: null }));
      await settle();
      http.expectOne(drawUrl).flush(...notFound('public_draws.not_found'));

      expect(element.querySelector('.tournament-hero app-public-court-backdrop')?.getAttribute('aria-hidden')).toBe('true');
      expect(element.querySelector('.tournament-detail__status')).toBeNull();
      expect(text('.tournament-detail__sr-only')).toBe('Datos del torneo');
      // The text after the decorative icon of each term.
      const terms = Array.from(element.querySelectorAll('.tournament-detail__info dt')).map(term => term.lastChild?.textContent?.trim());
      expect(terms).toEqual(['Fechas', 'Ventana de inscripción', 'Complejo', 'Categoría', 'Género', 'Modalidad', 'Máx. parejas',
        'Inscripción por pareja', 'Premios']);
      expect(Array.from(element.querySelectorAll('.tournament-detail__info dt mat-icon')).every(icon => icon.getAttribute('aria-hidden') === 'true'))
        .toBeTrue();
    });

    it('shows the full organization block with its description and links', async () => {
      http.expectOne(detailUrl).flush(buildPublicTournament());
      await settle();
      http.expectOne(drawUrl).flush(...notFound('public_draws.not_found'));

      expect(element.querySelector('app-public-organization-card')).not.toBeNull();
      expect(text('.public-organization__description')).toBe('Club de pádel de la zona norte');
      expect(element.querySelector('a[data-link="whatsapp"]')?.getAttribute('href')).toBe('https://wa.me/5491122334455');
    });

    it('renders no organization block when the organization is not public', async () => {
      http.expectOne(detailUrl).flush(buildPublicTournament({ organization: null }));
      await settle();
      http.expectOne(drawUrl).flush(...notFound('public_draws.not_found'));

      expect(element.querySelector('app-public-organization-card')).toBeNull();
    });


    it('shows the translated not-found state when the API answers 404 and never requests a draw', async () => {
      http.expectOne(detailUrl).flush(...notFound('public_tournaments.not_found'));
      await settle();

      expect(text('.tournament-detail__not-found')).toContain('Este torneo no está disponible');
      expect(element.querySelector('.tournament-detail__not-found a[href="/tournaments"]')).not.toBeNull();
      expect(element.querySelector('h1')).toBeNull();
      expectNoDrawRequest();
    });

    it('shows the error state with a retry that requests the slug again', async () => {
      http.expectOne(detailUrl).flush(null, { status: 500, statusText: 'Server Error' });
      await settle();

      expect(element.querySelector('app-error-state')).not.toBeNull();
      expectNoDrawRequest();
      element.querySelector<HTMLButtonElement>('app-error-state button')!.click();
      fixture.detectChanges();

      http.expectOne(detailUrl).flush(buildPublicTournament());
      await settle();
      http.expectOne(drawUrl).flush(...notFound('public_draws.not_found'));
      expect(text('h1')).toBe('Open Norte');
    });
  });

  describe('register CTA (S2)', () => {
    const registrationUrl = `${detailUrl}/registration`;
    const cta = () => element.querySelector<HTMLAnchorElement>('a.tournament-detail__register');

    const loadWith = async (respond: (request: ReturnType<HttpTestingController['expectOne']>) => void) => {
      create();
      http.expectOne(detailUrl).flush(buildPublicTournament());
      await settle();
      http.expectOne(drawUrl).flush(...notFound('public_draws.not_found'));
      const request = http.expectOne(registrationUrl);
      expect(request.request.context.get(PUBLIC_REQUEST)).toBeTrue();
      respond(request);
      await settle();
    };
    const withInfo = (info: PublicRegistrationInfo) => loadWith(request => request.flush(info));

    /** `yyyy-MM-dd` of today (UTC) plus some days, as the registration window dates. */
    const inDays = (days: number) => {
      const date = new Date();
      date.setUTCDate(date.getUTCDate() + days);
      return date.toISOString().slice(0, 10);
    };
    const countdown = () => text('.tournament-detail__countdown span');
    const confirmedLink = () => element.querySelector<HTMLAnchorElement>('a.tournament-detail__confirmed');

    it('links to the wizard by slug with the places left when registration is open', async () => {
      await withInfo(buildPublicRegistrationInfo());

      expect(cta()?.getAttribute('href')).toBe('/tournaments/open-norte-abc123/register');
      expect(element.querySelector('.tournament-detail__registration')?.classList).toContain('tournament-detail__registration--open');
      expect(text('.tournament-detail__registration')).toContain(
        ES_TRANSLATIONS['registration.public.placesLeft'].replace('{count}', '3'));
    });

    it('tells a player registered without agreeing to contact the organizer through its public contact (polish S3)', async () => {
      await withInfo(buildPublicRegistrationInfo());

      const notice = '.tournament-detail__registration app-registration-dispute-notice';
      expect(text(notice)).toContain(ES_TRANSLATIONS['registration.public.dispute.title']);
      expect(element.querySelector(`${notice} .rdn`)?.classList).toContain('rdn--hero');
      expect(element.querySelector(`${notice} [data-contact="email"]`)?.getAttribute('href')).toBe('mailto:hola@clubnorte.example.com');
      expect(element.querySelector(`${notice} [data-contact="whatsapp"]`)?.getAttribute('href')).toBe('https://wa.me/5491122334455');
    });

    it('keeps the link with the waitlist hint when the places are taken', async () => {
      await withInfo(buildPublicRegistrationInfo({ capacity: { maxPairs: 8, placesLeft: 0, waitlistOnly: true } }));

      expect(cta()).not.toBeNull();
      expect(text('.tournament-detail__registration')).toContain(ES_TRANSLATIONS['registration.public.waitlistOnly']);
    });

    it('shows the reason instead of the link before the window opens and after it ends', async () => {
      await withInfo(buildPublicRegistrationInfo({ state: 'notStarted', isOpen: false }));

      expect(cta()).toBeNull();
      expect(text('.tournament-detail__registration')).toContain(ES_TRANSLATIONS['registration.public.closed.notStarted']);
    });

    it('shows the ended reason when registration has closed', async () => {
      await withInfo(buildPublicRegistrationInfo({ state: 'ended', isOpen: false }));

      expect(cta()).toBeNull();
      expect(text('.tournament-detail__registration')).toContain(ES_TRANSLATIONS['registration.public.closed.ended']);
    });

    it('says the organizer closed registration when it was closed by hand', async () => {
      await withInfo(buildPublicRegistrationInfo({ state: 'closed', isOpen: false }));

      expect(cta()).toBeNull();
      expect(text('.tournament-detail__registration')).toContain(ES_TRANSLATIONS['registration.public.closed.manual']);
    });

    it('counts down the days until the open window closes (round 4 S3)', async () => {
      await withInfo(buildPublicRegistrationInfo({ closesOn: inDays(5) }));
      expect(countdown()).toBe('Cierra en 5 días');
      expect(cta()).not.toBeNull();

      TestBed.inject(I18nService).setLocale('en');
      fixture.detectChanges();
      expect(countdown()).toBe('Closes in 5 days');
    });

    it('says when the open window closes today or tomorrow', async () => {
      await withInfo(buildPublicRegistrationInfo({ closesOn: inDays(0) }));
      expect(countdown()).toBe('Cierra hoy');

      component.registration.set(buildPublicRegistrationInfo({ closesOn: inDays(1) }));
      fixture.detectChanges();
      expect(countdown()).toBe('Cierra mañana');
    });

    it('counts down the days until a window that has not started opens, without the register link', async () => {
      await withInfo(buildPublicRegistrationInfo({ state: 'notStarted', isOpen: false, opensOn: inDays(3) }));
      expect(countdown()).toBe('Abre en 3 días');
      expect(cta()).toBeNull();

      component.registration.set(buildPublicRegistrationInfo({ state: 'notStarted', isOpen: false, opensOn: inDays(1) }));
      fixture.detectChanges();
      expect(countdown()).toBe('Abre mañana');
    });

    it('shows no countdown once the window ended or without a closing date', async () => {
      await withInfo(buildPublicRegistrationInfo({ state: 'ended', isOpen: false, closesOn: inDays(-2) }));
      expect(element.querySelector('.tournament-detail__countdown')).toBeNull();
      expect(element.querySelector('.tournament-detail__registration')?.classList).not.toContain('tournament-detail__registration--open');

      component.registration.set(buildPublicRegistrationInfo({ closesOn: null }));
      fixture.detectChanges();
      expect(element.querySelector('.tournament-detail__countdown')).toBeNull();
      expect(cta()).not.toBeNull();
    });

    it('links to the confirmed pairs of the tournament whether the window is open or closed', async () => {
      await withInfo(buildPublicRegistrationInfo());
      expect(confirmedLink()?.getAttribute('href')).toBe('/tournaments/open-norte-abc123/confirmed-pairs');
      expect(confirmedLink()?.textContent?.trim()).toContain('Parejas confirmadas');

      component.registration.set(buildPublicRegistrationInfo({ state: 'ended', isOpen: false }));
      fixture.detectChanges();
      expect(confirmedLink()?.getAttribute('href')).toBe('/tournaments/open-norte-abc123/confirmed-pairs');
    });

    it('names the confirmed list, the places and the fee after teams for a teams tournament (teams S1)', async () => {
      create();
      http.expectOne(detailUrl).flush(buildPublicTournament({
        modality: { key: 'teams', nameEs: 'Equipos', nameEn: 'Teams', namePt: 'Equipes' }, maxPairs: 12
      }));
      await settle();
      http.expectOne(drawUrl).flush(...notFound('public_draws.not_found'));
      http.expectOne(registrationUrl).flush(buildPublicRegistrationInfo({ slots: [], teamMinMembers: 5, teamMaxMembers: 11 }));
      await settle();

      expect(confirmedLink()?.getAttribute('href')).toBe('/tournaments/open-norte-abc123/confirmed-pairs');
      expect(confirmedLink()?.textContent?.trim()).toContain(ES_TRANSLATIONS['confirmedPairs.teams.title']);
      expect(text('.tournament-detail__info')).toContain(ES_TRANSLATIONS['publicTournaments.field.maxTeams']);
      expect(text('.tournament-detail__info')).toContain(ES_TRANSLATIONS['publicTournaments.field.registrationFeePerTeam']);
      expect(text('.tournament-detail__info')).not.toContain(ES_TRANSLATIONS['tournaments.maxPairs']);
    });

    it('hides the registration block when the registration info cannot be read', async () => {
      await loadWith(request => request.flush(null, { status: 500, statusText: 'Server Error' }));

      expect(element.querySelector('.tournament-detail__registration')).toBeNull();
      expect(confirmedLink()).toBeNull();
      expect(text('h1')).toBe('Open Norte');
    });
  });

  describe('schedule tab (match scheduling S5)', () => {
    const scheduleUrl = `${detailUrl}/schedule`;
    const scheduleItems = [
      { matchId: 'KO-R1-M1', roundName: 'quarterfinal', date: '2026-12-26', start: '18:30', courtName: 'Cancha 2', participants: ['Gómez / Pérez', 'Club Sur'], result: null },
      { matchId: 'KO-R2-M1', roundName: 'semifinal', date: '2026-12-27', start: '10:00', courtName: 'Central', participants: [], result: null }
    ];

    const expectNoScheduleRequest = () => expect(http.match(scheduleUrl).length).withContext('schedule requests').toBe(0);

    const respondSchedule = (items: unknown[] | null) => {
      const request = http.expectOne(scheduleUrl);
      expect(request.request.context.get(PUBLIC_REQUEST)).toBeTrue();
      if (items) {
        request.flush({ items });
      } else {
        request.flush(...notFound('public_draws.not_found'));
      }
      tick();
      fixture.detectChanges();
    };

    it('opens on Programación with ?tab=schedule and lists the scheduled matches by day', fakeAsync(() => {
      queryParamMap$.next(convertToParamMap({ tab: 'schedule' }));
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());
      respondSchedule(scheduleItems);

      const tab = element.querySelector('#tournament-tab-schedule')!;
      expect(tab.getAttribute('aria-selected')).toBe('true');
      expect(text('#tournament-tab-schedule span')).toBe('Programación');
      expect(element.querySelector('app-tournament-bracket')).toBeNull();
      expect(Array.from(element.querySelectorAll('.schedule-day__label')).map(node => node.textContent?.trim()))
        .toEqual(['Sábado, 26 de diciembre', 'Domingo, 27 de diciembre']);
      expect(text('.schedule-match__court-name')).toBe('Cancha 2');

      fixture.destroy();
    }));

    it('says the schedule is not published yet when there is none', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(null);
      expectNoScheduleRequest();

      element.querySelector<HTMLButtonElement>('#tournament-tab-schedule')!.click();
      fixture.detectChanges();
      respondSchedule(null);

      expect(component.activeTab()).toBe('schedule');
      expect(text('.tournament-detail__coming-soon')).toContain('La programación todavía no fue publicada.');

      fixture.destroy();
    }));

    it('reloads the schedule with each live draw refresh while the tab is open', fakeAsync(() => {
      queryParamMap$.next(convertToParamMap({ tab: 'schedule' }));
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());
      respondSchedule(scheduleItems.slice(0, 1));
      expect(element.querySelectorAll('.schedule-match').length).toBe(1);

      tick(REFRESH_MS);
      respondDraw(buildEightPairKnockoutDraw());
      respondSchedule(scheduleItems);
      expect(element.querySelectorAll('.schedule-match').length).toBe(2);

      fixture.destroy();
    }));

  });

  describe('published draw (D10)', () => {
    it('shows the shared loading state while the draw is first requested', fakeAsync(() => {
      create();
      loadTournament();

      expect(element.querySelector('.tournament-detail__content app-loading-state')).not.toBeNull();
      expect(element.querySelector('app-tournament-bracket')).toBeNull();

      respondDraw(null);
      fixture.destroy();
    }));

    it('renders the non-interactive bracket when a published draw exists', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      expect(element.querySelector('.tournament-detail__content app-loading-state')).toBeNull();
      expect(element.querySelector('.tournament-detail__coming-soon')).toBeNull();
      expect(element.querySelector('app-tournament-bracket')).not.toBeNull();
      expect(text('app-tournament-bracket')).toContain('GÓMEZ');

      fixture.destroy();
    }));

    it('opens on the tab named by the tab query parameter, so shared links land on Cuadros (S5)', fakeAsync(() => {
      queryParamMap$.next(convertToParamMap({ tab: 'results' }));
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      const tabs = element.querySelectorAll<HTMLButtonElement>('.tournament-tabs__tab');
      expect(tabs[1].getAttribute('aria-selected')).toBe('true');
      expect(element.querySelectorAll<HTMLButtonElement>('.draw-view__mode-btn')[1].getAttribute('aria-pressed')).toBe('true');

      queryParamMap$.next(convertToParamMap({ tab: 'bracket' }));
      fixture.detectChanges();
      expect(tabs[0].getAttribute('aria-selected')).toBe('true');

      fixture.destroy();
    }));

    it('opens on Cuadros in the Cuadro mode on every visit, ignoring a remembered Completo (round 4 S4)', fakeAsync(() => {
      localStorage.setItem(DRAW_VIEW_MODE_STORAGE_KEY, 'overview');
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      expect(component.activeTab()).toBe('bracket');
      expect(element.querySelector('#tournament-tab-bracket')?.getAttribute('aria-selected')).toBe('true');
      expect(element.querySelector('.draw-view__mode-btn[aria-pressed="true"]')?.getAttribute('data-mode')).toBe('bracket');
      expect(element.querySelector('.draw-view__overview-tools')).toBeNull();
      expect(element.querySelector('[data-draw-fullscreen-root]')?.getAttribute('data-fullscreen')).toBeNull();

      fixture.destroy();
    }));

    it('still opens on Resultados with ?tab=results, and Cuadros then shows the Cuadro mode (round 4 S4)', fakeAsync(() => {
      localStorage.setItem(DRAW_VIEW_MODE_STORAGE_KEY, 'overview');
      queryParamMap$.next(convertToParamMap({ tab: 'results' }));
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      const pressed = () => element.querySelector('.draw-view__mode-btn[aria-pressed="true"]')?.getAttribute('data-mode');
      expect(element.querySelector('#tournament-tab-results')?.getAttribute('aria-selected')).toBe('true');
      expect(pressed()).toBe('list');

      element.querySelector<HTMLButtonElement>('#tournament-tab-bracket')!.click();
      fixture.detectChanges();
      expect(pressed()).toBe('bracket');

      fixture.destroy();
    }));

    it('fits the four tabs on a phone with a short Agenda label for Programación (round 4 S3)', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(null);

      expect(text('#tournament-tab-schedule .tournament-tabs__label')).toBe('Programación');
      expect(text('#tournament-tab-schedule .tournament-tabs__label--short')).toBe('Agenda');
      expect(element.querySelector('#tournament-tab-bracket .tournament-tabs__label--short')).toBeNull();

      const phoneRules = Array.from(document.styleSheets)
        .flatMap(sheet => {
          try {
            return Array.from(sheet.cssRules);
          } catch {
            return [];
          }
        })
        .filter((rule): rule is CSSMediaRule => rule instanceof CSSMediaRule && rule.conditionText.includes('max-width: 599px'))
        .flatMap(rule => Array.from(rule.cssRules) as CSSStyleRule[]);
      const hidden = (selectorPart: string) =>
        phoneRules.some(rule => rule.selectorText?.includes(selectorPart) && rule.style.getPropertyValue('display') === 'none');
      expect(hidden('.tournament-tabs__label--has-short')).withContext('full label hidden on phones').toBeTrue();
      expect(getComputedStyle(element.querySelector<HTMLElement>('.tournament-tabs')!).display).toBe('grid');

      fixture.destroy();
    }));

    it('ignores an unknown tab query parameter and keeps the Cuadros tab', fakeAsync(() => {
      queryParamMap$.next(convertToParamMap({ tab: 'standings' }));
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      expect(element.querySelectorAll<HTMLButtonElement>('.tournament-tabs__tab')[0].getAttribute('aria-selected')).toBe('true');
      expect(element.querySelector('app-tournament-bracket')).not.toBeNull();

      fixture.destroy();
    }));

    it('keeps the coming-soon state when the tournament has no published draw', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(null);

      expect(component.activeTab()).toBe('bracket');
      expect(element.querySelector('app-tournament-bracket')).toBeNull();
      expect(text('.tournament-detail__coming-soon')).toContain('El cuadro del torneo se publicará aquí');

      element.querySelectorAll<HTMLButtonElement>('.tournament-tabs__tab')[1].click();
      fixture.detectChanges();
      expect(text('.tournament-detail__coming-soon')).toContain('Los resultados en vivo');

      element.querySelector<HTMLButtonElement>('#tournament-tab-participants')!.click();
      fixture.detectChanges();
      expect(text('.tournament-detail__coming-soon')).toContain('La lista de inscriptos confirmados');

      fixture.destroy();
    }));

    it('shows the results tab as the list view of the same draw', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      element.querySelectorAll<HTMLButtonElement>('.tournament-tabs__tab')[1].click();
      fixture.detectChanges();
      const modeButtons = element.querySelectorAll<HTMLButtonElement>('.draw-view__mode-btn');
      expect(modeButtons[1].getAttribute('aria-pressed')).toBe('true');

      element.querySelectorAll<HTMLButtonElement>('.tournament-tabs__tab')[0].click();
      fixture.detectChanges();
      expect(element.querySelectorAll<HTMLButtonElement>('.draw-view__mode-btn')[0].getAttribute('aria-pressed')).toBe('true');

      element.querySelector<HTMLButtonElement>('#tournament-tab-participants')!.click();
      fixture.detectChanges();
      expect(element.querySelector('app-tournament-bracket')).toBeNull();
      expect(text('.tournament-detail__coming-soon')).toContain('La lista de inscriptos confirmados');

      fixture.destroy();
    }));

    it('shows the tournament statistics below the draw on the results tab only (standings statistics S2)', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(buildGoalsKnockoutDraw());

      expect(element.querySelector('app-draw-statistics-table')).toBeNull();

      element.querySelectorAll<HTMLButtonElement>('.tournament-tabs__tab')[1].click();
      fixture.detectChanges();
      expect(text('app-draw-statistics-table h2')).toBe('Estadísticas del torneo');
      expect(Array.from(element.querySelectorAll('app-draw-statistics-table tbody .standings__pair')).map(th => th.textContent?.trim()))
        .toEqual(['Deportivo Este', 'Club Norte', 'Unión Oeste', 'Atlético Sur']);

      element.querySelectorAll<HTMLButtonElement>('.tournament-tabs__tab')[0].click();
      fixture.detectChanges();
      expect(element.querySelector('app-draw-statistics-table')).toBeNull();

      fixture.destroy();
    }));

    it('shows the initial draw error with a retry that requests the draw again', fakeAsync(() => {
      create();
      loadTournament();
      failDraw();

      expect(text('.tournament-detail__content app-error-state')).toContain('No pudimos cargar el cuadro');
      element.querySelector<HTMLButtonElement>('.tournament-detail__content app-error-state button')!.click();
      fixture.detectChanges();
      respondDraw(buildEightPairKnockoutDraw());

      expect(element.querySelector('app-tournament-bracket')).not.toBeNull();
      fixture.destroy();
    }));

    it('shows when the draw was last updated as HH:mm in the active language', fakeAsync(() => {
      // fakeAsync freezes the clock: only `tick` moves it.
      const hhmm = (date: Date) => `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`;
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());
      const firstUpdate = hhmm(new Date());

      expect(text('.public-draw-panel__updated')).toBe(`Actualizado a las ${firstUpdate}`);

      TestBed.inject(I18nService).setLocale('pt');
      fixture.detectChanges();
      expect(text('.public-draw-panel__updated')).toBe(`Atualizado às ${firstUpdate}`);

      TestBed.inject(I18nService).setLocale('en');
      // The refresh due at 30 s is answered two minutes later.
      tick(2 * 60_000);
      respondDraw(buildEightPairKnockoutDraw());
      const secondUpdate = hhmm(new Date());
      expect(secondUpdate).not.toBe(firstUpdate);
      expect(text('.public-draw-panel__updated')).toBe(`Updated at ${secondUpdate}`);

      fixture.destroy();
    }));

    it('polls every 30 seconds while the page is visible without a loading flash', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      tick(REFRESH_MS - 1);
      expectNoDrawRequest();
      tick(1);
      fixture.detectChanges();
      const refresh = http.expectOne(drawUrl);
      expect(element.querySelector('.tournament-detail__content app-loading-state')).toBeNull();
      expect(element.querySelector('app-tournament-bracket')).not.toBeNull();
      refresh.flush(drawWithFinalWinner());
      tick();
      fixture.detectChanges();
      expect(text('app-tournament-bracket')).toContain('REFRESHED');

      tick(REFRESH_MS);
      respondDraw(drawWithFinalWinner());

      fixture.destroy();
    }));

    it('picks up a draw published after the page opened', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(null);

      tick(REFRESH_MS);
      respondDraw(buildEightPairKnockoutDraw());

      expect(element.querySelector('app-tournament-bracket')).not.toBeNull();
      fixture.destroy();
    }));

    it('pauses while the page is hidden and refreshes on becoming visible after 30 seconds', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      tick(10_000);
      setVisibility('hidden');
      tick(5 * REFRESH_MS);
      expectNoDrawRequest();

      setVisibility('visible');
      respondDraw(buildEightPairKnockoutDraw());

      tick(REFRESH_MS - 1);
      expectNoDrawRequest();
      tick(1);
      respondDraw(buildEightPairKnockoutDraw());

      fixture.destroy();
    }));

    it('waits for the rest of the interval when the page becomes visible again before 30 seconds', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      tick(10_000);
      setVisibility('hidden');
      tick(5_000);
      setVisibility('visible');
      expectNoDrawRequest();

      tick(REFRESH_MS - 15_000 - 1);
      expectNoDrawRequest();
      tick(1);
      respondDraw(buildEightPairKnockoutDraw());

      fixture.destroy();
    }));

    it('stops polling when the page is destroyed', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      fixture.destroy();
      tick(3 * REFRESH_MS);
      setVisibility('hidden');
      setVisibility('visible');
      tick(3 * REFRESH_MS);
      expectNoDrawRequest();
      discardPeriodicTasks();
    }));

    it('ignores a draw response for the previous slug after the slug changes', fakeAsync(() => {
      create();
      loadTournament();
      const staleDraw = http.expectOne(drawUrl);

      paramMap$.next(convertToParamMap({ slug: 'copa-sur' }));
      fixture.detectChanges();
      staleDraw.flush(buildEightPairKnockoutDraw());
      tick();
      fixture.detectChanges();
      expect(element.querySelector('app-tournament-bracket')).toBeNull();

      http.expectOne('/api/public/tournaments/copa-sur').flush(buildPublicTournament({ slug: 'copa-sur', name: 'Copa Sur' }));
      tick();
      fixture.detectChanges();
      http.expectOne('/api/public/tournaments/copa-sur/draw').flush(...notFound('public_draws.not_found'));
      tick();
      fixture.detectChanges();

      expect(text('h1')).toBe('Copa Sur');
      expect(element.querySelector('app-tournament-bracket')).toBeNull();
      expect(text('.tournament-detail__coming-soon')).toContain('El cuadro del torneo se publicará aquí');

      tick(REFRESH_MS);
      expectNoDrawRequest();
      http.expectOne('/api/public/tournaments/copa-sur/draw').flush(...notFound('public_draws.not_found'));
      tick();
      fixture.destroy();
      flush();
    }));

    it('keeps the last draw on a refresh error and shows a discreet note with a retry', fakeAsync(() => {
      create();
      loadTournament();
      respondDraw(buildEightPairKnockoutDraw());

      tick(REFRESH_MS);
      failDraw();

      expect(element.querySelector('app-tournament-bracket')).not.toBeNull();
      expect(element.querySelector('.tournament-detail__content app-error-state')).toBeNull();
      expect(element.querySelector('.tournament-detail__content app-loading-state')).toBeNull();
      expect(text('.public-draw-panel__refresh-error')).toContain('No pudimos actualizar el cuadro');

      element.querySelector<HTMLButtonElement>('.public-draw-panel__retry')!.click();
      fixture.detectChanges();
      expect(element.querySelector('.tournament-detail__content app-loading-state')).toBeNull();
      respondDraw(drawWithFinalWinner());

      expect(element.querySelector('.public-draw-panel__refresh-error')).toBeNull();
      expect(text('app-tournament-bracket')).toContain('REFRESHED');

      tick(REFRESH_MS);
      respondDraw(drawWithFinalWinner());
      fixture.destroy();
    }));
  });
});
