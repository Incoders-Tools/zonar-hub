# PublicStatusChipComponent

## Purpose

Status of a public tournament as a lit signal (round 4 S3): a dot in the state colour plus the translated label. Used on the dark public surfaces: the tournament detail hero and the media area of the public tournament card.

## Inputs

| Input | Type | Description |
| --- | --- | --- |
| `status` | `PublicTournamentStatus` (required) | Status catalog entry of the public API (`key` plus optional `nameEs` / `nameEn` / `namePt`). |

## Outputs

None.

## Label rule (never the raw key)

`publicTournamentStatusLabel` (`features/tournaments/public-tournament-status.ts`):

1. The catalog name of the active locale, when the API sends it.
2. Else the translated label of the status variant (`publicTournamentStatusVariant`): `publicTournaments.status.open`, `.closed`, `.upcoming`, `.inProgress`, `.finished`, `.cancelled`, `.draft`. A status like `upcoming` without catalog names reads "Próximo" / "Upcoming" / "Em breve".
3. Else a catalog name of another locale.
4. Else the key made readable (`on_hold` → "On hold").

## Variants and states

`data-status` on the host carries the variant (`open`, `closed`, `upcoming`, `in-progress`, `finished`, `cancelled`, `draft`, `info`) and picks the signal colour. `open` and `in-progress` add `status-chip--live`: the dot pulses, except with `prefers-reduced-motion: reduce`.

## Accessibility notes

The dot is `aria-hidden`; the state is always written, never conveyed by colour alone. White text on the dark glass keeps AA contrast.

## i18n considerations

Keys `publicTournaments.status.*` (es, en, pt). The label follows locale changes.

## Theming considerations

Public showcase tokens only (`--zh-public-signal-*`, `--zh-public-glass-*`, `--zh-public-hero-ink`), defined in `src/styles/_tokens.scss`. Meant for dark public surfaces; light surfaces keep `app-status-badge`.

## Reuse guidance

Use it wherever a public page shows a tournament status over the hero or the card media.
