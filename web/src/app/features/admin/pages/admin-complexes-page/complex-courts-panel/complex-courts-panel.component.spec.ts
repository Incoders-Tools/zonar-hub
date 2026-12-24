import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ComplexCourtsPanelComponent } from './complex-courts-panel.component';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { Court, Sport } from '../../../../../core/models';
import { chooseZhSelectOption, zhSelectOptions, zhSelectTrigger } from '../../../../../shared/components/zh-select/zh-select.testing';

describe('ComplexCourtsPanelComponent', () => {
  let component: ComplexCourtsPanelComponent;
  let fixture: ComponentFixture<ComplexCourtsPanelComponent>;

  const mockCourts: Court[] = [
    { id: 'ct1', complexId: 'cx1', name: 'Cancha 1', sportIds: ['sp1'], surfaceType: 'sintético', isIndoor: false, isActive: true },
    { id: 'ct2', complexId: 'cx1', name: 'Cancha 2', sportIds: ['sp1', 'sp2'], surfaceType: 'cemento', isIndoor: true, isActive: true }
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ComplexCourtsPanelComponent, NoopAnimationsModule]
    }).compileComponents();

    fixture = TestBed.createComponent(ComplexCourtsPanelComponent);
    component = fixture.componentInstance;

    TestBed.runInInjectionContext(() => {
      fixture.componentRef.setInput('complexId', 'cx1');
      fixture.componentRef.setInput('courts', mockCourts);
    });
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('should display courts as table rows', () => {
    fixture.detectChanges();
    expect(component.tableData.length).toBe(2);
    expect(component.tableData[0].name).toBe('Cancha 1');
  });

  it('should open create form', () => {
    component.openCreate();
    expect(component.showForm()).toBe(true);
    expect(component.editingCourt()).toBeNull();
  });

  it('should close form', () => {
    component.openCreate();
    component.closeForm();
    expect(component.showForm()).toBe(false);
  });

  it('should emit courtDeleted on delete', () => {
    spyOn(component.courtDeleted, 'emit');
    component.deletingId.set('ct1');
    component.executeDelete();
    expect(component.courtDeleted.emit).toHaveBeenCalledWith('ct1');
  });

  it('shows only availability and rejects mutations in availability-only mode', () => {
    fixture.componentRef.setInput('availabilityOnly', true);
    fixture.detectChanges();
    const saved = spyOn(component.courtSaved, 'emit');
    const deleted = spyOn(component.courtDeleted, 'emit');
    expect(fixture.nativeElement.querySelector('.courts-panel__actions app-async-button')).toBeNull();
    expect(component.rowActions.map(action => action.action)).toEqual(['availability']);
    component.openCreate();
    component.openEdit(component.tableData[0]);
    component.onRowAction({ action: 'delete', row: component.tableData[0] });
    component.deletingId.set('ct1');
    component.executeDelete();
    expect(component.showForm()).toBeFalse();
    expect(component.showDeleteDialog()).toBeFalse();
    expect(saved).not.toHaveBeenCalled();
    expect(deleted).not.toHaveBeenCalled();
  });

  it('still requests availability for persisted courts in availability-only mode', () => {
    fixture.componentRef.setInput('availabilityOnly', true);
    fixture.detectChanges();
    const requested = spyOn(component.availabilityRequested, 'emit');
    component.onRowAction({ action: 'availability', row: component.tableData[0] });
    expect(requested).toHaveBeenCalledOnceWith('ct1');
  });

  it('labels a court without surface or roof data as not defined instead of a raw key', () => {
    fixture.componentRef.setInput('courts', [
      { id: 'ct3', complexId: 'cx1', name: 'Cancha 3', sportIds: [], surfaceType: null as unknown as string, isIndoor: null as unknown as boolean, isActive: true }
    ]);
    fixture.detectChanges();

    const text: string = fixture.nativeElement.textContent;
    expect(text).toContain('Sin definir');
    expect(text).not.toContain('admin.complexes.courts.surfaceType');
    expect(text).not.toContain('Al aire libre');
  });

  it('labels known surfaces and roof states and shows a free-text surface as stored', () => {
    fixture.componentRef.setInput('courts', [
      { id: 'ct4', complexId: 'cx1', name: 'Cancha 4', sportIds: [], surfaceType: 'synthetic', isIndoor: true, isActive: true },
      { id: 'ct5', complexId: 'cx1', name: 'Cancha 5', sportIds: [], surfaceType: 'hard', isIndoor: false, isActive: true }
    ]);
    fixture.detectChanges();

    const text: string = fixture.nativeElement.textContent;
    expect(text).toContain('Sintético');
    expect(text).toContain('Techado');
    expect(text).toContain('hard');
    expect(text).toContain('Al aire libre');
    expect(text).not.toContain('admin.complexes.courts.surfaceType');
  });

  it('should emit availabilityRequested', () => {
    spyOn(component.availabilityRequested, 'emit');
    component.onRowAction({ action: 'availability', row: { id: 'ct1', name: 'Cancha 1', surfaceType: 'sintético', surfaceTypeLabel: 'admin.complexes.courts.surfaceType.synthetic', isIndoor: false, isActive: true, indoorLabel: '', statusLabel: '', statusVariant: 'active' } });
    expect(component.availabilityRequested.emit).toHaveBeenCalledWith('ct1');
  });
});

describe('ComplexCourtsPanelComponent court form controls', () => {
  let component: ComplexCourtsPanelComponent;
  let fixture: ComponentFixture<ComplexCourtsPanelComponent>;

  const sports: Sport[] = [
    { id: 'sp1', name: 'Pádel', key: 'padel', icon: 'padel', iconSource: 'svg', modalityIds: [], sortOrder: 1, isActive: true, createdAt: '2024-01-01', updatedAt: '2024-01-01' },
    { id: 'sp2', name: 'Tenis', key: 'tenis', icon: '🎾', iconSource: 'unicode', modalityIds: [], sortOrder: 2, isActive: true, createdAt: '2024-01-01', updatedAt: '2024-01-01' }
  ];
  const court: Court = { id: 'ct1', complexId: 'cx1', name: 'Cancha 1', sportIds: ['sp2'], surfaceType: 'cement', isIndoor: true, isActive: true };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ComplexCourtsPanelComponent, NoopAnimationsModule]
    }).compileComponents();

    fixture = TestBed.createComponent(ComplexCourtsPanelComponent);
    component = fixture.componentInstance;
    fixture.componentRef.setInput('complexId', 'cx1');
    fixture.componentRef.setInput('courts', [court]);
    fixture.componentRef.setInput('sports', sports);
    fixture.detectChanges();
  });

  function host(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function sportInputs(): HTMLInputElement[] {
    return Array.from(host().querySelectorAll<HTMLInputElement>('zh-option-cards .zh-option-card__input'));
  }

  function openEdit(): void {
    component.openEdit(component.tableData[0]);
    fixture.detectChanges();
  }

  it('offers the sports as selectable chips with their icons', () => {
    component.openCreate();
    fixture.detectChanges();

    const group = host().querySelector('zh-option-cards .zh-option-cards') as HTMLElement;
    expect(group.classList).toContain('zh-option-cards--chip');
    expect(group.getAttribute('aria-labelledby')).toBe('court-sports-label');
    expect(sportInputs().map(input => input.type)).toEqual(['checkbox', 'checkbox']);
    expect(group.querySelector('img.sport-icon--svg')?.getAttribute('src')).toBe('uploads/sports-icons/padel.svg');
    expect(group.textContent).toContain('Tenis');
  });

  it('shows the stored sports, surface and roof of the edited court', () => {
    openEdit();

    expect(sportInputs().map(input => input.checked)).toEqual([false, true]);
    expect(zhSelectTrigger(host(), '#court-surface-type').value).toBe('cement');
    expect((host().querySelector('#court-is-indoor') as HTMLInputElement).checked).toBe(true);
  });

  it('emits the selected sports in selection order, the surface and the roof flag', () => {
    const saved = spyOn(component.courtSaved, 'emit');
    component.openCreate();
    fixture.detectChanges();
    component.courtForm.get('name')!.setValue('Central');

    sportInputs()[1].click();
    sportInputs()[0].click();
    chooseZhSelectOption(fixture, zhSelectTrigger(host(), '#court-surface-type'), 'clay');
    (host().querySelector('#court-is-indoor') as HTMLInputElement).click();
    fixture.detectChanges();
    component.saveCourt();

    expect(saved).toHaveBeenCalledWith(jasmine.objectContaining({
      complexId: 'cx1',
      name: 'Central',
      sportIds: ['sp2', 'sp1'],
      surfaceType: 'clay',
      isIndoor: true,
      isActive: true
    }));
  });

  it('keeps a stored surface the form does not offer selected instead of showing another one', () => {
    fixture.componentRef.setInput('courts', [{ ...court, surfaceType: 'hard' }]);
    fixture.detectChanges();
    openEdit();

    const surface = zhSelectTrigger(host(), '#court-surface-type');
    expect(surface.value).toBe('hard');
    expect(zhSelectOptions(fixture, surface).map(option => option.value)).toEqual(['synthetic', 'cement', 'grass', 'clay', 'hard']);
  });

  it('disables the sports, the surface and the roof switch while mutations are blocked', () => {
    openEdit();
    fixture.componentRef.setInput('mutationsBlocked', true);
    fixture.detectChanges();

    expect(sportInputs().every(input => input.disabled)).toBe(true);
    expect(zhSelectTrigger(host(), '#court-surface-type').disabled).toBe(true);
    expect((host().querySelector('#court-is-indoor') as HTMLInputElement).disabled).toBe(true);
    expect((host().querySelector('#court-name') as HTMLInputElement).disabled).toBe(true);

    fixture.componentRef.setInput('mutationsBlocked', false);
    fixture.detectChanges();
    expect(sportInputs().every(input => !input.disabled)).toBe(true);
    expect((host().querySelector('#court-is-indoor') as HTMLInputElement).disabled).toBe(false);
  });
});
