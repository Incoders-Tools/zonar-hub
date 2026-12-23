import { ComponentFixture, TestBed } from '@angular/core/testing';
import { PlanFormPanelComponent } from './plan-form-panel.component';
import { Plan } from '../../../../../core/models';

const proPlan: Plan = {
  id: 'plan-pro', name: 'Pro', key: 'pro', priceMonthly: 100, priceAnnual: 1000, priceSingleUse: null,
  maxTournaments: 10, maxRegistrations: null, maxAdmins: 3, maxComplexes: 2, maxCourts: 8, features: [],
  dedicatedServer: false, dedicatedDatabase: true, dedicatedAI: false, isActive: true
};

describe('PlanFormPanelComponent dedicated resources', () => {
  let fixture: ComponentFixture<PlanFormPanelComponent>;
  let emitted: Partial<Plan>[];

  async function render(plan: Plan | null): Promise<void> {
    await TestBed.configureTestingModule({ imports: [PlanFormPanelComponent] }).compileComponents();
    fixture = TestBed.createComponent(PlanFormPanelComponent);
    fixture.componentRef.setInput('plan', plan);
    emitted = [];
    fixture.componentInstance.submitted.subscribe(value => emitted.push(value));
    fixture.detectChanges();
  }

  const host = () => fixture.nativeElement as HTMLElement;
  const flagCards = () => Array.from(host().querySelectorAll<HTMLElement>('.form-field__dedicated .zh-option-card'));
  const flagInputs = () => flagCards().map(card => card.querySelector('input') as HTMLInputElement);
  const submitButton = () => host().querySelector<HTMLButtonElement>('app-async-button button[type="submit"]')!;

  function toggle(index: number): void {
    flagInputs()[index].click();
    fixture.detectChanges();
  }

  it('renders the three dedicated flags as subtle checkbox cards with translated titles', async () => {
    await render(null);

    const group = host().querySelector('.form-field__dedicated .zh-option-cards') as HTMLElement;
    expect(group.classList).toContain('zh-option-cards--subtle');
    expect(group.getAttribute('aria-labelledby')).toBe('plan-dedicated-label');
    expect(flagInputs().map(input => input.type)).toEqual(['checkbox', 'checkbox', 'checkbox']);
    expect(flagInputs().map(input => input.checked)).toEqual([false, false, false]);
    for (const card of flagCards()) {
      expect(card.textContent).not.toContain('admin.plans');
    }
  });

  it('shows the stored flags of the edited plan and keeps submit disabled until a change', async () => {
    await render(proPlan);

    expect(flagInputs().map(input => input.checked)).toEqual([false, true, false]);
    expect(submitButton().disabled).toBe(true);
  });

  it('writes each flag back to its own boolean control and submits them', async () => {
    await render(proPlan);

    toggle(0);
    toggle(1);
    toggle(2);

    const form = fixture.componentInstance.form;
    expect(form.get('dedicatedServer')!.value).toBe(true);
    expect(form.get('dedicatedDatabase')!.value).toBe(false);
    expect(form.get('dedicatedAI')!.value).toBe(true);
    expect(form.dirty).toBe(true);
    expect(submitButton().disabled).toBe(false);

    fixture.componentInstance.onSubmit();
    expect(emitted).toEqual([jasmine.objectContaining({ dedicatedServer: true, dedicatedDatabase: false, dedicatedAI: true })]);
  });
});
