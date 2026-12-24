import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { PLAYER_SEARCH_DEBOUNCE_MS, PublicPlayerSearchComponent, playerInitials } from './public-player-search.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { PublicPlayerMatch } from '../../../../core/models';

const juan: PublicPlayerMatch = { id: 'p-1', displayName: 'Juan Pérez', clubName: 'Club Norte', categoryName: '7ª Categoría', genderKey: 'male' };
const juana: PublicPlayerMatch = { id: 'p-2', displayName: 'Juana Paz', clubName: null, categoryName: null, genderKey: null };
const jose: PublicPlayerMatch = { id: 'p-3', displayName: 'José Ruiz', clubName: 'Sur', categoryName: '6ª Categoría', genderKey: 'male' };
const es = (key: string) => ES_TRANSLATIONS[key];

@Component({
  standalone: true,
  imports: [PublicPlayerSearchComponent],
  template: `
    <app-public-player-search inputId="slot-1-search" [search]="search" [excludedIds]="excluded()"
                              (selected)="chosen.push($event)" (manualRequested)="manual = manual + 1" />`
})
class HostComponent {
  search = jasmine.createSpy('search').and.resolveTo([juan, juana, jose]);
  excluded = signal<string[]>([]);
  chosen: PublicPlayerMatch[] = [];
  manual = 0;
}

describe('PublicPlayerSearchComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let element: HTMLElement;

  const input = () => element.querySelector<HTMLInputElement>('#slot-1-search')!;
  const options = () => Array.from(element.querySelectorAll<HTMLElement>('[role="option"]'));
  const type = (value: string) => {
    input().value = value;
    input().dispatchEvent(new Event('input'));
    fixture.detectChanges();
  };
  const settle = () => {
    tick(PLAYER_SEARCH_DEBOUNCE_MS);
    fixture.detectChanges();
    tick();
    fixture.detectChanges();
  };
  const key = (name: string) => {
    input().dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true }));
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  });

  it('is a combobox wired to its listbox, collapsed until there are results', () => {
    expect(input().getAttribute('role')).toBe('combobox');
    expect(input().getAttribute('aria-autocomplete')).toBe('list');
    expect(input().getAttribute('aria-expanded')).toBe('false');
    expect(element.querySelector(`#${input().getAttribute('aria-controls')}`)?.getAttribute('role')).toBe('listbox');
    expect(input().getAttribute('aria-activedescendant')).toBeNull();
  });

  it('does not search below 3 characters and says how many it needs', fakeAsync(() => {
    type('ju ');
    settle();

    expect(host.search).not.toHaveBeenCalled();
    expect(element.querySelector('.pps__hint')?.textContent?.trim()).toBe(es('registration.public.player.minChars'));
  }));

  it('waits for the debounce and sends one trimmed request for the last query typed', fakeAsync(() => {
    type('jua');
    tick(PLAYER_SEARCH_DEBOUNCE_MS - 1);
    type(' juan ');
    tick(PLAYER_SEARCH_DEBOUNCE_MS - 1);
    expect(host.search).not.toHaveBeenCalled();

    settle();
    expect(host.search).toHaveBeenCalledOnceWith('juan');
  }));

  it('lists name, club and category, and announces the count politely', fakeAsync(() => {
    type('jua');
    settle();

    expect(input().getAttribute('aria-expanded')).toBe('true');
    expect(options().map(o => o.querySelector('.pps__name')?.textContent?.trim())).toEqual(['Juan Pérez', 'Juana Paz', 'José Ruiz']);
    expect(options()[0].querySelector('.pps__club')?.textContent?.trim()).toBe('Club Norte');
    expect(options()[0].querySelector('.pps__tag')?.textContent?.trim()).toBe('7ª Categoría');
    expect(options()[1].querySelector('.pps__meta')).toBeNull();
    expect(element.querySelector('[role="status"]')?.textContent?.trim())
      .toBe(es('registration.public.player.resultsMany').replace('{count}', '3'));
  }));

  it('moves the active option with the arrows through aria-activedescendant and selects it with Enter', fakeAsync(() => {
    type('jua');
    settle();
    expect(input().getAttribute('aria-activedescendant')).toBe(options()[0].id);

    key('ArrowDown');
    expect(input().getAttribute('aria-activedescendant')).toBe(options()[1].id);
    expect(options()[1].getAttribute('aria-selected')).toBe('true');
    key('ArrowUp');
    key('ArrowUp');
    expect(input().getAttribute('aria-activedescendant')).toBe(options()[2].id);

    key('Enter');
    expect(host.chosen).toEqual([jose]);
    expect(input().getAttribute('aria-expanded')).toBe('false');
  }));

  it('closes with Escape and reopens with the arrow keys', fakeAsync(() => {
    type('jua');
    settle();
    key('Escape');
    expect(input().getAttribute('aria-expanded')).toBe('false');

    key('ArrowDown');
    expect(input().getAttribute('aria-expanded')).toBe('true');
  }));

  it('selects with a click and skips players already chosen in another slot', fakeAsync(() => {
    host.excluded.set(['p-1']);
    type('jua');
    settle();

    expect(options()[0].getAttribute('aria-disabled')).toBe('true');
    expect(options()[0].textContent).toContain(es('registration.public.player.alreadyChosen'));
    expect(input().getAttribute('aria-activedescendant')).toBe(options()[1].id);
    options()[0].click();
    expect(host.chosen).toEqual([]);

    options()[1].click();
    expect(host.chosen).toEqual([juana]);
  }));

  it('shows players already registered in the tournament as read-only and skips them with the keyboard (polish S2)', fakeAsync(() => {
    host.search.and.resolveTo([{ ...juan, alreadyRegistered: true }, juana, { ...jose, alreadyRegistered: true }]);
    type('jua');
    settle();

    const registered = options()[0];
    expect(registered.getAttribute('aria-disabled')).toBe('true');
    expect(registered.getAttribute('data-registered')).toBe('true');
    expect(registered.querySelector('.pps__tag--registered')?.textContent).toContain('Ya inscripto en este torneo');
    expect(registered.querySelector('.pps__club')).toBeNull();
    expect(options()[1].getAttribute('aria-disabled')).toBeNull();
    expect(input().getAttribute('aria-activedescendant')).toBe(options()[1].id);

    key('ArrowDown');
    expect(input().getAttribute('aria-activedescendant')).toBe(options()[1].id);
    key('End');
    expect(input().getAttribute('aria-activedescendant')).toBe(options()[1].id);
    registered.dispatchEvent(new Event('mouseenter'));
    fixture.detectChanges();
    expect(input().getAttribute('aria-activedescendant')).toBe(options()[1].id);

    registered.click();
    options()[2].click();
    expect(host.chosen).toEqual([]);
    key('Enter');
    expect(host.chosen).toEqual([juana]);
  }));

  it('shows the empty result with the manual entry', fakeAsync(() => {
    host.search.and.resolveTo([]);
    type('zzz');
    settle();

    expect(element.querySelector('[data-state="empty"]')?.textContent)
      .toContain(es('registration.public.player.noResults').replace('{query}', 'zzz'));
    element.querySelector<HTMLButtonElement>('[data-state="empty"] button')!.click();
    expect(host.manual).toBe(1);
  }));

  it('shows a translated error and searches again on retry', fakeAsync(() => {
    host.search.and.rejectWith(new Error('public_registrations.errors.too_many_requests'));
    type('jua');
    settle();

    expect(element.querySelector('[data-state="error"]')?.getAttribute('role')).toBe('alert');
    expect(element.querySelector('[data-state="error"]')?.textContent).toContain(es('public_registrations.errors.too_many_requests'));

    host.search.and.resolveTo([juan]);
    element.querySelector<HTMLButtonElement>('[data-state="error"] button')!.click();
    tick();
    fixture.detectChanges();
    expect(host.search).toHaveBeenCalledTimes(2);
    expect(options().length).toBe(1);
  }));

  it('drops the answer of a query the visitor already shortened', fakeAsync(() => {
    let resolve!: (items: PublicPlayerMatch[]) => void;
    host.search.and.returnValue(new Promise(r => (resolve = r)));
    type('jua');
    tick(PLAYER_SEARCH_DEBOUNCE_MS);
    type('ju');
    resolve([juan]);
    tick();
    fixture.detectChanges();

    expect(options().length).toBe(0);
    expect(input().getAttribute('aria-expanded')).toBe('false');
  }));

  it('builds avatar initials from the display name', () => {
    expect(playerInitials(' juan  pérez gómez ')).toBe('JP');
    expect(playerInitials('Ana')).toBe('A');
  });
});
