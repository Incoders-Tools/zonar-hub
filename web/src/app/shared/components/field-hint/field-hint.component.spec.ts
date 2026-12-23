import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FieldHintComponent } from './field-hint.component';

const SHORT = 'Dejá en blanco para sin límite';
const LONG = 'Opcional. Un perfil activo define quién puede inscribirse en cada lugar y reemplaza la categoría, el género y la '
  + 'modalidad del torneo. Un perfil inactivo se ignora y se aplican las reglas propias del torneo.';

@Component({
  standalone: true,
  imports: [FieldHintComponent],
  template: `<div [style.width.px]="width()"><app-field-hint [text]="text()" [label]="label()" /></div>`
})
class HostComponent {
  readonly width = signal(240);
  readonly text = signal(SHORT);
  readonly label = signal('Perfil de elegibilidad');
}

/** Lets the ResizeObserver report the rendered size. */
async function settle(fixture: ComponentFixture<unknown>): Promise<void> {
  for (let i = 0; i < 3; i++) {
    fixture.detectChanges();
    await new Promise(resolve => requestAnimationFrame(() => setTimeout(resolve)));
  }
  fixture.detectChanges();
}

describe('FieldHintComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let element: HTMLElement;

  const text = () => element.querySelector<HTMLElement>('.field-hint__text')!;
  const toggle = () => element.querySelector<HTMLButtonElement>('.field-hint__toggle');

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    element = fixture.nativeElement;
  });

  it('shows a hint that fits on one line inline, without a toggle', async () => {
    await settle(fixture);

    expect(text().textContent?.trim()).toBe(SHORT);
    expect(toggle()).toBeNull();
    expect(text().offsetHeight).toBeLessThan(2 * parseFloat(getComputedStyle(text()).lineHeight));
  });

  it('collapses a longer hint to one line behind an "i" toggle and expands it on demand', async () => {
    host.text.set(LONG);
    await settle(fixture);

    const button = toggle()!;
    expect(button).not.toBeNull();
    expect(button.type).toBe('button');
    expect(button.getAttribute('aria-expanded')).toBe('false');
    expect(button.getAttribute('aria-controls')).toBe(text().id);
    expect(button.getAttribute('aria-label')).toBe('Mostrar más información: Perfil de elegibilidad');
    expect(button.textContent?.trim()).toBe('info');
    const lineHeight = parseFloat(getComputedStyle(text()).lineHeight);
    expect(text().offsetHeight).toBeLessThan(2 * lineHeight);
    // The full text stays in the page for assistive technologies
    expect(text().textContent?.trim()).toBe(LONG);

    button.click();
    fixture.detectChanges();

    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(button.getAttribute('aria-label')).toBe('Ocultar información: Perfil de elegibilidad');
    expect(text().offsetHeight).toBeGreaterThan(2 * lineHeight);

    button.click();
    fixture.detectChanges();
    expect(button.getAttribute('aria-expanded')).toBe('false');
  });

  it('offers the toggle only once the hint no longer fits its width', async () => {
    host.text.set('Reglas de torneo que aplican a esta competencia');
    host.width.set(900);
    await settle(fixture);
    expect(toggle()).toBeNull();

    host.width.set(120);
    await settle(fixture);
    expect(toggle()).not.toBeNull();
  });

  it('uses a generic label when the field has none', async () => {
    host.text.set(LONG);
    host.label.set('');
    await settle(fixture);

    expect(toggle()!.getAttribute('aria-label')).toBe('Mostrar más información');
  });

  it('renders nothing without text', async () => {
    host.text.set('');
    await settle(fixture);

    expect(element.querySelector('.field-hint')).toBeNull();
  });
});
