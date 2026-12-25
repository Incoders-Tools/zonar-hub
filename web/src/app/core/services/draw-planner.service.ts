import { Injectable, computed, inject, signal } from '@angular/core';
import {
  DrawCourt,
  DrawParticipant,
  ScoringKind,
  Tournament,
  TournamentDraw,
  TournamentDrawMatchResultRequest,
  TournamentDrawRequest,
  tournamentDrawHasResults
} from '../models';
import { ApiTournamentAdminRepository } from '../repositories/api/api-tournament-admin.repository';
import { ApiTournamentDrawRepository } from '../repositories/api/api-tournament-draw.repository';
import { ApiRegistrationRepository } from '../repositories/api/api-registration.repository';
import { TournamentDisplayNamesService, withTournamentDisplayNames } from './tournament-display-names.service';

/** Court list of the result dialog: not requested yet, loading, loaded (possibly empty) or failed. */
export type DrawCourtsStatus = 'idle' | 'loading' | 'ready' | 'error';

/**
 * State of the admin draw page (D9) for one tournament: the tournament, its stored draw (D1: at most one, draft or
 * published) and the last unsaved preview. Provided by the page, so each visit starts clean.
 *
 * The courts eligible for results (D13) load on first use and stay cached for the tournament (`loadCourts`).
 * The confirmed registrations are read as draw participants on demand (`loadConfirmedParticipants`, S4).
 *
 * Write methods update the state and reject with an `Error` whose message is a translation key; the page turns it
 * into a notification.
 */
@Injectable()
export class DrawPlannerService {
  private readonly drawRepository = inject(ApiTournamentDrawRepository);
  private readonly tournamentRepository = inject(ApiTournamentAdminRepository);
  private readonly registrationRepository = inject(ApiRegistrationRepository);
  private readonly displayNames = inject(TournamentDisplayNamesService);

  private readonly tournamentIdState = signal<string | null>(null);
  private readonly tournamentState = signal<Tournament | null>(null);
  private readonly drawState = signal<TournamentDraw | null>(null);
  private readonly previewState = signal<TournamentDraw | null>(null);
  private readonly loadingState = signal(false);
  private readonly errorState = signal<string | null>(null);
  private readonly courtsState = signal<DrawCourt[]>([]);
  private readonly courtsStatusState = signal<DrawCourtsStatus>('idle');
  private readonly sportScoringKindState = signal<ScoringKind>('sets');
  /** Tournament the cached courts belong to. */
  private courtsTournamentId: string | null = null;

  readonly tournament = this.tournamentState.asReadonly();
  /** The stored draw, or null when the tournament has none yet. */
  readonly draw = this.drawState.asReadonly();
  /** The last generated preview that is not saved yet. */
  readonly preview = this.previewState.asReadonly();
  readonly loading = this.loadingState.asReadonly();
  /** Translation key of the last load failure, or null. */
  readonly error = this.errorState.asReadonly();
  readonly courts = this.courtsState.asReadonly();
  readonly courtsStatus = this.courtsStatusState.asReadonly();
  /** Scoring kind of the tournament sport (S3), the default of a new draw; `sets` when the catalog is unavailable. */
  readonly sportScoringKind = this.sportScoringKindState.asReadonly();

  readonly hasResults = computed(() => tournamentDrawHasResults(this.drawState()));
  /** The draw shown in the page: the unsaved preview first, else the stored draw. */
  readonly shownDraw = computed(() => this.previewState() ?? this.drawState());

  async load(tournamentId: string): Promise<void> {
    this.tournamentIdState.set(tournamentId);
    if (this.courtsTournamentId !== tournamentId) {
      this.courtsTournamentId = null;
      this.courtsState.set([]);
      this.courtsStatusState.set('idle');
    }
    this.loadingState.set(true);
    this.errorState.set(null);
    this.previewState.set(null);
    try {
      // The modality key picks the default participation format, so the tournament gets its catalog names first.
      const [tournament, draw, lookups] = await Promise.all([
        this.tournamentRepository.getById(tournamentId),
        this.drawRepository.get(tournamentId),
        this.displayNames.loadLookups()
      ]);
      this.tournamentState.set(tournament ? withTournamentDisplayNames(tournament, lookups) : null);
      this.sportScoringKindState.set(lookups.sports?.find(sport => sport.id === tournament?.sportId)?.scoringKind ?? 'sets');
      this.drawState.set(draw);
    } catch (error) {
      this.errorState.set(error instanceof Error ? error.message : 'common.unexpectedError');
      this.tournamentState.set(null);
      this.drawState.set(null);
    } finally {
      this.loadingState.set(false);
    }
  }

  /**
   * Loads the tournament's eligible courts once: later calls reuse the cache (or the running request); only a
   * failed load is retried. Never rejects: a failure sets `courtsStatus` to `error`.
   */
  async loadCourts(): Promise<void> {
    const tournamentId = this.requireTournamentId();
    const status = this.courtsStatusState();
    if (this.courtsTournamentId === tournamentId && (status === 'loading' || status === 'ready')) return;

    this.courtsTournamentId = tournamentId;
    this.courtsStatusState.set('loading');
    try {
      const courts = await this.drawRepository.getCourts(tournamentId);
      if (this.courtsTournamentId !== tournamentId) return;
      this.courtsState.set(courts);
      this.courtsStatusState.set('ready');
    } catch {
      if (this.courtsTournamentId !== tournamentId) return;
      this.courtsState.set([]);
      this.courtsStatusState.set('error');
    }
  }

  /** Confirmed registrations of the tournament in creation order (D5: id = registration id, members in slot order). */
  async loadConfirmedParticipants(): Promise<DrawParticipant[]> {
    return this.registrationRepository.getDrawParticipants(this.requireTournamentId());
  }

  async generatePreview(request: TournamentDrawRequest): Promise<TournamentDraw> {
    const preview = await this.drawRepository.preview(this.requireTournamentId(), request);
    this.previewState.set(preview);
    return preview;
  }

  async saveDraft(request: TournamentDrawRequest): Promise<TournamentDraw> {
    const draw = await this.drawRepository.saveDraft(this.requireTournamentId(), request);
    this.drawState.set(draw);
    this.previewState.set(null);
    return draw;
  }

  async publish(): Promise<TournamentDraw> {
    const draw = await this.drawRepository.publish(this.requireTournamentId());
    this.drawState.set(draw);
    return draw;
  }

  async unpublish(): Promise<TournamentDraw> {
    const draw = await this.drawRepository.unpublish(this.requireTournamentId());
    this.drawState.set(draw);
    return draw;
  }

  async delete(): Promise<void> {
    await this.drawRepository.delete(this.requireTournamentId());
    this.drawState.set(null);
    this.previewState.set(null);
  }

  /** Records, replaces or clears one match result (F3); the stored draw becomes the re-resolved draw of the API. */
  async saveMatchResult(matchId: string, result: TournamentDrawMatchResultRequest): Promise<TournamentDraw> {
    const draw = await this.drawRepository.saveMatchResult(this.requireTournamentId(), matchId, result);
    this.drawState.set(draw);
    return draw;
  }

  discardPreview(): void {
    this.previewState.set(null);
  }

  private requireTournamentId(): string {
    const id = this.tournamentIdState();
    if (!id) {
      throw new Error('common.notFound');
    }
    return id;
  }
}
