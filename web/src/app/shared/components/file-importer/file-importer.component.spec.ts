import { ComponentFixture, TestBed } from '@angular/core/testing';
import { I18nService } from '../../../core/i18n/i18n.service';
import { FileImporterComponent } from './file-importer.component';

const csv = (name = 'jugadores.csv') => new File(['a,b\n1,2'], name, { type: 'text/csv' });

const dropEvent = (file: File): DragEvent => {
  const dataTransfer = new DataTransfer();
  dataTransfer.items.add(file);
  return new DragEvent('drop', { dataTransfer, bubbles: true, cancelable: true });
};

describe('FileImporterComponent', () => {
  let fixture: ComponentFixture<FileImporterComponent>;
  let component: FileImporterComponent;
  let element: HTMLElement;
  let emittedFiles: (File | null)[];
  let templateRequests: number;
  let processRequests: number;

  const button = (action: string) =>
    element.querySelector<HTMLButtonElement>(`[data-action="${action}"] button, button[data-action="${action}"]`);
  const fileInput = () => element.querySelector<HTMLInputElement>('input[type="file"]')!;

  const selectThroughInput = (file: File) => {
    const dataTransfer = new DataTransfer();
    dataTransfer.items.add(file);
    fileInput().files = dataTransfer.files;
    fileInput().dispatchEvent(new Event('change'));
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [FileImporterComponent],
      providers: [I18nService]
    }).compileComponents();

    fixture = TestBed.createComponent(FileImporterComponent);
    component = fixture.componentInstance;
    element = fixture.nativeElement;
    fixture.componentRef.setInput('keyPrefix', 'players.importer');
    emittedFiles = [];
    templateRequests = 0;
    processRequests = 0;
    component.fileChange.subscribe(file => {
      emittedFiles.push(file);
      fixture.componentRef.setInput('file', file);
    });
    component.templateRequested.subscribe(() => templateRequests++);
    component.processRequested.subscribe(() => processRequests++);
    fixture.detectChanges();
  });

  it('renders the three steps with the translated texts of the key prefix', () => {
    const i18n = TestBed.inject(I18nService);
    const titles = Array.from(element.querySelectorAll('.file-importer__step-title')).map(t => t.textContent?.trim());

    expect(element.querySelector('.file-importer__title')?.textContent?.trim()).toBe(i18n.translate('players.importer.title'));
    expect(titles).toEqual([
      i18n.translate('players.importer.step1'),
      i18n.translate('players.importer.step2'),
      i18n.translate('players.importer.step3')
    ]);
    expect(element.textContent).not.toContain('players.importer.');
    expect(element.textContent).not.toContain('fileImporter.');
  });

  it('accepts spreadsheets and CSV files by default', () => {
    expect(fileInput().accept).toBe('.xlsx,.xls,.csv');
    expect(element.querySelector('.file-importer__formats')?.textContent).toContain('.xlsx, .xls, .csv');
  });

  it('requests the template when the download button is pressed', () => {
    button('download-template')!.click();
    expect(templateRequests).toBe(1);
  });

  it('keeps processing disabled until a file is selected', () => {
    expect(button('process')!.disabled).toBeTrue();
    button('process')!.click();
    expect(processRequests).toBe(0);
  });

  it('opens the native file picker from the drop zone', () => {
    const click = spyOn(fileInput(), 'click');
    button('select-file')!.click();
    expect(click).toHaveBeenCalled();
  });

  it('emits the selected file, shows its name and enables processing', () => {
    selectThroughInput(csv());
    fixture.detectChanges();

    expect(emittedFiles.map(f => f?.name)).toEqual(['jugadores.csv']);
    expect(element.querySelector('.file-importer__file-name')?.textContent?.trim()).toBe('jugadores.csv');
    expect(button('process')!.disabled).toBeFalse();
    button('process')!.click();
    expect(processRequests).toBe(1);
  });

  it('accepts a dropped file of an accepted type', () => {
    element.querySelector('.file-importer__drop-area')!.dispatchEvent(dropEvent(csv('dropped.xlsx')));
    fixture.detectChanges();

    expect(emittedFiles.map(f => f?.name)).toEqual(['dropped.xlsx']);
    expect(element.querySelector('.file-importer__error')).toBeNull();
  });

  it('rejects a dropped file of another type without emitting it', () => {
    element.querySelector('.file-importer__drop-area')!.dispatchEvent(dropEvent(csv('foto.png')));
    fixture.detectChanges();

    expect(emittedFiles).toEqual([]);
    expect(element.querySelector('.file-importer__error')?.textContent?.trim())
      .toBe(TestBed.inject(I18nService).translate('fileImporter.invalidType'));
    expect(button('process')!.disabled).toBeTrue();
  });

  it('clears the selected file and disables processing again', () => {
    selectThroughInput(csv());
    fixture.detectChanges();

    button('clear-file')!.click();
    fixture.detectChanges();

    expect(emittedFiles.map(f => f?.name ?? null)).toEqual(['jugadores.csv', null]);
    expect(element.querySelector('.file-importer__file-name')).toBeNull();
    expect(button('process')!.disabled).toBeTrue();
  });

  it('replaces the selected file through the native file picker', () => {
    selectThroughInput(csv());
    fixture.detectChanges();
    const click = spyOn(fileInput(), 'click');

    button('replace-file')!.click();

    expect(click).toHaveBeenCalled();
  });

  it('shows the processing state on the process button', () => {
    selectThroughInput(csv());
    fixture.componentRef.setInput('processing', true);
    fixture.detectChanges();

    expect(button('process')!.disabled).toBeTrue();
    expect(element.querySelector('[data-action="process"] .async-btn__spinner')).not.toBeNull();
  });

  it('blocks every action and explains why while a prerequisite is missing', () => {
    fixture.componentRef.setInput('disabled', true);
    fixture.componentRef.setInput('disabledHintKey', 'registrations.importer.selectTournamentFirst');
    fixture.detectChanges();

    expect(button('download-template')!.disabled).toBeTrue();
    expect(button('select-file')!.disabled).toBeTrue();
    expect(button('process')!.disabled).toBeTrue();
    expect(fileInput().disabled).toBeTrue();
    expect(element.querySelector('.file-importer__notice span')?.textContent?.trim())
      .toBe(TestBed.inject(I18nService).translate('registrations.importer.selectTournamentFirst'));

    element.querySelector('.file-importer__drop-area')!.dispatchEvent(dropEvent(csv()));
    expect(emittedFiles).toEqual([]);
  });
});
