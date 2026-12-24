import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { CdkDragDrop, CdkDrag, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { MatIcon } from '@angular/material/icon';
import { TranslatePipe } from '../../pipes/translate.pipe';
import { I18nService } from '../../../core/i18n/i18n.service';
import { ZhSelectComponent, ZhSelectOption } from '../zh-select/zh-select.component';

export interface FilterField {
  key: string;
  labelKey: string;
  type: 'text' | 'select';
  options?: { value: string; labelKey: string }[];
}

export interface SortOption {
  key: string;
  labelKey: string;
}

export interface SortRule {
  field: string;
  dir: 'asc' | 'desc';
}

@Component({
  selector: 'app-filter-panel',
  standalone: true,
  imports: [FormsModule, TranslatePipe, MatIcon, CdkDropList, CdkDrag, CdkDragHandle, ZhSelectComponent],
  templateUrl: './filter-panel.component.html',
  styleUrl: './filter-panel.component.scss'
})
export class FilterPanelComponent {
  private readonly i18n = inject(I18nService);

  readonly fields = input.required<FilterField[]>();
  readonly sortFields = input<SortOption[]>([]);
  readonly defaultSortRules = input<SortRule[]>([]);
  /**
   * Sort rules the host applied by other means (a click on a column header): the builder shows them without emitting
   * `sortRulesChanged` back. Null leaves the builder in charge of its own rules.
   */
  readonly activeSortRules = input<SortRule[] | null>(null);
  readonly collapsible = input(false);
  readonly defaultCollapsed = input(false);
  readonly filtersApplied = output<Record<string, string>>();
  readonly filtersCleared = output<void>();
  readonly sortRulesChanged = output<SortRule[]>();

  readonly collapsed = signal(false);
  readonly sortsOpen = signal(false);
  values: Record<string, string> = {};

  private readonly sortRulesState = signal<SortRule[]>([]);

  get sortRules(): SortRule[] {
    return this.sortRulesState();
  }

  set sortRules(rules: SortRule[]) {
    this.sortRulesState.set(rules);
  }

  /** zh-select options of every select field, translated (they follow a locale change). */
  readonly selectOptions = computed<Partial<Record<string, ZhSelectOption[]>>>(() => {
    const options: Partial<Record<string, ZhSelectOption[]>> = {};
    for (const field of this.fields()) {
      if (field.type === 'select') {
        options[field.key] = (field.options ?? []).map(option => ({
          value: option.value,
          label: this.i18n.translate(option.labelKey)
        }));
      }
    }
    return options;
  });

  /** Field options of each rule, in rule order: its own field plus the fields no other rule uses. */
  readonly ruleFieldOptions = computed<(ZhSelectOption[] | undefined)[]>(() =>
    this.sortRulesState().map(rule =>
      this.availableFieldsForRule(rule.field).map(field => ({ value: field.key, label: this.i18n.translate(field.labelKey) }))
    )
  );

  readonly directionOptions = computed<ZhSelectOption[]>(() => [
    { value: 'asc', label: this.i18n.translate('filter.sortAsc') },
    { value: 'desc', label: this.i18n.translate('filter.sortDesc') }
  ]);

  constructor() {
    effect(() => {
      const active = this.activeSortRules();
      if (active) {
        untracked(() => this.sortRulesState.set(active.map(rule => ({ ...rule }))));
      }
    });
  }

  get hasActiveFilters(): boolean {
    return Object.values(this.values).some(v => v != null && v !== '');
  }

  ngOnInit(): void {
    if (this.defaultCollapsed()) {
      this.collapsed.set(true);
    }
    const defaults = this.defaultSortRules();
    if (defaults.length > 0 && !this.activeSortRules()) {
      this.sortRules = defaults.map(r => ({ ...r }));
    }
  }

  toggleCollapsed(): void {
    this.collapsed.update(v => !v);
  }

  toggleSorts(): void {
    this.sortsOpen.update(v => !v);
  }

  apply(): void {
    this.filtersApplied.emit({ ...this.values });
  }

  /** Enter in a text field applies every filter, as the apply button does. */
  applyFromKeyboard(event: Event): void {
    event.preventDefault();
    this.apply();
  }

  /** Empties one text field and applies the filters again, so the list stops being narrowed by it. */
  clearField(key: string): void {
    this.values = { ...this.values, [key]: '' };
    this.apply();
  }

  clear(): void {
    this.values = {};
    this.sortRules = [];
    this.sortsOpen.set(false);
    this.filtersCleared.emit();
    this.sortRulesChanged.emit([]);
  }

  // ── Sort rule management ──

  availableFieldsForRule(currentField: string): SortOption[] {
    const usedFields = new Set(this.sortRules.map(r => r.field));
    return this.sortFields().filter(f => f.key === currentField || !usedFields.has(f.key));
  }

  addSortRule(): void {
    const available = this.sortFields().filter(
      f => !this.sortRules.some(r => r.field === f.key)
    );
    if (available.length === 0) return;
    this.sortRules = [...this.sortRules, { field: available[0].key, dir: 'asc' }];
    this.emitSortRules();
  }

  removeSortRule(index: number): void {
    this.sortRules = this.sortRules.filter((_, i) => i !== index);
    this.emitSortRules();
  }

  updateSortField(index: number, field: string): void {
    if (!field || this.sortRules[index]?.field === field) return;
    this.sortRules = this.sortRules.map((r, i) => i === index ? { ...r, field } : r);
    this.emitSortRules();
  }

  updateSortDir(index: number, dir: 'asc' | 'desc'): void {
    if (this.sortRules[index]?.dir === dir) return;
    this.sortRules = this.sortRules.map((r, i) => i === index ? { ...r, dir } : r);
    this.emitSortRules();
  }

  canAddSortRule(): boolean {
    return this.sortRules.length < this.sortFields().length;
  }

  dropSortRule(event: CdkDragDrop<SortRule[]>): void {
    const rules = [...this.sortRules];
    moveItemInArray(rules, event.previousIndex, event.currentIndex);
    this.sortRules = rules;
    this.emitSortRules();
  }

  private emitSortRules(): void {
    this.sortRulesChanged.emit([...this.sortRules]);
  }
}
