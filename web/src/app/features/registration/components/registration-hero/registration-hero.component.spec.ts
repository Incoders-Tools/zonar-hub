import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RegistrationHeroComponent } from './registration-hero.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { buildPublicTournament } from '../../../../core/models/public-tournament.testing';

const es = (key: string) => ES_TRANSLATIONS[key];

describe('RegistrationHeroComponent', () => {
  let fixture: ComponentFixture<RegistrationHeroComponent>;
  let element: HTMLElement;

  const text = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const set = (inputs: Record<string, unknown>) => {
    for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [RegistrationHeroComponent], providers: [provideRouter([])] }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
    fixture = TestBed.createComponent(RegistrationHeroComponent);
    element = fixture.nativeElement as HTMLElement;
    set({
      tournament: buildPublicTournament(),
      tournamentPath: '/tournaments/open-norte-abc123',
      feeText: '25.000',
      placesLeftText: 'Quedan 3 lugares',
      lineup: [
        { slotNumber: 1, label: 'Jugador 1', name: 'Juana Pérez' },
        { slotNumber: 2, label: 'Jugador 2', name: '' }
      ],
      steps: [
        { labelKey: 'registration.step.participants', state: 'done' },
        { labelKey: 'registration.step.verification', state: 'current' },
        { labelKey: 'registration.step.confirmation', state: 'upcoming' }
      ],
      stepText: 'Paso 2 de 3'
    });
  });

  it('shows the tournament name as the title with the page under it, and a link back', () => {
    expect(text('h1 .rw__tournament-name')).toBe('Open Norte');
    expect(text('h1 .rw-hero__page')).toBe(es('registration.title'));
    expect(element.querySelector('.rw-pill')?.getAttribute('href')).toBe('/tournaments/open-norte-abc123');
  });

  it('lists the facts, the fee and the places left', () => {
    expect(text('.rw-facts')).toContain('Complejo Norte');
    expect(text('.rw-facts')).toContain('Cuarta categoría');
    expect(text('.rw-facts')).toContain('25.000');
    expect(text('.rw__capacity')).toBe('Quedan 3 lugares');
  });

  it('says when only the waiting list is left', () => {
    set({ waitlistOnly: true });
    expect(text('.rw__capacity')).toBe(es('registration.public.waitlistOnly'));
  });

  it('shows the line-up with filled and empty players', () => {
    const members = element.querySelectorAll('.rw-lineup__member');
    expect(members[0].classList).toContain('rw-lineup__member--filled');
    expect(members[0].textContent).toContain('Juana Pérez');
    expect(members[1].classList).not.toContain('rw-lineup__member--filled');
    expect(members[1].textContent).toContain(es('registration.public.lineup.empty'));
  });

  it('shows the team and its member count instead of the slot players for a teams tournament (teams S2)', () => {
    set({ team: { name: 'Los Pumas', memberCountText: '12 integrantes' } });

    expect(element.querySelector('.rw-lineup__list')).toBeNull();
    expect(element.querySelector('.rw-lineup__team')?.classList).toContain('rw-lineup__member--filled');
    expect(text('.rw-lineup__team')).toContain(es('registration.public.team.title'));
    expect(text('.rw-lineup__team .rw-lineup__name')).toBe('Los Pumas');
    expect(text('.rw-lineup__count')).toBe('12 integrantes');
    expect(text('.rw-facts')).toContain(es('publicTournaments.field.registrationFeePerTeam'));

    set({ team: { name: '', memberCountText: null } });
    expect(text('.rw-lineup__team .rw-lineup__name')).toBe(es('registration.public.lineup.empty'));
    expect(element.querySelector('.rw-lineup__count')).toBeNull();
  });

  it('marks the current step with aria-current and announces it politely', () => {
    const steps = element.querySelectorAll('.rw-steps li');
    expect(element.querySelector('.rw-steps')?.getAttribute('aria-label')).toBe(es('registration.public.steps.label'));
    expect(steps[1].getAttribute('aria-current')).toBe('step');
    expect(steps[0].getAttribute('aria-current')).toBeNull();
    expect(steps[0].classList).toContain('rw-steps__step--done');
    expect(text('[aria-live="polite"]')).toBe('Paso 2 de 3');
  });

  it('asks for the tutorial', () => {
    let asked = 0;
    fixture.componentInstance.tutorialRequested.subscribe(() => asked++);
    element.querySelector<HTMLButtonElement>('.rw__tutorial-btn')!.click();
    expect(asked).toBe(1);
  });
});
