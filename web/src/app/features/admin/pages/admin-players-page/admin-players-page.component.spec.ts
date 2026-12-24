import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { AdminPlayersPageComponent, PlayerRow } from './admin-players-page.component';
import { PlayerFacadeService, PlayerStatusFilter } from './player-facade.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { ActiveOrganizationService } from '../../../../core/services/active-organization.service';
import { Player } from '../../../../core/models';

const player = (overrides: Partial<Player> = {}): Player => ({
  id: 'p1', firstName: 'Ana', lastName: 'Gil', email: 'ana@club.test', documentId: '301', genderId: 'g-f',
  genderLabel: 'Femenino', categoryId: 'c-4', categoryName: 'Cuarta', club: 'Norte', birthDate: '1990-05-20',
  isActive: true, createdAt: '', ...overrides
});

const row = (overrides: Partial<PlayerRow> = {}): PlayerRow => ({
  id: 'p1', name: 'Ana Gil', firstName: 'Ana', lastName: 'Gil', email: 'ana@club.test', documentId: '301', categoryName: 'Cuarta', genderLabel: 'Femenino',
  club: 'Norte', birthDate: '1990-05-20', isActive: true, reviewStatus: 'active', pendingSince: '',
  statusLabel: 'admin.players.status.active', statusVariant: 'active',
  ...overrides
});

describe('AdminPlayersPageComponent', () => {
  let component: AdminPlayersPageComponent;
  let fixture: ComponentFixture<AdminPlayersPageComponent>;
  let facadeSpy: jasmine.SpyObj<PlayerFacadeService>;
  const players = signal<Player[]>([]);
  const loading = signal(false);
  const error = signal<string | null>(null);
  const organizationChanged = signal(0);
  const statusFilter = signal<PlayerStatusFilter>('all');
  const pendingCount = signal<number | null>(null);

  beforeEach(async () => {
    players.set([player(), player({ id: 'p2', firstName: 'Bea', isActive: false })]);
    loading.set(false);
    error.set(null);
    statusFilter.set('all');
    pendingCount.set(null);
    facadeSpy = jasmine.createSpyObj('PlayerFacadeService', [
      'load', 'goToPage', 'applyFilters', 'clearFilters', 'save', 'setActive', 'selectStatus', 'review'
    ], {
      players,
      page: signal(1),
      pageSize: 25,
      totalCount: signal(2),
      loading,
      error,
      saving: signal(false),
      updatingStatus: signal(false),
      reviewing: signal(false),
      statusFilter,
      pendingCount,
      filters: signal({}),
      categories: signal([]),
      genders: signal([])
    });
    facadeSpy.setActive.and.resolveTo(true);
    facadeSpy.review.and.resolveTo(true);

    await TestBed.configureTestingModule({
      imports: [AdminPlayersPageComponent],
      providers: [
        I18nService,
        provideNoopAnimations(),
        provideHttpClient(),
        { provide: ActiveOrganizationService, useValue: { organizationChanged, activeOrganizationId: signal('org-1') } }
      ]
    })
    .overrideComponent(AdminPlayersPageComponent, {
      set: { providers: [{ provide: PlayerFacadeService, useValue: facadeSpy }] }
    })
    .compileComponents();

    fixture = TestBed.createComponent(AdminPlayersPageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('loads the first server page once on init and again when the organization changes', () => {
    expect(facadeSpy.goToPage).toHaveBeenCalledOnceWith(1);
    component.openCreate();
    organizationChanged.update(v => v + 1);
    fixture.detectChanges();
    expect(facadeSpy.goToPage).toHaveBeenCalledTimes(2);
    expect(component.showFormPanel()).toBeFalse();
  });

  it('renders one row per player of the page with its status', () => {
    expect(component.tableData().map(r => [r.name, r.statusVariant])).toEqual([['Ana Gil', 'active'], ['Bea Gil', 'inactive']]);
    expect(component.tableData()[0].club).toBe('Norte');
  });

  it('shows the translated load error above the list', () => {
    error.set('common.forbidden');
    fixture.detectChanges();
    const alert = (fixture.nativeElement as HTMLElement).querySelector('.players-page__load-error');
    expect(alert).not.toBeNull();
    expect(alert!.textContent).not.toContain('common.forbidden');
  });

  it('forwards search and status to the server and clears the selection', () => {
    component.onSelectionChanged([row()]);
    component.onFiltersApplied({ search: '  gil ', isActive: 'true' });
    expect(facadeSpy.applyFilters).toHaveBeenCalledWith({ search: 'gil', isActive: 'true' });
    expect(component.selectedPlayers()).toEqual([]);

    component.onFiltersCleared();
    expect(facadeSpy.clearFilters).toHaveBeenCalled();
  });

  it('requests the selected page from the server', () => {
    component.onPageChange(2);
    expect(facadeSpy.goToPage).toHaveBeenCalledWith(2);
  });

  it('offers deactivate for active rows and reactivate for inactive rows, never delete', () => {
    expect(component.playerRowActionsFilter(row()).map(a => a.action)).toEqual(['edit', 'deactivate']);
    expect(component.playerRowActionsFilter(row({ isActive: false })).map(a => a.action)).toEqual(['edit', 'reactivate']);
    expect(component.playerRowActions.some(a => a.action === 'delete')).toBeFalse();
  });

  it('deactivates only after confirmation', async () => {
    component.onRowActionClicked({ action: 'deactivate', row: row() });
    expect(component.showDeactivateDialog()).toBeTrue();
    expect(facadeSpy.setActive).not.toHaveBeenCalled();

    await component.executeDeactivate();
    expect(facadeSpy.setActive).toHaveBeenCalledOnceWith(['p1'], false);
    expect(component.showDeactivateDialog()).toBeFalse();
  });

  it('does not deactivate when the confirmation is cancelled', () => {
    component.confirmDeactivate(row());
    component.cancelDeactivate();
    expect(component.showDeactivateDialog()).toBeFalse();
    expect(component.deactivatingId()).toBeNull();
    expect(facadeSpy.setActive).not.toHaveBeenCalled();
  });

  it('keeps the dialog open when the deactivation fails', async () => {
    facadeSpy.setActive.and.resolveTo(false);
    component.confirmDeactivate(row());
    await component.executeDeactivate();
    expect(component.showDeactivateDialog()).toBeTrue();
  });

  it('reactivates an inactive player without confirmation', () => {
    component.onRowActionClicked({ action: 'reactivate', row: row({ id: 'p2', isActive: false }) });
    expect(facadeSpy.setActive).toHaveBeenCalledOnceWith(['p2'], true);
  });

  it('bulk-deactivates only the active players of the selection after confirmation', async () => {
    component.openBulkDeactivate();
    expect(component.showBulkDeactivateDialog()).toBeFalse();

    component.onSelectionChanged([row(), row({ id: 'p2', isActive: false })]);
    component.openBulkDeactivate();
    expect(component.showBulkDeactivateDialog()).toBeTrue();

    await component.executeBulkDeactivate();
    expect(facadeSpy.setActive).toHaveBeenCalledOnceWith(['p1'], false);
    expect(component.selectedPlayers()).toEqual([]);
  });

  it('opens the edit panel with the stored player', () => {
    component.onRowActionClicked({ action: 'edit', row: row() });
    expect(component.showFormPanel()).toBeTrue();
    expect(component.editingPlayer()?.id).toBe('p1');
    component.closeFormPanel();
    expect(component.editingPlayer()).toBeNull();
  });

  describe('client-side sorting of the visible page (S11)', () => {
    const el = () => fixture.nativeElement as HTMLElement;
    const names = () => component.tableData().map(r => r.name);
    const renderedNames = () =>
      Array.from(el().querySelectorAll('tbody tr')).map(tr => tr.querySelectorAll('td')[1]?.textContent?.trim());
    const header = (labelKey: string) => {
      const label = TestBed.inject(I18nService).translate(labelKey);
      return Array.from(el().querySelectorAll<HTMLElement>('thead th'))
        .find(th => th.querySelector('.data-table__sort-btn > span')?.textContent?.trim() === label)!;
    };
    const serverCalls = () =>
      facadeSpy.load.calls.count() + facadeSpy.goToPage.calls.count() + facadeSpy.applyFilters.calls.count();

    beforeEach(() => {
      players.set([
        player({ id: 'p1', firstName: 'Carla', lastName: 'Díaz', club: 'Sur' }),
        player({ id: 'p2', firstName: 'ana', lastName: 'Zapata', club: '' }),
        player({ id: 'p3', firstName: 'Bruno', lastName: 'Gil', club: 'Norte' })
      ]);
      fixture.detectChanges();
    });

    it('keeps the server order until a sort is chosen', () => {
      expect(names()).toEqual(['Carla Díaz', 'ana Zapata', 'Bruno Gil']);
      expect(header('admin.players.column.name').getAttribute('aria-sort')).toBe('none');
    });

    it('sorts the page by full name ascending, then descending, from the column header without asking the server', () => {
      const before = serverCalls();
      const button = () => header('admin.players.column.name').querySelector<HTMLButtonElement>('.data-table__sort-btn')!;

      button().click();
      fixture.detectChanges();
      expect(renderedNames()).toEqual(['ana Zapata', 'Bruno Gil', 'Carla Díaz']);
      expect(header('admin.players.column.name').getAttribute('aria-sort')).toBe('ascending');
      expect(header('admin.players.column.name').querySelector('.data-table__sort-icon')?.getAttribute('data-direction')).toBe('asc');

      button().click();
      fixture.detectChanges();
      expect(renderedNames()).toEqual(['Carla Díaz', 'Bruno Gil', 'ana Zapata']);
      expect(header('admin.players.column.name').getAttribute('aria-sort')).toBe('descending');

      expect(serverCalls()).toBe(before);
    });

    it('offers the sort builder in the filter panel and applies its rules in priority order', () => {
      const panel = el().querySelector('app-filter-panel')!;
      panel.querySelector<HTMLButtonElement>('.filter-panel__toggle')!.click();
      fixture.detectChanges();
      panel.querySelector<HTMLButtonElement>('.sort-builder__toggle')!.click();
      fixture.detectChanges();

      component.onSortRulesChanged([{ field: 'club', dir: 'asc' }, { field: 'lastName', dir: 'desc' }]);
      fixture.detectChanges();

      // Empty clubs go last; the builder is the same one other screens use
      expect(names()).toEqual(['Bruno Gil', 'Carla Díaz', 'ana Zapata']);
      expect(component.sortFields.map(f => f.key)).toContain('lastName');
      expect(panel.querySelectorAll('.sort-builder__rule').length).toBe(2);
    });

    it('shows a header sort in the sort builder, and a note that resets the server order', () => {
      header('admin.players.column.name').querySelector<HTMLButtonElement>('.data-table__sort-btn')!.click();
      fixture.detectChanges();
      expect(component.sortRules()).toEqual([{ field: 'name', dir: 'asc' }]);

      const note = el().querySelector('[data-hint="sort"]')!;
      expect(note.textContent).toContain(TestBed.inject(I18nService).translate('admin.players.sort.pageHint'));
      note.querySelector<HTMLButtonElement>('button')!.click();
      fixture.detectChanges();

      expect(component.sortRules()).toEqual([]);
      expect(names()).toEqual(['Carla Díaz', 'ana Zapata', 'Bruno Gil']);
      expect(el().querySelector('[data-hint="sort"]')).toBeNull();
    });

    it('keeps the chosen order when the next server page arrives', () => {
      component.onSorted({ key: 'name', direction: 'desc' });
      players.set([player({ id: 'p4', firstName: 'Ana', lastName: 'B' }), player({ id: 'p5', firstName: 'Zoe', lastName: 'A' })]);
      fixture.detectChanges();
      expect(names()).toEqual(['Zoe A', 'Ana B']);
    });

    it('searches when Enter is pressed in the filter search field', () => {
      el().querySelector<HTMLButtonElement>('.filter-panel__toggle')!.click();
      fixture.detectChanges();
      const input = el().querySelector<HTMLInputElement>('#filter-search')!;
      input.value = 'gil';
      input.dispatchEvent(new Event('input'));
      input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      expect(facadeSpy.applyFilters).toHaveBeenCalledWith({ search: 'gil', isActive: undefined });
    });
  });

  describe('pending players (registration-experience S2)', () => {
    const host = () => fixture.nativeElement as HTMLElement;
    const i18n = () => TestBed.inject(I18nService);
    const pendingPlayer = player({ id: 'p3', firstName: 'Caro', status: 'pending_approval', pendingSince: '2026-12-20T09:00:00Z' });

    it('marks pending players with their own pill and the date they arrived', () => {
      players.set([player(), pendingPlayer, player({ id: 'p4', status: 'rejected' })]);
      const rows = component.tableData();
      expect(rows.map(r => [r.reviewStatus, r.statusLabel, r.statusVariant])).toEqual([
        ['active', 'admin.players.status.active', 'active'],
        ['pending_approval', 'admin.players.review.pending', 'warning'],
        ['rejected', 'admin.players.review.rejected', 'danger']
      ]);
      expect(rows.map(r => r.pendingSince)).toEqual(['', '2026-12-20T09:00:00Z', '']);
      expect(component.columns.some(c => c.key === 'pendingSince' && c.renderType === 'date')).toBeTrue();
    });

    it('offers edit, approve and reject for a pending player and only edit for a rejected one', () => {
      expect(component.playerRowActionsFilter(row({ reviewStatus: 'pending_approval' })).map(a => a.action))
        .toEqual(['edit', 'approve', 'reject']);
      expect(component.playerRowActionsFilter(row({ reviewStatus: 'rejected' })).map(a => a.action)).toEqual(['edit']);
      expect(component.playerRowActionsFilter(row()).map(a => a.action)).toEqual(['edit', 'deactivate']);
    });

    it('renders the four status segments with the pending total and selects one', () => {
      pendingCount.set(4);
      fixture.detectChanges();
      const segments = Array.from(host().querySelectorAll<HTMLButtonElement>('.players-page__segment'));
      expect(segments.map(s => s.dataset['status'])).toEqual(['active', 'pending_approval', 'rejected', 'all']);
      expect(segments.map(s => s.querySelector('span')!.textContent!.trim())).toEqual([
        i18n().translate('admin.players.statusFilter.active'), i18n().translate('admin.players.statusFilter.pending_approval'),
        i18n().translate('admin.players.statusFilter.rejected'), i18n().translate('admin.players.statusFilter.all')
      ]);
      expect(segments[3].getAttribute('aria-pressed')).toBe('true');
      expect(segments[1].querySelector('[data-field="pending-count"]')!.textContent!.trim()).toBe('4');

      component.onSelectionChanged([row()]);
      segments[1].click();
      expect(facadeSpy.selectStatus).toHaveBeenCalledOnceWith('pending_approval');
      expect(component.selectedPlayers()).toEqual([]);
    });

    it('explains the review only on the pending segment', () => {
      expect(host().querySelector('[data-hint="pending"]')).toBeNull();
      statusFilter.set('pending_approval');
      fixture.detectChanges();
      expect(host().querySelector('[data-hint="pending"]')!.textContent).toContain(i18n().translate('admin.players.review.hint'));
    });

    it('approves only after confirmation and closes the dialog', async () => {
      component.onRowActionClicked({ action: 'approve', row: row({ id: 'p3', reviewStatus: 'pending_approval' }) });
      fixture.detectChanges();
      const dialog = host().querySelector('app-confirm-dialog[data-dialog="review"]')!;
      expect(dialog.textContent).toContain(i18n().translate('admin.players.confirm.approveMessage'));
      expect(facadeSpy.review).not.toHaveBeenCalled();

      await component.executeReview();
      expect(facadeSpy.review).toHaveBeenCalledOnceWith('p3', 'approve');
      expect(component.reviewRequest()).toBeNull();
    });

    it('warns that rejecting cancels the pending registrations and keeps the dialog when it fails', async () => {
      facadeSpy.review.and.resolveTo(false);
      component.onRowActionClicked({ action: 'reject', row: row({ id: 'p3', reviewStatus: 'pending_approval' }) });
      fixture.detectChanges();
      const dialog = host().querySelector('app-confirm-dialog[data-dialog="review"]')!;
      expect(dialog.textContent).toContain(i18n().translate('admin.players.confirm.rejectWarning'));

      await component.executeReview();
      expect(facadeSpy.review).toHaveBeenCalledOnceWith('p3', 'reject');
      expect(component.reviewRequest()).not.toBeNull();
    });

    it('does not review when the confirmation is cancelled', () => {
      component.onRowActionClicked({ action: 'reject', row: row({ reviewStatus: 'pending_approval' }) });
      component.cancelReview();
      expect(component.reviewRequest()).toBeNull();
      expect(facadeSpy.review).not.toHaveBeenCalled();
    });

    it('edits a pending player with the existing form before approving it', () => {
      players.set([pendingPlayer]);
      component.onRowActionClicked({ action: 'edit', row: row({ id: 'p3', reviewStatus: 'pending_approval' }) });
      expect(component.showFormPanel()).toBeTrue();
      expect(component.editingPlayer()?.id).toBe('p3');
    });

    it('leaves pending players out of the bulk deactivation', async () => {
      component.onSelectionChanged([row({ id: 'p3', reviewStatus: 'pending_approval' })]);
      expect(component.hasActiveSelection()).toBeFalse();

      component.onSelectionChanged([row(), row({ id: 'p3', reviewStatus: 'pending_approval' })]);
      component.openBulkDeactivate();
      await component.executeBulkDeactivate();
      expect(facadeSpy.setActive).toHaveBeenCalledOnceWith(['p1'], false);
    });
  });

  describe('importer tab', () => {
    const importerButton = (action: string) =>
      fixture.nativeElement.querySelector(`app-file-importer [data-action="${action}"] button, app-file-importer button[data-action="${action}"]`) as HTMLButtonElement;

    const selectFile = (file: File) => {
      const dataTransfer = new DataTransfer();
      dataTransfer.items.add(file);
      const input = fixture.nativeElement.querySelector('app-file-importer input[type="file"]') as HTMLInputElement;
      input.files = dataTransfer.files;
      input.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };

    beforeEach(() => {
      component.activeTab.set('importer');
      fixture.detectChanges();
    });

    it('renders the shared importer with the player texts', () => {
      expect(fixture.nativeElement.querySelector('app-file-importer .file-importer__title')?.textContent?.trim())
        .toBe(TestBed.inject(I18nService).translate('players.importer.title'));
    });

    it('downloads the player template from step 1', () => {
      const download = spyOn(component, 'downloadPlayerTemplate');
      importerButton('download-template').click();
      expect(download).toHaveBeenCalled();
    });

    it('keeps the selected file and processes it from step 3', () => {
      const process = spyOn(component, 'processImporterFile').and.resolveTo();
      expect(importerButton('process').disabled).toBeTrue();

      selectFile(new File(['a'], 'jugadores.csv', { type: 'text/csv' }));

      expect(component.importerFile()?.name).toBe('jugadores.csv');
      importerButton('process').click();
      expect(process).toHaveBeenCalled();
    });

    it('forgets the file when it is cleared in the importer', () => {
      selectFile(new File(['a'], 'jugadores.csv', { type: 'text/csv' }));
      importerButton('clear-file').click();
      fixture.detectChanges();

      expect(component.importerFile()).toBeNull();
      expect(importerButton('process').disabled).toBeTrue();
    });
  });
});
