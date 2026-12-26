# AdminDrawPlannerPageComponent

## Purpose

Admin draw page (D9) of one tournament: the organizer enters the participants (table rows, a pasted list or the confirmed registrations), chooses the format, options and randomization, previews the draw, saves it as a draft, publishes or unpublishes it, deletes it and enters match results (F3). It replaces the former in-memory zone planner; the API is the source of truth.

## Feature context and business intent

- One draw per tournament (D1): `draft` (private, editable) → `published` (shown on the public tournament page when the tournament is public).
- A draw whose matches have started or been decided can no longer be regenerated, replaced (save draft) or deleted. Result entry per match: see "Result entry" below.
- Only confirmed registrations reach the draw (S4): "Import confirmed registrations" fills the participants from them (see "Import confirmed registrations" below). Rows can still be typed or pasted by hand.

## Routes

| Route | Behaviour |
| --- | --- |
| `/admin/tournaments/:tournamentId/draw` | The draw page of the tournament. Reached from the "Draw" row action of the tournaments list. |
| `/admin/tournaments/:tournamentId/draw?import=confirmed` | Same page; imports the confirmed registrations with their seeds once loaded. Reached from "Generar cuadro" on the registrations page (S1). |
| `/admin/draw-planner` | Kept for the existing menu entry: without a tournament id the page is a tournament picker; choosing a tournament navigates to `/admin/tournaments/:id/draw`. |

Both routes use `data: { toolKey: 'draw-planner' }` with `toolGuard` (unchanged tool semantics).

## Steps: Cuadro and Cronograma (match scheduling)

The page has two tabs (`role="tablist"`, arrow keys, Home and End): **Cuadro** (everything below) and **Cronograma**, the schedule of the saved draw (`./draw-schedule-panel/`, see its doc). "Cronograma" is disabled (`aria-disabled`, lock icon) until a draw is saved, with the hint `adminDraw.tabs.scheduleLocked`; deleting the draw returns to "Cuadro". Opening it loads the tournament courts (`DrawPlannerService.loadCourts`, the same cache as result entry). The schedule works on the stored draw, never on an unsaved preview; it is public together with the published draw.

## Inputs / outputs

None (route-level container). The tournament id comes from the `tournamentId` route parameter.

## Dependencies

- `DrawPlannerService` (provided by the page): tournament + stored draw + unsaved preview state; calls `ApiTournamentDrawRepository` (D5 endpoints), `ApiTournamentAdminRepository.getById` and `ApiRegistrationRepository.getDrawParticipants` (confirmed registrations). The tournament gets its catalog names and modality key from `TournamentDisplayNamesService` (the API returns ids only), so the default participation format follows the real modality.
- `PublicTournamentLinkService`: `shareUrl` / `copyShareUrl` build and copy the tournament's public URL (`/tournaments/:slug`, the same link as the tournament form); `tabUrl(slug, 'bracket')` builds the "Open" link on the Cuadros tab.
- `ZhSwitchComponent` (on/off draw options) and `ChildCollectionGridComponent` with `focusAddedRow` (participant rows).
- `draw-participant-entries.ts` (pure): paste parser, participant validation, draw participants to entries (`drawEntriesFromParticipants`, used for a loaded draw and the import), request mapping, seed validation.
- `match-result-rules.ts` (pure): result availability (bye / pending participants), lock rule and score rules used by result entry.
- `MatchResultDialogComponent` (`./match-result-dialog/`): the result dialog.
- `DrawShuffleComponent` (`shared/components/draw-shuffle/`) and `draw-shuffle.sequence.ts`: the animated draw (round 4 S5).
- `TournamentService` (picker list), `NotificationService` (toasts), `I18nService`.
- Shared: `FormShellComponent`, `ChildCollectionGridComponent` (participant rows, add/remove/reorder), `ZhSelectComponent`, `AsyncButtonComponent`, `ConfirmDialogComponent`, `HelpButtonComponent`, `ProgressBarComponent`, `LoadingStateComponent`, `ErrorStateComponent`, `EmptyStateComponent`, `StatusBadgeComponent`, `TournamentBracketComponent` (the shared draw view).

## Form (Reactive Forms)

| Control | Rules |
| --- | --- |
| `format` | `singleElimination` · `roundRobin` · `groupsThenKnockout` |
| `participationFormat` | `pair` · `individual` · `team`; defaults from the tournament modality (singles → individual, team modalities → team, otherwise pair). Changing it changes the participant columns. |
| `thirdPlaceMatch` | Single elimination and groups then knockout. Shared `zh-switch`. |
| `legs` | 1 or 2; round robin and the group stage. |
| `groupSizing` + `groupCount` (≥ 1) / `groupSize` (≥ 2), `qualifiersPerGroup` (≥ 1) | Groups then knockout; only the chosen sizing is sent. |
| `thirdSetSuperTiebreak` | Scoring option used by result entry (D3). Shared `zh-switch` with the rule as its hint; shown for a sets draw only. |
| `scoringKind` | "Forma de puntuar" (S3): `sets` or `goals`, shared `zh-option-cards` (single). A new draw takes the tournament sport's `scoringKind` (`DrawPlannerService.sportScoringKind`, read from the sports catalog lookups; `sets` when unknown); a stored draw takes `options.scoring.kind` (absent = `sets`). Sent as `options.scoring.kind`; a goals draw sends no `thirdSetSuperTiebreak`. |
| `randomizationMode` | `seeded` (seed ranks respected) · `random` (seed ranks ignored). |
| `seed` | Optional unsigned 64-bit decimal. Empty → the API generates one; after a preview the field shows the seed used, so saving reproduces the previewed draw. |
| `participants` | `FormArray` of rows (`id`, `displayName`, `member1`, `member2`, `teamMembers`, `seedRank`, `separationKey`, `registrationId`). |

Participant columns per format: pair → player 1, player 2, display name (optional, defaults to "Player 1 / Player 2"), seed, club; individual → player, seed, club; team → team name, members separated by `/`, seed, club.

Participants section (round 3, S6 and S7): the heading is a disclosure button (chevron, `aria-expanded`, `aria-controls`) that collapses the hint and the table; the count badge (`status`) and the issue list stay visible while it is collapsed. The state is kept for the browser session (`sessionStorage` key `zh.adminDraw.participantsExpanded`; expanded by default, and for this page only when storage is unavailable). "Add participant" moves the focus to the first field of the new row (Jugador 1 for pairs) and opens the section if it is collapsed.

Participant validation (`validateDrawParticipantEntries`, same rules as the API): 2–256 participants; every member name filled; pair = 2 names, individual = 1, team needs a name and at least one member; seed rank a whole number ≥ 1; no duplicate names (case-insensitive) or seed ranks. Issues are listed by row ("Row 3: …").

## Paste syntax (`parseDrawParticipantPaste`)

One participant per line; empty lines are ignored.

- Pair: `Name A / Name B`
- Individual: `Name`
- Team: `Team name: Member / Member / Member`
- Optional seed rank `[n]` anywhere in the line (one per line, whole number ≥ 1) and club `#Club` at the end, e.g. `Ana Gómez / Bea Pérez [1] #Club Norte` or `Ana Gómez / Bea Pérez #Club Norte [1]`.

"Check list" shows the parsed entries or the issues by line ("Line 3: …"); "Replace participants" / "Add to the list" stay disabled until the list is valid. The syntax is also in the page help.

Emphasis (S8): "Replace participants" is the primary `app-async-button` of the paste box; "Check list" and "Add to the list" are `secondary`.

## Import confirmed registrations

`GET /api/admin/tournaments/{tournamentId}/registrations/draw-participants` returns the confirmed registrations in creation order as `DrawParticipant` (D5): `id` = registration id, `members` in slot order, `displayName` joined with " / ", `separationKey` = club, `seedRank` = the seed the organizer chose on the registrations page (S1 of `odd/tasks/public-registrations.md`; null without one). The seed lands in each row's seed field and in the request.

- **Replace, not merge.** The import replaces the participant list. S4 says only confirmed registrations go into the draw, so the list must match them exactly: a merge would duplicate a pair already typed by hand (different id, flagged as a duplicate name) and would keep a pair whose registration was cancelled since the last import. Rows can still be added or edited afterwards.
- With an empty list the import applies at once. With rows already in the list, the shared `app-confirm-dialog` asks first (`adminDraw.import.confirm.*`); cancelling keeps the list untouched.
- The registration ids become the draw participant ids, so a saved draw keeps them and a later import of the same registrations keeps the same ids.
- Each imported row also keeps its `registrationId` (a hidden control of the row, no column) and the draw request sends it per participant (optional field): the scheduler reads the registration's availability through it. Rows typed or pasted by hand have none; a stored draft keeps the ones it has when saved again.
- States: loading (`data-state="import-loading"`, async-button spinner), empty (`data-state="import-empty"`: no confirmed registrations yet), error (`data-state="import-error"`, translated `registrations.errors.*` / `common.*` key). Success toast `adminDraw.import.done` with the count.
- Locked like the paste when the draw has results. Nothing is saved until the organizer saves the draft.
- **From registrations (S1).** "Generar cuadro" opens `/admin/tournaments/<id>/draw?import=confirmed` (`DRAW_IMPORT_QUERY_PARAM` / `DRAW_IMPORT_CONFIRMED` in `draw-participant-entries.ts`). Once the tournament is loaded the page runs the same import (same confirm-dialog when a stored draft has rows) and replaces the address without the parameter, so a reload does not import again. A draw with results imports nothing and warns with `adminDraw.import.lockedByResults`.

## Actions and disabled rules

| Action | Enabled when | Effect |
| --- | --- | --- |
| Preview | valid form and participant list, no results, no running action | `POST preview`; renders the bracket and the separation-conflicts warning; nothing saved. Shows a simulated staged progress bar (planner rule). |
| Regenerate (when a draw exists) | as Preview | Clears the seed and previews with a new API seed. |
| Save draft | as Preview | `PUT draw`; the draw becomes `draft` (also when it was published). |
| Publish | draw saved as `draft` and no unsaved preview | `POST publish`. |
| Unpublish | draw `published` | `POST unpublish`; results are kept. |
| Delete | draw `draft` without results | Confirm dialog, then `DELETE`; the participant list stays in the form. |
| Import confirmed registrations | no results, no running import | Reads the confirmed registrations; replaces the list (confirm dialog when it has rows). |

Every action uses `app-async-button` (loading + duplicate-click guard). API failures show the translated key from `drawErrorKey` as an error toast.

Emphasis (S8): "Save draft" is the primary (green in the default theme) action of the form; "Preview" and "Regenerate with another seed" are `secondary`.

## Animated draw (round 4 S5)

After every successful Preview or Regenerate the page plays the draw over the rendered grid (`afterNextRender`, so the
slots exist): papers with the participant labels shuffle in a bowl docked at the bottom right, then one paper at a time
flies into its slot. Timings and the component contract are in
`shared/components/draw-shuffle/draw-shuffle.component.md`.

- **Papers and order.** `drawShufflePapers(shownDraw)` gives one paper per participant in slot order: groups zone by zone
  and row by row, a round robin by its table, a knockout by first-round match (home, then away). Byes and undecided
  slots have no paper. Labels are the display names (pair "A / B", team name, player); the announcement says where the
  paper went (`adminDraw.animation.toGroup|toMatch|toTable`).
- **Slots.** `findDrawSlotTarget` searches the result section (`#drawResult`) for the earliest of
  `[data-draw-slot="<participantId>"]`, a match-card name whose `title` is the label, or a table row header with the
  label. The shared bracket does not mark its slots with `data-draw-slot` yet; the other two cover every format.
- **"Ver sorteo"** (`data-action="replay-draw"`, result header) replays the shown draw, preview or saved; it is
  disabled while a run plays and not offered under `prefers-reduced-motion`.
- **"Saltar"** (inside the bowl) shows the final grid at once.
- **Never blocks.** The form and its actions stay usable. Saving, discarding or reloading changes the shown draw, which
  ends a running animation at once (`effect` on `shownDraw`).
- **Reduced motion.** The component ends without animating and the grid is final immediately.

## Public link of the published draw (S8)

- While the draw is `published` and the tournament is public with a `publicSlug`, the state section shows the public link (`data-state="public-link"`). It is the tournament's public URL `/tournaments/<slug>`, the same link as the tournament form's "Public link" (round 3, S5 and L2), not a separate draw page: the URL, "Open" (`/tournaments/<slug>?tab=bracket`, so it lands on the Cuadros tab; a link styled as the primary button, new tab, `rel="noopener noreferrer"`) and "Copy link" (`PublicTournamentLinkService.copyShareUrl`, shared copy toasts). It appears right after a successful publish and on every later load while the draw stays published; "Unpublish" stays available and the hint `public-link-edit` explains to unpublish, edit and publish again.
- Published draw of a private tournament: `data-state="public-link-private"` explains that nobody else can see it and how to make the tournament public (Tournaments → "Show publicly").
- Public tournament without a slug yet (`data-state="public-link-pending"`): the link is generated when the tournament is saved as public.
- Draft or no draw: no link.

Concurrent modification (D12): when save draft, publish, unpublish, delete or a result save (or clear) answers `draws.errors.concurrent_modification` (409, someone else changed the draw), the page shows it as a warning toast ("Someone else changed this draw; it was reloaded"), closes the result dialog and the delete confirmation, and reloads the tournament and its draw (the form follows the stored draw).

## Result entry (F3)

- Only on the saved draw: the bracket is `interactive` when a draw is stored and no unsaved preview is shown (hint `result-entry`); on a preview the hint `result-entry-preview` (a `status` with an info icon) asks to save first.
- Tournament statistics (standings statistics S2): the bracket of the saved draw (draft or published) gets `showStatistics`, so "Estadísticas del torneo" shows below it; an unsaved preview shows none.
- Discoverable entry (S2): in interactive mode every match card shows its result entry state (`data-entry`): "Cargar resultado" on a match with both participants and nothing played (accent border, `match-card--awaiting-result`), "Editar resultado" once a result is recorded, and "Esperando rivales" while a participant is pending. Cards lift on hover and focus; the state is part of the card's accessible name. A preview shows none of it.
- The same entry, filtered by status and participant, also lives on the results screen (`../admin-results-page/`), which reuses `MatchResultDialogComponent` and `DrawPlannerService.saveMatchResult`.
- Activating a match: when both slots are resolved participants and it is not a bye, the result dialog opens; otherwise a warning toast explains why (`draws.errors.results.participants_pending` / `bye_match`). Bye cards are not activatable.
- Save: `DrawPlannerService.saveMatchResult` → `PUT matches/{matchId}/result`; the stored draw becomes the API response (re-resolved), so the bracket shows the winner in the next match and the standings at once. Success toast `adminDraw.resultDialog.messages.saved`.
- Clear result: confirm dialog, then status `scheduled` without sets or winner (court and planned time kept). Toast `adminDraw.resultDialog.messages.cleared`.
- Failures keep the dialog open with the translated API message (`draws.errors.results.*`: `locked_by_next_match`, `participants_pending`, `bye_match`, `unknown_match`, score codes). Saving is guarded against double submission (page and dialog).
- Courts (D13): opening the first result dialog loads the tournament's eligible courts once (`DrawPlannerService.loadCourts` → `GET draw/courts`); later dialogs reuse the cache; a failed load is retried from the dialog's retry link. The cache is reset only when the page loads another tournament.
- Lock rule: once the winner played the next match (a non-scheduled result there; for a group match, a started match fed by its group) the outcome cannot change; court and times still can.

## States

- Picker: loading / empty (no tournaments) / select.
- Draw page: loading (`app-loading-state`), error with retry (`app-error-state`), tournament not found (`app-empty-state`), no draw yet (status "No draw", empty result section), draft, published, unsaved preview (labelled "Unsaved preview", discardable), results lock.

## Business help

Inline hints (`data-hint`): result entry (or save first on a preview), results lock, fix participants, saving a published draw returns it to draft, preview vs save vs regenerate, save before publish, unpublish before delete, a draw with results cannot be deleted, and public visibility (public tournament → shown on its public page; private tournament → not public until the tournament is public). The help button explains the steps, the paste syntax, the import of confirmed registrations, states, results, result entry (opening a match, set rules, super tie-break, goals draws, statuses, the lock rule, clearing, the court picker, concurrent changes) the draw animation ("Saltar", "Ver sorteo", reduced motion) and visibility (clubs are never shown publicly).

## Accessibility notes

- Sections are `section` elements labelled by their headings; inputs have labels; invalid inputs set `aria-invalid`; hints of the seed and paste box are linked with `aria-describedby`.
- The participant count is a `status` region; issue lists are `aria-live="polite"`.
- The participants heading contains the disclosure button, so the section keeps its `h3` label; the chevron is decorative. A new participant row receives the focus.
- On/off options are `zh-switch` (native checkbox with `role="switch"`; Space and Enter toggle it; the hint is linked with `aria-describedby`).
- Decorative icons are `aria-hidden`; the progress bar exposes its stage label.
- The animated draw announces each placement in a polite live region; the papers are `aria-hidden`; "Saltar" never takes
  the focus by itself.

## i18n notes

Keys under `adminDraw.*` (page, including `adminDraw.import.*`, `adminDraw.publicLink.*` and `adminDraw.help.import.*`, `adminDraw.resultDialog.*` and `adminDraw.help.resultEntry.*`) and `draws.errors.*` (API problem codes: engine, `invalid_seed`, `not_draft`, `concurrent_modification`, and `draws.errors.results.*` including `invalid_court`), plus `admin.tournaments.actions.draw`, in es, en and pt. The schedule step adds `adminDraw.tabs.*`, `adminDraw.help.schedule.*` and the keys listed in its own doc. The animated draw adds `adminDraw.animation.*` (`{name}`, `{group}`, `{match}`, `{position}`), `adminDraw.help.animation.*` and the component's `drawShuffle.*`. Messages with counts use `{count}`, `{min}`, `{max}` and `{n}` placeholders interpolated in the component.

## Theming notes

Only `--zh-*` semantic tokens (surfaces, borders, text, primary, warning, danger). No hardcoded colors.

## Reuse guidance

- Do not add a second planner: extend this page.
- Keep parsing and validation in `draw-participant-entries.ts` and HTTP in `ApiTournamentDrawRepository`.
- Render draws only through `<app-tournament-bracket>`.

## Known limits

- Changing the participation format keeps the row values of the shared controls (`member1`, `member2`, `displayName`); team members are not converted from pair rows.
- Whether a draw "has results" is computed from the loaded draw like the API (`TournamentDrawScope.HasResults`): any match result other than `scheduled`; a scheduled row with only court/time, or a cleared result, does not lock the draw. The API remains the authority and answers 409 otherwise.
