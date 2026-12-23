# PublicTournamentCardComponent

## Purpose

Card of one public tournament, shared by the `/tournaments` showcase and the home upcoming-tournaments section.

## Feature context

Public tournament showcase (S4, S5, S6). Data comes from `GET /api/public/tournaments` through `PublicTournamentService`.

## Inputs

| Input | Type | Description |
| --- | --- | --- |
| `tournament` | `PublicTournament` (required) | One item of the public list. |

## Outputs

None. Navigation uses router links built with `publicTournamentPath(slug)`.

## Dependencies

- `SportIconComponent` (`<app-sport-icon>` with the API `icon` / `iconSource`)
- `PublicStatusChipComponent` (translated status signal) and `PublicCourtBackdropComponent` (media without image)
- `PublicOrganizationCardComponent` (compact variant)
- `FormatDatePipe`, `TranslatePipe`, `MatIcon`, `RouterLink`
- `localizedPublicName` for multilingual modality names

## Content and states

| Element | Rule |
| --- | --- |
| Media | `imageUrl`, else `coverImageUrl`; without either, the floodlit court backdrop. The status and the sport sit on it (round 4 S3) |
| Sport icon | Hidden when `sport` is null |
| Status | `app-public-status-chip`: catalog name of the active locale, else the translated status label, never the raw key; hidden when `status` is null |
| Dates | Start date, plus end date when it differs |
| Complex | Name and address; hidden when `complex` is null |
| Tags | Category name, gender name, modality name for the active locale, skipping nulls |
| Organization | Compact organization block only when `organization` is not null |
| Links | The name and the "View tournament" call to action go to `/tournaments/<slug>` |

The organization block sits outside the tournament link, so its links are separate valid anchors.

## Accessibility notes

- `article` with an `h3` title link.
- Decorative icons and the image are hidden from assistive technology; the dates and complex rows carry visually hidden labels.
- The call to action's accessible name includes the tournament name.

## i18n considerations

Keys: `publicTournaments.card.viewDetails`, `tournaments.dates`, `tournaments.complex`, `publicTournaments.status.*` (through the chip). Catalog names come from the API.

## Theming considerations

Only `--zh-*` tokens and the shared SCSS mixins (`card`, `focus-ring`, `visually-hidden`). The media area is always dark (`--zh-public-hero-base`), so the status signal and the sport read in white in every theme. The hover lift is disabled with `prefers-reduced-motion: reduce`.

## Reuse guidance

Use it for any list of public tournaments. Backoffice lists use `zh-collection-view` instead.
