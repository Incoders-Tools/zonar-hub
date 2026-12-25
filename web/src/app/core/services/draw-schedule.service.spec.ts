import { TestBed } from '@angular/core/testing';
import { DrawScheduleService } from './draw-schedule.service';
import { ApiTournamentScheduleRepository } from '../repositories/api/api-tournament-schedule.repository';
import { ApiTournamentAdminRepository } from '../repositories/api/api-tournament-admin.repository';
import { ScheduleEntry } from '../models';

function entry(matchId: string, overrides: Partial<ScheduleEntry> = {}): ScheduleEntry {
  return { matchId, courtId: 'court-1', date: '2030-12-06', start: '09:00', end: '10:30', locked: false, ...overrides };
}

describe('DrawScheduleService', () => {
  let service: DrawScheduleService;
  let repository: jasmine.SpyObj<ApiTournamentScheduleRepository>;

  beforeEach(async () => {
    repository = jasmine.createSpyObj<ApiTournamentScheduleRepository>('ApiTournamentScheduleRepository',
      ['getSlots', 'saveSlots', 'getSchedule', 'generate', 'updateMatch', 'unscheduleMatch']);
    repository.getSlots.and.resolveTo([]);
    repository.getSchedule.and.resolveTo({ items: [entry('KO-R1-M1')], unplaced: [{ matchId: 'KO-R1-M2', reason: 'no_slot' }] });
    TestBed.configureTestingModule({
      providers: [
        DrawScheduleService,
        { provide: ApiTournamentScheduleRepository, useValue: repository },
        { provide: ApiTournamentAdminRepository, useValue: jasmine.createSpyObj('ApiTournamentAdminRepository', ['update']) }
      ]
    });
    service = TestBed.inject(DrawScheduleService);
    await service.load('t-1');
  });

  it('replaces the moved match entry, takes it off the unplaced list and keeps its warnings until the next generation', async () => {
    repository.updateMatch.and.resolveTo({ entry: entry('KO-R1-M2', { start: '11:00', end: '' }), warnings: ['court_busy'] });

    const warnings = await service.updateMatch('KO-R1-M2', { courtId: 'court-1', date: '2030-12-06', start: '11:00', locked: true }, 60);

    expect(warnings).toEqual(['court_busy']);
    // An answer without an end gets start + duration
    expect(service.schedule().items.find(item => item.matchId === 'KO-R1-M2')?.end).toBe('12:00');
    expect(service.schedule().unplaced).toEqual([]);
    expect(service.warnings().get('KO-R1-M2')).toEqual(['court_busy']);

    repository.generate.and.resolveTo({ items: [], unplaced: [] });
    await service.generate(true);
    expect(service.warnings().size).toBe(0);
  });

  it('removes an unscheduled match from the schedule', async () => {
    repository.unscheduleMatch.and.resolveTo();
    await service.unscheduleMatch('KO-R1-M1');
    expect(repository.unscheduleMatch).toHaveBeenCalledOnceWith('t-1', 'KO-R1-M1');
    expect(service.schedule().items).toEqual([]);
  });

  it('keeps the schedule when a write fails', async () => {
    repository.updateMatch.and.rejectWith(new Error('schedule.errors.unexpected'));
    await expectAsync(service.updateMatch('KO-R1-M1', { courtId: 'court-2', date: '2030-12-06', start: '18:00', locked: true }, 90))
      .toBeRejectedWithError('schedule.errors.unexpected');
    expect(service.schedule().items).toEqual([entry('KO-R1-M1')]);
  });
});
