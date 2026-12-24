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

Registration-and-admin-polish S9 and S10 reorganized the page from top to bottom around the chosen tournament:

1. **Page header**: title, subtitle and help button.
2. **Tournament picker** (`data-section="picker"`): the shared `zh-tournament-picker` over the tournaments of the active organization, full width at the top as the page's context (search by name, status chips, sport icon, dates, status, and the registration count of the chosen tournament). Choosing one remembers it per organization (`AdminTournamentSelectionService`, scope `registrations`); the page opens on it again, ignoring an id that is not a tournament of the organization. No tournaments → `data-state="no-tournaments"` instead of the picker. No tournament chosen → `data-state="no-tournament"` ("Elegí un torneo para ver sus inscripciones") and no tabs.
3. **Tournament surface** (`data-section="tournament"`, one bordered surface, no nested cards):
   - name, dates, category · gender · modality;
   - chips (`app-status-badge`): registration window (`open`, `notStarted`, `ended`, `closed`), confirmed places (`3 / 8`, or `3` without a limit), public or private;
   - actions: **Nueva inscripción** (opens the side sheet), **Cerrar / Reabrir inscripciones**, **Generar cuadro**;
   - notices: full capacity (`data-hint="capacity-full"`), fewer than two confirmed registrations (`data-hint="draw-needs-confirmed"`);
   - **Inscripción pública** block, separated by a divider: private → explanation and **Hacer público**; public with slug → registration URL with **Copiar** and **Abrir** (new tab) and **Ver parejas confirmadas**; public without slug yet → `admin.tournaments.share.generatedOnSave`.
4. **Tabs** (only with a tournament): Listado (with its count), Cabezas de serie, Importador, then the secondary Asistente (Beta) at the end. WAI-ARIA tabs: `aria-controls` / `tabpanel`, roving `tabindex`, ArrowLeft/ArrowRight/Home/End.
5. **Registration detail side sheet** (`data-section="detail-sheet"`, row action "Ver detalle"): participants (with the pending-approval badge), status and payment badges, seed, full availability, contact email, source, registration date and notes, and the actions the registration allows (the same as its row). Closes with the close button, the overlay or Escape, and after a successful reject or withdrawal.
6. **New registration side sheet** (`data-section="create-sheet"`, `role="dialog"`, `aria-modal`): hosts `app-registration-form-panel`; closes with the close button, the overlay or Escape.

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
| Availability | S5: a column and a card fact summarize the registration's availability (contract "Availability"): "Disponibles: Vie 18–23, Sáb 9–13 / 16–20", "No pueden: Dom" (a whole day shows only its name), or "Sin indicar". The detail lists every window ("Viernes 06/12 · 18:00–23:00", "Todo el día"). |
| Row actions | Ver detalle first, then only what D2 allows for the status: pending → confirm, reject, waitlist, dar de baja; waitlisted → confirm, dar de baja; confirmed → dar de baja; rejected and cancelled → none. Then the allowed payment mark, then share. |
| Dar de baja la pareja | S3: the cancel transition, named by the modality ("Dar de baja la pareja", "al jugador", "al equipo"). Its confirm-dialog names the participants and explains that the players are freed and can register again (and that a confirmed one frees a place). The API transition takes only the revision, so no reason is asked or stored. |
| Confirm while full | Replaced by "Confirm (full)", which explains why instead of calling the API. |
| Confirm, waitlist, mark paid | Run at once. |
| Reject, dar de baja, mark refunded | Run only after the `app-confirm-dialog`. |

## Teams tournaments (teams S1)

- A tournament whose modality is teams lists teams: the first columns are Equipo (the team name), Integrantes ("7
  integrantes", `registrations.team.memberCount`) and Alta del equipo (the "Equipo pendiente de alta" pill while the
  team is `pending_approval`); cards show the same, the pill as the card badge. The search also matches the team name.
- Every place that names a registration (detail title, seeds, withdrawal confirmation, share) uses the team name.
- The detail side sheet reads the team (`GET .../teams/{teamId}`, `RegistrationFacadeService.loadTeamDetail`) and lists
  its members with the captain and the pending-player badge; while it loads a status line shows, and a failed read
  says so (`data-state="team-members-unknown"`). A pending team explains that confirming the registration approves it
  with its pending players (the API does it).
- "Nueva inscripción" picks a team (see `registration-form-panel.component.md`). Help: `registrations.help.teams*`.

## Cabezas de serie tab

- Lists the confirmed registrations, seeded first in rank order, each with a number input (`min=1`, `max=` confirmed count).
- Client validation mirrors the API (`registrationSeedIssues`): not a positive integer → `invalid`; above the confirmed count → `outOfRange`; the same rank twice → `duplicate` on every row that shares it. The issue shows under the row (`role="alert"`, linked with `aria-describedby`).
- **Guardar cabezas de serie** stays disabled until a rank changed and no issue remains; it sends every confirmed registration with its rank (`PUT .../registrations/seeds`) and reloads. **Quitar todas** sets every rank to empty; **Cancelar** restores the stored ranks.
- A refusal shows its translated `registrations.errors.*` key (`data-state="seeds-error"`) and keeps the typed ranks.
- A notice (`data-hint="seeds-pending"`) recommends waiting while pending registrations remain. No confirmed registrations → `data-state="no-confirmed"` empty state.
- The tab uses a plain list instead of the shared child-collection grid: rows are fixed (no add, remove or reorder) and only one field is editable.

## Other tabs

- Importer: the shared `app-file-importer` (keys `registrations.importer.*`) works on the page tournament shown in the header; it has no selector or tournament pill of its own. A notice (`data-hint="importer-preview"`) says that parsing and import are still simulated and point to "Nueva inscripción" and the public link. Changing the page tournament drops the chosen file and its preview.
- Asistente (Beta): a compact card (one line on what it does, one example, "Abrir asistente") opens the embedded `app-chatbot-bubble` (context `registrations`, a keyword mock) with the tournaments of the active organization; the tournament chosen in the conversation becomes the page's tournament and is remembered; an id outside the active organization is ignored.
- The former Tokens tab (in-memory mock of `RegistrationService`) was removed: the public link replaces it.

## Dependencies

- `RegistrationFacadeService` (provided by the page): list, capacity, status segments and counts, filters, transitions, payment marks, create, seeds save, close and reopen on `ApiRegistrationRepository`.
- `TournamentService` (tournament list, `saveTournament`, `refreshTournament`), `SportService` (sport icons of the picker), `AdminTournamentSelectionService` (remembered tournament), `PublicTournamentLinkService` (registration URL and copy, `publicConfirmedPairsPath`), `ActiveOrganizationService`, `NotificationService`, `I18nService`, `Router`.
- `RegistrationFormPanelComponent` (admin create).
- Shared: `ZhTournamentPickerComponent`, `ZhCollectionViewComponent`, `ZhListCard`, `FilterPanelComponent`, `ConfirmDialogComponent`, `AsyncButtonComponent`, `ZhFormActionsComponent`, `HelpButtonComponent`, `EmptyStateComponent`, `StatusBadgeComponent`, `FileImporterComponent`, `SocialSharePreviewComponent`, `ChatbotBubbleComponent`.

## States

- No tournaments (empty state), no tournament selected (`data-state="no-tournament"`).
- Loading, empty and error of the list (`zh-collection-view`), with the translated load error above the list and a retry.
- Busy buttons while close, reopen, publish and seeds save run.
- Success and failure toasts for every change.

## Accessibility notes

The tab bar uses `role="tablist"` and `aria-selected`. The tournament surface is labelled by the tournament name; its chips are a labelled list. Segments are a labelled `group` of toggle buttons with `aria-pressed`. Seed inputs have a visible label and `aria-invalid`. The side sheet is a modal dialog labelled by its title. Notices are `status` regions, errors `alert`s. Links that open a new tab say so through the icon and open with `rel="noopener"`.

## i18n notes

Keys under `registrations.*` (`picker.chooseFirst`, `picker.sectionLabel`, `tabs.label`, `tabs.assistant`, `agent.beta|summary|open`, `importer.previewNotice`, `action.details`, `action.withdraw.*`, `confirmAction.withdraw.*` with `{names}`, `detail.*`, `column.availability`, `availability.*`, `help.withdraw*`, `help.availability*`, `errors.invalid_availability`, `workspace`, `window`, `public`, `segments`, `seeds`, `tabs.seeds`, `column.seed`, `help.public*`, `help.seeds*`, `help.draw*`, `errors.*seed*`, plus the existing picker, capacity, status, payment, source, action, confirmAction, feedback, errors and help keys) and `admin.registrations`, in es, en and pt. `registrations.seeds.hint` and `registrations.seeds.issues.outOfRange` interpolate `{max}`. The `registrations.tokens.*` keys stay in the dictionaries but this page no longer uses them.

## Theming notes

Chips use the shared `app-status-badge` statuses (`success`, `info`, `warning`, `danger`, `draft`); status and payment pills use the shared variants. The SCSS uses `--zh-*` tokens only; the side sheet reuses the overlay and elevation tokens of the confirm-dialog.

## Tests

`admin-registrations-page.component.spec.ts` (through the template, the real facade and a repository spy): organization-scoped picker, tabs without tokens, tournament header and window chip, full capacity, public link copy/open/confirmed pairs, make public behind the confirm-dialog (and refused), pending link, close and reopen behind the confirm-dialog (and refused), generate draw (warning while open, direct when closed, disabled under two confirmed), list loading, empty and error with retry, status segments with counts, local payment filter, seed column, D2 actions per status, confirm and waitlist at once, confirm replaced while full, reject, cancel and refund behind the confirm-dialog, side sheet, seeds validation (duplicate, out of range, invalid), save, clear, discard and API error, organization change, assistant and importer. Registration-and-admin-polish adds: picker at the top with the organization's tournaments, header right under it and tabs only after a pick, registration count in the picker, remembered tournament (and an unknown remembered id ignored), no tournaments, tab order and keyboard, "Dar de baja" per modality behind its explanatory confirm-dialog (and cancelled), availability in the table and cards, the detail sheet (full availability, not given, actions, withdrawal from the detail, refusal keeps it open, rejected without actions), the compact assistant, and the importer notice. Teams S1 adds: team columns, member count and pending badge in the table and cards, search by team name, the team members in the detail (and the unreadable case), and the withdrawal naming the team. `registration-facade.service.spec.ts` covers the facade, including the team search and the team detail.

## Reuse guidance

Keep the D2 and D5 tables, the seeds rules (`registrationSeedIssues`) and the window rule (`registrationWindowStatus`) in `tournament-registration.model.ts`; this page and the facade only read them. Build registration and confirmed pairs links with `public-tournament-link.service.ts`, and open the draw import through `DRAW_IMPORT_QUERY_PARAM` (`draw-participant-entries.ts`).
