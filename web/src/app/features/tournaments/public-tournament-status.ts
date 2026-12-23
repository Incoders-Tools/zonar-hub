import { AppLocale } from '../../core/i18n/i18n.types';
import { PublicTournamentStatus, PublicTournamentStatusVariant, localizedPublicName, publicTournamentStatusVariant } from '../../core/models';

/** Translation key of each known status variant; `info` (an unknown key) has none. */
const STATUS_LABEL_KEYS: Record<PublicTournamentStatusVariant, string | null> = {
  open: 'publicTournaments.status.open',
  closed: 'publicTournaments.status.closed',
  upcoming: 'publicTournaments.status.upcoming',
  'in-progress': 'publicTournaments.status.inProgress',
  finished: 'publicTournaments.status.finished',
  cancelled: 'publicTournaments.status.cancelled',
  draft: 'publicTournaments.status.draft',
  info: null
};

const LOCALE_NAME_FIELD: Record<AppLocale, 'nameEs' | 'nameEn' | 'namePt'> = { es: 'nameEs', en: 'nameEn', pt: 'namePt' };

/**
 * Label of a public tournament status (round 4 S3), never the raw catalog key: the catalog name of the active
 * locale, else the translated label of the status variant, else a catalog name of another locale, else the key
 * made readable (`registration_pending` → `Registration pending`).
 */
export function publicTournamentStatusLabel(
  status: PublicTournamentStatus | null | undefined,
  locale: AppLocale,
  translate: (key: string) => string
): string | null {
  if (!status) return null;
  const own = status[LOCALE_NAME_FIELD[locale]];
  if (typeof own === 'string' && own.trim().length > 0) return own;
  const key = STATUS_LABEL_KEYS[publicTournamentStatusVariant(status.key)];
  if (key) return translate(key);
  const readable = (status.key ?? '').replace(/[_-]+/g, ' ').trim();
  return localizedPublicName(status, locale) ?? (readable ? readable.charAt(0).toUpperCase() + readable.slice(1) : null);
}
