import { ComponentFixture, TestBed, discardPeriodicTasks, fakeAsync, flush, tick } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { RegistrationWizardPageComponent } from './registration-wizard-page.component';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { PublicTournamentService } from '../../../../core/services/public-tournament.service';
import { ApiPublicRegistrationRepository } from '../../../../core/repositories/api/api-public-registration.repository';
import { ApiCategoryRepository } from '../../../../core/repositories/api/api-category.repository';
import { ApiGenderRepository } from '../../../../core/repositories/api/api-gender.repository';
import { Category, Gender } from '../../../../core/models';
import { buildPublicTournament } from '../../../../core/models/public-tournament.testing';
import { buildPublicRegistrationInfo } from '../../../../core/models/public-registration.testing';

/** Production shape of `torneo-comercial-2026-ea7ri1` (L2): seeded catalog ids, two male/seventh slots, tolerance 1. */
const MALE = 'a1000000-0000-0000-0000-000000000001';
const FEMALE = 'a1000000-0000-0000-0000-000000000002';
const MIXED = 'a1000000-0000-0000-0000-000000000003';
const UNSPECIFIED = 'a1000000-0000-0000-0000-000000000004';
const SEVENTH = 'b1000000-0000-0000-0000-000000000007';

const genders: Gender[] = ([
  [MALE, 'Caballeros', 'male', 1, true, true],
  [FEMALE, 'Damas', 'female', 2, true, true],
  [MIXED, 'Mixto', 'mixed', 3, false, true],
  [UNSPECIFIED, 'Sin definir', 'unspecified', 4, true, false]
] as const).map(([id, name, key, sortOrder, appliesToPlayers, appliesToTournaments]) => ({
  id, name, key, sortOrder, appliesToPlayers, appliesToTournaments, isActive: true,
  createdAt: '2026-12-19T00:00:00Z', updatedAt: '2026-12-19T00:00:00Z'
}));
const ordinal = ['first', 'second', 'third', 'fourth', 'fifth', 'sixth', 'seventh', 'eighth'];
const categories: Category[] = ordinal.map((key, i) => ({
  id: `b1000000-0000-0000-0000-00000000000${i + 1}`, name: `${i + 1}ª Categoría`, shortName: `${i + 1}ª`, key,
  level: i + 1, isActive: true, sortOrder: i + 1, createdAt: '', updatedAt: ''
}));

describe('RegistrationWizardPageComponent with the production registration shape (S1)', () => {
  let fixture: ComponentFixture<RegistrationWizardPageComponent>;
  let element: HTMLElement;

  const scenario = (body: () => void) => fakeAsync(() => {
    body();
    fixture?.destroy();
    flush();
    discardPeriodicTasks();
  });
  const create = () => {
    fixture = TestBed.createComponent(RegistrationWizardPageComponent);
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    tick();
    fixture.detectChanges();
  };
  /** Value shown by a gender or category control of a slot, whatever control renders it. */
  const shownValue = (id: string) => {
    const select = element.querySelector<HTMLSelectElement>(`#${id}`);
    if (select instanceof HTMLSelectElement) return select.value;
    return element.querySelector<HTMLInputElement>(`[data-field="${id}"] input[type="radio"]:checked`)?.value ?? '';
  };
  const offered = (id: string) => {
    const select = element.querySelector<HTMLSelectElement>(`#${id}`);
    if (select instanceof HTMLSelectElement) return Array.from(select.options).map(o => o.value).filter(v => v !== '');
    return Array.from(element.querySelectorAll<HTMLInputElement>(`[data-field="${id}"] input[type="radio"]`)).map(i => i.value);
  };
  /** Opens "Cargar manualmente" on a slot, where the gender and category controls live. */
  const manual = (slot: number) => {
    element.querySelector<HTMLButtonElement>(`[data-slot="${slot}"] .rw-player__manual button`)!.click();
    fixture.detectChanges();
    tick();
    fixture.detectChanges();
  };

  beforeEach(async () => {
    const info = buildPublicRegistrationInfo({
      slug: 'torneo-comercial-2026-ea7ri1',
      categoryTolerance: 1,
      slots: [1, 2].map(slotNumber =>
        ({ slotNumber, label: null, required: true, genderId: MALE, categoryId: SEVENTH, minAge: null, maxAge: null }))
    });
    const tournament = buildPublicTournament({
      slug: 'torneo-comercial-2026-ea7ri1', name: 'Torneo comercial 2026',
      gender: { key: 'male', name: 'Caballeros' }, category: { key: 'seventh', name: '7ª Categoría', shortName: '7ª' }
    });
    const repository = jasmine.createSpyObj<ApiPublicRegistrationRepository>('ApiPublicRegistrationRepository',
      ['getInfo', 'requestCode', 'submit', 'getConfirmedPairs', 'searchPlayers']);
    repository.getInfo.and.resolveTo(info);

    await TestBed.configureTestingModule({
      imports: [RegistrationWizardPageComponent],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: info.slug }) } } },
        { provide: PublicTournamentService, useValue: { getBySlug: () => Promise.resolve(tournament) } },
        { provide: ApiPublicRegistrationRepository, useValue: repository },
        { provide: ApiCategoryRepository, useValue: { getAll: () => Promise.resolve(categories) } },
        { provide: ApiGenderRepository, useValue: { getAll: () => Promise.resolve(genders) } }
      ]
    }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
  });

  it('preselects each slot gender and category from the slot rule', scenario(() => {
    create();
    for (const slot of [1, 2]) {
      manual(slot);
      expect(shownValue(`slot-${slot}-genderId`)).withContext(`slot ${slot} gender`).toBe(MALE);
      expect(shownValue(`slot-${slot}-categoryId`)).withContext(`slot ${slot} category`).toBe(SEVENTH);
    }
  }));

  it('never offers Mixto as a player gender', scenario(() => {
    create();
    manual(1);
    expect(offered('slot-1-genderId')).toEqual([MALE, UNSPECIFIED]);
    expect(offered('slot-1-categoryId')).toEqual(categories.slice(5, 8).map(c => c.id));
  }));

  it('keeps a gender the visitor chose when the defaults are applied again', scenario(() => {
    create();
    manual(1);
    element.querySelector<HTMLInputElement>(`[data-field="slot-1-genderId"] input[value="${UNSPECIFIED}"]`)!.click();
    fixture.detectChanges();

    // A later change of the catalogs or the tournament re-runs the defaults; touched fields keep the visitor's choice.
    (fixture.componentInstance as unknown as { applyDefaults(): void }).applyDefaults();
    fixture.detectChanges();
    expect(shownValue('slot-1-genderId')).toBe(UNSPECIFIED);
    expect(shownValue('slot-1-categoryId')).toBe(SEVENTH);
  }));
});
