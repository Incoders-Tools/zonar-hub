import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { I18nService } from '../../core/i18n/i18n.service';
import { ES_TRANSLATIONS } from '../../core/i18n/i18n.es';
import { EN_TRANSLATIONS } from '../../core/i18n/i18n.en';
import { TranslatePluralPipe } from './translate-plural.pipe';

@Component({
  standalone: true,
  imports: [TranslatePluralPipe],
  template: `<span>{{ 'confirmedPairs.count' | tp: count() }}</span>`
})
class HostComponent {
  readonly count = signal(1);
}

describe('TranslatePluralPipe', () => {
  it('renders the singular for 1 and the plural otherwise, and follows the locale', async () => {
    const fixture = TestBed.createComponent(HostComponent);
    const text = () => (fixture.nativeElement as HTMLElement).textContent?.trim();
    fixture.detectChanges();
    expect(text()).toBe(ES_TRANSLATIONS['confirmedPairs.count.one'].replace('{count}', '1'));

    fixture.componentInstance.count.set(2);
    fixture.detectChanges();
    expect(text()).toBe(ES_TRANSLATIONS['confirmedPairs.count.other'].replace('{count}', '2'));

    await TestBed.inject(I18nService).setLocale('en');
    fixture.detectChanges();
    expect(text()).toBe(EN_TRANSLATIONS['confirmedPairs.count.other'].replace('{count}', '2'));
  });
});
