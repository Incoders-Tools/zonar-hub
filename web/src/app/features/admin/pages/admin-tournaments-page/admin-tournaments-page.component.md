# AdminTournamentsPageComponent

## Purpose
Admin CRUD screen for the active organization's tournaments: create, edit, delete (single and bulk), filters, sorting, table/card views, social share image (story, post or square), copying the public link of public tournaments and opening the tournament draw.

## Inputs
None (route-level container component).

## Outputs
None.

## Dependencies
- `TournamentsFacadeService` — component-scoped orchestration (load, filters, sorting, save, delete)
- `PublicTournamentLinkService` — share URL `{origin}/tournaments/{publicSlug}` and clipboard copy with toast feedback
- `ActiveOrganizationService` (reload on organization change), `Router`
- `PermissionService` — shows the draw action only with the `draw-planner` tool
- Shared: `ZhCollectionViewComponent`, `FilterPanelComponent`, `ConfirmDialogComponent`, `AsyncButtonComponent`, `HelpButtonComponent`, `SocialSharePreviewComponent`, `TranslatePipe`
- `TournamentsFormComponent` — inline create/edit panel (see `tournaments-form/tournaments-form.component.md`)

## Row actions
- Every row: edit, share (social preview image), delete.
- Share builds the image from the tournament: organization (falls back to the active organization), venue, dates in the user's date format (`25/12/2026 – 15/01/2027`), modality · category and capacity (`share.capacity.max` or `registrations.capacity.unlimited`). Empty facts are left blank and the image skips them.
- Users with the `draw-planner` tool also get "Draw" (`account_tree` icon, `admin.tournaments.actions.draw`) right after edit. It opens `/admin/tournaments/:tournamentId/draw` (the admin draw page, guarded by the same tool).
- Public tournaments that already have a `publicSlug` also get "Copy public link" (`link` icon, `admin.tournaments.share.copyPublicLink`), placed before delete. It copies the share URL and shows `admin.tournaments.share.copySuccess` or `admin.tournaments.share.copyError`.
- The per-row list is provided through `rowActionsFilter`, so table and card modes stay equivalent.

## Variants and States
- Loading / empty / error — delegated to `ZhCollectionViewComponent`
- Form panel — create or edit. "Create" always opens the form; the plan limit (1 tournament per calendar month on the initial plan) is enforced by the server and shown by the form as `tournaments.errors.plan_month_limit`.
- Dialogs — delete, bulk delete
- Share preview overlay
- Changing the active organization closes the panel and dialogs and reloads.

## Business help
The help button covers tournament management plus a "Public visibility and link" section: public tournaments appear in the ZonarHub tournaments section, saving generates a permanent link that can be copied from the form or the list, and private tournaments stay backoffice-only.

## Accessibility
Row actions expose translated labels (`title`/`aria-label` in the table, visible text in cards).

## i18n
`admin.tournaments.*` (including `admin.tournaments.share.*`, `admin.tournaments.actions.draw` and `admin.tournaments.help.public*`), `share.label`, `share.detail.*`, `share.capacity.max`, `registrations.capacity.unlimited`, `common.*` in es, en and pt.

## Theming
No page-specific colors; shared components carry the tokens.

## Reuse guidance
Add conditional row actions through `rowActionsFilter` on `zh-collection-view` and keep the base `rowActions` array for the common ones.
