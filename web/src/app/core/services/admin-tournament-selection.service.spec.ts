import { TestBed } from '@angular/core/testing';
import { AdminTournamentSelectionService, storageKey } from './admin-tournament-selection.service';

describe('AdminTournamentSelectionService', () => {
  let service: AdminTournamentSelectionService;

  beforeEach(() => {
    service = TestBed.inject(AdminTournamentSelectionService);
    ['org-1', 'org-2', null].forEach(org => localStorage.removeItem(storageKey('registrations', org)));
  });

  afterEach(() => ['org-1', 'org-2', null].forEach(org => localStorage.removeItem(storageKey('registrations', org))));

  it('remembers the last tournament per screen and organization', () => {
    service.remember('registrations', 'org-1', 't-1');
    service.remember('registrations', 'org-2', 't-9');

    expect(service.remembered('registrations', 'org-1')).toBe('t-1');
    expect(service.remembered('registrations', 'org-2')).toBe('t-9');
    expect(service.remembered('draw', 'org-1')).toBeNull();
    expect(service.remembered('registrations', null)).toBeNull();
  });

  it('forgets the tournament when the selection is cleared', () => {
    service.remember('registrations', 'org-1', 't-1');
    service.remember('registrations', 'org-1', null);

    expect(service.remembered('registrations', 'org-1')).toBeNull();
  });

  it('remembers nothing when the storage refuses', () => {
    spyOn(Storage.prototype, 'setItem').and.throwError('QuotaExceededError');
    spyOn(Storage.prototype, 'getItem').and.throwError('SecurityError');

    expect(() => service.remember('registrations', 'org-1', 't-1')).not.toThrow();
    expect(service.remembered('registrations', 'org-1')).toBeNull();
  });
});
