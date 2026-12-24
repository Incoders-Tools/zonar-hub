import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import { API_BASE_URL } from '../../config/api-base-url.token';
import { Team, TeamPage, TeamPageQuery, TeamStatus, TeamWrite } from '../../models/team.model';
import { ActiveOrganizationService } from '../../services/active-organization.service';
import { TeamRepository } from '../team.repository';
import { extractApiErrorCode } from './api-error.util';

interface TeamApiDto {
  id: string;
  organizationId: string;
  sportId: string;
  name: string;
  categoryId: string | null;
  logoUrl: string | null;
  notes: string | null;
  isActive: boolean;
  status: TeamStatus;
  pendingSince: string | null;
  captainPlayerId: string | null;
  members: { playerId: string; displayName: string; isCaptain: boolean }[] | null;
  createdAt: string;
  updatedAt: string;
}

interface TeamPageApiDto {
  items: TeamApiDto[];
  page: number;
  pageSize: number;
  totalCount: number;
}

interface TeamWriteRequest {
  name: string;
  sportId: string;
  categoryId: string | null;
  logoUrl: string | null;
  notes: string | null;
  memberPlayerIds: string[];
  captainPlayerId: string | null;
  isActive?: boolean;
}

/** Problem codes of the Teams contract (`odd/tasks/teams.md`); each has a `teams.errors.*` translation. */
const TEAM_ERROR_CODES = new Set([
  'teams.name_required', 'teams.name_taken', 'teams.sport_not_enabled', 'teams.invalid_member',
  'teams.invalid_captain', 'teams.in_use', 'teams.not_found'
]);

/**
 * Translation key of a failed team request: `teams.<code>` becomes `teams.errors.<code>`, the shared tenant refusal
 * becomes `common.forbidden`, network and status fallbacks stay `common.*`, anything else is generic.
 */
export function teamErrorKey(error: unknown): string {
  const code = extractApiErrorCode(error);
  if (TEAM_ERROR_CODES.has(code)) return code.replace('teams.', 'teams.errors.');
  if (code === 'tournaments.forbidden') return 'common.forbidden';
  return code.startsWith('common.') ? code : 'common.unexpectedError';
}

/** Organization teams (teams S1): `/api/admin/organizations/{activeOrganizationId}/teams`. */
@Injectable({ providedIn: 'root' })
export class ApiTeamRepository implements TeamRepository {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly activeOrg = inject(ActiveOrganizationService);

  private endpoint(organizationId: string): string {
    return `${this.apiBaseUrl}/admin/organizations/${organizationId}/teams`;
  }

  async getPage(query: TeamPageQuery): Promise<TeamPage> {
    const organizationId = this.activeOrg.activeOrganizationId();
    if (!organizationId) return { items: [], page: query.page, pageSize: query.pageSize, totalCount: 0 };
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    const search = query.search?.trim();
    if (search) params = params.set('search', search);
    if (query.sportId) params = params.set('sportId', query.sportId);
    if (query.status) params = params.set('status', query.status);
    const dto = await this.request(this.http.get<TeamPageApiDto>(this.endpoint(organizationId), { params }));
    return {
      items: (dto.items ?? []).map(toModel),
      page: dto.page,
      pageSize: dto.pageSize,
      totalCount: dto.totalCount
    };
  }

  async getById(id: string): Promise<Team | undefined> {
    const organizationId = this.activeOrg.activeOrganizationId();
    if (!organizationId) return undefined;
    try {
      const dto = await firstValueFrom(this.http.get<TeamApiDto>(`${this.endpoint(organizationId)}/${encodeURIComponent(id)}`));
      return toModel(dto);
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 404) return undefined;
      throw new Error(teamErrorKey(error));
    }
  }

  async create(team: TeamWrite): Promise<void> {
    const organizationId = this.requireOrganization();
    await this.request(this.http.post<unknown>(this.endpoint(organizationId), toRequest(team)));
  }

  async update(id: string, team: TeamWrite & { isActive: boolean }): Promise<void> {
    const organizationId = this.requireOrganization();
    const body: TeamWriteRequest = { ...toRequest(team), isActive: team.isActive };
    await this.request(this.http.put<unknown>(`${this.endpoint(organizationId)}/${encodeURIComponent(id)}`, body));
  }

  /** 409 `teams.in_use` while the team holds a pending, confirmed or waitlisted registration. */
  async delete(id: string): Promise<void> {
    const organizationId = this.requireOrganization();
    await this.request(this.http.delete<void>(`${this.endpoint(organizationId)}/${encodeURIComponent(id)}`));
  }

  /** `POST .../teams/{teamId}/approve` → 204: the pending team becomes active. */
  approve(id: string): Promise<void> {
    return this.review(id, 'approve');
  }

  /** `POST .../teams/{teamId}/reject` → 204: the team becomes rejected and its pending and waitlisted registrations are cancelled. */
  reject(id: string): Promise<void> {
    return this.review(id, 'reject');
  }

  private async review(id: string, decision: 'approve' | 'reject'): Promise<void> {
    const organizationId = this.requireOrganization();
    await this.request(this.http.post<void>(`${this.endpoint(organizationId)}/${encodeURIComponent(id)}/${decision}`, null));
  }

  private requireOrganization(): string {
    const organizationId = this.activeOrg.activeOrganizationId();
    if (!organizationId) throw new Error('common.forbidden');
    return organizationId;
  }

  private async request<T>(call: Observable<T>): Promise<T> {
    try {
      return await firstValueFrom(call);
    } catch (error) {
      throw new Error(teamErrorKey(error));
    }
  }
}

function toRequest(team: TeamWrite): TeamWriteRequest {
  return {
    name: team.name.trim(),
    sportId: team.sportId,
    categoryId: blankToNull(team.categoryId),
    logoUrl: blankToNull(team.logoUrl),
    notes: blankToNull(team.notes),
    memberPlayerIds: [...team.memberPlayerIds],
    captainPlayerId: blankToNull(team.captainPlayerId)
  };
}

function toModel(dto: TeamApiDto): Team {
  return {
    id: dto.id,
    organizationId: dto.organizationId,
    sportId: dto.sportId,
    name: dto.name,
    categoryId: dto.categoryId ?? null,
    logoUrl: dto.logoUrl ?? null,
    notes: dto.notes ?? null,
    isActive: dto.isActive,
    status: dto.status ?? 'active',
    pendingSince: dto.pendingSince ?? null,
    captainPlayerId: dto.captainPlayerId ?? null,
    members: (dto.members ?? []).map(m => ({ playerId: m.playerId, displayName: m.displayName, isCaptain: m.isCaptain === true })),
    createdAt: dto.createdAt,
    updatedAt: dto.updatedAt
  };
}

function blankToNull(value: string | null | undefined): string | null {
  const trimmed = value?.trim();
  return trimmed ? trimmed : null;
}
