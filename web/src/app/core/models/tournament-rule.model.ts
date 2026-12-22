import { AppLocale } from '../i18n/i18n.types';
import { localizedPublicName } from './public-tournament.model';

export interface TournamentRule {
  id: string;
  /** Fallback name, shown when the rule set has no name in any locale. */
  name: string;
  nameEs?: string | null;
  nameEn?: string | null;
  namePt?: string | null;
  descriptionEs?: string | null;
  descriptionEn?: string | null;
  descriptionPt?: string | null;
  sortOrder: number;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
}

/** Rule set name in the user's locale, then the other locales, then the fallback `name`. */
export function tournamentRuleLabel(rule: TournamentRule, locale: AppLocale): string {
  const localized = localizedPublicName(
    { nameEs: rule.nameEs ?? null, nameEn: rule.nameEn ?? null, namePt: rule.namePt ?? null },
    locale
  );
  return localized ?? rule.name;
}

/** Rule set description in the user's locale, then the other locales; empty when none exists. */
export function tournamentRuleDescription(rule: TournamentRule, locale: AppLocale): string {
  return localizedPublicName(
    { nameEs: rule.descriptionEs ?? null, nameEn: rule.descriptionEn ?? null, namePt: rule.descriptionPt ?? null },
    locale
  ) ?? '';
}
