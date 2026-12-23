# TournamentListPageComponent

## Purpose

Public `/tournaments` showcase: every tournament an organization made public, so visitors see real organizations and real data.

## Business context

- Route: `/tournaments` (`PUBLIC_TOURNAMENTS_ROUTE`).
- Reads `GET /api/public/tournaments` anonymously through `PublicTournamentService`. It needs no session or active organization, unlike the backoffice `TournamentService`.
- The API lists tournaments that are public, active and not cancelled, from every organization, ordered by start date.

## Inputs / Outputs

Routed page. No inputs or outputs.

## Dependencies

- `PublicTournamentService` (`tournaments`, `loading`, `error`, `load()`)
- `PublicTournamentCardComponent` (one card per tournament)
- `PublicCourtBackdropComponent` (header background)
- Shared `app-loading-state`, `app-empty-state`, `app-error-state`

## States

| State | Description |
| --- | --- |
| Loading | `app-loading-state` with `publicTournaments.list.loading` |
| Error | `app-error-state` titled `publicTournaments.list.errorTitle`, with the API error key as the message; Retry calls the endpoint again |
| Empty | `app-empty-state` with `publicTournaments.list.empty` |
| Loaded | Responsive grid of tournament cards |

## Layout (round 4 S3)

A dark header over the floodlit court backdrop (`app-public-court-backdrop`) with the display title and the subtitle in the white public ink, then the state block. The empty state sits on a light surface with a soft primary glow. Every status on the cards is translated (see `public-status-chip.component.md`).

## Accessibility

Single `h1`; the cards are list items with `h3` titles. The backdrop is `aria-hidden`; the header text keeps AA contrast on the dark court in every theme.

## i18n keys

`tournaments.title`, `publicTournaments.list.*`, plus the card keys.

## Theming

All tokens via `--zh-*`; the header uses the public showcase tokens (`--zh-public-*`, `src/styles/_tokens.scss`), derived from the theme hero gradient.

## Test expectations

- Calls the public endpoint and never the admin one
- Organization block only for tournaments that send `organization`; links keep `target` and `rel`
- Loading, empty, and error-with-retry states
- Court header with the translated title; card statuses translated, never the raw catalog key, following the locale
