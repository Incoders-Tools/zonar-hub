# DrawMatchDetailComponent

## Purpose

Modal panel with the details of one draw match: status badge, round, court, date and time, score (the same set-per-row block as the cards, or goals) and duration (from `startedAt` / `finishedAt`). Opened by `app-tournament-bracket` when a match card is activated and the view is not `interactive`.

It follows the repository's overlay dialog pattern (`app-confirm-dialog`): a fixed overlay with a centred panel, `--zh-surface-overlay` backdrop and elevated surface.

## Inputs

| Input | Type | Description |
|---|---|---|
| `match` | `DrawMatchView` | Prepared by `buildDrawView`. |

## Outputs

| Output | Payload | When |
|---|---|---|
| `closed` | `void` | Close button, Escape or backdrop click. The parent removes the panel and returns focus to the card. |

## Dependencies

`app-draw-set-scores`, `app-status-badge`, `FormatDatePipe` (date in the user's date format), `CdkTrapFocus`, `MatIcon`, `TranslatePipe`, `I18nService`.

## States

- With sets (`odd/tasks/production-review-round-4.md` S9): the two sides as a list (`match-detail__side`; the winner bold on the soft brand tint with a check icon and hidden "Winner" text), then one row per set (`app-draw-set-scores`: `Set 1   7 – 6  (12–10)`, tie-break in parentheses, "Super tie-break" for a deciding one, the live set of a match in progress marked). Each set is spoken once ("Set 1: 7-6, tie-break 12-10"). Team names are the team's display name, never its members.
- With goals (goals draws, standings statistics S3): table with the team and its goals, plus a Penales column when a shoot-out decided the match; a draw adds an "Empate" tag under the table and marks no winner. A match in progress shows its live goals.
- Without sets or goals: both pair names and "No score yet".
- Scheduled match (`match.schedule`, match scheduling S5): the date and time fact reads the planned long day and time (`Sábado, 26 de diciembre · 18:30`, locale-aware); the court fact reads the result's court, else the scheduled court.
- Court or schedule missing: "To be confirmed".
- Duration shown only when both timestamps exist and the difference is positive (`1 h 25 min`, `40 min`).

Status badge mapping: scheduled → `upcoming`, inProgress → `in-progress`, completed → `completed`, walkover / retired → `warning`.

## Accessibility notes

`role="dialog"`, `aria-modal="true"`, labelled by the `h2` title; focus is trapped and captured on open; the close button has a translated `aria-label`; facts use a description list.

## i18n notes

`bracket.detail.*`, `bracket.score.*`, `bracket.status.*`, `bracket.duration.*`, `bracket.match.winner`, `common.close`. The duration label follows locale changes.

## Theming notes

Tokens only: `--zh-surface-overlay`, `--zh-surface-elevated`, `--zh-elevation-lg`, `--zh-primary-soft`, `--zh-success`, text and border tokens.

## Reuse guidance

Use through `app-tournament-bracket`. Admin result entry (F3) uses its own form dialog, not this read-only panel.
