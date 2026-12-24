export interface Category {
  id: string;
  name: string;
  shortName: string;
  key: string;
  level: number;
  isActive: boolean;
  sortOrder: number;
  createdAt: string;
  updatedAt: string;
}

export interface Gender {
  id: string;
  name: string;
  key: string;
  isActive: boolean;
  sortOrder: number;
  /** Players may pick it (API gender scopes); a catalog without scopes applies everywhere. */
  appliesToPlayers?: boolean;
  /** Tournaments may pick it (API gender scopes); a catalog without scopes applies everywhere. */
  appliesToTournaments?: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface City {
  id: string;
  name: string;
  provinceOrState?: string;
}

export interface Role {
  id: string;
  name: string;
  description: string;
  isActive: boolean;
  createdAt: Date;
  updatedAt: Date;
}

export const SYSTEM_ROLE_NAMES = ['system_admin', 'admin', 'editor', 'user', 'viewer'];

export function isSystemRole(name: string): boolean {
  return SYSTEM_ROLE_NAMES.includes(name.toLowerCase());
}

export interface RoleFormData extends Omit<Role, 'id' | 'createdAt' | 'updatedAt'> {}

export interface RoleCreatePayload extends Omit<Role, 'id' | 'createdAt' | 'updatedAt'> {}

export interface RoleUpdatePayload extends Partial<Omit<Role, 'id' | 'createdAt' | 'updatedAt'>> {}

export interface PlayerCondition {
  id: string;
  label: string;
}
