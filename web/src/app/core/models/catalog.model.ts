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
  /**
   * Offered when a player is created or edited ("Sin definir" yes, "Mixto" no). `ApiGenderRepository` always fills it;
   * when it is missing, `gendersForPlayers` falls back to the seed rule by key.
   */
  appliesToPlayers?: boolean;
  /** Offered when a tournament is created or edited ("Mixto" yes, "Sin definir" no); same fallback as above. */
  appliesToTournaments?: boolean;
  createdAt: string;
  updatedAt: string;
}

/** Seed keys of the genders whose scope is limited: `mixed` is for tournaments only, `unspecified` for players only. */
export const MIXED_GENDER_KEY = 'mixed';
export const UNSPECIFIED_GENDER_KEY = 'unspecified';

/** Whether a player may be given `gender`; without the flag, every gender except `mixed`. */
export function genderAppliesToPlayers(gender: Pick<Gender, 'key' | 'appliesToPlayers'>): boolean {
  return gender.appliesToPlayers ?? gender.key !== MIXED_GENDER_KEY;
}

/** Whether a tournament may be given `gender`; without the flag, every gender except `unspecified`. */
export function genderAppliesToTournaments(gender: Pick<Gender, 'key' | 'appliesToTournaments'>): boolean {
  return gender.appliesToTournaments ?? gender.key !== UNSPECIFIED_GENDER_KEY;
}

/** The genders a player form offers, in the given order. */
export function gendersForPlayers<T extends Pick<Gender, 'key' | 'appliesToPlayers'>>(genders: readonly T[]): T[] {
  return genders.filter(genderAppliesToPlayers);
}

/** The genders a tournament form offers, in the given order. */
export function gendersForTournaments<T extends Pick<Gender, 'key' | 'appliesToTournaments'>>(genders: readonly T[]): T[] {
  return genders.filter(genderAppliesToTournaments);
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
