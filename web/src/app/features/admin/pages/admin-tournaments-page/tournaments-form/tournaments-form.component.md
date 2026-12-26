# TournamentsFormComponent

## Purpose
Create/edit form for a tournament in the tournaments admin page: identity, sport and modality, complexes and courts, dates and registration window, gender/category/rule set, capacity, active status, public visibility and share link, optional and technical fields.

## Inputs
- `tournament: Tournament | null` — `null` for create; a tournament pre-fills the form (including `isPublic`) and provides its read-only `publicSlug`.
- `saving: boolean` — async-button loading state.

## Outputs
- `saved: Partial<Tournament>` — emitted after `TournamentsFacadeService.saveTournament` succeeds. The payload includes `isPublic`; it never includes `publicSlug`.
- `cancelled: void`

## Dependencies
- `TournamentsFacadeService` (page-scoped) — lookups, courts, uniqueness checks, status computation and save
- `PublicTournamentLinkService` (`core/services/public-tournament-link.service.ts`) — builds the share URL `{origin}/tournaments/{publicSlug}` and copies it with toast feedback
- `AuthService`, `I18nService`, `DateFormatService`
- Shared: `FormShellComponent`, `AsyncButtonComponent`, `CollapsibleSectionComponent`, `ChildCollectionGridComponent`, `ActiveToggleComponent`, `DateInputComponent`, `ZhSelectComponent`, `FieldHintComponent`, `TranslatePipe`, `MatIcon`
- Shared validator: `dateRangeValidator` for the tournament and registration ranges

## Public visibility and share link
- "Show publicly" toggle (`isPublic`, off for new tournaments) reuses `app-active-toggle` with Public/Private labels.
- Business help: public tournaments appear in the ZonarHub tournaments section and get a shareable link for competitors; private ones are only visible in the backoffice; the link stays the same if visibility is turned off and on again.
- Share block, driven by the current toggle value and the saved slug:

| Toggle | `publicSlug` | Shown |
| --- | --- | --- |
| Off | any | nothing |
| On | present | link `{origin}/tournaments/{slug}` (opens in a new tab, `rel="noopener noreferrer"`) and a "Copy link" button |
| On | missing | note: the link is generated when the tournament is saved as public |

- Link hint (`admin.tournaments.share.linkHint`, shared `app-field-hint`): invites to share the link so competitors see the tournament, register while registration is open and follow draws and results live (S8).
- Copy writes the URL with `navigator.clipboard.writeText` and shows `admin.tournaments.share.copySuccess`, or `admin.tournaments.share.copyError` when the clipboard is unavailable or refuses.
- The API generates the slug on the first public save and never changes it; the client never sends it.

## Category tolerance (registration-experience S4)
- `zh-select` right after Categoría, bound to `categoryTolerance`: options 0–3 (`admin.tournaments.form.categoryTolerance.option0..3`), default 0 for a new tournament and for a stored tournament without the field.
- Hint (`admin.tournaments.form.categoryTolerance.hint`, through the shared `app-field-hint`): 0 = only that category, 1 = one category above or below, and so on. The API applies it to the tournament's category and to the category of each eligibility profile slot.
- Saved as an integer in the tournament create/update request (`categoryTolerance`); a value outside 0–3 keeps the form invalid and nothing is sent. Before this field the public form showed a fixed "± 1" from an API constant (registration-experience L2).

## Team size (teams S4)
- "Integrantes mínimos" and "Integrantes máximos" (`admin.tournaments.form.teamMinMembers` / `teamMaxMembers`) show
  next to the maximum only while the selected modality's key is `teams`; any other modality hides them and saves both
  as `null` (the API refuses a team size there).
- Both optional (empty = no limit), whole numbers 1–50, minimum ≤ maximum: the client mirror of
  `tournaments.invalid_team_size` (`teamSizeIssue` in `core/models/team.model.ts`). A broken rule shows
  `admin.tournaments.error.teamSizeRange` or `teamSizeOrder` under the fields once one of them was edited, and keeps the
  save disabled. The API refusal is translated (`tournaments.errors.invalid_team_size`) in the facade toast.
- Hint `admin.tournaments.form.teamSize.hint` through the shared `app-field-hint`.
- Saved as `teamMinMembers` / `teamMaxMembers` of the tournament create/update request.

## Match duration (match scheduling)
- "Duración de cada partido (minutos)" (`admin.tournaments.form.matchDuration`), a number input after the team size, bound to `matchDurationMinutes`: 90 for a new tournament and for a stored tournament without the field.
- Whole number 15–300: the client mirror of `tournaments.invalid_match_duration`. An invalid value shows `admin.tournaments.error.matchDurationRange` once edited (or on a save attempt) and nothing is sent; the API refusal is translated (`tournaments.errors.invalid_match_duration`).
- Hint `admin.tournaments.form.matchDuration.hint` through the shared `app-field-hint`: the draw planner's schedule books this much court time per match. The same value can be changed from the planner's "Cronograma" step.
- Saved as an integer in the tournament create/update request.

## Plan month limit (round 4 S6)

- The organization's plan limits its tournaments per calendar month (the initial plan: 1). Only the API can check it, because it needs the organization's other tournaments: a create, a date change or an un-cancel into a month already at the limit returns `409 tournaments.plan_month_limit`.
- The repository maps it to `tournaments.errors.plan_month_limit`; the facade shows it in the error toast, and the form shows it under the dates (`data-error="plan-month-limit"`, `role="alert"`) after that save attempt, keeping the form open: "Tu plan permite 1 torneo por mes y ese mes ya tiene un torneo." (es, with en and pt translations).

## Eligibility profile (R2b)
- `zh-select` next to gender and category, listing the organization's profiles (`facade.eligibilityProfiles()`); inactive ones carry an "inactive" suffix and stay assignable.
- Help text (`admin.tournaments.form.eligibilityProfileHint`): an active profile defines who may register in each place and replaces the tournament's category, gender and modality; an inactive profile is ignored and the tournament's own rules apply (L8).
- The choice lives in its own `FormControl`, outside the tournament form, because the tournament contract does not carry it. Editing reads the assignment with `facade.loadEligibilityProfileId`; while it loads the picker is disabled (`role="status"` note). If it cannot be read the picker stays disabled with the translated reason, so a save can never clear an unknown assignment.
- On submit the facade receives the profile only when the choice changed (`null` clears it), and assigns it through `PUT /api/admin/tournaments/{id}/eligibility-profile` after the tournament save. A failed assignment keeps the saved tournament and shows `admin.tournaments.eligibilityProfile.assignFailed` with the reason.

Why here and not on the profiles page: a tournament has at most one profile and the profile overrides the gender, category and modality chosen in this same form, so the operator decides both together; the profiles page would need a tournament picker per profile and would hide the override from the tournament screen.

## Field hints and alignment (S10)
- Every hint under a field uses the shared `app-field-hint` (the `zh-select` hints too): a one-line hint stays inline;
  a longer one (eligibility profile, visibility help, registration window) is cut to one line with an "i" toggle
  (`aria-expanded`) that opens it.
- The grid cells start at the top and every field spaces label, control and hint with `--zh-space-xs` (the `zh-select`
  rhythm), so the controls and the hints of a row line up whatever the hint length.
- The public link box keeps `--zh-space-md` from the visibility help above it.
- Native inputs, selects and textareas use the shared `form-control` mixins, the same as `zh-select`: every control of
  the grid has the `--zh-control-height`, radius and type and fills its cell (S6). `app-date-input` keeps its own style.
- The gender select offers the genders that apply to tournaments (`appliesToTournaments`: "Mixto" yes, "Sin definir"
  no), plus the stored gender of the edited tournament (S4).

## Validation and disabled submit
Complexes are picked with `zh-option-cards` (`card` variant, multiple, `stadium` icon, address and city as description). The first selected complex is the primary one (`complexId`); the selector turns invalid after a submit without complexes.

Submit is disabled while the form is invalid (required name, sport, modality, dates, gender; date ranges; `maxPairs ≥ 2`; key pattern). On submit the form also requires at least one complex and checks key/name uniqueness.

## States
- Create / edit
- Registration dates disabled until both tournament dates exist (with hint)
- Courts loading / empty
- Public with link / public pending link / private
- Saving (async-button loader); save errors are reported by the facade toast (`tournaments.errors.forbidden` for a tenant refusal, `toast.error` otherwise)

## Accessibility
- The share link is a real anchor with the full URL as text; the copy button has a translated `aria-label` and visible text; the icon is `aria-hidden`.
- The pending-link note uses `role="status"`.

## i18n
`admin.tournaments.form.*`, `admin.tournaments.form.visibility.*`, `admin.tournaments.share.*`, `admin.tournaments.error.*`, `admin.tournaments.eligibilityProfile.*`, `eligibility_profiles.errors.*`, `tournaments.errors.*`, `common.*` in es, en and pt.

## Theming
Share block uses `--zh-surface-muted`, `--zh-border-subtle`, `--zh-text-link` and spacing/radius tokens. No hardcoded colors in the new styles.

## Reuse guidance
Build public tournament URLs only through `PublicTournamentLinkService` / `publicTournamentPath` so backoffice links and the public route stay in sync.
