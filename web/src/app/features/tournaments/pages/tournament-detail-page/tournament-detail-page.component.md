# TournamentDetailPageComponent

## Purpose

Public tournament detail reached through the share link: tournament information, the organization's public profile, and the live published draw with its results (D10, S1, S5).

## Business context

- Route: `/tournaments/:slug`. Links are built only with `publicTournamentPath(slug)`, the same builder as the backoffice share link.
- Reads `GET /api/public/tournaments/{slug}` anonymously through `PublicTournamentService.getBySlug`.
- Draw and results tabs: once the tournament is loaded, the page starts its own `PublicDrawLiveService` (provided in the component) with the slug. It reads `GET /api/public/tournaments/{slug}/draw` and the tabs render `app-public-draw-panel`: the draw tab shows the bracket view, the results tab the list view of the same draw with "Estadísticas del torneo" below it (`showStatistics`, `odd/tasks/standings-statistics.md` S2: every decided match per participant, knockout included). When the tournament has no published draw (API 404), both tabs keep the translated coming-soon state, projected into the panel.
- Live update (S5): the draw is requested again every 30 s while the document is visible. A hidden page is not polled; when it becomes visible again it refreshes at once if the last request is 30 s old or more, otherwise when the 30 s are up. Polling stops when the page is destroyed and when the slug changes (the answer for the previous slug is ignored). No draw request is made for a tournament that is not found or failed to load.
- Schedule tab "Programación" (`odd/tasks/match-scheduling.md`, S5): `app-public-schedule-panel` lists the scheduled matches by day (time, court, round, participants, result once played) with a day filter, from `GET /api/public/tournaments/{slug}/schedule`. It is requested only while the tab is open and reloads with each live draw refresh (`drawUpdatedAt`). Without scheduled matches the coming-soon block says "La programación todavía no fue publicada.". The match cards of the draw and results tabs also show each match's day, time and court when the draw payload carries its `schedule`.
- Initial tab: the `tab` query parameter (`PUBLIC_TOURNAMENT_TAB_PARAM`; `bracket`, `results`, `schedule` or `participants`) selects the tab, so the published-draw link of the admin draw page (`/tournaments/:slug?tab=bracket`, built with `publicTournamentTabPath`) lands on Cuadros. Without it, or with an unknown value, the page opens on the draw tab, always in the Cuadro view mode (`odd/tasks/production-review-round-4.md` S4): a remembered mode is not restored; Completo and Pantalla completa only on the visitor's click.
- Participants tab: the participant list is not public yet, so it keeps the coming-soon state. The page shows no placeholder bracket data.
- Layout (round 4 S3): a dark hero over the floodlit court backdrop holds the back link, the sport, the status signal, the display title, the facts strip (glass cells with icons) and, at its side on desktop, the registration panel. Description, rules and the organization follow, then the segmented tab bar and the tab content. The status is always translated (`app-public-status-chip`), never the raw catalog key.
- Register call to action (S2): once the tournament is loaded, the page reads `GET /api/public/tournaments/{slug}/registration` (`ApiPublicRegistrationRepository.getInfo`, public request). While the window is open it links to the wizard `/tournaments/:slug/register` with the places left, or the waitlist hint when new registrations would be waitlisted (they still can register). Before the window opens or after it ends, the link is replaced by the translated reason. When the info cannot be read (404 or any error) the block is hidden; the rest of the page is unaffected. A slug change discards the answer for the previous slug. The panel also shows a countdown (round 4 S3): while open, "Closes today", "Closes tomorrow" or "Closes in N days" up to `closesOn`; before the window, "Opens tomorrow" or "Opens in N days" up to `opensOn`; nothing once ended or without the date (days counted on UTC dates, as the window of D2). It always links to the confirmed pairs page `/tournaments/:slug/confirmed-pairs`, named "Equipos confirmados" for a teams tournament (`odd/tasks/teams.md`, S1), whose facts also read "Máx. equipos" and "Inscripción por equipo". Under it, `RegistrationDisputeNoticeComponent` (`tone="hero"`, from the registration feature) tells a player registered without their agreement to contact the organizer, with the organization's public email and WhatsApp when its public profile carries them (`odd/tasks/registration-and-admin-polish.md`, S3); it reads only the public tournament data.

## Inputs / Outputs

Routed page. Reads `slug` from the route `paramMap` and reloads when it changes; reads `tab` from the `queryParamMap`.

## Dependencies

- `PublicTournamentService`
- `ApiPublicRegistrationRepository` (registration info for the call to action)
- `RegistrationDisputeNoticeComponent` (registration feature: organizer contact for a disputed registration)
- `PublicDrawLiveService` (page-scoped provider) and `PublicDrawPanelComponent` (`features/tournaments/components/public-draw-panel`), which renders the shared non-interactive `app-tournament-bracket`
- `PublicSchedulePanelComponent` (`features/tournaments/components/public-schedule-panel`), the schedule tab
- `PublicOrganizationCardComponent` (full variant, with description)
- `SportIconComponent`, `PublicStatusChipComponent`, `PublicCourtBackdropComponent`, shared `app-loading-state` and `app-error-state`
- `localizedPublicName` (modality)

## States

| State | Description |
| --- | --- |
| Loading | `app-loading-state` |
| Not found | API 404 (unknown, private, inactive or cancelled slug): translated message and a link back to `/tournaments` |
| Error | `app-error-state` with Retry, which requests the slug again |
| Loaded | Hero (status, title, facts strip, registration panel when its info is read), description, rules, organization block (only when sent), tabs |

Draw area (draw and results tabs, see `public-draw-panel.component.md`):

| State | Description |
| --- | --- |
| Draw loading | First draw request only: `app-loading-state` |
| Draw error | First draw request failed: `app-error-state` with Retry |
| No published draw | Coming-soon state of the active tab |
| Draw | Bracket (draw tab) or list (results tab), "updated at HH:mm" |
| Refresh failed | The last draw stays; a discreet "could not update" note with Retry. Background refreshes never show a loading state |

## Accessibility

- Information uses a description list (`dl`) introduced by a visually hidden `h2` (`publicTournaments.detail.factsLabel`); fact icons are decorative.
- The hero is always dark; its text uses the white public ink tokens (AA in every theme) and its links a white focus ring. The court backdrop is `aria-hidden`; its line drawing and the live status pulse stop with `prefers-reduced-motion: reduce`.
- Tabs use `role="tablist"`, `role="tab"`, `aria-selected`, `aria-controls`, and the panel is `aria-labelledby` the active tab.
- Coming-soon and not-found blocks use `role="status"`; the coming-soon icon mark is decorative.
- Tabs are at least 48 px tall; on phones the icon sits above the label, and a label that does not fit the four-tab track ends in an ellipsis. Below 600 px, Programación and Inscriptos show their short labels (`tournaments.tab.scheduleShort` "Agenda", `tournaments.tab.participantsShort`), so the four tabs fit 360 px (round 4 S3). The back and confirmed links are at least 44 px tall.
- Mobile first (round 4 S3): no horizontal overflow at 360, 390 and 768 px (`document.documentElement.scrollWidth <= innerWidth`); the title is fluid (`clamp`), the facts strip and the registration panel stack full width, wide content (standings) scrolls inside its own container.
- The registration block is a titled `section`; the closed reason uses `role="status"`; the call to action is a real link with a visible focus outline and a decorative icon.

## i18n keys

`publicTournaments.detail.*`, `publicTournaments.field.*`, `publicTournaments.registration.*` (countdown: `closesToday`, `closesTomorrow`, `closesIn`, `opensTomorrow`, `opensIn`), `publicTournaments.status.*`, `confirmedPairs.title`, `confirmedPairs.teams.title`, `publicTournaments.field.maxTeams|registrationFeePerTeam`, `registration.public.placesLeft`, `registration.public.waitlistOnly`, `registration.public.closed.*`, `registration.public.dispute.*`, `publicOrganization.links.email|whatsapp`, `publicTournaments.comingSoon.*`, `publicTournaments.draw.*` (through the panel), `tournaments.tab.schedule`, `tournaments.tab.scheduleShort`, `tournaments.tab.participantsShort` (phone labels), `publicTournaments.schedule.*` (through the schedule panel; `.empty` is the schedule tab's coming-soon text), plus the existing `tournaments.*` labels. Status and modality names follow the active locale.

## Theming

All tokens via `--zh-*`; the hero uses the public showcase tokens (`--zh-public-*` in `src/styles/_tokens.scss`), derived from the theme hero gradient: green in court-energy, clay in clay-match, indigo in night-arena; the call to action is padel-ball yellow in every theme. The hero and the about block become two columns from the desktop breakpoint.

## Test expectations

- Loads by slug from the public endpoint
- Not-found state on 404, error state with retry on other failures
- Organization block only when sent
- Status translated when the catalog sends no names, following the locale; hero with backdrop and labelled facts
- Register CTA: link by slug with places left when open; countdown to closing (N days, today, tomorrow) and to opening; no countdown once ended or without a date; confirmed pairs link whether open or closed; teams wording of the link and facts for a teams tournament; kept with the waitlist hint; replaced by the not-started or ended reason; hidden when the info fails; the request carries the public-request marker; the dispute notice in the hero tone with the organization's email and WhatsApp links
- Schedule tab: `?tab=schedule` opens it and lists the matches by day; the not-published message when the API has none (404), with no request before the tab opens; reloaded with each live draw refresh
- Defaults (round 4 S4): Cuadros tab and Cuadro mode on entry even with a remembered Completo, no overview tools or fullscreen; `?tab=results` opens the list, and Cuadros then shows the Cuadro mode
- Phone tabs: the short Agenda label and the phone rule hiding the full label
- Draw (fake timers): loading state on the first draw request; bracket when a draw exists; coming-soon when there is none; results tab = list view; tournament statistics below the draw on the results tab only; initial draw error with retry; updated-at label per locale; polling every 30 s without a loading flash; a draw published later appears; paused while hidden and refreshed on becoming visible after 30 s (or after the rest of the interval); no requests after destroy; stale answer ignored after a slug change; refresh error keeps the last draw and shows the note with a working retry
