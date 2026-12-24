import { Component } from '@angular/core';
import { ComponentFixture, TestBed, fakeAsync, tick } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ZhSelectComponent, ZhSelectOption } from './zh-select.component';
import { chooseZhSelectOption, closeZhSelect, openZhSelect, zhSelectOptions, zhSelectTrigger } from './zh-select.testing';

function key(target: EventTarget, name: string, init: KeyboardEventInit = {}): KeyboardEvent {
  const event = new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true, ...init });
  target.dispatchEvent(event);
  return event;
}

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, ZhSelectComponent],
  template: `<zh-select [formControl]="modality" [required]="true" label="Modality"
    [options]="options" [errorMessage]="'Modality is required'"
    [error]="explicitError" />`
})
class SelectHostComponent {
  readonly modality = new FormControl('', Validators.required);
  readonly options = [{ value: 'doubles', label: 'Doubles' }];
  explicitError = false;
}

describe('ZhSelectComponent required state', () => {
  let fixture: ComponentFixture<SelectHostComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [SelectHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(SelectHostComponent);
    fixture.detectChanges();
  });

  const trigger = () => zhSelectTrigger(fixture.nativeElement, 'zh-select');

  function expectError(visible: boolean): void {
    const wrapper = fixture.nativeElement.querySelector('.zh-select') as HTMLElement;
    expect(wrapper.classList.contains('zh-select--invalid')).toBe(visible);
    expect(trigger().getAttribute('aria-invalid')).toBe(visible ? 'true' : null);
    expect(fixture.nativeElement.querySelector('[role="alert"]') !== null).toBe(visible);
  }

  it('clears the required error after selecting a valid modality', () => {
    trigger().dispatchEvent(new FocusEvent('focusout', { bubbles: true }));
    fixture.detectChanges();
    expect(fixture.componentInstance.modality.invalid).toBe(true);
    expect(fixture.componentInstance.modality.touched).toBe(true);
    expectError(true);
    expect(trigger().getAttribute('aria-describedby')).toContain(fixture.nativeElement.querySelector('[role="alert"]').id);

    chooseZhSelectOption(fixture, trigger(), 'doubles');
    expect(fixture.componentInstance.modality.valid).toBe(true);
    expectError(false);
  });

  it('keeps an explicitly supplied error visible after selecting a value', () => {
    fixture.componentInstance.explicitError = true;
    chooseZhSelectOption(fixture, trigger(), 'doubles');
    expectError(true);
  });

  it('names the control with its label and marks it required', () => {
    const label = fixture.nativeElement.querySelector(`label[for="${trigger().id}"]`) as HTMLLabelElement;
    expect(label.textContent).toContain('Modality');
    expect(trigger().getAttribute('role')).toBe('combobox');
    expect(trigger().getAttribute('aria-required')).toBe('true');
  });
});

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, ZhSelectComponent],
  template: `<zh-select inputId="court" [formControl]="court" [options]="options" [placeholder]="placeholder" label="Court" />
    <button type="button" class="outside">Outside</button>`
})
class PreselectHostComponent {
  readonly court = new FormControl('court-2', { nonNullable: true });
  options: ZhSelectOption[] = [{ value: 'court-1', label: 'Central' }, { value: 'court-2', label: 'Lateral' }];
  placeholder = 'No court';
}

describe('ZhSelectComponent selected option', () => {
  function render(initial: string, placeholder = 'No court'): ComponentFixture<PreselectHostComponent> {
    const fixture = TestBed.createComponent(PreselectHostComponent);
    fixture.componentInstance.court.setValue(initial);
    fixture.componentInstance.placeholder = placeholder;
    fixture.detectChanges();
    return fixture;
  }

  const trigger = (fixture: ComponentFixture<unknown>) => zhSelectTrigger(fixture.nativeElement, '#court');
  const shown = (fixture: ComponentFixture<unknown>) => trigger(fixture).querySelector('.zh-select__value')!.textContent!.trim();

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [PreselectHostComponent] }).compileComponents();
  });

  it('shows a value written before the first render as the selected option', () => {
    const fixture = render('court-2');
    expect(trigger(fixture).value).toBe('court-2');
    expect(shown(fixture)).toBe('Lateral');
  });

  it('keeps the selected option when the options arrive or change after the value', () => {
    const fixture = render('court-2');
    fixture.componentInstance.options = [{ value: 'court-0', label: 'Anexo' }, ...fixture.componentInstance.options];
    fixture.detectChanges();
    expect(shown(fixture)).toBe('Lateral');

    fixture.componentInstance.court.setValue('court-1');
    fixture.detectChanges();
    expect(trigger(fixture).value).toBe('court-1');
    expect(shown(fixture)).toBe('Central');
  });

  it('shows the placeholder muted without a value, and lists it first so the value can be cleared', () => {
    const fixture = render('');
    expect(shown(fixture)).toBe('No court');
    expect(trigger(fixture).querySelector('.zh-select__value--placeholder')).not.toBeNull();
    expect(zhSelectOptions(fixture, trigger(fixture)).map(option => option.label)).toEqual(['No court', 'Central', 'Lateral']);

    fixture.componentInstance.court.setValue('court-1');
    fixture.detectChanges();
    chooseZhSelectOption(fixture, trigger(fixture), '');
    expect(fixture.componentInstance.court.value).toBe('');
  });

  it('shows the translated generic placeholder, never an option it did not select, when there is neither', () => {
    const fixture = render('', '');
    expect(shown(fixture)).toBe('Seleccionar');
    expect(fixture.componentInstance.court.value).toBe('');
    expect(zhSelectOptions(fixture, trigger(fixture)).map(option => option.value)).toEqual(['court-1', 'court-2']);
  });

  it('emits the chosen value to the form control and marks the selected row with a check', () => {
    const fixture = render('');
    chooseZhSelectOption(fixture, trigger(fixture), 'court-1');
    expect(fixture.componentInstance.court.value).toBe('court-1');

    const listbox = openZhSelect(fixture, trigger(fixture));
    const selected = listbox.querySelector('[aria-selected="true"]') as HTMLElement;
    expect(selected.dataset['value']).toBe('court-1');
    expect(selected.querySelector('.zh-select__check')).not.toBeNull();
    expect(listbox.querySelectorAll('[aria-selected="true"]').length).toBe(1);
  });

  it('opens on click, names the listbox after the label and closes on a second click', () => {
    const fixture = render('court-2');
    expect(trigger(fixture).getAttribute('aria-expanded')).toBe('false');
    const listbox = openZhSelect(fixture, trigger(fixture));
    expect(trigger(fixture).getAttribute('aria-expanded')).toBe('true');
    expect(listbox.getAttribute('role')).toBe('listbox');
    expect(document.getElementById(listbox.getAttribute('aria-labelledby')!)?.textContent).toContain('Court');
    // The listbox lives in the overlay container, outside the host
    expect(fixture.nativeElement.contains(listbox)).toBe(false);

    trigger(fixture).click();
    fixture.detectChanges();
    expect(trigger(fixture).getAttribute('aria-expanded')).toBe('false');
  });

  it('closes on an outside click without changing the value, and marks the control touched', () => {
    const fixture = render('court-2');
    openZhSelect(fixture, trigger(fixture));
    expect(fixture.componentInstance.court.touched).toBe(false);

    (fixture.nativeElement.querySelector('.outside') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(trigger(fixture).getAttribute('aria-expanded')).toBe('false');
    expect(fixture.componentInstance.court.value).toBe('court-2');
    expect(fixture.componentInstance.court.touched).toBe(true);
  });

  it('closes on Escape, keeps the value, returns focus and keeps the Escape from a surrounding dialog', () => {
    const fixture = render('court-2');
    const dialogEscape = jasmine.createSpy('dialog escape');
    fixture.nativeElement.addEventListener('keydown', dialogEscape);
    trigger(fixture).focus();
    openZhSelect(fixture, trigger(fixture));

    const event = key(trigger(fixture), 'Escape');
    fixture.detectChanges();
    expect(event.defaultPrevented).toBe(true);
    expect(dialogEscape).not.toHaveBeenCalled();
    expect(trigger(fixture).getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(trigger(fixture));
    expect(fixture.componentInstance.court.value).toBe('court-2');
  });

  it('removes the listbox once the close animation ends', fakeAsync(() => {
    const fixture = render('court-2');
    openZhSelect(fixture, trigger(fixture));
    closeZhSelect(fixture, trigger(fixture));
    tick(300);
    fixture.detectChanges();
    expect(document.getElementById(trigger(fixture).getAttribute('aria-controls')!)).toBeNull();
  }));

  it('does not open or emit while disabled by the form control', () => {
    const fixture = render('court-2');
    fixture.componentInstance.court.disable();
    fixture.detectChanges();
    expect(trigger(fixture).disabled).toBe(true);

    trigger(fixture).click();
    key(trigger(fixture), 'ArrowDown');
    fixture.detectChanges();
    expect(trigger(fixture).getAttribute('aria-expanded')).toBe('false');
    expect(document.getElementById(trigger(fixture).getAttribute('aria-controls')!)).toBeNull();
  });
});

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, ZhSelectComponent],
  template: `<zh-select inputId="surface" [formControl]="surface" [options]="options" label="Surface" />`
})
class KeyboardHostComponent {
  readonly surface = new FormControl('cement', { nonNullable: true });
  options: ZhSelectOption[] = [
    { value: 'synthetic', label: 'Synthetic' },
    { value: 'cement', label: 'Cement' },
    { value: 'grass', label: 'Grass', disabled: true },
    { value: 'clay', label: 'Clay' },
    { value: 'carpet', label: 'Carpet' }
  ];
}

describe('ZhSelectComponent keyboard', () => {
  let fixture: ComponentFixture<KeyboardHostComponent>;
  const trigger = () => zhSelectTrigger(fixture.nativeElement, '#surface');
  const active = () => document.getElementById(trigger().getAttribute('aria-activedescendant') ?? '')?.dataset['value'];
  const press = (name: string, init: KeyboardEventInit = {}) => {
    key(trigger(), name, init);
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [KeyboardHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(KeyboardHostComponent);
    fixture.detectChanges();
    trigger().focus();
  });

  it('opens with ArrowDown on the selected option, skips disabled options and selects with Enter', () => {
    press('ArrowDown');
    expect(trigger().getAttribute('aria-expanded')).toBe('true');
    expect(active()).toBe('cement');

    press('ArrowDown');
    expect(active()).withContext('Grass is disabled').toBe('clay');
    press('ArrowUp');
    expect(active()).toBe('cement');
    press('ArrowDown');
    press('Enter');

    expect(fixture.componentInstance.surface.value).toBe('clay');
    expect(trigger().getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(trigger());
  });

  it('opens with Space and stays open when the Space key comes up (no second button click)', () => {
    press(' ');
    const keyup = new KeyboardEvent('keyup', { key: ' ', bubbles: true, cancelable: true });
    trigger().dispatchEvent(keyup);
    fixture.detectChanges();
    expect(keyup.defaultPrevented).toBe(true);
    expect(trigger().getAttribute('aria-expanded')).toBe('true');
  });

  it('jumps to the first and last options with Home and End, and selects with Space', () => {
    press('End');
    expect(active()).toBe('carpet');
    press('Home');
    expect(active()).toBe('synthetic');
    press(' ');
    expect(fixture.componentInstance.surface.value).toBe('synthetic');
  });

  it('moves to the option that starts with the typed letters, cycling on a repeated letter', () => {
    press('c');
    expect(trigger().getAttribute('aria-expanded')).toBe('true');
    expect(active()).withContext('after Cement').toBe('clay');
    press('c');
    expect(active()).toBe('carpet');
    press('a');
    expect(active()).withContext('"cca" matches nothing, so it stays').toBe('carpet');
    press('Enter');
    expect(fixture.componentInstance.surface.value).toBe('carpet');
  });

  it('ignores a click on a disabled option', () => {
    const listbox = openZhSelect(fixture, trigger());
    const grass = listbox.querySelector('[data-value="grass"]') as HTMLElement;
    expect(grass.getAttribute('aria-disabled')).toBe('true');
    grass.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.surface.value).toBe('cement');
    expect(trigger().getAttribute('aria-expanded')).toBe('true');
  });

  it('closes on Tab without changing the value', () => {
    press('ArrowDown');
    press('ArrowDown');
    press('Tab');
    expect(trigger().getAttribute('aria-expanded')).toBe('false');
    expect(fixture.componentInstance.surface.value).toBe('cement');
  });
});

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, ZhSelectComponent],
  template: `<zh-select inputId="country" [formControl]="country" [options]="options" label="Country" placeholder="None" />`
})
class SearchHostComponent {
  readonly country = new FormControl('', { nonNullable: true });
  options: ZhSelectOption[] = [
    'Argentina', 'Brasil', 'Chile', 'Colombia', 'Ecuador', 'España', 'México', 'Paraguay', 'Perú', 'Uruguay'
  ].map(name => ({ value: name.slice(0, 3).toUpperCase(), label: name, meta: `+${name.length}` }));
}

describe('ZhSelectComponent search', () => {
  let fixture: ComponentFixture<SearchHostComponent>;
  const trigger = () => zhSelectTrigger(fixture.nativeElement, '#country');
  const search = () => document.querySelector<HTMLInputElement>('.zh-select__search-input');
  const labels = (listbox: HTMLElement) =>
    Array.from(listbox.querySelectorAll('[role="option"] .zh-select__option-label')).map(node => node.textContent!.trim());

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [SearchHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(SearchHostComponent);
    fixture.detectChanges();
  });

  it('has no search box with up to eight options', () => {
    fixture.componentInstance.options = fixture.componentInstance.options.slice(0, 8);
    fixture.detectChanges();
    openZhSelect(fixture, trigger());
    expect(search()).toBeNull();
  });

  it('focuses a search box that filters without accents and selects the first match with Enter', async () => {
    const listbox = openZhSelect(fixture, trigger());
    await fixture.whenStable();
    expect(document.activeElement).toBe(search());
    expect(fixture.componentInstance.country.touched).withContext('focus inside the listbox is not a blur').toBe(false);

    search()!.value = 'peru';
    search()!.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(labels(listbox)).toEqual(['Perú']);
    expect(search()!.getAttribute('aria-activedescendant')).toBe(listbox.querySelector('[role="option"]')!.id);

    key(search()!, 'Enter');
    fixture.detectChanges();
    expect(fixture.componentInstance.country.value).toBe('PER');
    expect(document.activeElement).toBe(trigger());
  });

  it('also searches the trailing meta text, and explains when nothing matches', () => {
    const listbox = openZhSelect(fixture, trigger());
    search()!.value = '+9';
    search()!.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(labels(listbox)).toEqual(['Argentina']);

    search()!.value = 'zz';
    search()!.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(labels(listbox)).toEqual([]);
    expect(listbox.querySelector('.zh-select__empty')?.textContent).toContain('Ninguna opción coincide');
  });

  it('clears the search when it opens again', () => {
    openZhSelect(fixture, trigger());
    search()!.value = 'chi';
    search()!.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    key(search()!, 'Escape');
    fixture.detectChanges();

    const listbox = openZhSelect(fixture, trigger());
    expect(search()!.value).toBe('');
    expect(labels(listbox).length).toBe(11);
  });
});

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, ZhSelectComponent],
  template: `<zh-select inputId="cat" [formControl]="category" [options]="options" ariaLabel="Category" />`
})
class GroupHostComponent {
  readonly category = new FormControl('', { nonNullable: true });
  options: ZhSelectOption[] = [
    { value: 'm4', label: '4ª', group: 'Caballeros' },
    { value: 'd4', label: '4ª', group: 'Damas' },
    { value: 'm5', label: '5ª', group: 'Caballeros' }
  ];
}

describe('ZhSelectComponent groups and empty list', () => {
  let fixture: ComponentFixture<GroupHostComponent>;
  const trigger = () => zhSelectTrigger(fixture.nativeElement, '#cat');

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [GroupHostComponent] }).compileComponents();
    fixture = TestBed.createComponent(GroupHostComponent);
    fixture.detectChanges();
  });

  it('lists the options under their group headings, in the order the groups first appear', () => {
    const listbox = openZhSelect(fixture, trigger());
    const groups = Array.from(listbox.querySelectorAll<HTMLElement>('[role="group"]'));
    expect(groups.map(group => document.getElementById(group.getAttribute('aria-labelledby')!)!.textContent!.trim()))
      .toEqual(['Caballeros', 'Damas']);
    expect(Array.from(groups[0].querySelectorAll<HTMLElement>('[role="option"]')).map(option => option.dataset['value']))
      .toEqual(['m4', 'm5']);
    expect(zhSelectOptions(fixture, trigger()).map(option => option.value)).toEqual(['m4', 'm5', 'd4']);
  });

  it('uses the aria label without a visible label', () => {
    expect(trigger().getAttribute('aria-label')).toBe('Category');
    expect(openZhSelect(fixture, trigger()).getAttribute('aria-label')).toBe('Category');
  });

  it('says there are no options when the list is empty', () => {
    fixture.componentInstance.options = [];
    fixture.detectChanges();
    const listbox = openZhSelect(fixture, trigger());
    expect(listbox.querySelector('[role="option"]')).toBeNull();
    expect(listbox.querySelector('.zh-select__empty')?.textContent).toContain('No hay opciones disponibles.');
  });
});
