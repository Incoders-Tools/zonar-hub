import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { signal } from '@angular/core';
import { PlayerFormPanelComponent } from './player-form-panel.component';
import { PlayerFacadeService } from '../player-facade.service';
import { I18nService } from '../../../../../core/i18n/i18n.service';
import { Gender, Player } from '../../../../../core/models';

const gender = (id: string, key: string, name: string, appliesToPlayers: boolean): Gender => ({
  id, key, name, appliesToPlayers, appliesToTournaments: key !== 'unspecified', isActive: true, sortOrder: 1, createdAt: '', updatedAt: ''
});
const genders = [
  gender('g-f', 'female', 'Damas', true), gender('g-x', 'mixed', 'Mixto', false), gender('g-u', 'unspecified', 'Sin definir', true)
];

const stored: Player = {
  id: 'p1', firstName: 'Ana', lastName: 'Gil', email: 'ana@club.test', documentId: '301', genderId: 'g-f', genderLabel: '',
  categoryId: 'c-4', categoryName: '', birthDate: '1990-05-20', club: 'Norte', isActive: true, createdAt: ''
};

describe('PlayerFormPanelComponent', () => {
  let component: PlayerFormPanelComponent;
  let fixture: ComponentFixture<PlayerFormPanelComponent>;
  let facadeSpy: jasmine.SpyObj<PlayerFacadeService>;

  async function render(player: Player | null, width?: number): Promise<void> {
    facadeSpy = jasmine.createSpyObj('PlayerFacadeService', ['save'], { saving: signal(false) });
    facadeSpy.save.and.resolveTo(true);
    await TestBed.configureTestingModule({
      imports: [PlayerFormPanelComponent],
      providers: [I18nService, provideNoopAnimations(), { provide: PlayerFacadeService, useValue: facadeSpy }]
    }).compileComponents();
    fixture = TestBed.createComponent(PlayerFormPanelComponent);
    fixture.componentRef.setInput('player', player);
    fixture.componentRef.setInput('genders', genders);
    component = fixture.componentInstance;
    if (width) {
      const host = fixture.nativeElement as HTMLElement;
      host.style.width = `${width}px`;
      // Global tokens are not loaded in unit tests: set the ones the grid gap depends on
      host.style.setProperty('--zh-space-md', '16px');
    }
    fixture.detectChanges();
  }

  const host = () => fixture.nativeElement as HTMLElement;
  const genderNames = () =>
    Array.from(host().querySelectorAll<HTMLOptionElement>('#player-genderId option')).slice(1).map(o => o.textContent!.trim());
  const leftOf = (selector: string) => Math.round(host().querySelector(selector)!.getBoundingClientRect().left);
  const topOf = (selector: string) => Math.round(host().querySelector(selector)!.getBoundingClientRect().top);

  describe('gender options (S4)', () => {
    it('offers the genders that apply to players: "Sin definir" yes, "Mixto" no', async () => {
      await render(null);
      expect(genderNames()).toEqual(['Damas', 'Sin definir']);
    });

    it('still shows the stored gender of an edited player that no longer applies to players', async () => {
      await render({ ...stored, genderId: 'g-x' });
      expect(genderNames()).toEqual(['Damas', 'Mixto', 'Sin definir']);
      expect(host().querySelector<HTMLSelectElement>('#player-genderId')!.value).toBe('g-x');
    });
  });

  describe('two-column layout (S3)', () => {
    it('pairs first and last name, email and phone, gender and category on wide forms', async () => {
      await render(null, 900);

      expect(topOf('#player-firstName')).toBe(topOf('#player-lastName'));
      expect(leftOf('#player-lastName')).toBeGreaterThan(leftOf('#player-firstName'));
      expect(topOf('#player-email')).toBe(topOf('app-phone-input'));
      expect(topOf('#player-genderId')).toBe(topOf('#player-categoryId'));
      expect(topOf('#player-genderId')).toBeGreaterThan(topOf('#player-email'));
      const hint = host().querySelector('.player-form__eligibility-hint')!.getBoundingClientRect();
      const grid = host().querySelector('.player-form__grid')!.getBoundingClientRect();
      expect(Math.round(hint.width)).toBe(Math.round(grid.width));
    });

    it('stacks every field in one column on a narrow form', async () => {
      await render(null, 360);

      expect(leftOf('#player-lastName')).toBe(leftOf('#player-firstName'));
      expect(topOf('#player-lastName')).toBeGreaterThan(topOf('#player-firstName'));
      expect(leftOf('#player-categoryId')).toBe(leftOf('#player-genderId'));
    });
  });

  describe('create mode', () => {
    beforeEach(() => render(null));

    it('needs only first and last name: email, gender, category and birth date are optional', () => {
      expect(component.canSubmit).toBeFalse();
      component.form.patchValue({ firstName: 'Ana', lastName: 'Gil' });
      expect(component.canSubmit).toBeTrue();
    });

    it('rejects an invalid email and fields over the API limits', () => {
      component.form.patchValue({ firstName: 'Ana', lastName: 'Gil', email: 'not-an-email' });
      expect(component.canSubmit).toBeFalse();
      component.form.patchValue({ email: '', documentId: 'x'.repeat(41) });
      expect(component.canSubmit).toBeFalse();
      component.form.patchValue({ documentId: '', club: 'x'.repeat(121) });
      expect(component.canSubmit).toBeFalse();
    });

    it('shows the missing-data eligibility hint and hides the status toggle', () => {
      const host = fixture.nativeElement as HTMLElement;
      expect(host.querySelector('.player-form__eligibility-hint')).not.toBeNull();
      expect(host.querySelector('app-active-toggle')).toBeNull();
    });

    it('saves the API fields, always active, and emits saved', async () => {
      spyOn(component.saved, 'emit');
      component.form.patchValue({ firstName: 'Ana', lastName: 'Gil', club: 'Norte', isActive: false });
      await component.onSubmit();
      expect(facadeSpy.save).toHaveBeenCalledOnceWith(jasmine.objectContaining({
        firstName: 'Ana', lastName: 'Gil', club: 'Norte', email: '', genderId: '', categoryId: '', isActive: true
      }), undefined);
      expect(component.saved.emit).toHaveBeenCalled();
    });

    it('does not emit saved when the save fails', async () => {
      facadeSpy.save.and.resolveTo(false);
      spyOn(component.saved, 'emit');
      component.form.patchValue({ firstName: 'Ana', lastName: 'Gil' });
      await component.onSubmit();
      expect(component.saved.emit).not.toHaveBeenCalled();
    });

    it('emits cancelled on cancel', () => {
      spyOn(component.cancelled, 'emit');
      component.onCancel();
      expect(component.cancelled.emit).toHaveBeenCalled();
    });
  });

  describe('edit mode', () => {
    beforeEach(() => render(stored));

    it('fills the stored player and waits for a change before enabling update', () => {
      expect(component.form.getRawValue()).toEqual(jasmine.objectContaining({ club: 'Norte', documentId: '301', isActive: true }));
      expect(component.canSubmit).toBeFalse();
      component.form.get('club')!.setValue('Sur');
      component.form.markAsDirty();
      expect(component.canSubmit).toBeTrue();
    });

    it('shows the status toggle and sends the chosen status with the player id', async () => {
      expect((fixture.nativeElement as HTMLElement).querySelector('app-active-toggle')).not.toBeNull();
      component.form.get('isActive')!.setValue(false);
      component.form.markAsDirty();
      await component.onSubmit();
      expect(facadeSpy.save).toHaveBeenCalledOnceWith(jasmine.objectContaining({ isActive: false }), 'p1');
    });
  });
});
