import { ComponentFixture } from '@angular/core/testing';

function iconsIn(root: ParentNode | null, selector: string): string[] {
  if (!root) return [];
  return Array.from(root.querySelectorAll(selector)).map(icon => icon.textContent?.trim() ?? '');
}

/**
 * Test helper: icons of every action a `zh-collection-view` card offers, in
 * display order (labelled buttons, then the "more" menu items, then the
 * destructive buttons). Opens and closes the overflow menu to read it.
 */
export function cardActionIcons(card: HTMLElement, fixture: ComponentFixture<unknown>): string[] {
  const inline = iconsIn(card, '.zh-collection-view__card-actions > .zh-collection-view__card-action mat-icon');
  const danger = iconsIn(card, '.zh-collection-view__card-danger mat-icon');
  const more = card.querySelector<HTMLButtonElement>('.zh-collection-view__card-more');
  if (!more) return [...inline, ...danger];

  more.click();
  fixture.detectChanges();
  const panelId = more.getAttribute('aria-controls');
  const overflow = iconsIn(panelId ? document.getElementById(panelId) : null, '.zh-collection-view__card-menu-item mat-icon');
  more.click();
  fixture.detectChanges();
  return [...inline, ...overflow, ...danger];
}
