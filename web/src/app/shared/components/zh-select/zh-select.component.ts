import {
  Component,
  ElementRef,
  HostListener,
  Injector,
  afterNextRender,
  computed,
  forwardRef,
  inject,
  input,
  signal,
  viewChild
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import {
  CdkConnectedOverlay,
  CdkOverlayOrigin,
  ConnectedOverlayPositionChange,
  ConnectedPosition,
  Overlay
} from '@angular/cdk/overlay';
import { FieldHintComponent } from '../field-hint/field-hint.component';
import { TranslatePipe } from '../../pipes/translate.pipe';

export interface ZhSelectOption {
  value: string;
  label: string;
  description?: string;
  disabled?: boolean;
  /** Heading of the group the option is listed under; options of one group are listed together. */
  group?: string;
  /** Short text at the end of the option row (a code, a count); it is also searched. */
  meta?: string;
  /** Shorter label the closed control shows for this option; the list always shows `label`. */
  selectedLabel?: string;
}

/** One row of the listbox: an option, or the placeholder row that clears the value. */
interface ZhSelectEntry {
  value: string;
  label: string;
  description?: string;
  meta?: string;
  disabled: boolean;
  placeholder: boolean;
  id: string;
}

interface ZhSelectGroup {
  label: string;
  id: string;
  entries: ZhSelectEntry[];
}

let nextZhSelectId = 0;

/** Lower case without accents, so "peru" finds "Perú". */
function normalize(text: string): string {
  return text.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
}

const TYPEAHEAD_RESET_MS = 600;
/** Fallback when the close animation never reports its end (reduced motion, hidden tab). */
const CLOSE_FALLBACK_MS = 220;

/**
 * Reusable select control: a button that opens a listbox in a CDK overlay (keyboard navigation, type-ahead, search
 * when there are many options, groups, check mark on the selected option), with the shared label, hint and error.
 * Implements ControlValueAccessor so it binds with `formControlName`, `[formControl]` or `[(ngModel)]`; the value is
 * the option `value` string, '' when nothing is selected.
 */
@Component({
  selector: 'zh-select',
  standalone: true,
  imports: [CdkConnectedOverlay, CdkOverlayOrigin, FieldHintComponent, TranslatePipe],
  templateUrl: './zh-select.component.html',
  styleUrl: './zh-select.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => ZhSelectComponent),
      multi: true
    }
  ]
})
export class ZhSelectComponent implements ControlValueAccessor {
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly label = input<string>('');
  readonly required = input<boolean>(false);
  readonly options = input<ZhSelectOption[]>([]);
  readonly placeholder = input<string>('');
  readonly hint = input<string>('');
  readonly errorMessage = input<string>('');
  readonly error = input<boolean>(false);
  readonly disabledInput = input<boolean>(false, { alias: 'disabled' });
  readonly inputId = input<string>('');
  /** Accessible name when there is no visible label (e.g. the country code of the phone field). */
  readonly ariaLabel = input<string>('');
  /** The search box shows when there are more options than this. */
  readonly searchThreshold = input<number>(8);
  /** Translated search placeholder; defaults to `controls.select.searchPlaceholder`. */
  readonly searchPlaceholder = input<string>('');
  /** Translated text of an empty list; defaults to `controls.select.empty`. */
  readonly emptyText = input<string>('');
  /** Extra class(es) on the overlay pane, to restyle the popover in a given context (it lives outside the host). */
  readonly panelClass = input<string>('');

  protected readonly value = signal<string>('');
  protected readonly touched = signal<boolean>(false);
  protected readonly disabledByFormControl = signal<boolean>(false);
  /** The listbox is open: `aria-expanded`, keyboard and search follow it. */
  protected readonly open = signal(false);
  /** The overlay is attached: stays true during the close animation. */
  protected readonly panelAttached = signal(false);
  protected readonly closing = signal(false);
  protected readonly query = signal('');
  protected readonly activeIndex = signal(-1);
  protected readonly panelWidth = signal(0);
  protected readonly placement = signal<'below' | 'above'>('below');

  private readonly uid = nextZhSelectId++;
  protected readonly listboxId = `zh-select-listbox-${this.uid}`;
  protected readonly labelId = `zh-select-label-${this.uid}`;
  protected readonly errorId = `zh-select-error-${this.uid}`;
  protected readonly descriptionId = `zh-select-description-${this.uid}`;

  protected readonly isDisabled = computed(() =>
    this.disabledInput() || this.disabledByFormControl()
  );

  protected readonly hasError = computed(() =>
    !!this.error() || (!!this.errorMessage() && this.touched() && !this.value())
  );

  protected readonly autoId = computed(() => this.inputId() || `zh-select-${this.uid}`);

  protected readonly selectedOption = computed(() =>
    this.options().find(o => o.value === this.value())
  );

  protected readonly selectedDescription = computed(() =>
    this.selectedOption()?.description ?? ''
  );

  /** Text of the closed control: the selected option, else the placeholder (muted). */
  protected readonly triggerLabel = computed(() => {
    const selected = this.selectedOption();
    return selected ? (selected.selectedLabel ?? selected.label) : '';
  });

  protected readonly searchable = computed(() => this.options().length > this.searchThreshold());

  protected readonly describedBy = computed(() => {
    const ids = [
      this.selectedDescription() ? this.descriptionId : '',
      this.hasError() && this.errorMessage() ? this.errorId : ''
    ].filter(Boolean);
    return ids.length ? ids.join(' ') : null;
  });

  /** Groups in order of first appearance; options without a group form one unnamed group. */
  protected readonly groups = computed<ZhSelectGroup[]>(() => {
    const query = normalize(this.query().trim());
    const groups: ZhSelectGroup[] = [];
    const byLabel = new Map<string, ZhSelectGroup>();
    if (this.placeholder() && !query) {
      groups.push({
        label: '',
        id: `${this.listboxId}-g-placeholder`,
        entries: [{ value: '', label: this.placeholder(), disabled: false, placeholder: true, id: '' }]
      });
    }
    this.options().forEach(option => {
      const haystack = normalize([option.label, option.description, option.meta, option.group].filter(Boolean).join(' '));
      if (query && !haystack.includes(query)) return;
      const key = option.group ?? '';
      let group = byLabel.get(key);
      if (!group) {
        group = { label: key, id: `${this.listboxId}-g${byLabel.size}`, entries: [] };
        byLabel.set(key, group);
        groups.push(group);
      }
      group.entries.push({
        value: option.value,
        label: option.label,
        description: option.description,
        meta: option.meta,
        disabled: !!option.disabled,
        placeholder: false,
        id: ''
      });
    });
    // Ids follow the visual order, which is also the keyboard order
    let index = 0;
    groups.forEach(group => group.entries.forEach(entry => (entry.id = `${this.listboxId}-o${index++}`)));
    return groups;
  });

  protected readonly entries = computed(() => this.groups().flatMap(group => group.entries));
  protected readonly hasOptions = computed(() => this.entries().some(entry => !entry.placeholder));

  protected readonly activeDescendant = computed(() =>
    this.open() ? (this.entries()[this.activeIndex()]?.id ?? null) : null
  );

  protected readonly paneClasses = computed(() => ['zh-select-pane', ...this.panelClass().split(' ').filter(Boolean)]);

  protected readonly positions: ConnectedPosition[] = [
    { originX: 'start', originY: 'bottom', overlayX: 'start', overlayY: 'top', offsetY: 6 },
    { originX: 'start', originY: 'top', overlayX: 'start', overlayY: 'bottom', offsetY: -6 },
    { originX: 'end', originY: 'bottom', overlayX: 'end', overlayY: 'top', offsetY: 6 },
    { originX: 'end', originY: 'top', overlayX: 'end', overlayY: 'bottom', offsetY: -6 }
  ];
  protected readonly scrollStrategy = inject(Overlay).scrollStrategies.reposition();

  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');
  private readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('searchInput');

  private typeahead = '';
  private typeaheadTimer: ReturnType<typeof setTimeout> | undefined;
  private closeTimer: ReturnType<typeof setTimeout> | undefined;

  private onChange: (v: string) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  writeValue(value: string | null | undefined): void {
    this.value.set(value ?? '');
  }

  registerOnChange(fn: (v: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabledByFormControl.set(isDisabled);
    if (isDisabled) this.close(false);
  }

  protected toggle(): void {
    if (this.open()) {
      this.close(true);
    } else {
      this.openPanel();
    }
  }

  protected openPanel(highlight: 'selected' | 'first' | 'last' = 'selected'): void {
    if (this.isDisabled() || this.open()) return;
    clearTimeout(this.closeTimer);
    this.panelWidth.set(this.trigger().nativeElement.getBoundingClientRect().width);
    this.query.set('');
    this.closing.set(false);
    this.open.set(true);
    this.panelAttached.set(true);
    const selected = this.entries().findIndex(entry => entry.value === this.value() && !entry.disabled);
    if (highlight === 'last') {
      this.activeIndex.set(this.stepFrom(this.entries().length, -1));
    } else if (highlight === 'first' || selected < 0) {
      this.activeIndex.set(this.stepFrom(-1, 1));
    } else {
      this.activeIndex.set(selected);
    }
    afterNextRender(() => {
      this.searchInput()?.nativeElement.focus();
      this.scrollActiveIntoView();
    }, { injector: this.injector });
  }

  /** Closes the listbox; `restoreFocus` returns focus to the control (keyboard and selection). */
  protected close(restoreFocus: boolean): void {
    if (!this.open()) return;
    this.open.set(false);
    this.query.set('');
    this.markTouched();
    if (restoreFocus) this.trigger().nativeElement.focus();
    const reducedMotion = typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (reducedMotion) {
      this.finishClose();
      return;
    }
    this.closing.set(true);
    this.closeTimer = setTimeout(() => this.finishClose(), CLOSE_FALLBACK_MS);
  }

  protected finishClose(): void {
    if (this.open()) return;
    clearTimeout(this.closeTimer);
    this.closing.set(false);
    this.panelAttached.set(false);
  }

  /** The CDK detached the overlay on its own (e.g. the page navigated away). */
  protected onDetach(): void {
    this.open.set(false);
    this.finishClose();
  }

  protected onPanelAnimationEnd(): void {
    if (this.closing()) this.finishClose();
  }

  protected onOutsideClick(event: MouseEvent): void {
    const target = event.target as Node | null;
    if (target && this.trigger().nativeElement.contains(target)) return;
    this.close(false);
  }

  protected onPositionChange(change: ConnectedOverlayPositionChange): void {
    this.placement.set(change.connectionPair.originY === 'top' ? 'above' : 'below');
  }

  protected choose(entry: ZhSelectEntry): void {
    if (entry.disabled) return;
    if (entry.value !== this.value()) {
      this.value.set(entry.value);
      this.onChange(entry.value);
    }
    this.close(true);
  }

  protected onSearch(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
    this.activeIndex.set(this.stepFrom(-1, 1));
    this.scrollActiveIntoView();
  }

  protected onTriggerKeydown(event: KeyboardEvent): void {
    if (this.isDisabled()) return;
    if (!this.open()) {
      if (['ArrowDown', 'ArrowUp', 'Enter', ' ', 'Home', 'End'].includes(event.key)) {
        event.preventDefault();
        this.openPanel(event.key === 'Home' ? 'first' : event.key === 'End' ? 'last' : 'selected');
      } else if (this.isPrintable(event)) {
        event.preventDefault();
        this.openPanel();
        this.typeAhead(event.key);
      }
      return;
    }
    if (event.key === ' ' && !this.searchable()) {
      event.preventDefault();
      this.chooseActive();
      return;
    }
    if (this.isPrintable(event) && !this.searchable()) {
      event.preventDefault();
      this.typeAhead(event.key);
      return;
    }
    this.handleNavigation(event);
  }

  protected onSearchKeydown(event: KeyboardEvent): void {
    this.handleNavigation(event);
  }

  @HostListener('focusout', ['$event'])
  protected handleBlur(event: FocusEvent): void {
    // Focus moving into the open listbox (its search box) is not leaving the control
    if (this.open()) return;
    const next = event.relatedTarget as Node | null;
    if (next && this.host.nativeElement.contains(next)) return;
    this.markTouched();
  }

  private handleNavigation(event: KeyboardEvent): void {
    const entries = this.entries();
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        this.moveActive(this.stepFrom(this.activeIndex(), 1));
        break;
      case 'ArrowUp':
        event.preventDefault();
        if (event.altKey) {
          this.chooseActive();
        } else {
          this.moveActive(this.stepFrom(this.activeIndex(), -1));
        }
        break;
      case 'Home':
        if (this.searchable()) return;
        event.preventDefault();
        this.moveActive(this.stepFrom(-1, 1));
        break;
      case 'End':
        if (this.searchable()) return;
        event.preventDefault();
        this.moveActive(this.stepFrom(entries.length, -1));
        break;
      case 'PageDown':
        event.preventDefault();
        this.moveActive(this.stepFrom(Math.min(this.activeIndex() + 10, entries.length - 1), -1, true));
        break;
      case 'PageUp':
        event.preventDefault();
        this.moveActive(this.stepFrom(Math.max(this.activeIndex() - 10, 0), 1, true));
        break;
      case 'Enter':
        event.preventDefault();
        this.chooseActive();
        break;
      case 'Escape':
        // Only the listbox closes: a dialog around the control keeps its own Escape for the next press
        event.preventDefault();
        event.stopPropagation();
        this.close(true);
        break;
      case 'Tab':
        // Focus goes back to the control first, so Tab continues from it in the page order
        this.close(false);
        this.trigger().nativeElement.focus();
        break;
    }
  }

  private chooseActive(): void {
    const entry = this.entries()[this.activeIndex()];
    if (entry) {
      this.choose(entry);
    } else {
      this.close(true);
    }
  }

  /** Index of the next enabled entry from `from` in `direction` (`inclusive` also accepts `from`), or -1. */
  private stepFrom(from: number, direction: 1 | -1, inclusive = false): number {
    const entries = this.entries();
    for (let i = inclusive ? from : from + direction; i >= 0 && i < entries.length; i += direction) {
      if (!entries[i].disabled) return i;
    }
    return -1;
  }

  private moveActive(index: number): void {
    if (index < 0) return;
    this.activeIndex.set(index);
    this.scrollActiveIntoView();
  }

  private typeAhead(key: string): void {
    clearTimeout(this.typeaheadTimer);
    this.typeahead += normalize(key);
    this.typeaheadTimer = setTimeout(() => (this.typeahead = ''), TYPEAHEAD_RESET_MS);
    const entries = this.entries();
    // Repeating one letter cycles through the options starting with it
    const repeated = this.typeahead.length > 1 && [...this.typeahead].every(char => char === this.typeahead[0]);
    const prefix = repeated ? this.typeahead[0] : this.typeahead;
    const start = repeated || this.typeahead.length === 1 ? this.activeIndex() + 1 : Math.max(this.activeIndex(), 0);
    for (let offset = 0; offset < entries.length; offset++) {
      const index = (start + offset) % entries.length;
      const entry = entries[index];
      if (!entry.disabled && !entry.placeholder && normalize(entry.label).startsWith(prefix)) {
        this.moveActive(index);
        return;
      }
    }
  }

  private isPrintable(event: KeyboardEvent): boolean {
    return event.key.length === 1 && event.key !== ' ' && !event.ctrlKey && !event.metaKey && !event.altKey;
  }

  private scrollActiveIntoView(): void {
    const id = this.activeDescendant();
    if (!id) return;
    afterNextRender(() => document.getElementById(id)?.scrollIntoView?.({ block: 'nearest' }), { injector: this.injector });
  }

  private markTouched(): void {
    this.touched.set(true);
    this.onTouched();
  }
}
