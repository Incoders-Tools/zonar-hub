import { TestBed, discardPeriodicTasks, fakeAsync, tick } from '@angular/core/testing';
import { ContactTarget, ParticipantDraft, TeamDraft, WizardFacadeService } from './wizard-facade.service';
import { PublicTournamentService } from '../../../../core/services/public-tournament.service';
import {
  ApiPublicRegistrationRepository,
  PUBLIC_REGISTRATION_ERRORS
} from '../../../../core/repositories/api/api-public-registration.repository';
import { ApiCategoryRepository } from '../../../../core/repositories/api/api-category.repository';
import { ApiGenderRepository } from '../../../../core/repositories/api/api-gender.repository';
import { Category, Gender, PublicPlayerMatch, PublicRegistrationInfo, PublicRegistrationResult, PublicTournament } from '../../../../core/models';
import { buildPublicTournament } from '../../../../core/models/public-tournament.testing';
import { buildPublicRegistrationInfo } from '../../../../core/models/public-registration.testing';

const categories: Category[] = [3, 4, 6].map(level =>
  ({ id: `c-${level}`, name: `Level ${level}`, shortName: '', key: `level-${level}`, level, isActive: true, sortOrder: level, createdAt: '', updatedAt: '' }));
/** Contract seeds: Mixto applies to tournaments only, Sin definir to players only. */
const genders: Gender[] = ([
  ['g-female', 'female', true, true], ['g-male', 'male', true, true],
  ['g-mixed', 'mixed', false, true], ['g-unspecified', 'unspecified', true, false]
] as const).map(([id, key, appliesToPlayers, appliesToTournaments]) =>
  ({ id, name: key, key, isActive: true, sortOrder: 1, appliesToPlayers, appliesToTournaments, createdAt: '', updatedAt: '' }));

const draft = (overrides: Partial<ParticipantDraft> = {}): ParticipantDraft => ({
  slotNumber: 1, chosen: null, firstName: 'Ana', lastName: 'Gil', email: '', phone: '', documentId: '', birthDate: '',
  genderId: 'g-female', categoryId: 'c-4', club: '', ...overrides
});

/** A player chosen from the public search: its typed fields stay empty. */
const chosen = (slotNumber: number, match: Partial<PublicPlayerMatch> = {}): ParticipantDraft => ({
  ...draft({ slotNumber, firstName: '', lastName: '', genderId: '', categoryId: '' }),
  chosen: { id: `p-${slotNumber}`, displayName: `Player ${slotNumber}`, clubName: null, categoryName: 'Level 4', genderKey: 'female', ...match }
});

const EMAIL: ContactTarget = { kind: 'email', email: 'contact@club.test' };
const JUANA: ContactTarget = { kind: 'player', playerId: 'p-1', maskedEmail: 'j•••@gmail.com' };

const pending: PublicRegistrationResult = { reference: 'reg-1', status: 'pending', payment: { status: 'pending', amount: 20000 } };

describe('WizardFacadeService', () => {
  let facade: WizardFacadeService;
  let repository: jasmine.SpyObj<ApiPublicRegistrationRepository>;
  let tournament: PublicTournament | null;
  let info: PublicRegistrationInfo;

  const slots = (genderId: string | null, categoryId: string | null, extra: Partial<PublicRegistrationInfo['slots'][0]> = {}) =>
    [1, 2].map(slotNumber => ({ slotNumber, label: null, required: true, genderId, categoryId, minAge: null, maxAge: null, ...extra }));

  beforeEach(() => {
    tournament = buildPublicTournament();
    info = buildPublicRegistrationInfo({ slots: slots('g-female', 'c-4') });
    repository = jasmine.createSpyObj<ApiPublicRegistrationRepository>('ApiPublicRegistrationRepository',
      ['getInfo', 'requestCode', 'submit', 'getConfirmedPairs', 'searchPlayers', 'searchTeams']);
    repository.getInfo.and.callFake(() => Promise.resolve(info));
    repository.requestCode.and.resolveTo({ expiresInSeconds: 900, resendAfterSeconds: 60 });
    repository.submit.and.resolveTo(pending);
    repository.searchPlayers.and.resolveTo([]);
    repository.searchTeams.and.resolveTo([]);

    TestBed.configureTestingModule({
      providers: [
        WizardFacadeService,
        { provide: PublicTournamentService, useValue: { getBySlug: () => Promise.resolve(tournament) } },
        { provide: ApiPublicRegistrationRepository, useValue: repository },
        { provide: ApiCategoryRepository, useValue: { getAll: () => Promise.resolve(categories) } },
        { provide: ApiGenderRepository, useValue: { getAll: () => Promise.resolve(genders) } }
      ]
    });
    facade = TestBed.inject(WizardFacadeService);
  });

  describe('load', () => {
    it('loads the tournament and its registration info by slug from the public API only', async () => {
      await facade.load('open-norte-abc123');

      expect(repository.getInfo).toHaveBeenCalledWith('open-norte-abc123');
      expect(facade.state()).toBe('ready');
      expect(facade.tournament()?.name).toBe('Open Norte');
      expect(facade.slots().map(s => s.slotNumber)).toEqual([1, 2]);
      expect(facade.categories()).toEqual(categories);
    });

    it('asks for availability unless the registration info turns it off (polish S5)', async () => {
      await facade.load('open-norte-abc123');
      expect(facade.availabilityRequested()).toBeTrue();

      info = buildPublicRegistrationInfo({ availabilityRequested: false });
      await facade.load('open-norte-abc123');
      expect(facade.availabilityRequested()).toBeFalse();
    });

    it('is not found when the tournament or its registration is not public', async () => {
      tournament = null;
      await facade.load('gone');
      expect(facade.state()).toBe('notFound');
    });

    it('is closed with the window reason when the registration is not open', async () => {
      info = buildPublicRegistrationInfo({ state: 'notStarted', isOpen: false });
      await facade.load('open-norte-abc123');

      expect(facade.state()).toBe('closed');
      expect(facade.closedMessageKey()).toBe('registration.public.closed.notStarted');
    });

    it('shows the load error with its translated key', async () => {
      repository.getInfo.and.rejectWith(new Error('common.networkUnavailable'));
      await facade.load('open-norte-abc123');

      expect(facade.state()).toBe('error');
      expect(facade.loadErrorKey()).toBe('common.networkUnavailable');
    });
  });

  describe('pre-check (D3 + L8 mirror, server decides)', () => {
    beforeEach(() => facade.load('open-norte-abc123'));

    it('accepts typed participants that meet the slot rules within the category tolerance', () => {
      const result = facade.validate([draft(), draft({ slotNumber: 2, firstName: 'Bea', categoryId: 'c-3' })]);
      expect(result.valid).toBeTrue();
    });

    it('flags a gender mismatch and a category beyond the tolerance on their slot', () => {
      const result = facade.validate([draft({ genderId: 'g-male' }), draft({ slotNumber: 2, categoryId: 'c-6' })]);

      expect(result.valid).toBeFalse();
      expect(result.slotErrors[1]).toContain('validation.eligibility.genderMismatch');
      expect(result.slotErrors[2]).toContain('validation.eligibility.categoryOutOfRange');
    });

    it('rejects missing data that a rule needs (L8) and asks to complete it', () => {
      const result = facade.validate([draft({ genderId: '' }), draft({ slotNumber: 2, categoryId: '' })]);

      expect(result.slotErrors[1]).toEqual(['validation.eligibility.genderMismatch', 'validation.eligibility.missingGender']);
      expect(result.slotErrors[2]).toContain('validation.eligibility.missingCategory');
    });

    it('lets the mixed gender admit any player', async () => {
      info = buildPublicRegistrationInfo({ slots: slots('g-mixed', null) });
      await facade.load('open-norte-abc123');

      expect(facade.validate([draft({ genderId: 'g-male' }), draft({ slotNumber: 2, genderId: '' })]).valid).toBeTrue();
    });

    it('checks the age limits against the birth date', async () => {
      info = buildPublicRegistrationInfo({ slots: slots(null, null, { minAge: 40 }) });
      await facade.load('open-norte-abc123');

      const result = facade.validate([draft({ birthDate: '2010-01-01' }), draft({ slotNumber: 2, birthDate: '' })]);
      expect(result.slotErrors[1]).toEqual(['validation.eligibility.ageOutOfRange']);
      expect(result.slotErrors[2]).toEqual(['validation.eligibility.ageOutOfRange', 'validation.eligibility.missingBirthDate']);
    });

    it('requires every required slot to be filled', () => {
      const result = facade.validate([draft(), draft({ slotNumber: 2, firstName: '', lastName: '' })]);

      expect(result.valid).toBeFalse();
      expect(result.structureErrors).toEqual(['validation.eligibility.slotRequired']);
    });

    it('admits an unspecified gender in a female slot and marks that slot for organizer review', () => {
      const result = facade.validate([draft({ genderId: 'g-unspecified' }), draft({ slotNumber: 2, firstName: 'Bea' })]);

      expect(result.valid).toBeTrue();
      expect(result.slotErrors).toEqual({});
      expect(result.genderReviewSlots).toEqual([1]);
    });

    it('needs no review for an unspecified gender in a mixed tournament', async () => {
      info = buildPublicRegistrationInfo({ slots: slots('g-mixed', null) });
      await facade.load('open-norte-abc123');

      expect(facade.validate([draft({ genderId: 'g-unspecified' }), draft({ slotNumber: 2 })]).genderReviewSlots).toEqual([]);
    });

    it('uses the tournament category tolerance of the registration info: 0 admits only the slot category', async () => {
      info = buildPublicRegistrationInfo({ slots: slots('g-female', 'c-4'), categoryTolerance: 0 });
      await facade.load('open-norte-abc123');

      const result = facade.validate([draft(), draft({ slotNumber: 2, firstName: 'Bea', categoryId: 'c-3' })]);
      expect(result.slotErrors[1]).toBeUndefined();
      expect(result.slotErrors[2]).toEqual(['validation.eligibility.categoryOutOfRange']);
      expect(facade.categoryOptions(info.slots[0]).map(c => c.id)).toEqual(['c-4']);
    });

    it('checks a chosen player by its public gender key and category name', () => {
      expect(facade.validate([chosen(1), chosen(2)]).valid).toBeTrue();

      const result = facade.validate([chosen(1, { genderKey: 'male' }), chosen(2, { categoryName: 'Level 6' })]);
      expect(result.slotErrors[1]).toEqual(['validation.eligibility.genderMismatch']);
      expect(result.slotErrors[2]).toEqual(['validation.eligibility.categoryOutOfRange']);
    });

    it('leaves to the server the rules the public data of a chosen player cannot prove', async () => {
      info = buildPublicRegistrationInfo({ slots: slots('g-female', 'c-4', { minAge: 40 }) });
      await facade.load('open-norte-abc123');

      const result = facade.validate([chosen(1, { genderKey: null, categoryName: null }), chosen(2, { categoryName: 'Unknown' })]);
      expect(result.valid).toBeTrue();
    });

    it('flags the same chosen player in two slots', () => {
      const result = facade.validate([chosen(1, { id: 'p-9' }), chosen(2, { id: 'p-9' })]);
      expect(result.slotErrors[2]).toEqual(['registrations.errors.duplicate_player']);
    });

    it('flags a repeated email or document across participants', () => {
      const result = facade.validate([
        draft({ email: 'ana@club.test' }),
        draft({ slotNumber: 2, firstName: 'Bea', email: 'ANA@club.test ' })
      ]);
      expect(result.slotErrors[2]).toContain('registrations.errors.duplicate_player');
    });
  });

  describe('tournament defaults and choices (S7, S4)', () => {
    const slot = (genderId: string | null, categoryId: string | null) =>
      ({ slotNumber: 1, label: null, required: true, genderId, categoryId, minAge: null, maxAge: null });

    it('offers players only the genders that apply to players, including the unspecified one', async () => {
      await facade.load('open-norte-abc123');

      expect(facade.playerGenders().map(g => g.key)).toEqual(['female', 'male', 'unspecified']);
    });

    it('treats a catalog without scopes as applying to players', async () => {
      const unscoped = genders.map(({ appliesToPlayers: _p, appliesToTournaments: _t, ...g }) => g);
      TestBed.inject(ApiGenderRepository).getAll = () => Promise.resolve(unscoped);
      await facade.load('open-norte-abc123');

      expect(facade.playerGenders().length).toBe(4);
    });

    it('preselects the gender and category of the slot rules', async () => {
      await facade.load('open-norte-abc123');

      expect(facade.slotDefaults(slot('g-female', 'c-4'))).toEqual({ genderId: 'g-female', categoryId: 'c-4' });
    });

    it('falls back to the tournament gender and category when the slot has no rule', async () => {
      tournament = buildPublicTournament({ gender: { key: 'male', name: 'Caballeros' }, category: { key: 'level-6', name: 'Level 6', shortName: null } });
      await facade.load('open-norte-abc123');

      expect(facade.slotDefaults(slot(null, null))).toEqual({ genderId: 'g-male', categoryId: 'c-6' });
    });

    it('preselects no gender for a mixed tournament, since mixed is not a player gender', async () => {
      tournament = buildPublicTournament({ gender: { key: 'mixed', name: 'Mixto' }, category: null });
      await facade.load('open-norte-abc123');

      expect(facade.slotDefaults(slot('g-mixed', null))).toEqual({ genderId: '', categoryId: '' });
      expect(facade.slotDefaults(slot(null, null))).toEqual({ genderId: '', categoryId: '' });
    });

    it('limits the choices to what the slot admits: its gender or unspecified, categories within the tolerance', async () => {
      await facade.load('open-norte-abc123');

      expect(facade.genderOptions(slot('g-female', 'c-4')).map(g => g.id)).toEqual(['g-female', 'g-unspecified']);
      expect(facade.categoryOptions(slot('g-female', 'c-4')).map(c => c.id)).toEqual(['c-3', 'c-4']);
      expect(facade.genderOptions(slot('g-mixed', null)).map(g => g.id)).toEqual(['g-female', 'g-male', 'g-unspecified']);
      expect(facade.categoryOptions(slot(null, null)).map(c => c.id)).toEqual(['c-3', 'c-4', 'c-6']);
    });

    it('proposes the distinct participant emails as contact candidates in slot order', async () => {
      await facade.load('open-norte-abc123');

      expect(facade.contactCandidates([
        draft({ email: 'ana@club.test' }),
        draft({ slotNumber: 2, firstName: 'Bea', lastName: 'Paz', email: ' ANA@club.test ' }),
        draft({ slotNumber: 3, firstName: 'Cora', lastName: 'Sol', email: 'cora@club.test' }),
        draft({ slotNumber: 4, firstName: 'Dana', lastName: 'Ruiz', email: '' })
      ])).toEqual([
        { kind: 'email', value: 'ana@club.test', email: 'ana@club.test', name: 'Ana Gil' },
        { kind: 'email', value: 'cora@club.test', email: 'cora@club.test', name: 'Cora Sol' }
      ]);
    });
  });

  describe('player search (S2)', () => {
    it('searches the players of this tournament by slug', async () => {
      const match: PublicPlayerMatch = { id: 'p-1', displayName: 'Juan Pérez', clubName: 'Norte', categoryName: '7ª', genderKey: 'male' };
      repository.searchPlayers.and.resolveTo([match]);
      await facade.load('open-norte-abc123');

      expect(await facade.searchPlayers('pér')).toEqual([match]);
      expect(repository.searchPlayers).toHaveBeenCalledOnceWith('open-norte-abc123', 'pér');
    });

    it('offers no contact for a chosen player without a stored email', async () => {
      await facade.load('open-norte-abc123');

      expect(facade.contactCandidates([chosen(1), draft({ slotNumber: 2, email: 'bea@club.test', firstName: 'Bea' })]))
        .toEqual([{ kind: 'email', value: 'bea@club.test', email: 'bea@club.test', name: 'Bea Gil' }]);
    });

    it('offers a chosen player with a stored email by name and masked email, in slot order (polish S4)', async () => {
      await facade.load('open-norte-abc123');

      expect(facade.contactCandidates([
        draft({ slotNumber: 2, email: 'bea@club.test', firstName: 'Bea' }),
        chosen(1, { displayName: 'Juana Pérez', maskedEmail: 'j•••@gmail.com' })
      ])).toEqual([
        { kind: 'player', value: 'player:p-1', playerId: 'p-1', maskedEmail: 'j•••@gmail.com', name: 'Juana Pérez' },
        { kind: 'email', value: 'bea@club.test', email: 'bea@club.test', name: 'Bea Gil' }
      ]);
    });
  });

  describe('email code', () => {
    beforeEach(() => facade.load('open-norte-abc123'));

    it('sends the code and counts down the resend wait the API returned', fakeAsync(() => {
      void facade.requestCode(EMAIL);
      tick();

      expect(repository.requestCode).toHaveBeenCalledWith('open-norte-abc123', { contactEmail: 'contact@club.test' });
      expect(facade.codeSentTo()).toBe('contact@club.test');
      expect(facade.resendIn()).toBe(60);
      tick(59_000);
      expect(facade.resendIn()).toBe(1);
      tick(1_000);
      expect(facade.resendIn()).toBe(0);
    }));

    it('ignores a second request while the wait runs', fakeAsync(() => {
      void facade.requestCode(EMAIL);
      tick();
      void facade.requestCode(EMAIL);
      tick();

      expect(repository.requestCode).toHaveBeenCalledTimes(1);
      discardPeriodicTasks();
    }));

    it('shows the cooldown message with a countdown on 429 code_cooldown', fakeAsync(() => {
      repository.requestCode.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.codeCooldown));
      void facade.requestCode(EMAIL);
      tick();

      expect(facade.codeErrorKey()).toBe(PUBLIC_REGISTRATION_ERRORS.codeCooldown);
      expect(facade.resendIn()).toBe(60);
      expect(facade.codeSentTo()).toBeNull();
      discardPeriodicTasks();
    }));

    it('sends { playerId } for a chosen player and shows its masked email as the destination (polish S4)', fakeAsync(() => {
      void facade.requestCode(JUANA);
      tick();

      expect(repository.requestCode).toHaveBeenCalledOnceWith('open-norte-abc123', { playerId: 'p-1' });
      expect(facade.codeSentTo()).toBe('j•••@gmail.com');
      discardPeriodicTasks();
    }));

    it('stops offering a chosen player the API refuses as contact (409 contact_player_unavailable)', fakeAsync(() => {
      repository.requestCode.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.contactPlayerUnavailable));
      void facade.requestCode(JUANA);
      tick();

      expect(facade.codeErrorKey()).toBe(PUBLIC_REGISTRATION_ERRORS.contactPlayerUnavailable);
      expect(facade.codeSentTo()).toBeNull();
      expect(facade.state()).toBe('ready');
      expect(facade.contactCandidates([chosen(1, { maskedEmail: 'j•••@gmail.com' })])).toEqual([]);
    }));

    it('switches to the closed state on 409 closed', fakeAsync(() => {
      repository.requestCode.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.closed));
      void facade.requestCode(EMAIL);
      tick();

      expect(facade.state()).toBe('closed');
      expect(facade.closedMessageKey()).toBe(PUBLIC_REGISTRATION_ERRORS.closed);
    }));
  });

  describe('submit', () => {
    const drafts = [draft({ email: 'ana@club.test' }), draft({ slotNumber: 2, firstName: 'Bea', lastName: 'Paz' })];

    beforeEach(() => facade.load('open-norte-abc123'));

    it('posts the trimmed typed participants with empty fields as null and keeps the result', async () => {
      await facade.submit(EMAIL, '123456', [{ ...drafts[0], firstName: ' Ana ' }, drafts[1]], true);

      expect(repository.submit).toHaveBeenCalledOnceWith('open-norte-abc123', {
        contactEmail: 'contact@club.test',
        code: '123456',
        publicNameConsent: true,
        participants: [
          { slotNumber: 1, firstName: 'Ana', lastName: 'Gil', email: 'ana@club.test', phone: null, documentId: null,
            birthDate: null, genderId: 'g-female', categoryId: 'c-4', club: null },
          { slotNumber: 2, firstName: 'Bea', lastName: 'Paz', email: null, phone: null, documentId: null,
            birthDate: null, genderId: 'g-female', categoryId: 'c-4', club: null }
        ],
        availability: null
      });
      expect(facade.result()).toEqual(pending);
    });

    it('submits contactPlayerId for a chosen contact player and the availability windows sorted (polish S4, S5)', async () => {
      await facade.submit(JUANA, '123456', drafts, false, {
        kind: 'unavailable',
        windows: [{ date: '2099-11-21', start: '18:00', end: '23:00' }, { date: '2099-11-20', start: '08:00', end: '12:00' }]
      });

      const body = repository.submit.calls.mostRecent().args[1];
      expect('contactEmail' in body).toBeFalse();
      expect(body).toEqual(jasmine.objectContaining({
        contactPlayerId: 'p-1',
        availability: {
          kind: 'unavailable',
          windows: [{ date: '2099-11-20', start: '08:00', end: '12:00' }, { date: '2099-11-21', start: '18:00', end: '23:00' }]
        }
      }));
    });

    it('sends availability without windows as null', async () => {
      await facade.submit(EMAIL, '123456', drafts, false, { kind: 'available', windows: [] });
      expect(repository.submit.calls.mostRecent().args[1].availability).toBeNull();
    });

    it('drops a refused contact player on submit and keeps the form', async () => {
      repository.submit.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.contactPlayerUnavailable));
      await facade.submit(JUANA, '123456', drafts, false);

      expect(facade.submitErrorKey()).toBe(PUBLIC_REGISTRATION_ERRORS.contactPlayerUnavailable);
      expect(facade.unavailableContactPlayers()).toEqual(['p-1']);
      expect(facade.state()).toBe('ready');
    });

    it('posts a chosen player as { slotNumber, playerId } next to a typed one', async () => {
      await facade.submit(EMAIL, '123456', [chosen(1, { id: 'p-7' }), drafts[1]], false);

      expect(repository.submit.calls.mostRecent().args[1].participants).toEqual([
        { slotNumber: 1, playerId: 'p-7' },
        { slotNumber: 2, firstName: 'Bea', lastName: 'Paz', email: null, phone: null, documentId: null,
          birthDate: null, genderId: 'g-female', categoryId: 'c-4', club: null }
      ]);
    });

    it('sends a single request when submit is triggered twice', async () => {
      const first = facade.submit(EMAIL, '123456', drafts, false);
      const second = facade.submit(EMAIL, '123456', drafts, false);
      expect(facade.submitting()).toBeTrue();
      await Promise.all([first, second]);

      expect(repository.submit).toHaveBeenCalledTimes(1);
      expect(facade.submitting()).toBeFalse();
    });

    it('does not send when the pre-check fails', async () => {
      await facade.submit(EMAIL, '123456', [drafts[0]], false);
      expect(repository.submit).not.toHaveBeenCalled();
    });

    it('keeps the form with the translated refusal, such as the generic L9 error', async () => {
      repository.submit.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.participantUnavailable));
      await facade.submit(EMAIL, '123456', drafts, false);

      expect(facade.submitErrorKey()).toBe('public_registrations.errors.participant_unavailable');
      expect(facade.result()).toBeNull();
      expect(facade.state()).toBe('ready');
    });

    it('switches to the not-found state when the tournament stopped being public', async () => {
      repository.submit.and.rejectWith(new Error(PUBLIC_REGISTRATION_ERRORS.notFound));
      await facade.submit(EMAIL, '123456', drafts, false);
      expect(facade.state()).toBe('notFound');
    });
  });

  describe('teams tournament (teams S2, S4)', () => {
    const TEAMS_MODALITY = { key: 'teams', nameEs: 'Equipos', nameEn: 'Teams', namePt: 'Equipes' };
    const pumas = { id: 't-1', name: 'Los Pumas', memberCount: 12, alreadyRegistered: false };
    /** A new team with `count` typed members, each with its own email. */
    const newTeam = (count: number, name = 'Los Pumas'): TeamDraft => ({
      kind: 'new',
      name,
      members: Array.from({ length: count }, (_, i) =>
        draft({ slotNumber: i + 1, firstName: `M${i + 1}`, lastName: 'Gil', email: `m${i + 1}@club.test`, genderId: '', categoryId: '' }))
    });

    beforeEach(async () => {
      tournament = buildPublicTournament({ modality: TEAMS_MODALITY });
      info = buildPublicRegistrationInfo({ slots: [], teamMinMembers: 2, teamMaxMembers: 3 });
      await facade.load('open-norte-abc123');
    });

    it('knows a teams tournament by its modality and reads the team size from the registration info', () => {
      expect(facade.isTeamTournament()).toBeTrue();
      expect(facade.teamSize()).toEqual({ min: 2, max: 3 });
    });

    it('needs at least one member and no upper limit when the tournament sets no size', async () => {
      info = buildPublicRegistrationInfo({ slots: [], teamMinMembers: null, teamMaxMembers: null });
      await facade.load('open-norte-abc123');

      expect(facade.teamSize()).toEqual({ min: 1, max: null });
      expect(facade.validateTeam(newTeam(0)).errors).toEqual(['registration.public.team.errors.team_size_out_of_range']);
      expect(facade.validateTeam(newTeam(30)).valid).toBeTrue();
    });

    it('is not a teams tournament for a pairs modality', async () => {
      tournament = buildPublicTournament();
      await facade.load('open-norte-abc123');
      expect(facade.isTeamTournament()).toBeFalse();
    });

    it('searches the circuit teams through the public repository', async () => {
      repository.searchTeams.and.resolveTo([pumas]);
      expect(await facade.searchTeams('pum')).toEqual([pumas]);
      expect(repository.searchTeams).toHaveBeenCalledOnceWith('open-norte-abc123', 'pum');
    });

    it('pre-checks the team: chosen or created, the name, the size within min and max, no member twice', () => {
      expect(facade.validateTeam(null)).toEqual(
        { valid: false, errors: ['registration.public.team.errors.missing'], memberErrors: {} });
      expect(facade.validateTeam({ kind: 'existing', team: pumas }).valid).toBeTrue();
      expect(facade.validateTeam({ kind: 'existing', team: { ...pumas, alreadyRegistered: true } }).errors)
        .toEqual(['registration.public.team.errors.team_already_registered']);

      expect(facade.validateTeam(newTeam(2)).valid).toBeTrue();
      expect(facade.validateTeam(newTeam(3)).valid).toBeTrue();
      expect(facade.validateTeam(newTeam(1)).errors).toEqual(['registration.public.team.errors.team_size_out_of_range']);
      expect(facade.validateTeam(newTeam(4)).errors).toEqual(['registration.public.team.errors.team_size_out_of_range']);
      expect(facade.validateTeam(newTeam(2, '  ')).errors).toEqual(['registration.public.team.errors.nameRequired']);
      expect(facade.validateTeam(newTeam(2, 'x'.repeat(101))).errors).toEqual(['registration.public.team.errors.nameTooLong']);

      const three = newTeam(3) as Extract<TeamDraft, { kind: 'new' }>;
      const twice: TeamDraft = { ...three, members: three.members.map((m, i) => i === 2 ? { ...m, email: 'M1@club.test ' } : m) };
      const sameChosen: TeamDraft = { kind: 'new', name: 'Los Pumas', members: [chosen(1, { id: 'p-9' }), chosen(2, { id: 'p-9' })] };
      expect(facade.validateTeam(twice)).toEqual(
        { valid: false, errors: [], memberErrors: { 3: ['registrations.errors.duplicate_player'] } });
      expect(facade.validateTeam(sameChosen).memberErrors).toEqual({ 2: ['registrations.errors.duplicate_player'] });
    });

    it('offers the chosen members with a stored email (masked) and the typed member emails as contacts', () => {
      const team: TeamDraft = {
        kind: 'new', name: 'Los Pumas',
        members: [chosen(1, { id: 'p-1', displayName: 'Juana Pérez', maskedEmail: 'j•••@gmail.com' }), chosen(2, { maskedEmail: null }),
          draft({ slotNumber: 3, firstName: 'Bea', lastName: 'Gil', email: 'Bea@Club.test' })]
      };

      expect(facade.teamContactCandidates(team)).toEqual([
        { kind: 'player', value: 'player:p-1', playerId: 'p-1', maskedEmail: 'j•••@gmail.com', name: 'Juana Pérez' },
        { kind: 'email', value: 'bea@club.test', email: 'bea@club.test', name: 'Bea Gil' }
      ]);
      // A circuit team lists no members publicly: the visitor types the contact address.
      expect(facade.teamContactCandidates({ kind: 'existing', team: pumas })).toEqual([]);
      expect(facade.teamContactCandidates(null)).toEqual([]);
    });

    it('submits a circuit team as team { teamId } with no participants', async () => {
      await facade.submitTeam(EMAIL, '123456', { kind: 'existing', team: pumas }, true);

      expect(repository.submit).toHaveBeenCalledOnceWith('open-norte-abc123', {
        contactEmail: 'contact@club.test',
        code: '123456',
        participants: [],
        team: { teamId: 't-1' },
        publicNameConsent: true,
        availability: null
      });
      expect(facade.result()).toEqual(pending);
    });

    it('submits a new team with its trimmed name, chosen members by id and typed members with their data', async () => {
      const team: TeamDraft = {
        kind: 'new', name: ' Los Pumas ',
        members: [chosen(1, { id: 'p-1', maskedEmail: 'j•••@gmail.com' }), draft({ slotNumber: 2, firstName: ' Bea ', lastName: 'Paz', genderId: '', categoryId: '' })]
      };
      await facade.submitTeam(JUANA, '123456', team, false);

      const body = repository.submit.calls.mostRecent().args[1];
      expect('contactEmail' in body).toBeFalse();
      expect(body).toEqual(jasmine.objectContaining({ contactPlayerId: 'p-1', participants: [] }));
      expect(body.team).toEqual({
        name: 'Los Pumas',
        members: [
          { playerId: 'p-1' },
          { slotNumber: 2, firstName: 'Bea', lastName: 'Paz', email: null, phone: null, documentId: null, birthDate: null,
            genderId: null, categoryId: null, club: null }
        ]
      });
    });

    it('sends nothing for a team that fails the pre-check or a contact player who is not a member', async () => {
      await facade.submitTeam(EMAIL, '123456', newTeam(1), false);
      await facade.submitTeam(EMAIL, '123456', null, false);
      await facade.submitTeam(JUANA, '123456', newTeam(2), false);
      await facade.submitTeam(JUANA, '123456', { kind: 'existing', team: pumas }, false);

      expect(repository.submit).not.toHaveBeenCalled();
    });

    it('keeps the team with the translated refusal, such as a taken team name', async () => {
      repository.submit.and.rejectWith(new Error('registration.public.team.errors.name_taken'));
      await facade.submitTeam(EMAIL, '123456', newTeam(2), false);

      expect(facade.submitErrorKey()).toBe('registration.public.team.errors.name_taken');
      expect(facade.result()).toBeNull();
      expect(facade.state()).toBe('ready');
    });
  });
});
