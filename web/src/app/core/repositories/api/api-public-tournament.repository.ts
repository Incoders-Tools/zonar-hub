import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { publicRequestContext } from '../../http/public-request.context';
import {
  PublicOrganization,
  PublicScheduleItem,
  PublicScheduleResult,
  PublicTournament,
  PublicTournamentSport,
  matchScheduleOf,
  toMatchSchedule
} from '../../models';
import {
  DrawGoalsScore,
  DrawSetScore,
  TournamentDraw,
  normalizeTournamentDraw,
  toDrawMatchStatus,
  toDrawSide
} from '../../models/tournament-draw.model';
import { extractApiErrorCode } from './api-error.util';

/**
 * Server contract: anonymous, read-only showcase (see API `docs/api/public-tournaments.md`).
 * - GET /api/public/tournaments?limit=N → { items: PublicTournament[] }
 * - GET /api/public/tournaments/{slug}  → PublicTournament, or 404 `public_tournaments.not_found`
 * - GET /api/public/tournaments/{slug}/draw → published draw (D7 public shape, plus `schedule: { date, start, courtName }
 *   | null` per match), or 404 `public_tournaments.not_found` / `public_draws.not_found`
 * - GET /api/public/tournaments/{slug}/schedule → { items: [ { matchId, roundName, date, start, courtName,
 *   participants, result } ] } ordered by date, time and court, once the draw is published (match scheduling S5)
 * Unlike the admin repository it needs no active organization and sends no organization filter;
 * requests carry `PUBLIC_REQUEST`, so no credentials or tenant/organization headers are attached.
 */
type PublicSportDto = Omit<PublicTournamentSport, 'iconSource'> & { iconSource: string | null };
type PublicOrganizationDto = Omit<PublicOrganization, 'links'> & { links?: PublicOrganization['links'] | null };
type PublicTournamentDto = Omit<PublicTournament, 'sport' | 'organization'> & {
  sport: PublicSportDto | null;
  organization: PublicOrganizationDto | null;
};

interface PublicTournamentListResponse {
  items: PublicTournamentDto[];
}

interface PublicScheduleItemDto {
  matchId: string;
  roundName: string | null;
  date: string;
  start: string;
  courtName: string | null;
  participants: (string | null)[] | null;
  result: unknown;
}

interface PublicScheduleResponse {
  items: PublicScheduleItemDto[] | null;
}

@Injectable({ providedIn: 'root' })
export class ApiPublicTournamentRepository {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private get endpoint(): string {
    return `${this.apiBaseUrl}/public/tournaments`;
  }

  async getAll(limit?: number): Promise<PublicTournament[]> {
    try {
      const params = limit === undefined ? undefined : new HttpParams().set('limit', limit);
      const response = await firstValueFrom(
        this.http.get<PublicTournamentListResponse>(this.endpoint, { params, context: publicRequestContext() })
      );
      return response.items.map(dto => this.toModel(dto));
    } catch (error) {
      throw new Error(extractApiErrorCode(error));
    }
  }

  /** Resolves to `undefined` when the slug is unknown or no longer public (API 404). */
  async getBySlug(slug: string): Promise<PublicTournament | undefined> {
    try {
      const dto = await firstValueFrom(
        this.http.get<PublicTournamentDto>(`${this.endpoint}/${encodeURIComponent(slug)}`, {
          context: publicRequestContext()
        })
      );
      return this.toModel(dto);
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        return undefined;
      }
      throw new Error(extractApiErrorCode(error));
    }
  }

  /**
   * Published draw of a public tournament, resolved with its results. Resolves to `null` when the API answers 404:
   * the tournament is not public (`public_tournaments.not_found`) or has no published draw (`public_draws.not_found`).
   */
  async getDraw(slug: string): Promise<TournamentDraw | null> {
    try {
      const dto = await firstValueFrom(
        this.http.get<TournamentDraw>(`${this.endpoint}/${encodeURIComponent(slug)}/draw`, {
          context: publicRequestContext()
        })
      );
      return this.withSchedules(normalizeTournamentDraw(dto));
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        return null;
      }
      throw new Error(extractApiErrorCode(error));
    }
  }

  /**
   * Scheduled matches of the published draw, ordered by date, time and court. Resolves to an empty list when the API
   * answers 404 (no published draw, or the tournament is not public). Rows without a valid date and time are dropped.
   */
  async getSchedule(slug: string): Promise<PublicScheduleItem[]> {
    try {
      const response = await firstValueFrom(
        this.http.get<PublicScheduleResponse>(`${this.endpoint}/${encodeURIComponent(slug)}/schedule`, {
          context: publicRequestContext()
        })
      );
      return (response?.items ?? [])
        .map(dto => this.toScheduleItem(dto))
        .filter((item): item is PublicScheduleItem => item !== null)
        .sort((a, b) => a.date.localeCompare(b.date) || a.start.localeCompare(b.start)
          || (a.courtName ?? '').localeCompare(b.courtName ?? '', undefined, { numeric: true }));
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        return [];
      }
      throw new Error(extractApiErrorCode(error));
    }
  }

  /** Keeps only valid per-match schedules: `schedule` is null when the payload has none or a malformed one. */
  private withSchedules(draw: TournamentDraw): TournamentDraw {
    return {
      ...draw,
      phases: draw.phases.map(phase => ({
        ...phase,
        rounds: phase.rounds.map(round => ({
          ...round,
          matches: round.matches.map(match => ({ ...match, schedule: matchScheduleOf(match) }))
        }))
      }))
    };
  }

  private toScheduleItem(dto: PublicScheduleItemDto): PublicScheduleItem | null {
    const schedule = toMatchSchedule(dto);
    if (!schedule || !dto.matchId) return null;
    return {
      ...schedule,
      matchId: dto.matchId,
      roundName: dto.roundName ?? '',
      participants: (dto.participants ?? []).map(name => (name ?? '').trim()),
      result: this.toScheduleResult(dto.result)
    };
  }

  /** A D7 result object, or plain text; a result still in `scheduled` status is no result. */
  private toScheduleResult(value: unknown): PublicScheduleResult | null {
    if (typeof value === 'string') {
      return value.trim() ? { status: 'completed', sets: [], winnerSide: null, text: value.trim() } : null;
    }
    if (!value || typeof value !== 'object') return null;
    const raw = value as { status?: unknown; sets?: DrawSetScore[] | null; winnerSide?: unknown; goals?: unknown; penalties?: unknown };
    const status = toDrawMatchStatus(raw.status) ?? 'scheduled';
    if (status === 'scheduled') return null;
    const goals = this.toGoals(raw.goals);
    const penalties = this.toGoals(raw.penalties);
    return {
      status,
      sets: (raw.sets ?? []).map(set => ({ home: set.home, away: set.away, tiebreak: set.tiebreak ?? null })),
      winnerSide: toDrawSide(raw.winnerSide),
      // Goals results only (standings statistics S3); omitted otherwise, so set results keep their shape.
      ...(goals ? { goals } : {}),
      ...(penalties ? { penalties } : {})
    };
  }

  /** `{ home, away }` of non-negative integers, else null. */
  private toGoals(value: unknown): DrawGoalsScore | null {
    const score = value as Partial<DrawGoalsScore> | null | undefined;
    const valid = (n: unknown): n is number => typeof n === 'number' && Number.isInteger(n) && n >= 0;
    return score && valid(score.home) && valid(score.away) ? { home: score.home, away: score.away } : null;
  }

  private toModel(dto: PublicTournamentDto): PublicTournament {
    return {
      ...dto,
      sport: dto.sport
        ? { ...dto.sport, iconSource: dto.sport.iconSource === 'svg' ? 'svg' : 'unicode' }
        : null,
      organization: dto.organization
        ? { ...dto.organization, links: dto.organization.links ?? {} }
        : null
    };
  }
}
