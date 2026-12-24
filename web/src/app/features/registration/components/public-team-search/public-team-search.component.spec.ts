import { Component } from '@angular/core';
import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { PublicTeamSearchComponent } from './public-team-search.component';
import { PUBLIC_SEARCH_DEBOUNCE_MS } from '../public-search-combobox/public-search-combobox';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { PublicTeamMatch } from '../../../../core/models';

const pumas: PublicTeamMatch = { id: 't-1', name: 'Los Pumas', memberCount: 12, alreadyRegistered: false };
const pumitas: PublicTeamMatch = { id: 't-2', name: 'Pumitas', memberCount: 9, alreadyRegistered: true };
const solo: PublicTeamMatch = { id: 't-3', name: 'Puma Solo', memberCount: 1, alreadyRegistered: false };
const es = (key: string) => ES_TRANSLATIONS[key];

@Component({
  standalone: true,
  imports: [PublicTeamSearchComponent],
  template: `
    <app-public-team-search inputId="team-search" [search]="search"
                            (selected)="chosen.push($event)" (createRequested)="created = created + 1" />`
})
class HostComponent {
  search = jasmine.createSpy('search').and.resolveTo([pumas, pumitas, solo]);
  chosen: PublicTeamMatch[] = [];
  created = 0;
}

describe('PublicTeamSearchComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let element: HTMLElement;

  const input = () => element.querySelector<HTMLInputElement>('#team-search')!;
  const options = () => Array.from(element.querySelectorAll<HTMLElement>('[role="option"]'));
  const type = (value: string) => {
    input().value = value;
    input().dispatchEvent(new Event('input'));
    fixture.detectChanges();
  };
  const settle = () => {
    tick(PUBLIC_SEARCH_DEBOUNCE_MS);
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

  it('is a combobox wired to its team listbox, searching only from 3 characters after the debounce', fakeAsync(() => {
    expect(input().getAttribute('role')).toBe('combobox');
    expect(input().getAttribute('aria-controls')).toBe('team-search-listbox');

    type('pu');
    settle();
    expect(host.search).not.toHaveBeenCalled();
    expect(element.querySelector('.pps__hint')?.textContent).toContain(es('registration.public.player.minChars'));

    type(' pum ');
    settle();
    expect(host.search).toHaveBeenCalledOnceWith('pum');
    expect(input().getAttribute('aria-expanded')).toBe('true');
    expect(element.querySelector('[role="status"]')?.textContent)
      .toContain(es('registration.public.team.resultsMany').replace('{count}', '3'));
  }));

  it('shows each team by name and member count, singular for one member', fakeAsync(() => {
    type('pum');
    settle();

    expect(options()[0].textContent).toContain('Los Pumas');
    expect(options()[0].textContent).toContain(es('registration.public.team.memberCount.other').replace('{count}', '12'));
    expect(options()[2].textContent).toContain(es('registration.public.team.memberCount.one').replace('{count}', '1'));
  }));

  it('lists a team already registered in this tournament read-only, with the legend, and never emits it', fakeAsync(() => {
    type('pum');
    settle();

    const registered = options()[1];
    expect(registered.getAttribute('aria-disabled')).toBe('true');
    expect(registered.getAttribute('data-registered')).toBe('true');
    expect(registered.textContent).toContain(es('registration.public.player.alreadyRegistered'));
    registered.click();
    expect(host.chosen).toEqual([]);

    // The keys skip it: from the first team, ArrowDown lands on the third.
    key('ArrowDown');
    expect(input().getAttribute('aria-activedescendant')).toBe('team-search-option-2');
    key('Enter');
    expect(host.chosen).toEqual([solo]);
  }));

  it('emits the clicked team and closes the list', fakeAsync(() => {
    type('pum');
    settle();

    options()[0].click();
    fixture.detectChanges();

    expect(host.chosen).toEqual([pumas]);
    expect(input().getAttribute('aria-expanded')).toBe('false');
  }));

  it('offers "Crear equipo nuevo" when nothing matches', fakeAsync(() => {
    host.search.and.resolveTo([]);
    type('zzz');
    settle();

    expect(element.querySelector('[data-state="empty"]')?.textContent)
      .toContain(es('registration.public.team.noResults').replace('{query}', 'zzz'));
    element.querySelector<HTMLButtonElement>('[data-state="empty"] button')!.click();
    expect(host.created).toBe(1);
  }));

  it('shows the translated error with a retry that searches again at once', fakeAsync(() => {
    host.search.and.rejectWith(new Error('public_registrations.errors.too_many_requests'));
    type('pum');
    settle();
    expect(element.querySelector('[data-state="error"]')?.textContent)
      .toContain(es('public_registrations.errors.too_many_requests'));

    host.search.and.resolveTo([pumas]);
    element.querySelector<HTMLButtonElement>('[data-state="error"] button')!.click();
    tick();
    fixture.detectChanges();
    expect(host.search).toHaveBeenCalledTimes(2);
    expect(options().length).toBe(1);
  }));
});
