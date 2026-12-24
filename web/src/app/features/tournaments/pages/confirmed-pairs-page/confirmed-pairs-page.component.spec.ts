import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { API_BASE_URL } from '../../../../core/config/api-base-url.token';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { PUBLIC_REQUEST } from '../../../../core/http/public-request.context';
import { buildPublicTournament } from '../../../../core/models/public-tournament.testing';
import { ConfirmedPairsPageComponent } from './confirmed-pairs-page.component';

describe('ConfirmedPairsPageComponent', () => {
  let fixture: ComponentFixture<ConfirmedPairsPageComponent>;
  let element: HTMLElement;
  let http: HttpTestingController;

  const detailUrl = '/api/public/tournaments/open-norte-abc123';
  const pairsUrl = `${detailUrl}/confirmed-pairs`;
  const notFound = [{ code: 'public_tournaments.not_found' }, { status: 404, statusText: 'Not Found' }] as const;
  const text = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const settle = async () => {
    await new Promise<void>(resolve => setTimeout(resolve, 0));
    fixture.detectChanges();
  };
  const es = (key: string) => ES_TRANSLATIONS[key];
  const respond = async (pairs: object, tournament = buildPublicTournament()) => {
    http.expectOne(detailUrl).flush(tournament);
    const request = http.expectOne(pairsUrl);
    expect(request.request.context.get(PUBLIC_REQUEST)).toBeTrue();
    request.flush(pairs);
    await settle();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ConfirmedPairsPageComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'open-norte-abc123' }) } } }
      ]
    }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
    http = TestBed.inject(HttpTestingController);

    fixture = TestBed.createComponent(ConfirmedPairsPageComponent);
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  });
  afterEach(() => http.verify());

  it('shows the loading state while the pairs are requested', async () => {
    expect(element.querySelector('app-loading-state')).not.toBeNull();
    await respond({ items: [] });
  });

  it('renders the hero with the tournament name, the page name and a back link to the tournament', async () => {
    await respond({ items: [] });

    expect(text('.pairs-hero h1 .pairs-hero__tournament')).toBe('Open Norte');
    expect(text('.pairs-hero h1 .pairs-hero__page')).toBe(es('confirmedPairs.title'));
    expect(element.querySelector('.pairs-hero__back')?.getAttribute('href')).toBe('/tournaments/open-norte-abc123');
    expect(element.querySelector('.pairs-hero app-public-court-backdrop')).not.toBeNull();
    expect(element.querySelector('.pairs-hero app-public-status-chip')).not.toBeNull();
  });

  it('renders consented names and the translated anonymised label in registration order', async () => {
    await respond({ items: [
      { position: 1, displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], labelKey: null },
      { position: 2, displayName: null, members: [], labelKey: 'public_registrations.confirmed_pairs.anonymous' }
    ] });

    const rows = Array.from(element.querySelectorAll('ol.pairs-roster__list > li.pair-row'));
    expect(rows.length).toBe(2);
    expect(Array.from(rows[0].querySelectorAll('.pair-row__name')).map(n => n.textContent?.trim())).toEqual(['Ana Gil', 'Bea Paz']);
    expect(rows[0].classList).not.toContain('pair-row--anonymous');
    expect(rows[1].classList).toContain('pair-row--anonymous');
    expect(rows[1].querySelector('.pair-row__name')?.textContent?.trim()).toBe(es('public_registrations.confirmed_pairs.anonymous'));
    expect(rows[1].textContent).not.toContain('Ana Gil');
    expect(text('.pairs-roster__note span')).toBe(es('confirmedPairs.privacyNote'));
  });

  it('explains no privacy rule when every pair consented to show its names', async () => {
    await respond({ items: [{ position: 1, displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], labelKey: null }] });

    expect(element.querySelector('.pairs-roster__note')).toBeNull();
  });

  it('shows the anonymised label when the API sends an unknown label key', async () => {
    await respond({ items: [{ position: 1, displayName: null, members: [], labelKey: 'something.unknown' }] });

    expect(text('.pair-row__name')).toBe(es('public_registrations.confirmed_pairs.anonymous'));
  });

  it('counts the confirmed pairs against the places of the tournament', async () => {
    await respond({ items: [
      { position: 1, displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], labelKey: null },
      { position: 2, displayName: null, members: [], labelKey: null }
    ] }, buildPublicTournament({ maxPairs: 8 }));

    expect(text('.pairs-hero__count')).toBe(es('confirmedPairs.count.other').replace('{count}', '2'));
    expect(text('.pairs-hero__capacity')).toBe(es('confirmedPairs.capacity').replace('{max}', '8'));
    const strip = element.querySelector<HTMLElement>('.capacity-strip')!;
    expect(strip.getAttribute('aria-hidden')).toBe('true');
    expect(strip.classList).toContain('capacity-strip--segmented');
    expect(strip.querySelector<HTMLElement>('.capacity-strip__fill')!.style.inlineSize).toBe('25%');
  });

  it('uses the singular count and no capacity strip for a tournament without a limit', async () => {
    await respond({ items: [{ position: 1, displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], labelKey: null }] },
      buildPublicTournament({ maxPairs: null }));

    expect(text('.pairs-hero__count')).toBe(es('confirmedPairs.count.one').replace('{count}', '1'));
    expect(element.querySelector('.capacity-strip')).toBeNull();
  });

  it('shows the empty state with a way back to the tournament when no pair is confirmed yet', async () => {
    await respond({ items: [] });

    expect(text('.pairs-empty h2')).toBe(es('confirmedPairs.empty'));
    expect(text('.pairs-empty p')).toBe(es('confirmedPairs.emptyHint'));
    expect(element.querySelector('.pairs-empty a')?.getAttribute('href')).toBe('/tournaments/open-norte-abc123');
    expect(element.querySelector('.pair-row')).toBeNull();
    expect(text('.pairs-hero__count')).toBe(es('confirmedPairs.count.other').replace('{count}', '0'));
  });

  describe('teams tournament (teams S1)', () => {
    const teams = () => buildPublicTournament({
      modality: { key: 'teams', nameEs: 'Equipos', nameEn: 'Teams', namePt: 'Equipes' }, maxPairs: 8
    });

    it('reads "Equipos confirmados" with the team count, places, list label and privacy note', async () => {
      await respond({ items: [
        { position: 1, displayName: 'Ana Gil / Bea Paz / Eva Sol', members: ['Ana Gil', 'Bea Paz', 'Eva Sol'], labelKey: null },
        { position: 2, displayName: null, members: [], labelKey: 'public_registrations.confirmed_pairs.anonymous' }
      ] }, teams());

      expect(text('.pairs-hero h1 .pairs-hero__page')).toBe(es('confirmedPairs.teams.title'));
      expect(text('.pairs-hero__count')).toBe(es('confirmedPairs.teams.count.other').replace('{count}', '2'));
      expect(text('.pairs-hero__capacity')).toBe(es('confirmedPairs.teams.capacity').replace('{max}', '8'));
      expect(text('.pairs-roster__title')).toBe(es('confirmedPairs.teams.listLabel'));
      expect(text('.pairs-roster__note span')).toBe(es('confirmedPairs.teams.privacyNote'));
      const rows = Array.from(element.querySelectorAll('li.pair-row'));
      // The public payload names the members, not the team.
      expect(Array.from(rows[0].querySelectorAll('.pair-row__name')).map(n => n.textContent?.trim()))
        .toEqual(['Ana Gil', 'Bea Paz', 'Eva Sol']);
      expect(rows[1].querySelector('.pair-row__name')?.textContent?.trim()).toBe(es('confirmedPairs.teams.anonymous'));
    });

    it('names each team by its team name, members only with consent', async () => {
      await respond({ items: [
        { position: 1, displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], labelKey: null, teamName: 'Los Halcones' },
        { position: 2, displayName: null, members: [], labelKey: 'public_registrations.confirmed_pairs.anonymous', teamName: 'Las Águilas' }
      ] }, teams());

      const rows = Array.from(element.querySelectorAll('li.pair-row'));
      expect(rows[0].querySelector('.pair-row__team')?.textContent?.trim()).toBe('Los Halcones');
      expect(Array.from(rows[0].querySelectorAll('.pair-row__name')).map(n => n.textContent?.trim())).toEqual(['Ana Gil', 'Bea Paz']);
      expect(rows[1].querySelector('.pair-row__team')?.textContent?.trim()).toBe('Las Águilas');
      expect(rows[1].querySelector('.pair-row__name')).toBeNull();
    });

    it('uses the singular team count and the teams empty state', async () => {
      await respond({ items: [] }, teams());

      expect(text('.pairs-empty h2')).toBe(es('confirmedPairs.teams.empty'));
      expect(text('.pairs-empty p')).toBe(es('confirmedPairs.teams.emptyHint'));
      expect(text('.pairs-hero__count')).toBe(es('confirmedPairs.teams.count.other').replace('{count}', '0'));
    });
  });

  it('shows the not-found state with a link to the list when the tournament is not public', async () => {
    http.expectOne(detailUrl).flush(...notFound);
    http.expectOne(pairsUrl).flush(...notFound);
    await settle();

    expect(text('.confirmed-pairs__not-found')).toContain(es('publicTournaments.detail.notFound.title'));
    expect(element.querySelector('.confirmed-pairs__not-found a')?.getAttribute('href')).toBe('/tournaments');
  });

  it('shows the error state with a retry that requests the pairs again', async () => {
    http.expectOne(detailUrl).flush(buildPublicTournament());
    http.expectOne(pairsUrl).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();
    expect(element.querySelector('app-error-state')).not.toBeNull();

    element.querySelector<HTMLButtonElement>('app-error-state button')!.click();
    fixture.detectChanges();
    await respond({ items: [{ position: 1, displayName: 'Ana Gil / Bea Paz', members: ['Ana Gil', 'Bea Paz'], labelKey: null }] });

    expect(element.querySelectorAll('.pair-row').length).toBe(1);
  });
});
