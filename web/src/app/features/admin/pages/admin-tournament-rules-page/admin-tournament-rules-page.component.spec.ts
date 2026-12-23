import { TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { signal } from '@angular/core';
import { AdminTournamentRulesPageComponent } from './admin-tournament-rules-page.component';
import { TournamentRulesFacadeService } from './tournament-rules-facade.service';
import { AuthService } from '../../../../core/auth/auth.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { provideEagerTranslations } from '../../../../core/i18n/i18n.testing';
import { TournamentRule } from '../../../../core/models';

const proSet: TournamentRule = {
  id: 'rule-pro-set',
  name: 'Pro Set 9 games',
  nameEs: 'Pro set a 9 juegos',
  nameEn: 'Pro Set 9 games',
  namePt: 'Pro set de 9 games',
  descriptionEs: 'Un set largo a 9 juegos.',
  descriptionEn: 'A pro set to 9 games.',
  descriptionPt: 'Pro set até 9 games.',
  sortOrder: 2,
  isActive: true,
  createdAt: '2026-12-19T00:00:00Z',
  updatedAt: '2026-12-19T00:00:00Z'
};

/** The rules catalog names and describes each rule set in the user language (S14). */
describe('AdminTournamentRulesPageComponent', () => {
  let facade: jasmine.SpyObj<TournamentRulesFacadeService>;

  async function render(isSystemAdmin: boolean): Promise<AdminTournamentRulesPageComponent> {
    facade = jasmine.createSpyObj<TournamentRulesFacadeService>(
      'TournamentRulesFacadeService',
      ['load', 'saveRule', 'checkNameExists', 'getNextSortOrder', 'applyFilters', 'clearFilters', 'applySortOption', 'deleteRule', 'bulkDelete']);
    Object.defineProperties(facade, {
      entities: { value: signal([proSet]) },
      filteredRules: { value: signal([proSet]) },
      loading: { value: signal(false) },
      saving: { value: signal(false) },
      deleting: { value: signal(false) },
      error: { value: signal<string | null>(null) }
    });
    facade.load.and.resolveTo();
    facade.saveRule.and.resolveTo(true);
    facade.checkNameExists.and.resolveTo(false);
    facade.getNextSortOrder.and.returnValue(3);

    await TestBed.configureTestingModule({
      imports: [AdminTournamentRulesPageComponent],
      providers: [
        provideEagerTranslations(),
        { provide: AuthService, useValue: { isSystemAdmin: signal(isSystemAdmin) } }
      ]
    })
      .overrideComponent(AdminTournamentRulesPageComponent, {
        set: { template: '', imports: [], providers: [{ provide: TournamentRulesFacadeService, useValue: facade }] }
      })
      .compileComponents();

    const component = TestBed.createComponent(AdminTournamentRulesPageComponent).componentInstance;
    component.ngOnInit();
    return component;
  }

  it('lists each rule set with its name and description in the user language', async () => {
    const page = await render(false);
    const i18n = TestBed.inject(I18nService);

    expect(page.tableData()[0].name).toBe('Pro set a 9 juegos');
    expect(page.tableData()[0].description).toBe('Un set largo a 9 juegos.');
    await i18n.setLocale('pt');
    expect(page.tableData()[0].name).toBe('Pro set de 9 games');
    expect(page.tableData()[0].description).toBe('Pro set até 9 games.');
  });

  it('lets an organization admin rename the rule set in their own language only', async () => {
    const page = await render(false);
    page.openEdit(page.tableData()[0]);

    expect(page.form.get('name')!.value).toBe('Pro set a 9 juegos');
    page.form.get('name')!.setValue('Pro set largo');
    await page.onSave();

    const saved = facade.saveRule.calls.mostRecent().args[0] as TournamentRule;
    expect(saved.name).toBe('Pro set largo');
    expect(saved.nameEs).toBe('Pro set largo');
    expect(saved.nameEn).toBe('Pro Set 9 games');
    expect(saved.namePt).toBe('Pro set de 9 games');
  });

  it('lets a system admin edit the base name and every translation', async () => {
    const page = await render(true);
    page.openEdit(page.tableData()[0]);

    expect(page.form.get('name')!.value).toBe('Pro Set 9 games');
    page.form.patchValue({ nameEn: 'Pro set to 9', namePt: 'Pro set até 9' });
    await page.onSave();

    const saved = facade.saveRule.calls.mostRecent().args[0] as TournamentRule;
    expect(saved.name).toBe('Pro Set 9 games');
    expect(saved.nameEs).toBe('Pro set a 9 juegos');
    expect(saved.nameEn).toBe('Pro set to 9');
    expect(saved.namePt).toBe('Pro set até 9');
  });
});

/** S2: the form cancel action is the shared outline button, as in the other ABMs. */
describe('AdminTournamentRulesPageComponent form actions', () => {
  it('renders cancel as an outline async button that closes the form', async () => {
    const facade = jasmine.createSpyObj<TournamentRulesFacadeService>(
      'TournamentRulesFacadeService',
      ['load', 'saveRule', 'checkNameExists', 'getNextSortOrder', 'applyFilters', 'clearFilters', 'applySortOption', 'deleteRule', 'bulkDelete']);
    Object.defineProperties(facade, {
      entities: { value: signal([proSet]) },
      filteredRules: { value: signal([proSet]) },
      loading: { value: signal(false) },
      saving: { value: signal(false) },
      deleting: { value: signal(false) },
      error: { value: signal<string | null>(null) }
    });
    facade.load.and.resolveTo();
    facade.getNextSortOrder.and.returnValue(3);

    await TestBed.configureTestingModule({
      imports: [AdminTournamentRulesPageComponent],
      providers: [provideNoopAnimations(), provideEagerTranslations(), { provide: AuthService, useValue: { isSystemAdmin: signal(false) } }]
    })
      .overrideComponent(AdminTournamentRulesPageComponent, {
        set: { providers: [{ provide: TournamentRulesFacadeService, useValue: facade }] }
      })
      .compileComponents();

    const fixture = TestBed.createComponent(AdminTournamentRulesPageComponent);
    const page = fixture.componentInstance;
    fixture.detectChanges();
    page.openEdit(page.tableData()[0]);
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    const cancel = host.querySelector('[data-testid="tournament-rules-cancel"] button') as HTMLButtonElement;
    expect(cancel).not.toBeNull();
    expect(cancel.getAttribute('type')).toBe('button');
    expect(cancel.classList).toContain('async-btn--outline');
    expect(host.querySelector('.tournament-rules-page__btn-cancel')).toBeNull();

    cancel.click();
    fixture.detectChanges();

    expect(page.showFormPanel()).toBeFalse();
  });
});
