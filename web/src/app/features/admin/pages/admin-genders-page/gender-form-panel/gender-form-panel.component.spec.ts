import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { signal } from '@angular/core';
import { GenderFormPanelComponent } from './gender-form-panel.component';
import { GenderFacadeService } from '../gender-facade.service';
import { AuthService } from '../../../../../core/auth/auth.service';
import { Gender } from '../../../../../core/models';

const mixed: Gender = {
  id: 'g-mixed', name: 'Mixto', key: 'mixed', isActive: true, sortOrder: 3,
  appliesToPlayers: false, appliesToTournaments: true, createdAt: '2026-01-01', updatedAt: '2026-01-01'
};

describe('GenderFormPanelComponent scopes (S4)', () => {
  let fixture: ComponentFixture<GenderFormPanelComponent>;
  let component: GenderFormPanelComponent;
  let facade: jasmine.SpyObj<GenderFacadeService>;

  async function render(gender: Gender | null): Promise<void> {
    facade = jasmine.createSpyObj<GenderFacadeService>('GenderFacadeService', ['save', 'getExistingKeys'], { genders: signal([mixed]) });
    facade.save.and.resolveTo(true);
    facade.getExistingKeys.and.resolveTo(['mixed']);
    await TestBed.configureTestingModule({
      imports: [GenderFormPanelComponent],
      providers: [
        provideNoopAnimations(),
        { provide: GenderFacadeService, useValue: facade },
        { provide: AuthService, useValue: { isSystemAdmin: signal(true) } }
      ]
    }).compileComponents();
    fixture = TestBed.createComponent(GenderFormPanelComponent);
    fixture.componentRef.setInput('gender', gender);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
  }

  const switchInput = (id: string) => (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(`#${id}`)!;

  it('shows both scope switches with their labels, on for a new gender', async () => {
    await render(null);

    expect(switchInput('gender-applies-to-players').checked).toBeTrue();
    expect(switchInput('gender-applies-to-tournaments').checked).toBeTrue();
    const text = (fixture.nativeElement as HTMLElement).querySelector('.gender-form__scopes')!.textContent!;
    expect(text).toContain('Disponible para jugadores');
    expect(text).toContain('Disponible para torneos');
  });

  it('loads the stored scopes of the edited gender', async () => {
    await render(mixed);

    expect(switchInput('gender-applies-to-players').checked).toBeFalse();
    expect(switchInput('gender-applies-to-tournaments').checked).toBeTrue();
    expect(component.canSubmit).toBeFalse();
  });

  it('saves a scope the admin switched, with the other one unchanged', async () => {
    await render(mixed);

    switchInput('gender-applies-to-players').click();
    fixture.detectChanges();
    expect(component.canSubmit).toBeTrue();
    await component.onSubmit();

    expect(facade.save).toHaveBeenCalledOnceWith(
      jasmine.objectContaining({ key: 'mixed', appliesToPlayers: true, appliesToTournaments: true }), 'g-mixed');
  });
});
