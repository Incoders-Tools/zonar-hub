import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { By } from '@angular/platform-browser';
import { AdminGendersPageComponent } from './admin-genders-page.component';
import { GenderFacadeService } from './gender-facade.service';
import { AuthService } from '../../../../core/auth/auth.service';
import { Gender } from '../../../../core/models';
import { ZhCollectionViewComponent } from '../../../../shared/components/zh-collection-view/zh-collection-view.component';

const gender = (key: string, name: string, flags: Pick<Gender, 'appliesToPlayers' | 'appliesToTournaments'>): Gender => ({
  id: `g-${key}`, name, key, isActive: true, sortOrder: 1, createdAt: '', updatedAt: '', ...flags
});

const genders = [
  gender('female', 'Damas', { appliesToPlayers: true, appliesToTournaments: true }),
  gender('mixed', 'Mixto', { appliesToPlayers: false, appliesToTournaments: true }),
  gender('unspecified', 'Sin definir', { appliesToPlayers: true, appliesToTournaments: false })
];

describe('AdminGendersPageComponent scopes (S4)', () => {
  let fixture: ComponentFixture<AdminGendersPageComponent>;
  let element: HTMLElement;

  beforeEach(async () => {
    localStorage.removeItem('zh.collection-view.mode.admin-genders');
    const facade = {
      load: jasmine.createSpy('load').and.resolveTo(),
      filteredGenders: signal(genders),
      genders: signal(genders),
      loading: signal(false),
      error: signal(false),
      saving: signal(false),
      deleting: signal(false),
      applyFilters: jasmine.createSpy('applyFilters'),
      clearFilters: jasmine.createSpy('clearFilters'),
      applySortOption: jasmine.createSpy('applySortOption')
    };
    await TestBed.configureTestingModule({
      imports: [AdminGendersPageComponent],
      providers: [provideNoopAnimations(), { provide: AuthService, useValue: { isSystemAdmin: signal(false) } }]
    })
      .overrideComponent(AdminGendersPageComponent, { set: { providers: [{ provide: GenderFacadeService, useValue: facade }] } })
      .compileComponents();
    fixture = TestBed.createComponent(AdminGendersPageComponent);
    element = fixture.nativeElement;
    fixture.detectChanges();
    await fixture.whenStable();
  });

  afterEach(() => localStorage.removeItem('zh.collection-view.mode.admin-genders'));

  function setMode(mode: 'table' | 'cards'): void {
    fixture.debugElement.query(By.directive(ZhCollectionViewComponent)).componentInstance.setMode(mode);
    fixture.detectChanges();
  }

  it('shows whether each gender applies to players and to tournaments in the table', () => {
    setMode('table');
    const headers = Array.from(element.querySelectorAll('thead th')).map(th => th.textContent!.trim());
    expect(headers).toContain('Jugadores');
    expect(headers).toContain('Torneos');

    const cells = (name: string) => Array.from(element.querySelectorAll<HTMLTableRowElement>('tbody tr'))
      .find(tr => tr.textContent!.includes(name))!.textContent!;
    expect(cells('Mixto')).toMatch(/No\s+Sí/);
    expect(cells('Sin definir')).toMatch(/Sí\s+No/);
    expect(cells('Damas')).toMatch(/Sí\s+Sí/);
  });

  it('shows the two scopes as facts of each card', () => {
    setMode('cards');
    const card = Array.from(element.querySelectorAll<HTMLElement>('zh-list-card')).find(c => c.textContent!.includes('Mixto'))!;

    expect(card.textContent).toMatch(/Jugadores\s*No/);
    expect(card.textContent).toMatch(/Torneos\s*Sí/);
  });
});
