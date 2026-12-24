import { Team, TeamPage, TeamPageQuery, TeamWrite } from '../models/team.model';

export interface TeamRepository {
  getPage(query: TeamPageQuery): Promise<TeamPage>;
  getById(id: string): Promise<Team | undefined>;
  create(team: TeamWrite): Promise<void>;
  update(id: string, team: TeamWrite & { isActive: boolean }): Promise<void>;
  delete(id: string): Promise<void>;
  approve(id: string): Promise<void>;
  reject(id: string): Promise<void>;
}
