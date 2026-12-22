import { Component, ElementRef, Injector, afterNextRender, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { AsyncButtonComponent } from '../async-button/async-button.component';

let nextId = 0;

/**
 * Three-step file importer: download the template, fill it in, upload and process it.
 * Pages own the template content, the processing call, the preview and the result;
 * this component owns the layout, the file selection (picker or drag-and-drop) and its validation.
 */
@Component({
  selector: 'app-file-importer',
  standalone: true,
  imports: [MatIcon, TranslatePipe, AsyncButtonComponent],
  templateUrl: './file-importer.component.html',
  styleUrl: './file-importer.component.scss'
})
export class FileImporterComponent {
  private readonly injector = inject(Injector);

  /**
   * Translation key prefix. The component reads `<prefix>.title`, `.description`, `.step1`, `.step1Desc`,
   * `.downloadBtn`, `.step2`, `.step2Desc`, `.step3`, `.step3Desc`, `.selectFile` and `.processFile`.
   */
  readonly keyPrefix = input.required<string>();
  /** Material Symbols icon of the header. */
  readonly icon = input('upload_file');
  /** Accepted extensions or MIME types, as in the native `accept` attribute. */
  readonly accept = input('.xlsx,.xls,.csv');
  /** Currently selected file; the page keeps it so it can reset the importer. */
  readonly file = input<File | null>(null);
  /** Shows the spinner on the process button while the page parses the file. */
  readonly processing = input(false);
  /** Blocks every step while a business prerequisite is missing. */
  readonly disabled = input(false);
  /** Translation key that explains why the importer is disabled. */
  readonly disabledHintKey = input('');

  readonly templateRequested = output<void>();
  readonly fileChange = output<File | null>();
  readonly processRequested = output<void>();

  protected readonly titleId = `file-importer-title-${nextId++}`;
  protected readonly dragOver = signal(false);
  protected readonly rejected = signal(false);

  private readonly fileInput = viewChild.required<ElementRef<HTMLInputElement>>('fileInput');
  private readonly dropzone = viewChild<ElementRef<HTMLButtonElement>>('dropzone');

  protected readonly acceptedTokens = computed(() =>
    this.accept().split(',').map(token => token.trim().toLowerCase()).filter(token => token.length > 0));

  protected readonly formatsLabel = computed(() => this.acceptedTokens().join(', '));

  protected readonly fileSize = computed(() => {
    const size = this.file()?.size ?? 0;
    if (size < 1024) return `${size} B`;
    if (size < 1024 * 1024) return `${(size / 1024).toFixed(1)} KB`;
    return `${(size / (1024 * 1024)).toFixed(1)} MB`;
  });

  protected key(suffix: string): string {
    return `${this.keyPrefix()}.${suffix}`;
  }

  protected openPicker(): void {
    if (this.disabled()) return;
    const input = this.fileInput().nativeElement;
    input.value = '';
    input.click();
  }

  protected onInputChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) {
      this.select(file);
    }
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    if (!this.disabled()) {
      this.dragOver.set(true);
    }
  }

  protected onDragLeave(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file && !this.disabled()) {
      this.select(file);
    }
  }

  protected clear(): void {
    this.rejected.set(false);
    this.fileChange.emit(null);
    // The drop zone replaces the removed file card; keep keyboard focus inside the importer.
    afterNextRender({ read: () => this.dropzone()?.nativeElement.focus() }, { injector: this.injector });
  }

  private select(file: File): void {
    if (!this.isAccepted(file)) {
      this.rejected.set(true);
      return;
    }
    this.rejected.set(false);
    this.fileChange.emit(file);
  }

  /** The native picker filters by `accept`, but dropped files bypass it. */
  private isAccepted(file: File): boolean {
    const name = file.name.toLowerCase();
    const type = file.type.toLowerCase();
    return this.acceptedTokens().some(token => {
      if (token.startsWith('.')) return name.endsWith(token);
      if (token.endsWith('/*')) return type.startsWith(token.slice(0, -1));
      return type === token;
    });
  }
}
