# SportsFormPanelComponent

## Purpose

Create and edit form of a global sport catalog entry (system admin): name, icon, icon type, scoring kind, active
flag, modalities and the technical key and order. Saves through `SportsFacadeService` (`POST`/`PUT /api/admin/sports`).

## Inputs and outputs

| Name | Type | Description |
| --- | --- | --- |
| `sport` (input) | `Sport \| null` | Sport to edit; null creates one. The form re-fills whenever it changes. |
| `modalities` (input) | `TournamentModality[]` | Modalities offered in the selection grid (active ones). |
| `saving` (input) | `boolean` | The facade is saving: the submit button shows a spinner. |
| `saved` (output) | `void` | The sport was saved. |
| `cancelled` (output) | `void` | Cancel was pressed. |

## Fields

| Control | Rules |
| --- | --- |
| `name` | Required, unique in the list. Generates the key while creating. |
| `icon`, `iconSource` | Emoji or SVG key; preview next to the input. |
| `scoringKind` | "Forma de puntuar" (S3): `sets` ("Por sets": padel, tennis) or `goals` ("Por goles": football, rugby), shared `zh-option-cards` (single). Default `sets`; a sport without one reads as `sets`. It is the default scoring of a new draw of the sport; each draw can change it. |
| `isActive` | Shared active toggle. |
| modalities | At least one (`modalityRequired`); the first one is the primary one. |
| `key`, `sortOrder` | Technical fields (system admin): key `^[a-z_]+$`, unique; order unique except 0. |

A non-system admin editing a sport can only change `isActive`; every catalog field, the scoring kind included, is
disabled.

## Dependencies

`SportsFacadeService`, `AuthService`, `I18nService`; shared `FormShellComponent`, `ZhOptionCardsComponent`,
`ChildCollectionGridComponent`, `ActiveToggleComponent`, `SportIconComponent`, `AsyncButtonComponent`,
`ZhFormActionsComponent`, `CollapsibleSectionComponent`.

## Accessibility, i18n and theming

- The scoring kind cards are a radio group labelled by "Forma de puntuar" (`aria-labelledby`); each card has the
  sports it fits as its description.
- Keys under `admin.sports.form.*` (`scoringKind`, `scoringKindSets`, `scoringKindSetsHint`, `scoringKindGoals`,
  `scoringKindGoalsHint`, `scoringKindHint`) and `admin.sports.error.*`; es, en and pt.
- Semantic `--zh-*` tokens only.

## Reuse guidance

The scoring kind values come from `SCORING_KINDS` (`core/models/sport.model.ts`); `toScoringKind` normalises an API
value. The draw planner offers the same choice per draw.
