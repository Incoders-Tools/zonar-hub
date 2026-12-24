import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RegistrationDisputeNoticeComponent } from './registration-dispute-notice.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { buildPublicOrganization } from '../../../../core/models/public-tournament.testing';
import { PublicOrganization } from '../../../../core/models';

const es = (key: string) => ES_TRANSLATIONS[key];

describe('RegistrationDisputeNoticeComponent', () => {
  let fixture: ComponentFixture<RegistrationDisputeNoticeComponent>;
  let element: HTMLElement;

  const render = (organization: PublicOrganization | null, tone: 'surface' | 'hero' = 'surface') => {
    fixture = TestBed.createComponent(RegistrationDisputeNoticeComponent);
    fixture.componentRef.setInput('organization', organization);
    fixture.componentRef.setInput('tone', tone);
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  };
  const text = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const contact = (kind: string) => element.querySelector<HTMLAnchorElement>(`[data-contact="${kind}"]`);

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [RegistrationDisputeNoticeComponent] }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
  });

  it('asks a player registered without agreeing to contact the named organizer by email or WhatsApp', () => {
    render(buildPublicOrganization());

    expect(text('.rdn__title')).toBe('¿Te inscribieron sin tu acuerdo?');
    expect(text('.rdn__text')).toBe(es('registration.public.dispute.textNamed').replace('{name}', 'Club Norte'));
    expect(element.querySelector('aside')?.getAttribute('aria-labelledby')).toBe(element.querySelector('.rdn__title')?.id);

    expect(contact('email')?.getAttribute('href')).toBe('mailto:hola@clubnorte.example.com');
    expect(contact('email')?.textContent?.trim()).toContain('hola@clubnorte.example.com');
    expect(contact('email')?.getAttribute('target')).toBeNull();
    expect(contact('email')?.getAttribute('aria-label')).toBe(es('publicOrganization.links.email').replace('{name}', 'Club Norte'));

    expect(contact('whatsapp')?.getAttribute('href')).toBe('https://wa.me/5491122334455');
    expect(contact('whatsapp')?.getAttribute('target')).toBe('_blank');
    expect(contact('whatsapp')?.getAttribute('rel')).toBe('noopener noreferrer');
  });

  it('shows only the contacts the public profile carries', () => {
    render(buildPublicOrganization({ links: { websiteUrl: 'https://clubnorte.example.com' } }));

    expect(element.querySelector('[data-contact]')).toBeNull();
    expect(text('.rdn__text')).toContain('Club Norte');
  });

  it('keeps the advice without an organization profile', () => {
    render(null);

    expect(text('.rdn__title')).toBe(es('registration.public.dispute.title'));
    expect(text('.rdn__text')).toBe(es('registration.public.dispute.text'));
    expect(element.querySelector('.rdn__contacts')).toBeNull();
  });

  it('uses the hero tone on the tournament page panel', () => {
    render(buildPublicOrganization(), 'hero');
    expect(element.querySelector('.rdn')?.classList).toContain('rdn--hero');
  });
});
