# AdminDashboardPageComponent

## Purpose

Landing page of the backoffice: what is happening in the organization today, its key figures and the shortcuts an
organizer needs next (S14).

## Business context

- Landing page for admin users after login; figures are scoped to the active organization selected in the sidebar
- Shows the onboarding banner while the onboarding wizard is not completed, and the setup checklist until it is done
- Every count is named in the singular when it is 1 and in the plural otherwise (S7)

## Layout

1. **Match-day header** — the floodlit court of the public pages (`--zh-public-hero-*`, faint court lines): today's date,
   the organization name (`admin.dashboard` without one), live signals and the shortcuts. Signals use the public
   status colors: amber "N torneos en curso", lime "N torneos con inscripción abierta", or a quiet line when neither.
   Shortcuts: Torneos (primary, lime), Inscripciones, Jugadores, each only with its tool (`PermissionService.hasTool`).
2. **Key figures** — two primary tiles (active tournaments with "N en total, N finalizados"; registrations with the
   tournaments open for registration) and a compact facts list (players, complexes with their courts, active sports).
   Material Symbols icons, no emoji.
3. **Agenda "Próximos y en curso"** — up to five tournaments of the organization that have not ended (cancelled ones
   left out): in progress first, then by start date. Each row: a calendar block with the start day, name, phase chip
   (En curso, Inscripción abierta, Próximo), dates, sport, category and complex, and links to its registrations
   (`/admin/registrations?tournamentId=…`, tool `registrations`), draw (`/admin/tournaments/:id/draw`) and, once it
   started, results (`/admin/results/:id`), both with the `draw-planner` tool. "Ver todos los torneos" opens the list.
4. **Side column** — setup checklist (until complete) and plan usage.

The old "Accesos rápidos" list, the "Torneos por estado" bars and the "Tasa de inscripción" ring are gone: the header
shortcuts and the agenda links replace them, and the agenda and KPIs replace the charts.

## Inputs / Outputs

Routed page. No inputs or outputs.

## Dependencies

- `AdminDashboardService` — summary from `/api/admin/dashboard/summary` (`summary`, `summaryOrganizationId`, `loading`,
  `error` as a translation key). `totalPlayers` counts the organization's active players (contract "Dashboard").
- `TournamentService` — tournaments of the active organization (`loadTournaments` on every organization change) for
  the agenda and the live signals
- `PermissionService` — which shortcuts the user may open
- `ActiveOrganizationService`, `OnboardingStateService`, `TenantContextService` + `ApiPlanRepository` (plan limits)
- `I18nService` (date format, month names), `TranslatePipe`, `TranslatePluralPipe`, `FormatDatePipe`, `MatIcon`,
  `AsyncButtonComponent`

## States

| State | Description |
|-------|-------------|
| Onboarding banner | Driven only by `onboarding.progress` (wizard not completed); independent of the summary request |
| Loading summary | Compact `role="status"` text; checklist, figures and plan usage are hidden; header shortcuts stay |
| Summary error | `role="alert"` with a translated message and a `type="button"` retry; checklist, figures and plan usage are hidden so a failure never looks like zero progress; header shortcuts stay |
| Agenda loading / error / empty | Loading text; `role="alert"` with retry (`loadTournaments`) and no live signals; empty state inviting to create a tournament with a link to Torneos |
| Dashboard | Summary loaded: figures, agenda, checklist (until complete), plan usage |
| Zero data | A successful all-zero summary is real data and renders as zero progress |
| No organization | No request is made; the checklist shows only the "create organization" step; no figures, agenda or signals |

## Data consistency

- Only a summary whose `summaryOrganizationId` matches the active organization renders; tournaments of another
  organization are filtered out of the agenda.
- Phases use the user's local date: in progress when today is between start and end, registration open when today is
  inside the registration window, upcoming otherwise.

## Accessibility

- One `h1` (organization), `h2` per section, `h3` per agenda row; shortcuts in a labelled `nav`.
- Icons are `aria-hidden`; the calendar block is `aria-hidden` because the dates are also written in the row.
- Loading uses `role="status"`, errors `role="alert"`; the checklist bar is a labelled `progressbar`.

## i18n keys

`dashboard.signal.*`, `dashboard.kpi.*`, `dashboard.agenda.*`, `dashboard.actions.label`, `dashboard.checklist.*`,
`dashboard.planUsage`, `dashboard.summaryError`; counts use `.one`/`.other` keys through `I18nService.plural`
(`tp` pipe). Shared `admin.*` labels and `admin.tournaments.status.in_progress|upcoming`.

## Theming

Tokens only. The header uses `--zh-public-hero-base/-glow/-ink/-court-line/-glass*` and `--zh-public-ball*`, so each
theme keeps its hue; the rest uses surface, border, primary and status tokens.

## Test expectations

- Loads summary and tournaments for the active organization and reloads both on organization change
- Primary vs secondary figures; singular for 1 and plural otherwise (es and en)
- Header: organization, date, shortcuts filtered by tool, live/open signals with plurals, quiet line
- Agenda: filtering, order, limit, phase chips, links per tool and phase, empty state, error with retry
- No emoji and no quick-access list
- Loading and error states hide figures but keep the shortcuts; retry; no-organization step; onboarding banner; plan
  usage
