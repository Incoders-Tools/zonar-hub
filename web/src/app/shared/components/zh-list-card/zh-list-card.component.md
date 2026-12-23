# ZhListCardComponent and ZhListCardFactComponent

## Purpose

The one card body used by every cards view in the app. A page that renders a list through `<zh-collection-view>` puts a `<zh-list-card>` inside its `#cardTpl`; the collection view supplies the frame (surface, padding, radius, shadow, hover, focus) and the row actions, so every card in the system looks and behaves the same.

The card has three parts:

1. **Header**: optional eyebrow (type, code, club), the title (clamped to two lines, full text in the `title` tooltip), an optional one-line subtitle, and on the right an optional projected control (toggle) plus the status pill.
2. **Description**: optional, clamped to three lines.
3. **Facts**: a compact label/value grid of `<zh-list-card-fact>` items, each with an optional decorative icon.

## Usage

```html
<zh-collection-view viewKey="admin-tournaments" [items]="rows()" [rowActions]="rowActions" (rowAction)="onRowActionClicked($event)">
  <ng-template #cardTpl let-row>
    <zh-list-card
      [title]="row.name"
      [eyebrow]="row.tournamentTypeName"
      [status]="row.statusLabel | t"
      [statusVariant]="row.statusVariant">
      <zh-list-card-fact icon="location_on" [label]="'admin.tournaments.column.complex' | t" wide>{{ row.complexName }}</zh-list-card-fact>
      <zh-list-card-fact icon="event" [label]="'admin.tournaments.column.startDate' | t">{{ row.startDate | formatDate }}</zh-list-card-fact>
    </zh-list-card>
  </ng-template>
</zh-collection-view>
```

Import both components with `imports: [...ZH_LIST_CARD]` (from `zh-list-card.component.ts`).

## Inputs: `zh-list-card`

| Input | Type | Default | Notes |
|---|---|---|---|
| `title` | `string` | required | Card heading (`<h3>`); also names the `<article>` through `aria-labelledby`. |
| `eyebrow` | `string \| null` | `null` | Small uppercase line above the title. |
| `subtitle` | `string \| null` | `null` | One line under the title (email, address); ellipsis when long. |
| `description` | `string \| null` | `null` | Longer free text (notes, descriptions); up to three lines. |
| `status` | `string \| null` | `null` | Translated status label; no pill when empty. |
| `statusVariant` | `ZhListCardStatusVariant` | `'neutral'` | `active`, `success`, `inactive`, `neutral`, `info`, `warning`, `danger`; any other value renders the neutral pill. Same variants as the `app-data-table` pills. |
| `badge` | `string \| null` | `null` | Secondary pill shown before the status (for example the "Primary" organization marker). |
| `badgeVariant` | `ZhListCardStatusVariant` | `'info'` | Variant of `badge`. |

All text inputs are already-translated strings: pages keep their own keys and pipes (`| t`, `| formatDate`). Conditional translations use `cond ? (key | t) : null`, so the pipe never receives an empty key.

## Content slots: `zh-list-card`

| Slot | Use |
|---|---|
| default | `<zh-list-card-fact>` items. |
| `[zhListCardAside]` | A control next to the status, for example `<app-active-toggle zhListCardAside>`. |
| `[zhListCardEyebrow]` | Rich eyebrow content, for example a sport icon plus key. |
| `[zhListCardMedia]` | A full-bleed image at the top of the card (flyer thumbnails), shown at 16:9. |

Empty slots collapse with `:empty`. Do not use `:has()` for this: emulated view encapsulation rewrites the selector inside `:has()` and it never matches projected content.

## Inputs: `zh-list-card-fact`

| Input | Type | Default | Notes |
|---|---|---|---|
| `label` | `string` | required | Translated label shown above the value. |
| `icon` | `string \| null` | `null` | Material icon ligature; decorative (`aria-hidden`). |
| `wide` | `boolean` (attribute) | `false` | Spans the whole row; use for long values (venue, message, organizations). |

The value is the projected content. Format dates with `| formatDate` (the user's date format, `dd/MM/yyyy` by default), never as raw ISO strings.

## Outputs

None. Actions come from `zh-collection-view` `rowActions`, and projected controls keep their own outputs.

## Dependencies

- Angular `input`, `booleanAttribute`; `MatIcon` (fact icon).
- Rendered inside `ZhCollectionViewComponent` (frame and actions).

## States and variants

- Status pill variants as listed above; no pill when `status` is empty.
- Optional eyebrow, subtitle, description, badge, aside, media, and facts: each one disappears when it has no content.
- Long titles clamp to two lines, descriptions and fact values to three, subtitles to one line; the full title and subtitle stay available as tooltips.

## Accessibility

- Each card is an `<article>` named by its `<h3>` title.
- Facts are a `role="list"` of `role="listitem"` entries; each one reads as "label value". Icons are decorative.
- Status text is always visible text, never conveyed by color alone.
- The actions (in `zh-collection-view`) are native buttons, reachable with Tab; the "more" menu is a Material menu with arrow-key navigation and Escape to close.

## i18n

No hardcoded text: every label, status, and eyebrow is passed already translated. `zh-collection-view` adds `common.moreActions` for the overflow button (es/en/pt).

## Theming

Only `--zh-*` tokens: text (`--zh-text-primary|secondary|muted`), borders, `--zh-status-*-bg/-text`, `--zh-error-soft`/`--zh-danger`, spacing, radius, and font-size tokens. Works in court-energy, clay-match, and night-arena without overrides.

## Testing

`zh-list-card.component.spec.ts` covers the heading and its accessible name, status pill variants and the neutral fallback, the secondary badge, optional eyebrow/subtitle/description, facts (list roles, label, value, icon, `wide`), and collapsing or showing the media, facts, and aside slots.

## Reuse guidance

- Use it for every `#cardTpl`; do not add page-local card classes. Page SCSS may only style content it projects (for example the sports eyebrow icon alignment).
- Keep the facts the same as the table columns so both views carry the same information.
- Put row actions in `rowActions`, never as buttons inside the card body.
