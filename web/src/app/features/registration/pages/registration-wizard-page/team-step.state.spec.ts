import { TeamStepState, teamCounterText } from './team-step.state';
import { TeamSize } from './wizard-facade.service';
import { ES_TRANSLATIONS } from '../../../../core/i18n/i18n.es';
import { PublicPlayerMatch } from '../../../../core/models';

const juana: PublicPlayerMatch = { id: 'p-1', displayName: 'Juana Pérez', clubName: null, categoryName: null, genderKey: null };
const rosa: PublicPlayerMatch = { id: 'p-2', displayName: 'Rosa Gil', clubName: null, categoryName: null, genderKey: null };
const es = (key: string) => ES_TRANSLATIONS[key];

describe('TeamStepState (teams S2)', () => {
  let size: TeamSize;
  let state: TeamStepState;

  beforeEach(() => {
    size = { min: 1, max: 2 };
    state = new TeamStepState(() => size);
  });

  it('has no team while searching, the chosen one once picked, and the new one while creating', () => {
    expect(state.draft()).toBeNull();

    state.chooseTeam({ id: 't-1', name: 'Los Pumas', memberCount: 12, alreadyRegistered: false });
    expect(state.mode()).toBe('selected');
    expect(state.draft()).toEqual({ kind: 'existing', team: { id: 't-1', name: 'Los Pumas', memberCount: 12, alreadyRegistered: false } });

    state.createTeam();
    state.name.setValue('Los Tigres');
    expect(state.draft()).toEqual({ kind: 'new', name: 'Los Tigres', members: [] });

    state.searchTeam();
    expect(state.draft()).toBeNull();
  });

  it('never picks a team already registered in the tournament', () => {
    state.chooseTeam({ id: 't-2', name: 'Pumitas', memberCount: 9, alreadyRegistered: true });
    expect(state.mode()).toBe('search');
  });

  it('numbers members by position, refuses the same player twice and stops at the maximum', () => {
    state.createTeam();
    state.addChosen(juana);
    state.addChosen(juana);
    expect(state.members().map(m => m.slotNumber)).toEqual([1]);
    expect(state.excludedIds()).toEqual(['p-1']);

    state.addChosen(rosa);
    expect(state.full()).toBeTrue();
    state.openManual();
    state.memberForm.setValue({ firstName: 'Bea', lastName: 'Paz', email: '', documentId: '', birthDate: '', genderId: '', categoryId: '' });
    expect(state.addTyped()).toBeFalse();
    expect(state.members().length).toBe(2);

    state.removeMember(1);
    expect(state.members().map(m => [m.slotNumber, m.chosen?.id])).toEqual([[1, 'p-2']]);
  });

  it('adds a typed member only with valid data, then clears the form for the next one', () => {
    state.createTeam();
    state.openManual();
    state.memberForm.patchValue({ firstName: 'Bea' });
    expect(state.addTyped()).toBeFalse();
    expect(state.memberFieldError('lastName', 'required')).toBeTrue();

    state.memberForm.patchValue({ lastName: 'Paz', email: 'bea@club.test' });
    expect(state.addTyped()).toBeTrue();
    expect(state.members()[0]).toEqual(jasmine.objectContaining({ slotNumber: 1, chosen: null, firstName: 'Bea', lastName: 'Paz', email: 'bea@club.test' }));
    expect(state.adder()).toBe('search');
    expect(state.memberForm.getRawValue().firstName).toBe('');
    expect(state.memberFieldError('lastName', 'required')).toBeFalse();
  });

  it('words the counter by the tournament limits', () => {
    const t = (key: string) => es(key);
    expect(teamCounterText(3, { min: 5, max: 11 }, t)).toBe('3 de 5–11 integrantes');
    expect(teamCounterText(3, { min: 5, max: 5 }, t)).toBe('3 de 5 integrantes');
    expect(teamCounterText(3, { min: 1, max: null }, t)).toBe('3 integrantes (mínimo 1)');
  });
});
