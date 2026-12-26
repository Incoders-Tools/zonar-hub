import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Component } from '@angular/core';
import { By } from '@angular/platform-browser';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { ZhCollectionRowAction, ZhCollectionViewComponent } from './zh-collection-view.component';
import { DataTableComponent } from '../data-table/data-table.component';
import { DataTableColumn, DataTableSort } from '../data-table/data-table.component';
import { cardActionIcons } from './zh-collection-view.testing';

interface TestRow extends Record<string, unknown> {
  id: string;
  name: string;
}

@Component({
  standalone: true,
  imports: [ZhCollectionViewComponent],
  template: `
    <zh-collection-view
      viewKey="test-key"
      [items]="items"
      [columns]="columns"
      [paginated]="paginated"
      [rowActions]="rowActions"
      [rowActionsFilter]="filter"
      [pageSize]="pageSize"
      [serverSide]="serverSide"
      [page]="page"
      [totalCount]="totalCount"
      [selectable]="selectable"
      [cardInlineActions]="cardInlineActions"
      [sortState]="sortState"
      (sorted)="sorts.push($event)"
      (selectionChanged)="selections.push($event)"
      (pageChange)="pageChanges.push($event)"
      (rowAction)="emitted.push($event)">
    </zh-collection-view>
  `
})
class TestHostComponent {
  items: TestRow[] = [{ id: '1', name: 'Row 1' }];
  columns: DataTableColumn[] = [{ key: 'name', labelKey: 'Name' }];
  rowActions: ZhCollectionRowAction[] = [];
  filter: ((row: TestRow) => ZhCollectionRowAction[]) | null = null;
  emitted: { action: string; row: TestRow }[] = [];
  /** true → default mode is table (needed for tests that query DataTableComponent) */
  paginated = true;
  pageSize = 10;
  serverSide = false;
  page = 1;
  totalCount: number | null = null;
  pageChanges: number[] = [];
  selectable = false;
  selections: TestRow[][] = [];
  cardInlineActions = 2;
  sortState: DataTableSort | null | undefined = undefined;
  sorts: DataTableSort[] = [];
}

const STORAGE_KEY = 'zh.collection-view.mode.test-key';

const EDIT: ZhCollectionRowAction = { icon: 'edit', labelKey: 'common.edit', action: 'edit' };
const DELETE: ZhCollectionRowAction = { icon: 'delete', labelKey: 'common.delete', action: 'delete', variant: 'danger' };
const VIEW: ZhCollectionRowAction = { icon: 'visibility', labelKey: 'common.view', action: 'view' };
const SHARE: ZhCollectionRowAction = { icon: 'share', labelKey: 'common.details', action: 'share' };
const LINK: ZhCollectionRowAction = { icon: 'link', labelKey: 'common.actions', action: 'link', variant: 'warn' };

describe('ZhCollectionViewComponent', () => {
  let fixture: ComponentFixture<TestHostComponent>;
  let host: TestHostComponent;

  function showCards(): void {
    const cardsToggle = fixture.debugElement.queryAll(By.css('.zh-collection-view__toggle-btn'))[1];
    cardsToggle.nativeElement.click();
    fixture.detectChanges();
  }

  function cardActionsOf(cardIndex: number): string[] {
    const card = fixture.debugElement.queryAll(By.css('.zh-collection-view__card'))[cardIndex];
    return card
      .queryAll(By.css('.zh-collection-view__card-action mat-icon'))
      .map(icon => (icon.nativeElement as HTMLElement).textContent?.trim() ?? '');
  }

  afterEach(() => localStorage.removeItem(STORAGE_KEY));

  beforeEach(async () => {
    localStorage.removeItem(STORAGE_KEY);

    await TestBed.configureTestingModule({
      imports: [TestHostComponent, NoopAnimationsModule]
    }).compileComponents();

    fixture = TestBed.createComponent(TestHostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(host).toBeTruthy();
  });

  it('should render collection view', () => {
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('zh-collection-view')).toBeTruthy();
  });

  it('forwards rowActionsFilter to inner data-table in table mode', () => {
    const filterFn = (row: TestRow) => row.id === '1'
      ? [{ icon: 'edit', labelKey: 'Edit', action: 'edit' }]
      : [];

    host.filter = filterFn;
    fixture.detectChanges();

    const tableDebug = fixture.debugElement.query(By.directive(DataTableComponent));
    expect(tableDebug).toBeTruthy();
    const tableInstance = tableDebug.componentInstance as DataTableComponent<TestRow>;
    expect(tableInstance.rowActionsFilter()).toBe(filterFn);
  });

  it('forwards sortState to the table and re-emits its header sort', () => {
    host.columns = [{ key: 'name', labelKey: 'Name', sortable: true }];
    host.sortState = { key: 'name', direction: 'desc' };
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('thead th')?.getAttribute('aria-sort')).toBe('descending');

    el.querySelector<HTMLButtonElement>('.data-table__sort-btn')!.click();
    expect(host.sorts).toEqual([{ key: 'name', direction: 'asc' }]);
  });

  it('forwards null rowActionsFilter to inner data-table', () => {
    host.filter = null;
    fixture.detectChanges();

    const tableDebug = fixture.debugElement.query(By.directive(DataTableComponent));
    expect(tableDebug).toBeTruthy();
    const tableInstance = tableDebug.componentInstance as DataTableComponent<TestRow>;
    expect(tableInstance.rowActionsFilter()).toBeNull();
  });

  describe('card mode actions', () => {
    beforeEach(() => {
      host.items = [{ id: '1', name: 'Row 1' }, { id: '2', name: 'Row 2' }];
      host.rowActions = [EDIT, DELETE];
      fixture.detectChanges();
      showCards();
    });

    it('renders every rowAction on each card when no rowActionsFilter is provided', () => {
      expect(cardActionsOf(0)).toEqual(['edit', 'delete']);
      expect(cardActionsOf(1)).toEqual(['edit', 'delete']);
    });

    it('renders only the actions returned by rowActionsFilter for each card', () => {
      host.filter = row => row.id === '1' ? [EDIT] : [DELETE];
      fixture.detectChanges();

      expect(cardActionsOf(0)).toEqual(['edit']);
      expect(cardActionsOf(1)).toEqual(['delete']);
    });

    it('omits the card actions container when rowActionsFilter returns no actions for a row', () => {
      host.filter = row => row.id === '1' ? [EDIT] : [];
      fixture.detectChanges();

      const cards = fixture.debugElement.queryAll(By.css('.zh-collection-view__card'));
      expect(cards[0].query(By.css('.zh-collection-view__card-actions'))).toBeTruthy();
      expect(cards[1].query(By.css('.zh-collection-view__card-actions'))).toBeNull();
    });

    it('emits rowAction with the filtered action and its row', () => {
      host.filter = row => row.id === '2' ? [DELETE] : [];
      fixture.detectChanges();

      const card = fixture.debugElement.queryAll(By.css('.zh-collection-view__card'))[1];
      card.query(By.css('.zh-collection-view__card-action')).nativeElement.click();

      expect(host.emitted).toEqual([{ action: 'delete', row: host.items[1] }]);
    });
  });

  describe('card action layout', () => {
    function firstCard(): HTMLElement {
      return fixture.nativeElement.querySelector('.zh-collection-view__card') as HTMLElement;
    }

    function labelledIcons(): string[] {
      return Array.from(firstCard().querySelectorAll('.zh-collection-view__card-actions > .zh-collection-view__card-action mat-icon'))
        .map(icon => icon.textContent?.trim() ?? '');
    }

    function moreButton(): HTMLButtonElement | null {
      return firstCard().querySelector<HTMLButtonElement>('.zh-collection-view__card-more');
    }

    beforeEach(() => {
      host.rowActions = [EDIT, VIEW, SHARE, DELETE, LINK];
      fixture.detectChanges();
      showCards();
    });

    it('shows the first two non-destructive actions as labelled buttons', () => {
      expect(labelledIcons()).toEqual(['edit', 'visibility']);
      const labels = Array.from(firstCard().querySelectorAll('.zh-collection-view__card-actions > .zh-collection-view__card-action .zh-collection-view__card-action-label'))
        .map(label => label.textContent?.trim());
      expect(labels.length).toBe(2);
      expect(labels.every(label => !!label)).toBeTrue();
    });

    it('moves the remaining non-destructive actions into an accessible more menu, keeping their order', () => {
      const more = moreButton()!;
      expect(more).not.toBeNull();
      expect(more.getAttribute('aria-label')).toBeTruthy();
      expect(more.getAttribute('aria-haspopup')).toBe('menu');
      expect(cardActionIcons(firstCard(), fixture)).toEqual(['edit', 'visibility', 'share', 'link', 'delete']);
    });

    it('keeps destructive actions apart, icon-only, with an accessible name, after the more menu', () => {
      const danger = firstCard().querySelector('.zh-collection-view__card-danger')!;
      const buttons = Array.from(danger.querySelectorAll<HTMLButtonElement>('button'));
      expect(buttons.length).toBe(1);
      expect(buttons[0].classList).toContain('zh-collection-view__card-action--danger');
      expect(buttons[0].getAttribute('aria-label')).toBeTruthy();
      expect(buttons[0].querySelector('.zh-collection-view__card-action-label')).toBeNull();
      expect(moreButton()!.compareDocumentPosition(danger) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    });

    it('emits rowAction from a more-menu item and from the destructive button', () => {
      moreButton()!.click();
      fixture.detectChanges();
      const panel = document.getElementById(moreButton()!.getAttribute('aria-controls')!)!;
      const items = Array.from(panel.querySelectorAll<HTMLButtonElement>('.zh-collection-view__card-menu-item'));
      expect(items[1].classList).toContain('zh-collection-view__card-menu-item--warn');
      items[0].click();
      fixture.detectChanges();

      (firstCard().querySelector('.zh-collection-view__card-danger button') as HTMLButtonElement).click();

      expect(host.emitted).toEqual([
        { action: 'share', row: host.items[0] },
        { action: 'delete', row: host.items[0] }
      ]);
    });

    it('omits the more menu when every non-destructive action fits inline', () => {
      host.rowActions = [EDIT, VIEW, DELETE];
      fixture.detectChanges();

      expect(labelledIcons()).toEqual(['edit', 'visibility']);
      expect(moreButton()).toBeNull();
    });

    it('honours cardInlineActions', () => {
      host.cardInlineActions = 1;
      fixture.detectChanges();
      expect(labelledIcons()).toEqual(['edit']);
      expect(cardActionIcons(firstCard(), fixture)).toEqual(['edit', 'visibility', 'share', 'link', 'delete']);

      host.cardInlineActions = 0;
      fixture.detectChanges();
      expect(labelledIcons()).toEqual([]);
      expect(moreButton()).not.toBeNull();
    });

    it('renders only the destructive group when a row has nothing else', () => {
      host.rowActions = [DELETE];
      fixture.detectChanges();

      expect(labelledIcons()).toEqual([]);
      expect(moreButton()).toBeNull();
      expect(firstCard().querySelectorAll('.zh-collection-view__card-danger button').length).toBe(1);
    });
  });

  describe('default mode by screen width (round 4 S3)', () => {
    function createWithPhone(isPhone: boolean): ComponentFixture<TestHostComponent> {
      spyOn(window, 'matchMedia').and.callFake((query: string) => ({
        matches: isPhone && query === '(max-width: 599px)',
        media: query
      }) as MediaQueryList);
      const phoneFixture = TestBed.createComponent(TestHostComponent);
      phoneFixture.detectChanges();
      return phoneFixture;
    }

    function modeOf(target: ComponentFixture<TestHostComponent>): string {
      const view = target.debugElement.query(By.directive(ZhCollectionViewComponent));
      return (view.componentInstance as ZhCollectionViewComponent<TestRow>).currentMode();
    }

    it('opens a paginated list as cards on a phone when nothing is remembered', () => {
      const phoneFixture = createWithPhone(true);

      expect(modeOf(phoneFixture)).toBe('cards');
      expect(phoneFixture.debugElement.query(By.directive(DataTableComponent))).toBeNull();
      expect(phoneFixture.nativeElement.querySelectorAll('.zh-collection-view__card').length).toBe(1);
    });

    it('keeps the remembered table on a phone', () => {
      localStorage.setItem(STORAGE_KEY, 'table');
      const phoneFixture = createWithPhone(true);

      expect(modeOf(phoneFixture)).toBe('table');
    });

    it('still opens a paginated list as a table on a wider screen', () => {
      const wideFixture = createWithPhone(false);

      expect(modeOf(wideFixture)).toBe('table');
      expect(wideFixture.debugElement.query(By.directive(DataTableComponent))).toBeTruthy();
    });
  });

  describe('pagination', () => {
    const makeRows = (count: number): TestRow[] =>
      Array.from({ length: count }, (_, i) => ({ id: String(i + 1), name: `Row ${i + 1}` }));

    function el(): HTMLElement {
      return fixture.nativeElement as HTMLElement;
    }
    function pagers(): HTMLElement[] {
      return Array.from(el().querySelectorAll<HTMLElement>('.data-table__pagination'));
    }
    function nextBtn(): HTMLButtonElement {
      return el().querySelectorAll<HTMLButtonElement>('.data-table__pagination-btn')[1];
    }

    it('keeps the client card mode unpaginated by default', () => {
      host.items = makeRows(25);
      host.pageSize = 20;
      fixture.detectChanges();
      showCards();

      expect(el().querySelectorAll('.zh-collection-view__card').length).toBe(25);
      expect(pagers().length).toBe(0);
    });

    describe('server mode', () => {
      beforeEach(() => {
        host.items = makeRows(25);
        host.pageSize = 20;
        host.serverSide = true;
        host.page = 1;
        host.totalCount = 45;
        fixture.detectChanges();
      });

      it('renders a single pager in table mode with every supplied row', () => {
        expect(el().querySelectorAll('tbody tr').length).toBe(25);
        expect(pagers().length).toBe(1);
        expect(el().querySelector('.data-table__pagination-page')?.textContent).toContain('1 / 3');

        nextBtn().click();
        expect(host.pageChanges).toEqual([2]);
      });

      it('renders every supplied card plus the shared pager in card mode', () => {
        showCards();

        expect(el().querySelectorAll('.zh-collection-view__card').length).toBe(25);
        expect(pagers().length).toBe(1);
        expect(el().querySelector('.data-table__pagination-page')?.textContent).toContain('1 / 3');

        nextBtn().click();
        expect(host.pageChanges).toEqual([2]);
      });

      it('reflects the controlled page in card mode', () => {
        showCards();
        host.page = 3;
        host.items = makeRows(5);
        fixture.detectChanges();

        expect(el().querySelectorAll('.zh-collection-view__card').length).toBe(5);
        expect(el().querySelector('.data-table__pagination-page')?.textContent).toContain('3 / 3');
        expect(nextBtn().disabled).toBeTrue();
      });

      it('recovers from an out-of-range page in card mode', () => {
        showCards();
        host.pageSize = 10;
        host.page = 5;
        host.totalCount = 20;
        host.items = [];
        fixture.detectChanges();

        expect(el().querySelector('app-empty-state')).not.toBeNull();
        expect(pagers().length).toBe(1);
        expect(el().querySelector('.data-table__pagination-info')?.textContent).toContain('0–0');
        expect(nextBtn().disabled).toBeTrue();

        el().querySelectorAll<HTMLButtonElement>('.data-table__pagination-btn')[0].click();
        expect(host.pageChanges).toEqual([2]);
      });

      it('shows the empty state without a pager when the total is 0', () => {
        showCards();
        host.items = [];
        host.totalCount = 0;
        fixture.detectChanges();

        expect(el().querySelector('app-empty-state')).not.toBeNull();
        expect(pagers().length).toBe(0);
      });
    });
  });

  describe('selection across mode switches', () => {
    function el(): HTMLElement {
      return fixture.nativeElement as HTMLElement;
    }

    function rowCheckboxes(): HTMLInputElement[] {
      return Array.from(el().querySelectorAll<HTMLInputElement>('app-data-table tbody input[type="checkbox"]'));
    }

    function showTable(): void {
      fixture.debugElement.queryAll(By.css('.zh-collection-view__toggle-btn'))[0].nativeElement.click();
      fixture.detectChanges();
    }

    beforeEach(() => {
      host.selectable = true;
      host.items = [{ id: '1', name: 'Row 1' }, { id: '2', name: 'Row 2' }];
      fixture.detectChanges();
    });

    it('emits an empty selection exactly once when switching from table to cards with selected rows', () => {
      rowCheckboxes()[0].click();
      fixture.detectChanges();
      expect(host.selections).toEqual([[{ id: '1', name: 'Row 1' }]]);

      showCards();

      expect(host.selections.length).toBe(2);
      expect(host.selections[1]).toEqual([]);
    });

    it('does not re-emit when switching back to table, which starts with no checked rows', () => {
      rowCheckboxes()[0].click();
      fixture.detectChanges();
      showCards();
      showTable();

      expect(host.selections).toEqual([[{ id: '1', name: 'Row 1' }], []]);
      expect(rowCheckboxes().filter(box => box.checked).length).toBe(0);
    });

    it('does not emit when the mode changes without a selection', () => {
      showCards();
      showTable();

      expect(host.selections).toEqual([]);
    });

    it('does not emit when the active mode is selected again', () => {
      rowCheckboxes()[0].click();
      fixture.detectChanges();
      showTable();

      expect(host.selections).toEqual([[{ id: '1', name: 'Row 1' }]]);
    });

    it('does not emit again after the table already cleared its selection', () => {
      rowCheckboxes()[0].click();
      fixture.detectChanges();
      rowCheckboxes()[0].click();
      fixture.detectChanges();
      showCards();

      expect(host.selections).toEqual([[{ id: '1', name: 'Row 1' }], []]);
    });
  });
});
