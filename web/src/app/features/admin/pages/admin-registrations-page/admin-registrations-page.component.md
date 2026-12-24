# AdminRegistrationsPageComponent

## Purpose

Registrations workspace of one tournament (S1 of `odd/tasks/public-registrations.md`, S4 of `odd/tasks/registrations.md`) on the admin API (`/api/admin/tournaments/{tournamentId}/registrations`). The organizer picks a tournament and, on one surface, sees its registration window, places and public state; shares the public registration link; reviews the registrations by status; confirms, rejects, waitlists, cancels and marks payments; closes public sign-ups; picks the seeds; and opens the draw planner with the confirmed registrations.

## Business context

- Players sign up themselves through `/tournaments/<slug>/register` (one link per tournament, L3). Public sign-ups arrive `pending`; the organizer confirms, rejects or waitlists them. Admin creates arrive `pending` or `waitlisted` when the places are taken.
- Capacity is `maxPairs` over confirmed registrations. Confirming beyond it is refused.
- Payment: `notRequired`, `pending`, `paid`, `refunded` or `failed`. Cash payments are marked by hand: `paid` from `pending` or `failed`, `refunded` from `paid`.
- Every status and payment change sends the revision that was read. A stale revision (409 `registrations.errors.concurrent_modification`) reloads the list with a warning. Any other refusal reloads it with an error.
- Public sign-ups are accepted inside the registration dates (both days included, UTC; a missing date does not restrict its side) unless the organizer closed them by hand (`registrationsClosed`). Reopening gives the decision back to the dates.
- Seeds: only confirmed registrations take one; ranks are positive, unique and at most the number of confirmed registrations; null clears. A registration that stops being confirmed loses its seed (API).
- Confirmed pairs whose players consented to show their names appear on `/tournaments/<slug>/confirmed-pairs`.

## Screen structure

1. **Page header**: title, subtitle, tournament picker (`zh-select`, tournaments of the active organization) and help button.
2. **Tournament surface** (`data-section="tournament"`, one bordered surface, no nested cards):
   - name, dates, category · gender · modality;
   - chips (`app-status-badge`): registration window (`open`, `notStarted`, `ended`, `closed`), confirmed places (`3 / 8`, or `3` without a limit), public or private;
   - actions: **Nueva inscripción** (opens the side sheet), **Cerrar / Reabrir inscripciones**, **Generar cuadro**;
   - notices: full capacity (`data-hint="capacity-full"`), fewer than two confirmed registrations (`data-hint="draw-needs-confirmed"`);
   - **Inscripción pública** block, separated by a divider: private → explanation and **Hacer público**; public with slug → registration URL with **Copiar** and **Abrir** (new tab) and **Ver parejas confirmadas**; public without slug yet → `admin.tournaments.share.generatedOnSave`.
3. **Tabs**: Inscripciones, Cabezas de serie, Importador, Agente IA.
4. **New registration side sheet** (`data-section="create-sheet"`, `role="dialog"`, `aria-modal`): hosts `app-registration-form-panel`; closes with the close button, the overlay or Escape.

## Tournament actions

| Action | Prerequisite | Behaviour |
| --- | --- | --- |
| Hacer público | tournament private | Confirm-dialog, then `TournamentService.saveTournament({ id, isPublic: true })` (the existing tournament update); the API assigns the slug and the link appears. |
| Cerrar inscripciones | not closed by hand | Confirm-dialog, then `POST .../registrations/close`, then `TournamentService.refreshTournament` reads the tournament again. |
| Reabrir inscripciones | closed by hand | Confirm-dialog, then `POST .../registrations/reopen`, then the tournament is read again. |
| Generar cuadro | at least two confirmed registrations | Closed by hand or past the last day: opens `/admin/tournaments/<id>/draw?import=confirmed` at once. Still open: a confirm-dialog warns that registrations are open, then opens the planner. The planner imports the confirmed registrations with their seeds. |

Cancelling any confirm-dialog changes nothing.

## Inscripciones tab

| Element | Behaviour |
| --- | --- |
| Status segments | Pendientes, Confirmadas, Lista de espera, Canceladas y rechazadas, Todas (default), each with its count over the loaded list. Toggle buttons with `aria-pressed`; switching does not read the API again. |
| Filters | `app-filter-panel` (collapsed): search (participant name) and payment, applied locally. |
| Columns | Participants, status, payment, review, seed (`#1`), source, registration date. Cards show the same facts. |
| Gender review | A registration with `requiresGenderReview` (a player with gender "Sin definir" in a women or men tournament; the API keeps it pending) shows the "Revisar género" badge in the review column and on its card. It is confirmed like any pending registration; the help explains why. |
| Pending players | Registration-experience S2: participants have no review state of their own, so every load also reads the organization's `pending_approval` players (`GET .../players?status=pending_approval`, one page of 200; a failure only hides the marks). A registration with such a player shows the "Pendiente de alta" pill in its own column and the player names on its card, and a notice above the list explains that confirming the registration approves them (the API does it). Approve, edit or reject them one by one from Jugadores. |
| Row actions | Only what D2 allows for the status: pending → confirm, reject, waitlist, cancel; waitlisted → confirm, cancel; confirmed → cancel; rejected and cancelled → none. Then the allowed payment mark, then share. |
| Confirm while full | Replaced by "Confirm (full)", which explains why instead of calling the API. |
| Confirm, waitlist, mark paid | Run at once. |
| Reject, cancel, mark refunded | Run only after the `app-confirm-dialog`. |

## Cabezas de serie tab

- Lists the confirmed registrations, seeded first in rank order, each with a number input (`min=1`, `max=` confirmed count).
- Client validation mirrors the API (`registrationSeedIssues`): not a positive integer → `invalid`; above the confirmed count → `outOfRange`; the same rank twice → `duplicate` on every row that shares it. The issue shows under the row (`role="alert"`, linked with `aria-describedby`).
- **Guardar cabezas de serie** stays disabled until a rank changed and no issue remains; it sends every confirmed registration with its rank (`PUT .../registrations/seeds`) and reloads. **Quitar todas** sets every rank to empty; **Cancelar** restores the stored ranks.
- A refusal shows its translated `registrations.errors.*` key (`data-state="seeds-error"`) and keeps the typed ranks.
- A notice (`data-hint="seeds-pending"`) recommends waiting while pending registrations remain. No confirmed registrations → `data-state="no-confirmed"` empty state.
- The tab uses a plain list instead of the shared child-collection grid: rows are fixed (no add, remove or reorder) and only one field is editable.

## Other tabs

- Importer: the shared `app-file-importer` (keys `registrations.importer.*`) works on the page tournament; it has no selector of its own. Its prerequisite slot shows a "Tournament selected" pill with the tournament name. Changing the page tournament drops the chosen file and its preview. Parsing and import are still simulated.
- AI agent: the embedded `app-chatbot-bubble` (context `registrations`, still a local mock) receives the tournaments of the active organization; the tournament chosen in the conversation becomes the page's tournament; an id outside the active organization is ignored.
- The former Tokens tab (in-memory mock of `RegistrationService`) was removed: the public link replaces it.

## Dependencies

- `RegistrationFacadeService` (provided by the page): list, capacity, status segments and counts, filters, transitions, payment marks, create, seeds save, close and reopen on `ApiRegistrationRepository`.
- `TournamentService` (tournament list, `saveTournament`, `refreshTournament`), `PublicTournamentLinkService` (registration URL and copy, `publicConfirmedPairsPath`), `ActiveOrganizationService`, `NotificationService`, `I18nService`, `Router`.
- `RegistrationFormPanelComponent` (admin create).
- Shared: `ZhCollectionViewComponent`, `ZhListCard`, `FilterPanelComponent`, `ConfirmDialogComponent`, `AsyncButtonComponent`, `ZhFormActionsComponent`, `HelpButtonComponent`, `ZhSelectComponent`, `EmptyStateComponent`, `StatusBadgeComponent`, `FileImporterComponent`, `SocialSharePreviewComponent`, `ChatbotBubbleComponent`.

## States

- No tournaments (empty state), no tournament selected (`data-state="no-tournament"`).
- Loading, empty and error of the list (`zh-collection-view`), with the translated load error above the list and a retry.
- Busy buttons while close, reopen, publish and seeds save run.
- Success and failure toasts for every change.

## Accessibility notes

The tab bar uses `role="tablist"` and `aria-selected`. The tournament surface is labelled by the tournament name; its chips are a labelled list. Segments are a labelled `group` of toggle buttons with `aria-pressed`. Seed inputs have a visible label and `aria-invalid`. The side sheet is a modal dialog labelled by its title. Notices are `status` regions, errors `alert`s. Links that open a new tab say so through the icon and open with `rel="noopener"`.

## i18n notes

Keys under `registrations.*` (`workspace`, `window`, `public`, `segments`, `seeds`, `tabs.seeds`, `column.seed`, `help.public*`, `help.seeds*`, `help.draw*`, `errors.*seed*`, plus the existing picker, capacity, status, payment, source, action, confirmAction, feedback, errors and help keys) and `admin.registrations`, in es, en and pt. `registrations.seeds.hint` and `registrations.seeds.issues.outOfRange` interpolate `{max}`. The `registrations.tokens.*` keys stay in the dictionaries but this page no longer uses them.

## Theming notes

Chips use the shared `app-status-badge` statuses (`success`, `info`, `warning`, `danger`, `draft`); status and payment pills use the shared variants. The SCSS uses `--zh-*` tokens only; the side sheet reuses the overlay and elevation tokens of the confirm-dialog.

## Tests

`admin-registrations-page.component.spec.ts` (through the template, the real facade and a repository spy): organization-scoped picker, tabs without tokens, tournament header and window chip, full capacity, public link copy/open/confirmed pairs, make public behind the confirm-dialog (and refused), pending link, close and reopen behind the confirm-dialog (and refused), generate draw (warning while open, direct when closed, disabled under two confirmed), list loading, empty and error with retry, status segments with counts, local payment filter, seed column, D2 actions per status, confirm and waitlist at once, confirm replaced while full, reject, cancel and refund behind the confirm-dialog, side sheet, seeds validation (duplicate, out of range, invalid), save, clear, discard and API error, organization change, assistant and importer. `registration-facade.service.spec.ts` covers the facade.

## Reuse guidance

Keep the D2 and D5 tables, the seeds rules (`registrationSeedIssues`) and the window rule (`registrationWindowStatus`) in `tournament-registration.model.ts`; this page and the facade only read them. Build registration and confirmed pairs links with `public-tournament-link.service.ts`, and open the draw import through `DRAW_IMPORT_QUERY_PARAM` (`draw-participant-entries.ts`).
