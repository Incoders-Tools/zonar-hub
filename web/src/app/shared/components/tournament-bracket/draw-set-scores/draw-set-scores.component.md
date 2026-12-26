# DrawSetScoresComponent (`app-draw-set-scores`)

## Purpose

The set-per-row score block of set sports (`odd/tasks/production-review-round-4.md` S9, decision L2 "Un set por fila"). Below the two names of a match, one row per set:

```
Set 1            7 – 6  (12–10)
Set 2            6 – 4
Super tie-break  10 – 8
```

Games and tie-break points read home – away, in the same order as the names above. Tie-break points sit in parentheses at the same size as the games, never as a superscript. The match card (Cuadro, Lista and Completo) and the match detail both render it, so every view reads the same score.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `rows` | `DrawScoreRowView[]` | required | `DrawMatchView.scoreRows` from `buildDrawView`: label (`Set 1` or `Super tie-break`), games, set winner, tie-break text `(12–10)`, live flag and spoken text. Empty renders nothing. |
| `compact` | `boolean` | `false` | Overview card: smaller type and tighter rows. |
| `label` | `string` | `''` | Accessible name of the list ("Resultado por set"); omitted when empty. |

## Outputs

None.

## Dependencies

`TranslatePipe` (live set text). No services.

## Rules (in `draw-view.model.ts`)

- The third set is a super tie-break when the draw plays one (`options.scoring.thirdSetSuperTiebreak`, or `options.thirdSetSuperTiebreak` in older drafts) or when its score can only be one (10 points or more). It is labelled "Super tie-break" and has no tie-break text.
- A 7-6 set with recorded tie-break points shows `(home–away)`.
- The games of each set winner are bold; the match winner is marked on the names of the card (bold row and check), not here.
- The last set of a match in progress is the live set (`set-scores__row--live`: a dot and the in-progress colour on its label).
- Goals draws have no rows (`scoreRows` is empty), whatever the payload carries.

## Variants and states

Regular and compact; live set; super tie-break row; empty (nothing rendered).

## Accessibility notes

Phrasing content only (spans with `role="list"` / `role="listitem"`), so it can sit inside a card button. Each row's visual part is `aria-hidden`; a visually hidden text speaks it once: "Set 1: 7-6, tie-break 12-10", "Super tie-break: 10-8", plus "En juego" on the live set. Inside a card button the card's own `aria-label` (unchanged: "Resultado 7-6(12-10), 6-4") is what is read; in the detail dialog the rows are read.

## i18n considerations

Keys: `bracket.detail.set` (`Set {n}`), `bracket.score.superTiebreak`, `bracket.score.setSpoken`, `bracket.score.setWithTiebreakSpoken`, `bracket.score.superTiebreakSpoken`, `bracket.score.live`, `bracket.score.label`, in es, en and pt. Labels arrive translated in the rows.

## Theming considerations

Tokens only: `--zh-text-primary` / `-secondary` / `-muted`, `--zh-warning` for the live set, `--zh-space-*`, `--zh-font-size-*`. The three columns line up across rows with CSS subgrid.

## Reuse guidance

Use it wherever a set score of a draw match is shown. Do not render per-side set cells or superscript tie-breaks again.
