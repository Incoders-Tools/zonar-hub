# RegistrationHeroComponent

## Purpose

Hero of the public registration wizard (`odd/tasks/registration-experience.md`, S3), in the style of the public tournament page: the floodlit court, the tournament name as the title with "Inscripción al torneo" under it, the facts strip, the places or waitlist chip, the line-up of the registration and the three steps.

## Inputs

| Input | Type | Default | Use |
|---|---|---|---|
| `tournament` | `PublicTournament` (required) | — | Name, dates, complex, category, gender |
| `tournamentPath` | `string` (required) | — | Link of the back pill |
| `feeText` | `string \| null` | `null` | Formatted fee per pair; the fee fact shows only with a value |
| `placesLeftText` | `string \| null` | `null` | "Quedan n lugares" |
| `waitlistOnly` | `boolean` | `false` | Replaces the places with the waiting-list message |
| `lineup` | `RegistrationLineupMember[]` | `[]` | One row per slot: number, label, name (`''` while empty) |
| `team` | `RegistrationTeamSummary \| null` | `null` | Teams tournament (`odd/tasks/teams.md`, S2): one line with the team icon, "Equipo", the team name (`''` while none) and the member count text instead of the slot rows; the fee reads "Inscripción por equipo" |
| `steps` | `RegistrationStep[]` | `[]` | Label key and `done`, `current` or `upcoming` |
| `stepText` | `string` | `''` | "Paso n de 3", announced politely |

## Outputs

| Output | When |
|---|---|
| `tutorialRequested` | The tutorial pill is pressed |

## Dependencies

`PublicCourtBackdropComponent`, `RouterLink`, `MatIcon`, `TranslatePipe`, `FormatDatePipe`.

## Variants and states

- The line-up number is dashed while the slot is empty and lit in the ball colour once it has a name.
- The current step's segment and marker are lit; done steps show a check; on phones only the current step keeps its label.
- The capacity chip hides when there is neither a places count nor a waiting list.
- With `team`, the line-up is one lit line once the team has a name, with its member count under it (hidden while null).

## Accessibility

- One `h1` (tournament name and page); the facts are a `dl` under a visually hidden heading; the line-up is an `aside` named by its heading with an ordered list.
- The steps are an ordered list named "Pasos de la inscripción" with `aria-current="step"`; a polite line announces "Paso n de 3".
- The background is always dark: text uses the white public ink tokens, and the focus ring is white.

## i18n

`registration.title`, `registration.public.backToTournament`, `registration.tutorial.open`, `registration.public.lineup.*`, `registration.public.steps.label`, `registration.public.waitlistOnly`, `publicTournaments.detail.factsLabel`, `publicTournaments.field.registrationFee`, `publicTournaments.field.registrationFeePerTeam`, `registration.public.team.title`, `tournaments.dates|complex|category|gender`, and the step label keys passed in.

## Theming

Public showcase tokens (`--zh-public-hero-*`, `--zh-public-glass*`, `--zh-public-ball*`), so it follows court-energy, clay-match and night-arena like the tournament page. Transitions are off with `prefers-reduced-motion: reduce`.

## Reuse guidance

Specific to the registration wizard; the tournament page and the confirmed pairs page keep their own heroes, which share the backdrop and tokens.
