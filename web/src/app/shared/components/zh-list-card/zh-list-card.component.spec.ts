import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ZH_LIST_CARD } from './zh-list-card.component';

@Component({
  standalone: true,
  imports: [...ZH_LIST_CARD],
  template: `
    <zh-list-card
      [title]="title"
      [eyebrow]="eyebrow"
      [subtitle]="subtitle"
      [description]="description"
      [badge]="badge"
      [status]="status"
      [statusVariant]="statusVariant">
      @if (withMedia) {
        <img zhListCardMedia src="data:," alt="Preview" />
      }
      @if (withAside) {
        <button zhListCardAside type="button" class="aside-control">Toggle</button>
      }
      @if (withFacts) {
        <zh-list-card-fact icon="event" label="Start">25/12/2026</zh-list-card-fact>
        <zh-list-card-fact label="Venue" wide>Ocariz Padel</zh-list-card-fact>
      }
    </zh-list-card>
  `
})
class HostComponent {
  title = 'Torneo Comercial 2026';
  eyebrow: string | null = null;
  subtitle: string | null = null;
  description: string | null = null;
  badge: string | null = null;
  status: string | null = 'Upcoming';
  statusVariant = 'info';
  withMedia = false;
  withAside = false;
  withFacts = true;
}

describe('ZhListCardComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  const el = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const q = (selector: string): HTMLElement | null => el().querySelector<HTMLElement>(selector);
  const isHidden = (selector: string): boolean => getComputedStyle(q(selector)!).display === 'none';

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [HostComponent] }).compileComponents();
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders the title as the heading that names the card', () => {
    const title = q('h3.zh-list-card__title')!;
    expect(title.textContent?.trim()).toBe('Torneo Comercial 2026');
    expect(title.getAttribute('title')).toBe('Torneo Comercial 2026');
    expect(q('article.zh-list-card')!.getAttribute('aria-labelledby')).toBe(title.id);
  });

  it('renders the status pill with its variant and omits it when there is no status', () => {
    expect(q('.zh-list-card__status--info')?.textContent?.trim()).toBe('Upcoming');

    host.status = null;
    fixture.detectChanges();
    expect(q('.zh-list-card__status')).toBeNull();
  });

  it('falls back to the neutral pill when no variant is given', () => {
    host.statusVariant = '';
    fixture.detectChanges();
    expect(q('.zh-list-card__status--neutral')?.textContent?.trim()).toBe('Upcoming');
  });

  it('renders the secondary badge before the status only when provided', () => {
    expect(el().querySelectorAll('.zh-list-card__status').length).toBe(1);

    host.badge = 'Primary';
    host.statusVariant = 'active';
    fixture.detectChanges();
    const pills = Array.from(el().querySelectorAll('.zh-list-card__status')).map(p => p.textContent?.trim());
    expect(pills).toEqual(['Primary', 'Upcoming']);
    expect(q('.zh-list-card__status--info')?.textContent?.trim()).toBe('Primary');
  });

  it('renders eyebrow, subtitle and description only when they have text', () => {
    expect(q('.zh-list-card__eyebrow-text')).toBeNull();
    expect(isHidden('.zh-list-card__eyebrow')).toBeTrue();
    expect(q('.zh-list-card__subtitle')).toBeNull();
    expect(q('.zh-list-card__description')).toBeNull();

    host.eyebrow = 'Americano';
    host.subtitle = 'Ocariz';
    host.description = 'Notes';
    fixture.detectChanges();
    expect(q('.zh-list-card__eyebrow-text')?.textContent?.trim()).toBe('Americano');
    expect(isHidden('.zh-list-card__eyebrow')).toBeFalse();
    expect(q('.zh-list-card__subtitle')?.textContent?.trim()).toBe('Ocariz');
    expect(q('.zh-list-card__description')?.textContent?.trim()).toBe('Notes');
  });

  it('renders facts as a labelled list with a decorative icon and a wide variant', () => {
    const facts = Array.from(el().querySelectorAll<HTMLElement>('zh-list-card-fact'));
    expect(q('.zh-list-card__facts')!.getAttribute('role')).toBe('list');
    expect(facts.map(f => f.getAttribute('role'))).toEqual(['listitem', 'listitem']);
    expect(facts[0].querySelector('.zh-list-card-fact__label')?.textContent?.trim()).toBe('Start');
    expect(facts[0].querySelector('.zh-list-card-fact__value')?.textContent?.trim()).toBe('25/12/2026');
    expect(facts[0].querySelector('mat-icon')?.getAttribute('aria-hidden')).toBe('true');
    expect(facts[1].querySelector('mat-icon')).toBeNull();
    expect(facts[0].classList).not.toContain('zh-list-card-fact--wide');
    expect(facts[1].classList).toContain('zh-list-card-fact--wide');
  });

  it('hides the empty facts and media areas and shows projected media and aside content', () => {
    host.withFacts = false;
    fixture.detectChanges();
    expect(isHidden('.zh-list-card__facts')).toBeTrue();
    expect(isHidden('.zh-list-card__media')).toBeTrue();

    host.withMedia = true;
    host.withAside = true;
    fixture.detectChanges();
    expect(q('.zh-list-card__media img')).not.toBeNull();
    expect(isHidden('.zh-list-card__media')).toBeFalse();
    expect(q('.zh-list-card__aside .aside-control')).not.toBeNull();
  });
});
