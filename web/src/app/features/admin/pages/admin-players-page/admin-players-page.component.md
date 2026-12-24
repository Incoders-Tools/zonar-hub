# AdminPlayersPageComponent

## Purpose
Admin management screen for the players of the active organization (S3), backed by
`/api/admin/organizations/{organizationId}/players`. Supports server-paged search, create, edit, deactivate and
reactivate (single and bulk deactivate), plus the importer and AI agent tabs. The importer tab uses the shared
`app-file-importer` (keys `players.importer.*`); parsing and import are still simulated in the page.

Players are never deleted: their registrations keep referencing them. Retiring a player sets `isActive: false`;
new registrations then refuse it, and it can be reactivated at any time.

Pending players (registration-experience S2): a player typed in a public registration that matches no existing one
arrives with `status: "pending_approval"` and `pendingSince`. The organizer edits it with the usual form, then approves
it (`POST .../players/{id}/approve`, it becomes active) or rejects it (`POST .../players/{id}/reject`, its pending
registrations are cancelled). Confirming one of its registrations also approves it.

## Inputs
None (route-level container component).

## Outputs
None.

## Dependencies
- `PlayerFacadeService` — server-paged state, catalogs (genders, categories) and translated feedback
- `ZhCollectionViewComponent` — shared list in server-side mode (`serverSide`, `page`, `pageSize`, `totalCount`)
- `FilterPanelComponent` — search (name, email or document; Enter applies it) and active/inactive, sent to the API;
  its sort builder orders the visible page (see Sorting)
- Status segments — Activos, Pendientes de alta, Rechazados, Todos (default), sent as `status`; "Todos" sends no status,
  so the API leaves rejected players out. The pending segment shows the organization's pending total (a one-item page
  request per load, skipped when the unfiltered pending segment already carries it; a failure only hides the count)
- `ConfirmDialogComponent` — confirmation before deactivating one or several players, and before approving or
  rejecting a pending player (the reject warning says its pending registrations are cancelled)
- `AsyncButtonComponent`, `PlayerFormPanelComponent`, `HelpButtonComponent`, `TranslatePipe`

## Variants and States
- **Loading** — `zh-collection-view` loading state while a page is requested
- **Empty** — `admin.players.emptyState`
- **Error** — `zh-collection-view` error state with retry, plus the translated reason (`facade.error()` key, for
  example `common.forbidden`) above the list
- **Success** — translated toasts for save, deactivate and reactivate; API error codes become `players.errors.*`
- **Row actions** — edit, plus deactivate (active rows) or reactivate (inactive rows) through `rowActionsFilter`;
  pending rows offer edit, "Aprobar alta" and "Rechazar"; rejected rows only edit
- **Pending marks** — the status pill reads "Pendiente de alta" (warning) or "Rechazado" (danger) instead of
  active/inactive, and the "Pendiente desde" column and card fact show `pendingSince`
- **Bulk** — "Deactivate selected" appears only when the selection contains an active, approved player

## Behaviour notes
- The page owns list loads: one on init and one per active organization change (`goToPage(1)`).
- Filters and page changes clear the selection.

## Sorting (S11)
- Each page arrives in the API order (last name, first name). The page reorders the rows it has, in the browser, with
  the shared `sortRows`; no request is made.
- Column headers (full name, email, document, category, gender, club, birth date, pending since) sort like a
  spreadsheet: a click sorts by that column ascending, the next one descending; the arrow and `aria-sort` show it.
- The filter panel's sort builder (the shared multi-criteria container) adds criteria in priority order: full name,
  last name, first name and the sortable columns, each ascending or descending; the next criterion breaks ties. A header
  click replaces the criteria with that column and the builder shows it (`activeSortRules`).
- The chosen order stays when another page arrives. While a sort is applied a note says it covers the visible page and
  offers "Volver al orden por apellido"; clearing the filter panel also resets it.
- Reactivation runs without confirmation; deactivation always asks first.

## Accessibility
- Load error rendered with `role="alert"`
- Dialogs and table keyboard support come from the shared components

## i18n
`admin.players.*`, `players.errors.*` (every player error code of `docs/api/admin-registrations.md`). Locales: es, en, pt.

## Theming
Semantic tokens only (`--zh-*`).

## Reuse Guidance
Same server-paged pattern as the users page (`UsersFacadeService`): facade owns paging and filters, the page renders the
returned page as-is.
