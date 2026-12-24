import { ComponentFixture } from '@angular/core/testing';

/**
 * Spec helpers for screens that use <zh-select>. The listbox renders in the CDK overlay container (outside the
 * fixture), only while open; these helpers open it from the trigger the way a person does.
 */

/** The trigger button of a zh-select, found by its `inputId` or any selector. `trigger.value` is the current value. */
export function zhSelectTrigger(root: ParentNode, selector: string): HTMLButtonElement {
  const found = root.querySelector<HTMLElement>(selector);
  const trigger = found?.matches('.zh-select__trigger') ? found : found?.querySelector<HTMLElement>('.zh-select__trigger');
  if (!trigger) throw new Error(`zh-select trigger "${selector}" not rendered`);
  return trigger as HTMLButtonElement;
}

/** Opens the listbox (if closed) and returns it. */
export function openZhSelect(fixture: ComponentFixture<unknown>, trigger: HTMLButtonElement): HTMLElement {
  if (trigger.getAttribute('aria-expanded') !== 'true') {
    trigger.click();
    fixture.detectChanges();
  }
  const listbox = document.getElementById(trigger.getAttribute('aria-controls') ?? '');
  if (!listbox) throw new Error('zh-select listbox did not open');
  return listbox;
}

/** Closes an open listbox with Escape, as a keyboard user does. */
export function closeZhSelect(fixture: ComponentFixture<unknown>, trigger: HTMLButtonElement): void {
  if (trigger.getAttribute('aria-expanded') !== 'true') return;
  trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
  fixture.detectChanges();
}

/** The rows of the listbox (placeholder row included), read while open; the listbox is closed again afterwards. */
export function zhSelectOptions(
  fixture: ComponentFixture<unknown>,
  trigger: HTMLButtonElement
): { value: string; label: string; disabled: boolean }[] {
  const listbox = openZhSelect(fixture, trigger);
  const rows = Array.from(listbox.querySelectorAll<HTMLElement>('[role="option"]')).map(option => ({
    value: option.dataset['value'] ?? '',
    label: option.querySelector('.zh-select__option-label')?.textContent?.trim() ?? '',
    disabled: option.getAttribute('aria-disabled') === 'true'
  }));
  closeZhSelect(fixture, trigger);
  return rows;
}

/** Opens the listbox and clicks the option with the given value. */
export function chooseZhSelectOption(fixture: ComponentFixture<unknown>, trigger: HTMLButtonElement, value: string): void {
  const listbox = openZhSelect(fixture, trigger);
  const option = Array.from(listbox.querySelectorAll<HTMLElement>('[role="option"]'))
    .find(row => (row.dataset['value'] ?? '') === value);
  if (!option) throw new Error(`zh-select option "${value}" not listed`);
  option.click();
  fixture.detectChanges();
}
