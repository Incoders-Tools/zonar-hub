import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PlansPricingComponent, PricingPlanKey } from './plans-pricing.component';
import { provideEagerTranslations } from '../../../core/i18n/i18n.testing';

/** S5: the plan card calls to action use the shared button styles instead of unstyled native buttons and links. */
describe('PlansPricingComponent', () => {
  let fixture: ComponentFixture<PlansPricingComponent>;

  function render(inputs: Record<string, unknown> = {}): HTMLElement {
    TestBed.configureTestingModule({
      imports: [PlansPricingComponent],
      providers: [provideRouter([]), provideEagerTranslations()]
    });
    fixture = TestBed.createComponent(PlansPricingComponent);
    for (const [name, value] of Object.entries(inputs)) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  const ctaButtons = (host: HTMLElement): HTMLButtonElement[] =>
    Array.from(host.querySelectorAll<HTMLButtonElement>('.pricing-card app-async-button button'));

  describe('authenticated mode', () => {
    it('renders the highlighted plan as the primary full-width button and the others outlined', () => {
      const host = render({ mode: 'authenticated' });
      const [starter, pro, enterprise] = ctaButtons(host);

      expect(host.querySelector('.btn')).toBeNull();
      expect(pro.classList).toContain('async-btn--primary');
      expect(starter.classList).toContain('async-btn--outline');
      expect(enterprise.classList).toContain('async-btn--outline');
      expect(ctaButtons(host).every(button => button.classList.contains('async-btn--block'))).toBeTrue();
    });

    it('outlines and disables the current plan', () => {
      const host = render({ mode: 'authenticated', currentPlanKey: 'pro' });
      const pro = ctaButtons(host)[1];

      expect(pro.classList).toContain('async-btn--outline');
      expect(pro.disabled).toBeTrue();
      expect(ctaButtons(host)[0].disabled).toBeFalse();
    });

    it('emits the selected plan once when its button is clicked', () => {
      const host = render({ mode: 'authenticated' });
      const selected: PricingPlanKey[] = [];
      fixture.componentInstance.planSelected.subscribe(plan => selected.push(plan));

      ctaButtons(host)[0].click();

      expect(selected).toEqual(['starter']);
    });

    it('disables every button when read only', () => {
      const host = render({ mode: 'authenticated', readOnly: true });

      expect(ctaButtons(host).every(button => button.disabled)).toBeTrue();
    });
  });

  describe('public mode', () => {
    it('renders styled links to register with the plan, and to contact for enterprise', () => {
      const host = render();
      const links = Array.from(host.querySelectorAll<HTMLAnchorElement>('a.pricing-card__cta-link'));

      expect(host.querySelector('app-async-button')).toBeNull();
      expect(links.map(link => link.getAttribute('href'))).toEqual(['/register?plan=starter', '/register?plan=pro', '/contact']);
      expect(links[1].classList).toContain('pricing-card__cta-link--primary');
      expect(links[0].classList).toContain('pricing-card__cta-link--outline');
      expect(links[2].classList).toContain('pricing-card__cta-link--outline');
    });
  });
});
