import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FilterPanelComponent, FilterField, SortRule } from './filter-panel.component';
import { I18nService } from '../../../core/i18n/i18n.service';
import { chooseZhSelectOption, zhSelectOptions, zhSelectTrigger } from '../zh-select/zh-select.testing';

describe('FilterPanelComponent', () => {
  let fixture: ComponentFixture<FilterPanelComponent>;
  let component: FilterPanelComponent;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [FilterPanelComponent] }).compileComponents();
    fixture = TestBed.createComponent(FilterPanelComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('fields', []);
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  describe('filter fields', () => {
    const fields: FilterField[] = [
      { key: 'search', labelKey: 'admin.players.filter.search', type: 'text' },
      {
        key: 'isActive', labelKey: 'admin.players.filter.status', type: 'select',
        options: [
          { value: 'true', labelKey: 'admin.players.status.active' },
          { value: 'false', labelKey: 'admin.players.status.inactive' }
        ]
      }
    ];
    let i18n: I18nService;
    let applied: Record<string, string>[];

    const el = () => fixture.nativeElement as HTMLElement;
    const searchInput = () => el().querySelector<HTMLInputElement>('#filter-search')!;
    const clearButton = () => el().querySelector<HTMLButtonElement>('.filter-panel__search-clear');
    const type = (value: string) => {
      searchInput().value = value;
      searchInput().dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    const pressEnter = () => {
      searchInput().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
      fixture.detectChanges();
    };

    beforeEach(async () => {
      i18n = TestBed.inject(I18nService);
      applied = [];
      component.filtersApplied.subscribe(values => applied.push(values));
      fixture.componentRef.setInput('fields', fields);
      fixture.detectChanges();
      await fixture.whenStable();
    });

    it('applies the filters when Enter is pressed in the search field, without the apply button', () => {
      type('garcia');
      pressEnter();

      expect(applied).toEqual([{ search: 'garcia' }]);
    });

    it('renders the search field with a search icon, a translated placeholder and the search keyboard hint', () => {
      const input = searchInput();
      expect(input.type).toBe('search');
      expect(input.getAttribute('enterkeyhint')).toBe('search');
      expect(input.placeholder).toBe(i18n.translate('filter.search'));
      expect(el().querySelector('.filter-panel__search mat-icon')?.textContent?.trim()).toBe('search');
      expect(el().querySelector('label[for="filter-search"]')?.textContent?.trim()).toBe(i18n.translate('admin.players.filter.search'));
    });

    it('shows the clear button only with text; clearing empties the field and applies the filters again', () => {
      expect(clearButton()).toBeNull();
      type('ana');
      const clear = clearButton()!;
      expect(clear).not.toBeNull();
      expect(clear.getAttribute('type')).toBe('button');
      expect(clear.getAttribute('aria-label')).toBe(i18n.translate('filter.clearSearch'));

      clear.click();
      fixture.detectChanges();

      expect(component.values['search']).toBe('');
      expect(clearButton()).toBeNull();
      expect(applied).toEqual([{ search: '' }]);
    });

    it('renders select filters as zh-select with a "view all" row and translated options', () => {
      const trigger = zhSelectTrigger(el(), '#filter-isActive');
      expect(zhSelectOptions(fixture, trigger).map(option => option.label)).toEqual([
        i18n.translate('common.viewAll'),
        i18n.translate('admin.players.status.active'),
        i18n.translate('admin.players.status.inactive')
      ]);
    });

    it('sends the chosen select value with the search when the filters are applied', () => {
      chooseZhSelectOption(fixture, zhSelectTrigger(el(), '#filter-isActive'), 'false');
      type('lopez');
      pressEnter();

      expect(applied).toEqual([{ isActive: 'false', search: 'lopez' }]);
    });

    it('keeps the apply and clear buttons working as before', async () => {
      type('x');
      el().querySelector<HTMLButtonElement>('.filter-panel__apply')!.click();
      expect(applied).toEqual([{ search: 'x' }]);

      let cleared = 0;
      component.filtersCleared.subscribe(() => cleared++);
      el().querySelector<HTMLButtonElement>('.filter-panel__clear')!.click();
      fixture.detectChanges();
      expect(cleared).toBe(1);
      await fixture.whenStable();
      expect(searchInput().value).toBe('');
    });

    it('exposes the collapsible toggle state to assistive technology', () => {
      fixture.componentRef.setInput('collapsible', true);
      fixture.detectChanges();
      const toggle = el().querySelector<HTMLButtonElement>('.filter-panel__toggle')!;
      expect(toggle.getAttribute('type')).toBe('button');
      expect(toggle.getAttribute('aria-expanded')).toBe('true');

      toggle.click();
      fixture.detectChanges();
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      expect(searchInput()).toBeNull();
    });
  });

  describe('multi-criteria sort', () => {
    const sortFields = [
      { key: 'name', labelKey: 'Name' },
      { key: 'level', labelKey: 'Level' },
      { key: 'date', labelKey: 'Date' }
    ];

    beforeEach(() => {
      fixture.componentRef.setInput('sortFields', sortFields);
      fixture.detectChanges();
    });

    it('should add a sort rule with first available field', () => {
      component.addSortRule();
      expect(component.sortRules.length).toBe(1);
      expect(component.sortRules[0]).toEqual({ field: 'name', dir: 'asc' });
    });

    it('should emit sortRulesChanged when adding a rule', () => {
      let emitted: SortRule[] = [];
      component.sortRulesChanged.subscribe(rules => emitted = rules);
      component.addSortRule();
      expect(emitted.length).toBe(1);
    });

    it('should remove a sort rule by index', () => {
      component.addSortRule();
      component.addSortRule();
      expect(component.sortRules.length).toBe(2);
      component.removeSortRule(0);
      expect(component.sortRules.length).toBe(1);
      expect(component.sortRules[0].field).toBe('level');
    });

    it('should update sort field for a rule', () => {
      component.addSortRule();
      component.updateSortField(0, 'date');
      expect(component.sortRules[0].field).toBe('date');
    });

    it('should update sort direction for a rule', () => {
      component.addSortRule();
      component.updateSortDir(0, 'desc');
      expect(component.sortRules[0].dir).toBe('desc');
    });

    it('should not add more rules than available fields', () => {
      component.addSortRule();
      component.addSortRule();
      component.addSortRule();
      expect(component.sortRules.length).toBe(3);
      expect(component.canAddSortRule()).toBeFalse();
      component.addSortRule();
      expect(component.sortRules.length).toBe(3);
    });

    it('should only show available fields in availableFieldsForRule', () => {
      component.addSortRule(); // takes 'name'
      const available = component.availableFieldsForRule('');
      expect(available.map(f => f.key)).toEqual(['level', 'date']);
    });

    it('should include current field in availableFieldsForRule', () => {
      component.addSortRule(); // takes 'name'
      const available = component.availableFieldsForRule('name');
      expect(available.map(f => f.key)).toContain('name');
    });

    it('should clear sort rules on clear()', () => {
      component.addSortRule();
      component.addSortRule();
      const emitSpy = spyOn(component.sortRulesChanged, 'emit').and.callThrough();
      component.clear();
      expect(component.sortRules.length).toBe(0);
      expect(emitSpy).toHaveBeenCalledWith([]);
    });

    it('should initialize with defaultSortRules', () => {
      fixture.componentRef.setInput('defaultSortRules', [{ field: 'level', dir: 'desc' }]);
      component.ngOnInit();
      expect(component.sortRules).toEqual([{ field: 'level', dir: 'desc' }]);
    });

    it('follows activeSortRules from the host without emitting them back', () => {
      const emitted: SortRule[][] = [];
      component.sortRulesChanged.subscribe(rules => emitted.push(rules));

      fixture.componentRef.setInput('activeSortRules', [{ field: 'date', dir: 'desc' }]);
      fixture.detectChanges();

      expect(component.sortRules).toEqual([{ field: 'date', dir: 'desc' }]);
      expect(emitted).toEqual([]);
    });

    it('renders each rule with zh-select field and direction controls that update the rule', () => {
      const el = fixture.nativeElement as HTMLElement;
      const i18n = TestBed.inject(I18nService);
      component.addSortRule();
      component.addSortRule();
      component.toggleSorts();
      fixture.detectChanges();

      const fieldTriggers = el.querySelectorAll<HTMLElement>('.sort-builder__field-select');
      expect(fieldTriggers.length).toBe(2);
      // The second rule cannot pick the field the first rule already uses
      expect(zhSelectOptions(fixture, zhSelectTrigger(fieldTriggers[1], '.zh-select__trigger')).map(o => o.value))
        .toEqual(['level', 'date']);

      const dirTrigger = zhSelectTrigger(el.querySelectorAll<HTMLElement>('.sort-builder__dir-select')[0], '.zh-select__trigger');
      expect(dirTrigger.getAttribute('aria-label')).toBe(i18n.translate('filter.sortDirection'));
      chooseZhSelectOption(fixture, dirTrigger, 'desc');

      expect(component.sortRules[0]).toEqual({ field: 'name', dir: 'desc' });
    });

    it('should toggle sorts panel visibility', () => {
      expect(component.sortsOpen()).toBeFalse();
      component.toggleSorts();
      expect(component.sortsOpen()).toBeTrue();
      component.toggleSorts();
      expect(component.sortsOpen()).toBeFalse();
    });
  });
});
