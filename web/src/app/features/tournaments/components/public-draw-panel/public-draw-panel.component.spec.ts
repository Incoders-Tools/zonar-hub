import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TournamentDraw } from '../../../../core/models/tournament-draw.model';
import { buildEightPairKnockoutDraw, buildGoalsKnockoutDraw } from '../../../../core/models/tournament-draw.testing';
import { PublicDrawLiveService, PublicDrawLiveState } from '../../../../core/services/public-draw-live.service';
import { DrawViewMode } from '../../../../shared/components/tournament-bracket/tournament-bracket.component';
import { DRAW_VIEW_MODE_STORAGE_KEY } from '../../../../shared/components/tournament-bracket/draw-overview.rules';
import { PublicDrawPanelComponent } from './public-draw-panel.component';

class FakeLiveService {
  readonly state = signal<PublicDrawLiveState>('loading');
  readonly draw = signal<TournamentDraw | null>(null);
  readonly errorKey = signal<string | null>(null);
  readonly refreshErrorKey = signal<string | null>(null);
  readonly updatedAt = signal<Date | null>(null);
  readonly refreshing = signal(false);
  retries = 0;
  retry(): void {
    this.retries++;
  }
}

@Component({
  standalone: true,
  imports: [PublicDrawPanelComponent],
  template: `
    <app-public-draw-panel [mode]="mode()" [showStatistics]="showStatistics()"><p class="host-empty">No draw yet</p></app-public-draw-panel>
  `
})
class HostComponent {
  readonly mode = signal<DrawViewMode | null>('bracket');
  readonly showStatistics = signal(false);
}

describe('PublicDrawPanelComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let element: HTMLElement;
  let live: FakeLiveService;

  const text = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

  afterEach(() => localStorage.removeItem(DRAW_VIEW_MODE_STORAGE_KEY));

  beforeEach(async () => {
    localStorage.removeItem(DRAW_VIEW_MODE_STORAGE_KEY);
    live = new FakeLiveService();
    await TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [{ provide: PublicDrawLiveService, useValue: live }]
    }).compileComponents();
    TestBed.inject(I18nService).setLocale('es');
    fixture = TestBed.createComponent(HostComponent);
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  });

  it('shows the shared loading state during the first load', () => {
    expect(text('app-loading-state')).toContain('Cargando el cuadro');
    expect(element.querySelector('.host-empty')).toBeNull();
  });

  it('shows the error state of a failed first load and retries through the live service', () => {
    live.state.set('error');
    live.errorKey.set('common.networkUnavailable');
    fixture.detectChanges();

    expect(text('app-error-state')).toContain('No pudimos cargar el cuadro');
    element.querySelector<HTMLButtonElement>('app-error-state button')!.click();
    expect(live.retries).toBe(1);
  });

  it('projects the host empty content when there is no published draw', () => {
    live.state.set('loaded');
    fixture.detectChanges();

    expect(text('.host-empty')).toBe('No draw yet');
    expect(element.querySelector('app-tournament-bracket')).toBeNull();
    expect(element.querySelector('.public-draw-panel__updated')).toBeNull();
  });

  it('renders the draw with the updated-at time and no refresh note', () => {
    live.state.set('loaded');
    live.draw.set(buildEightPairKnockoutDraw());
    live.updatedAt.set(new Date(2026, 10, 1, 9, 7));
    fixture.detectChanges();

    expect(element.querySelector('app-tournament-bracket')).not.toBeNull();
    expect(element.querySelector('.host-empty')).toBeNull();
    expect(text('.public-draw-panel__updated')).toBe('Actualizado a las 09:07');
    expect(element.querySelector('.public-draw-panel__refresh-error')).toBeNull();
  });

  it('shows the refresh note with a retry that is disabled while a refresh runs', () => {
    live.state.set('loaded');
    live.draw.set(buildEightPairKnockoutDraw());
    live.refreshErrorKey.set('common.networkUnavailable');
    fixture.detectChanges();

    expect(element.querySelector('.public-draw-panel__refresh-error')?.getAttribute('role')).toBe('status');
    expect(text('.public-draw-panel__refresh-error')).toContain('No pudimos actualizar el cuadro');
    const retry = element.querySelector<HTMLButtonElement>('.public-draw-panel__retry')!;
    retry.click();
    expect(live.retries).toBe(1);

    live.refreshing.set(true);
    fixture.detectChanges();
    expect(retry.disabled).toBeTrue();
  });

  it('applies the requested view mode to the bracket', () => {
    live.state.set('loaded');
    live.draw.set(buildEightPairKnockoutDraw());
    fixture.componentInstance.mode.set('list');
    fixture.detectChanges();

    const buttons = element.querySelectorAll<HTMLButtonElement>('.draw-view__mode-btn');
    expect(buttons[1].getAttribute('aria-pressed')).toBe('true');
  });

  it('renders the draw through the shared bracket component (S1)', () => {
    live.state.set('loaded');
    live.draw.set(buildEightPairKnockoutDraw());
    fixture.detectChanges();

    expect(element.querySelectorAll('app-tournament-bracket').length).toBe(1);
    expect(element.querySelector('app-tournament-bracket [data-match-id="KO-R1-M1"]')).not.toBeNull();
  });

  it('opens in the Cuadro mode without a requested one, ignoring a remembered Completo (round 4 S4)', () => {
    localStorage.setItem(DRAW_VIEW_MODE_STORAGE_KEY, 'overview');
    live.state.set('loaded');
    live.draw.set(buildEightPairKnockoutDraw());
    fixture.componentInstance.mode.set(null);
    fixture.detectChanges();

    const pressed = () => element.querySelector('.draw-view__mode-btn[aria-pressed="true"]')?.getAttribute('data-mode');
    expect(pressed()).toBe('bracket');
    expect(element.querySelector('.draw-view__overview-tools')).toBeNull();
    expect(element.querySelector('[data-draw-fullscreen-root]')?.getAttribute('data-fullscreen')).toBeNull();

    fixture.componentInstance.mode.set('list');
    fixture.detectChanges();
    expect(pressed()).toBe('list');

    fixture.componentInstance.mode.set(null);
    fixture.detectChanges();
    expect(pressed()).toBe('bracket');
    expect(localStorage.getItem(DRAW_VIEW_MODE_STORAGE_KEY)).toBe('overview');
  });

  it('keeps the mode the visitor picks during the visit while the host imposes another one (round 4 S4)', () => {
    live.state.set('loaded');
    live.draw.set(buildEightPairKnockoutDraw());
    fixture.componentInstance.mode.set(null);
    fixture.detectChanges();

    const pressed = () => element.querySelector('.draw-view__mode-btn[aria-pressed="true"]')?.getAttribute('data-mode');
    element.querySelector<HTMLButtonElement>('.draw-view__mode-btn[data-mode="overview"]')!.click();
    fixture.detectChanges();
    expect(pressed()).toBe('overview');
    // Pantalla completa stays a click away: choosing Completo never enters it.
    expect(element.querySelector('[data-draw-fullscreen-root]')?.getAttribute('data-fullscreen')).toBeNull();

    fixture.componentInstance.mode.set('list');
    fixture.detectChanges();
    expect(pressed()).toBe('list');

    fixture.componentInstance.mode.set(null);
    fixture.detectChanges();
    expect(pressed()).toBe('overview');
  });

  it('wraps the draw toolbar, hides the zoom on phones outside fullscreen and keeps Pantalla completa on demand (round 4 S3, S4)', () => {
    const phoneRules = Array.from(document.styleSheets)
      .flatMap(sheet => {
        try {
          return Array.from(sheet.cssRules);
        } catch {
          return [];
        }
      })
      .filter((rule): rule is CSSMediaRule => rule instanceof CSSMediaRule && rule.conditionText.includes('max-width: 599px'))
      .flatMap(rule => Array.from(rule.cssRules) as CSSStyleRule[]);
    const declaration = (selectorPart: string, property: string) =>
      phoneRules.find(rule => rule.selectorText?.includes(selectorPart) && rule.style.getPropertyValue(property))?.style.getPropertyValue(property);

    const tools = '.draw-view:not(.draw-view--fullscreen) .draw-view__overview-tools';
    expect(declaration(`${tools} [data-action^="zoom"]`, 'display')).toBe('none');
    expect(declaration(`${tools} .draw-view__zoom-level`, 'display')).toBe('none');
    // The tool group itself stays: only its zoom controls go, Pantalla completa remains a thumb-sized button (S4)
    expect(phoneRules.some(rule => /\.draw-view__overview-tools\s*$/.test(rule.selectorText ?? '') && rule.style.getPropertyValue('display') === 'none'))
      .toBeFalse();
    expect(phoneRules.some(rule => /\[data-action="fullscreen"\]/.test(rule.selectorText ?? '') && rule.style.getPropertyValue('display') === 'none'))
      .toBeFalse();
    expect(declaration('.draw-view__tool-btn[data-action="fullscreen"]', 'min-block-size')).toBe('44px');
    expect(declaration('.draw-view__mode-toggle', 'inline-size')).toBe('100%');
    expect(declaration('.draw-view__mode-btn', 'min-block-size')).toBe('44px');

    live.state.set('loaded');
    live.draw.set(buildEightPairKnockoutDraw());
    fixture.detectChanges();
    const toolbar = element.querySelector<HTMLElement>('.draw-view__toolbar')!;
    expect(getComputedStyle(toolbar).flexWrap).toBe('wrap');
    expect(getComputedStyle(element.querySelector<HTMLElement>('.public-draw-panel__status')!).flexWrap).toBe('wrap');

    element.querySelector<HTMLButtonElement>('.draw-view__mode-btn[data-mode="overview"]')!.click();
    fixture.detectChanges();
    const fullscreen = element.querySelector<HTMLButtonElement>('.draw-view__tool-btn[data-action="fullscreen"]');
    expect(fullscreen?.textContent?.trim()).toContain('Pantalla completa');
  });

  it('shows the tournament statistics below the draw only when the host asks for them (standings statistics S2)', () => {
    live.state.set('loaded');
    live.draw.set(buildGoalsKnockoutDraw());
    fixture.detectChanges();
    expect(element.querySelector('app-draw-statistics-table')).toBeNull();

    fixture.componentInstance.showStatistics.set(true);
    fixture.detectChanges();
    expect(text('app-draw-statistics-table h2')).toBe('Estadísticas del torneo');
    expect(element.querySelector('app-tournament-bracket app-draw-statistics-table')).not.toBeNull();
  });
});
