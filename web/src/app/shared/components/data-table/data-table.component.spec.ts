import { ComponentFixture, TestBed } from '@angular/core/testing';
import { I18nService } from '../../../core/i18n/i18n.service';
import { DataTableColumn, DataTableComponent } from './data-table.component';

describe('DataTableComponent', () => {
  let fixture: ComponentFixture<DataTableComponent<Record<string, unknown>>>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [DataTableComponent] }).compileComponents();
    fixture = TestBed.createComponent(DataTableComponent);
    fixture.componentRef.setInput('columns', []);
    fixture.componentRef.setInput('data', []);
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(fixture.componentInstance).toBeTruthy();
  });

  describe('header sorting', () => {
    const sortColumns: DataTableColumn[] = [
      { key: 'name', labelKey: 'table.name', sortable: true },
      { key: 'club', labelKey: 'table.club', sortable: true },
      { key: 'note', labelKey: 'table.note' }
    ];
    let emitted: { key: string; direction: 'asc' | 'desc' }[];

    const el = () => fixture.nativeElement as HTMLElement;
    const header = (index: number) => el().querySelectorAll<HTMLElement>('thead th')[index];
    const sortButton = (index: number) => header(index).querySelector<HTMLButtonElement>('button.data-table__sort-btn');
    const arrow = (index: number) => header(index).querySelector('.data-table__sort-icon')?.getAttribute('data-direction') ?? null;

    beforeEach(() => {
      emitted = [];
      fixture.componentInstance.sorted.subscribe(event => emitted.push(event));
      fixture.componentRef.setInput('columns', sortColumns);
      fixture.componentRef.setInput('data', [{ id: '1', name: 'Ana', club: 'B', note: 'x' }]);
      fixture.detectChanges();
    });

    it('renders sortable headers as buttons whose text stays the column name', () => {
      expect(header(0).textContent?.trim()).toBe('table.name');
      expect(sortButton(0)?.getAttribute('type')).toBe('button');
      expect(sortButton(1)).not.toBeNull();
      expect(sortButton(2)).toBeNull();
      expect(header(0).getAttribute('aria-sort')).toBe('none');
      expect(header(2).hasAttribute('aria-sort')).toBeFalse();
    });

    it('toggles ascending and descending on each click with a visible arrow and aria-sort', () => {
      sortButton(0)!.click();
      fixture.detectChanges();
      expect(emitted).toEqual([{ key: 'name', direction: 'asc' }]);
      expect(arrow(0)).toBe('asc');
      expect(header(0).getAttribute('aria-sort')).toBe('ascending');

      sortButton(0)!.click();
      fixture.detectChanges();
      expect(emitted[1]).toEqual({ key: 'name', direction: 'desc' });
      expect(arrow(0)).toBe('desc');
      expect(header(0).getAttribute('aria-sort')).toBe('descending');

      // Another column starts ascending and takes the arrow
      sortButton(1)!.click();
      fixture.detectChanges();
      expect(emitted[2]).toEqual({ key: 'club', direction: 'asc' });
      expect(arrow(0)).toBeNull();
      expect(arrow(1)).toBe('asc');
    });

    it('shows the sort the host controls through sortState and toggles from it', () => {
      fixture.componentRef.setInput('sortState', { key: 'club', direction: 'desc' });
      fixture.detectChanges();
      expect(arrow(1)).toBe('desc');
      expect(arrow(0)).toBeNull();

      sortButton(1)!.click();
      fixture.detectChanges();
      expect(emitted).toEqual([{ key: 'club', direction: 'asc' }]);

      // A null state clears the arrow even after a click (the host dropped the sort)
      fixture.componentRef.setInput('sortState', null);
      fixture.detectChanges();
      expect(arrow(0)).toBeNull();
      expect(arrow(1)).toBeNull();
    });

    it('never emits for a non-sortable header', () => {
      header(2).click();
      fixture.detectChanges();
      expect(emitted).toEqual([]);
    });
  });

  describe('pill render type', () => {
    const pillColumns: DataTableColumn[] = [
      { key: 'name', labelKey: 'table.name' },
      { key: 'marker', labelKey: 'table.marker', renderType: 'pill' }
    ];

    function render(columns: DataTableColumn[], data: Record<string, unknown>[]): HTMLElement[] {
      fixture.componentRef.setInput('columns', columns);
      fixture.componentRef.setInput('data', data);
      fixture.detectChanges();
      const host = fixture.nativeElement as HTMLElement;
      return Array.from(host.querySelectorAll<HTMLElement>('tbody tr'));
    }

    function pillIn(row: HTMLElement): HTMLElement | null {
      return row.querySelector<HTMLElement>('.data-table__pill');
    }

    it('renders no pill when the cell value is empty, null or undefined', () => {
      const rows = render(pillColumns, [
        { id: '1', name: 'Empty', marker: '' },
        { id: '2', name: 'Null', marker: null },
        { id: '3', name: 'Missing' },
        { id: '4', name: 'Blank', marker: '   ' }
      ]);

      expect(rows.length).toBe(4);
      rows.forEach(row => expect(pillIn(row)).toBeNull());
    });

    it('renders a pill only for the row that carries a value', () => {
      const rows = render(pillColumns, [
        { id: '1', name: 'Primary', marker: 'primary' },
        { id: '2', name: 'Other', marker: null }
      ]);

      const primaryPill = pillIn(rows[0]);
      expect(primaryPill).not.toBeNull();
      expect(primaryPill?.getAttribute('data-variant')).toBe('primary');
      expect(primaryPill?.textContent?.trim()).toBe('primary');
      expect(pillIn(rows[1])).toBeNull();
    });

    it('keeps rendering legitimate false and 0 values as pills', () => {
      const rows = render(pillColumns, [
        { id: '1', name: 'False', marker: false },
        { id: '2', name: 'Zero', marker: 0 }
      ]);

      expect(pillIn(rows[0])?.textContent?.trim()).toBe('false');
      expect(pillIn(rows[1])?.textContent?.trim()).toBe('0');
    });

    it('keeps the variant from pillVariantKey for active/type pills', () => {
      const rows = render(
        [{ key: 'statusLabel', labelKey: 'table.status', renderType: 'pill', pillVariantKey: 'status' }],
        [
          { id: '1', statusLabel: 'Active', status: 'active' },
          { id: '2', statusLabel: 'Inactive', status: 'inactive' }
        ]
      );

      expect(pillIn(rows[0])?.getAttribute('data-variant')).toBe('active');
      expect(pillIn(rows[0])?.textContent?.trim()).toBe('Active');
      expect(pillIn(rows[1])?.getAttribute('data-variant')).toBe('inactive');
    });
  });

  describe('row actions', () => {
    it('exposes the translated action label as the accessible name of icon-only buttons', () => {
      const expectedLabel = TestBed.inject(I18nService).translate('common.edit');
      expect(expectedLabel).not.toBe('common.edit');

      fixture.componentRef.setInput('columns', [{ key: 'name', labelKey: 'table.name' }]);
      fixture.componentRef.setInput('data', [{ id: '1', name: 'Row' }]);
      fixture.componentRef.setInput('rowActions', [{ icon: 'edit', labelKey: 'common.edit', action: 'edit' }]);
      fixture.detectChanges();

      const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.data-table__action-btn');
      expect(button).not.toBeNull();
      expect(button?.getAttribute('aria-label')).toBe(expectedLabel);
      expect(button?.getAttribute('title')).toBe(expectedLabel);
      expect(button?.textContent?.trim()).toBe('edit');
    });
  });

  describe('pagination', () => {
    const columns: DataTableColumn[] = [{ key: 'name', labelKey: 'table.name' }];
    const makeRows = (count: number, offset = 0) =>
      Array.from({ length: count }, (_, i) => ({ id: String(offset + i + 1), name: `Row ${offset + i + 1}` }));

    function el(): HTMLElement {
      return fixture.nativeElement as HTMLElement;
    }
    function bodyRows(): HTMLElement[] {
      return Array.from(el().querySelectorAll<HTMLElement>('tbody tr'));
    }
    function pagers(): HTMLElement[] {
      return Array.from(el().querySelectorAll<HTMLElement>('.data-table__pagination'));
    }
    function prevBtn(): HTMLButtonElement {
      return el().querySelectorAll<HTMLButtonElement>('.data-table__pagination-btn')[0];
    }
    function nextBtn(): HTMLButtonElement {
      return el().querySelectorAll<HTMLButtonElement>('.data-table__pagination-btn')[1];
    }
    function text(selector: string): string {
      return (el().querySelector(selector)?.textContent ?? '').replace(/\s+/g, ' ').trim();
    }

    describe('client mode (default)', () => {
      beforeEach(() => {
        fixture.componentRef.setInput('columns', columns);
        fixture.componentRef.setInput('data', makeRows(25));
        fixture.componentRef.setInput('paginated', true);
        fixture.componentRef.setInput('pageSize', 20);
        fixture.detectChanges();
      });

      it('slices data locally and navigates with the internal currentPage', () => {
        const emitted: number[] = [];
        fixture.componentInstance.pageChange.subscribe(p => emitted.push(p));

        expect(bodyRows().length).toBe(20);
        expect(text('.data-table__pagination-page')).toContain('1 / 2');
        expect(prevBtn().disabled).toBeTrue();

        nextBtn().click();
        fixture.detectChanges();

        expect(fixture.componentInstance.currentPage()).toBe(2);
        expect(bodyRows().length).toBe(5);
        expect(bodyRows()[0].textContent).toContain('Row 21');
        expect(text('.data-table__pagination-info')).toContain('21–25');
        expect(nextBtn().disabled).toBeTrue();
        expect(emitted).toEqual([]);
      });
    });

    describe('server mode', () => {
      let emitted: number[];

      beforeEach(() => {
        emitted = [];
        fixture.componentInstance.pageChange.subscribe(p => emitted.push(p));
        fixture.componentRef.setInput('columns', columns);
        fixture.componentRef.setInput('data', makeRows(25));
        fixture.componentRef.setInput('serverSide', true);
        fixture.componentRef.setInput('pageSize', 20);
        fixture.componentRef.setInput('page', 1);
        fixture.componentRef.setInput('totalCount', 45);
        fixture.detectChanges();
      });

      it('renders every supplied item without slicing them again', () => {
        expect(bodyRows().length).toBe(25);
        expect(pagers().length).toBe(1);
        expect(text('.data-table__pagination-info')).toContain('1–25');
        expect(text('.data-table__pagination-info')).toContain('45');
        expect(text('.data-table__pagination-page')).toContain('1 / 3');
      });

      it('emits pageChange instead of changing the page internally', () => {
        expect(prevBtn().disabled).toBeTrue();

        nextBtn().click();
        fixture.detectChanges();

        expect(emitted).toEqual([2]);
        expect(text('.data-table__pagination-page')).toContain('1 / 3');
        expect(bodyRows()[0].textContent).toContain('Row 1');
      });

      it('reflects the controlled page and disables next on the last page', () => {
        fixture.componentRef.setInput('page', 3);
        fixture.componentRef.setInput('data', makeRows(5, 40));
        fixture.detectChanges();

        expect(bodyRows().length).toBe(5);
        expect(text('.data-table__pagination-info')).toContain('41–45');
        expect(text('.data-table__pagination-page')).toContain('3 / 3');
        expect(nextBtn().disabled).toBeTrue();
        expect(prevBtn().disabled).toBeFalse();

        prevBtn().click();
        expect(emitted).toEqual([2]);
      });

      it('exposes a localized accessible name on the pager', () => {
        const i18n = TestBed.inject(I18nService);
        const label = i18n.translate('admin.pagination.label');
        expect(label).not.toBe('admin.pagination.label');
        expect(pagers()[0].tagName.toLowerCase()).toBe('nav');
        expect(pagers()[0].getAttribute('aria-label')).toBe(label);
        expect(text('.data-table__pagination-page')).toContain(i18n.translate('admin.pagination.page'));
      });

      it('clears the selection when the controlled page changes and emits only visible rows', () => {
        const selections: string[][] = [];
        fixture.componentInstance.selectionChanged.subscribe(rows => selections.push(rows.map(r => String(r['id']))));
        fixture.componentRef.setInput('selectable', true);
        fixture.detectChanges();

        el().querySelector<HTMLInputElement>('tbody input[type="checkbox"]')!.click();
        fixture.detectChanges();
        expect(selections.at(-1)).toEqual(['1']);

        fixture.componentRef.setInput('page', 2);
        fixture.componentRef.setInput('data', makeRows(20, 20));
        fixture.detectChanges();

        expect(fixture.componentInstance.selectedIds().size).toBe(0);
        expect(selections.at(-1)).toEqual([]);
        expect(el().querySelectorAll('tbody input[type="checkbox"]:checked').length).toBe(0);
      });

      it('clears the selection when server data is replaced on the same page', () => {
        const selections: string[][] = [];
        fixture.componentInstance.selectionChanged.subscribe(rows => selections.push(rows.map(r => String(r['id']))));
        fixture.componentRef.setInput('selectable', true);
        fixture.detectChanges();

        el().querySelector<HTMLInputElement>('tbody input[type="checkbox"]')!.click();
        fixture.detectChanges();
        expect(selections.at(-1)).toEqual(['1']);

        // Same page, new server dataset (e.g. filter or scope change) that still contains row 1
        fixture.componentRef.setInput('data', makeRows(3));
        fixture.componentRef.setInput('totalCount', 3);
        fixture.detectChanges();

        expect(fixture.componentInstance.selectedIds().size).toBe(0);
        expect(selections.at(-1)).toEqual([]);
        expect(el().querySelectorAll('tbody input[type="checkbox"]:checked').length).toBe(0);
      });

      it('keeps the client-mode selection when data is replaced', () => {
        fixture.componentRef.setInput('serverSide', false);
        fixture.componentRef.setInput('selectable', true);
        fixture.detectChanges();
        el().querySelector<HTMLInputElement>('tbody input[type="checkbox"]')!.click();
        fixture.detectChanges();

        fixture.componentRef.setInput('data', makeRows(3));
        fixture.detectChanges();

        expect(fixture.componentInstance.selectedIds().has('1')).toBeTrue();
      });

      it('recovers from an out-of-range page by requesting the last valid page', () => {
        fixture.componentRef.setInput('pageSize', 10);
        fixture.componentRef.setInput('page', 5);
        fixture.componentRef.setInput('totalCount', 20);
        fixture.componentRef.setInput('data', []);
        fixture.detectChanges();

        expect(el().querySelector('app-empty-state')).not.toBeNull();
        expect(pagers().length).toBe(1);
        expect(text('.data-table__pagination-info')).toContain('0–0');
        expect(nextBtn().disabled).toBeTrue();

        prevBtn().click();
        expect(emitted).toEqual([2]);
      });

      it('shows the empty state and no pager when the total is 0', () => {
        fixture.componentRef.setInput('data', []);
        fixture.componentRef.setInput('totalCount', 0);
        fixture.detectChanges();

        expect(el().querySelector('app-empty-state')).not.toBeNull();
        expect(pagers().length).toBe(0);
        expect(bodyRows().length).toBe(0);
      });
    });
  });

  describe('empty state message', () => {
    it('renders the supplied emptyMessageKey instead of the default message', () => {
      const i18n = TestBed.inject(I18nService);
      fixture.componentRef.setInput('data', []);
      fixture.componentRef.setInput('emptyMessageKey', 'common.noResults');
      fixture.detectChanges();

      const message = (fixture.nativeElement as HTMLElement)
        .querySelector('.empty-state__message')?.textContent?.trim();

      expect(message).toBe(i18n.translate('common.noResults'));
      expect(message).not.toBe(i18n.translate('table.noData'));
    });
  });

  describe('sportIcon render type', () => {
    const sportColumns: DataTableColumn[] = [
      { key: 'name', labelKey: 'table.name' },
      { key: 'icon', labelKey: 'table.icon', renderType: 'sportIcon', iconSourceKey: 'iconSource' }
    ];

    function renderRows(data: Record<string, unknown>[]): HTMLElement[] {
      fixture.componentRef.setInput('columns', sportColumns);
      fixture.componentRef.setInput('data', data);
      fixture.detectChanges();
      return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('tbody tr'));
    }

    it('renders the svg drawing for an svg-source sport instead of its key', () => {
      const [row] = renderRows([{ id: '1', name: 'Padel', icon: 'padel', iconSource: 'svg' }]);

      const img = row.querySelector<HTMLImageElement>('img.sport-icon--svg');
      expect(img?.getAttribute('src')).toBe('uploads/sports-icons/padel.svg');
      expect(row.querySelector('.sport-icon--unicode')).toBeNull();
    });

    it('renders the emoji text for a unicode-source sport', () => {
      const [row] = renderRows([{ id: '1', name: 'Futbol', icon: '⚽', iconSource: 'unicode' }]);

      expect(row.querySelector('.sport-icon--unicode')?.textContent?.trim()).toBe('⚽');
      expect(row.querySelector('img')).toBeNull();
    });

    it('renders a dash when the sport has no icon', () => {
      const [row] = renderRows([{ id: '1', name: 'Empty', icon: '', iconSource: 'unicode' }]);

      expect(row.querySelector('.sport-icon')).toBeNull();
      expect(row.querySelector('.data-table__icon-empty')?.textContent?.trim()).toBe('—');
    });
  });
});
