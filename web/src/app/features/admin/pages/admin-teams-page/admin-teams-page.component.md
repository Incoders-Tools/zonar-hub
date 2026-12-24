# AdminTeamsPageComponent

## Purpose
Teams ABM of the active organization (teams S1, S3; contract "Teams" of `odd/tasks/teams.md`) on
`/api/admin/organizations/{organizationId}/teams`. A team is made of organization players, one of them optionally its
captain, for one sport enabled for the organization; team tournaments register teams and their draws name the team.

## Business context
- Teams created by a delegate in a public registration arrive `pending_approval` ("Pendiente de alta"). The organizer
  approves them (the team becomes active), rejects them (the API cancels their pending and waitlisted registrations),
  or confirms one of their registrations, which approves the team too.
- A player may belong to several teams, never to two teams registered in the same tournament (S3); the API refuses
  that registration (`registrations.member_already_registered`).
- A team holding a pending, confirmed or waitlisted registration cannot be deleted (409 `teams.in_use`).

## Screen structure
1. Header: title, subtitle, help, **Nuevo equipo**.
2. Inline form panel (`app-team-form-panel`) to create or edit.
3. Review-state segments **Activos / Pendientes / Rechazados / Todos** (toggle buttons with `aria-pressed`; "Pendientes"
   carries the pending total). "Todos" sends no status, so the API leaves rejected teams out. The pending segment adds
   a hint (`data-hint="pending"`).
4. Filter panel: search and sport (the enabled sports), sent to the API.
5. `zh-collection-view` (server paged, 25 per page): table columns name, sport, category, members, captain, status
   pill, pending since. Cards (`zh-list-card`) show the sport icon and name, the team name, member count, captain,
   category, pending date and the status badge (pending and rejected win over active/inactive).

## Row actions
| Status | Actions |
|---|---|
| `pending_approval` | edit, approve, reject, delete |
| `active`, `rejected` | edit, delete |

Approve and reject run after a confirm-dialog (`data-dialog="review"`); the reject warning says that the pending and
waitlisted registrations are cancelled. Delete runs after its confirm-dialog (`data-dialog="delete"`), which warns that
a team with active registrations cannot be deleted; the dialog closes either way and the toast explains a refusal.

## Dependencies
`TeamFacadeService` (page-provided: server paging, status segment, pending total, filters, lookups of all sports and
the organization's enabled ones, categories, player search, save, delete, approve, reject on `ApiTeamRepository`),
`ActiveOrganizationService` (reload and reset on organization change), shared `ZhCollectionViewComponent`,
`ZH_LIST_CARD`, `FilterPanelComponent`, `ConfirmDialogComponent`, `AsyncButtonComponent`, `HelpButtonComponent`,
`SportIconComponent`, `FormatDatePipe`, `TranslatePipe`.

## States
Loading, empty (`admin.teams.emptyState`) and error with retry (collection view) plus the translated load error above
the list; busy dialogs while delete and review run; success and error toasts with every contract code translated
(`teams.errors.*`).

## Accessibility
Segments are a labelled `group`; dialogs come from the shared confirm-dialog; the load error is an `alert`; the sport
icon carries the sport name as its accessible label.

## i18n
`admin.teams.*` (columns, actions, `review.*`, `statusFilter.*`, `feedback.*`, `confirm.*`, `deleteConfirm.*`,
`help.*`, `form.*`) and `teams.errors.*`, in es, en and pt.

## Theming
Segment, hint and error styles mirror the players page with `--zh-*` tokens only.

## Tests
`admin-teams-page.component.spec.ts` (real facade, repository spies): one server-paged load, segments and pending
total, segment sent to the API with its hint, cards (sport icon, name, members, captain, "Pendiente de alta"), row
actions per status, reject behind its explanatory confirmation, delete refused while in use, create and edit.
`team-facade.service.spec.ts` covers paging, filters, the pending total, enabled sports, player search, save errors,
delete in use and the review. `team-form-panel.component.spec.ts` covers the form.

## Reuse guidance
Mirror the players page for review-state segments (`admin-players-page`). Keep the team size rules in
`core/models/team.model.ts` (`teamSizeIssue`, `teamSizeFits`) and the error mapping in `api-team.repository.ts`.
