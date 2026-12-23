import { ComponentFixture, TestBed } from '@angular/core/testing';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PublicTournamentStatus } from '../../../../core/models';
import { PublicStatusChipComponent } from './public-status-chip.component';

describe('PublicStatusChipComponent', () => {
  let fixture: ComponentFixture<PublicStatusChipComponent>;
  let host: HTMLElement;

  const noNames = { nameEs: null, nameEn: null, namePt: null };
  const render = (status: PublicTournamentStatus) => {
    fixture = TestBed.createComponent(PublicStatusChipComponent);
    fixture.componentRef.setInput('status', status);
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };
  const label = () => host.textContent?.trim();

  beforeEach(() => TestBed.inject(I18nService).setLocale('es'));

  it('translates a status without catalog names instead of showing its raw key', () => {
    render({ key: 'upcoming', ...noNames });

    expect(label()).toBe('Próximo');
    expect(host.getAttribute('data-status')).toBe('upcoming');
    expect(host.classList).not.toContain('status-chip--live');
  });

  it('translates every known status variant in the active locale', () => {
    const keys = ['registration_open', 'registration_closed', 'upcoming', 'in_progress', 'finished', 'cancelled', 'draft'];
    const labelsIn = (locale: 'es' | 'en' | 'pt') => {
      TestBed.inject(I18nService).setLocale(locale);
      return keys.map(key => {
        render({ key, ...noNames });
        return label();
      });
    };

    expect(labelsIn('es')).toEqual(['Inscripción abierta', 'Inscripción cerrada', 'Próximo', 'En curso', 'Finalizado', 'Cancelado', 'Borrador']);
    expect(labelsIn('en')).toEqual(['Registration open', 'Registration closed', 'Upcoming', 'In progress', 'Finished', 'Cancelled', 'Draft']);
    expect(labelsIn('pt')).toEqual(['Inscrição aberta', 'Inscrição encerrada', 'Em breve', 'Em andamento', 'Finalizado', 'Cancelado', 'Rascunho']);
  });

  it('prefers the catalog name of the active locale', () => {
    render({ key: 'upcoming', nameEs: 'Muy pronto', nameEn: 'Soon', namePt: null });

    expect(label()).toBe('Muy pronto');
  });

  it('uses the translated label over a catalog name of another locale', () => {
    TestBed.inject(I18nService).setLocale('pt');
    render({ key: 'upcoming', nameEs: 'Muy pronto', nameEn: null, namePt: null });

    expect(label()).toBe('Em breve');
  });

  it('makes an unknown key readable when no catalog name exists', () => {
    render({ key: 'on_hold', ...noNames });

    expect(label()).toBe('On hold');
    expect(host.getAttribute('data-status')).toBe('info');
  });

  it('marks open registration and play in progress as live', () => {
    render({ key: 'registration_open', ...noNames });
    expect(host.classList).toContain('status-chip--live');

    render({ key: 'in_progress', ...noNames });
    expect(host.classList).toContain('status-chip--live');

    render({ key: 'finished', ...noNames });
    expect(host.classList).not.toContain('status-chip--live');
  });

  it('hides the decorative dot from assistive technology', () => {
    render({ key: 'finished', ...noNames });

    expect(host.querySelector('.status-chip__dot')?.getAttribute('aria-hidden')).toBe('true');
  });
});
