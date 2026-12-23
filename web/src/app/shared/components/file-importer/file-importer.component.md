# FileImporterComponent

## Purpose

Shared three-step importer for spreadsheet uploads: download the template, fill it in, upload and process it.
Used by the players importer (`admin-players-page`) and the registrations importer (`admin-registrations-page`).
The component owns the layout, the file selection (native picker or drag-and-drop) and the file-type check.
The page owns the template content, the processing call, the preview, the confirmation and the success state.

## Inputs

| Input | Type | Default | Description |
|---|---|---|---|
| `keyPrefix` | `string` (required) | — | Translation key prefix; see i18n below. |
| `icon` | `string` | `'upload_file'` | Material Symbols icon of the header. |
| `accept` | `string` | `'.xlsx,.xls,.csv'` | Accepted extensions or MIME types, as in the native `accept` attribute. Also shown in step 2. |
| `file` | `File \| null` | `null` | Selected file. The page keeps it so it can reset the importer. |
| `processing` | `boolean` | `false` | Shows the spinner on the process button and blocks replace/clear. |
| `disabled` | `boolean` | `false` | Blocks every step while a business prerequisite is missing. |
| `disabledHintKey` | `string` | `''` | Translation key that explains why the importer is disabled. |

## Outputs

| Output | Payload | When |
|---|---|---|
| `templateRequested` | `void` | Step 1 "download template" button. |
| `fileChange` | `File \| null` | A file of an accepted type is picked or dropped (`File`), or the user clears it (`null`). |
| `processRequested` | `void` | Step 3 process button; enabled only with a file and while not disabled. |

## Content projection

`[fileImporterPrerequisite]` renders between the header and the steps. The registrations page projects its
tournament selector there.

## Dependencies

`AsyncButtonComponent` (with `block` for full-width card actions), `MatIcon`, `TranslatePipe`.

## Variants and states

| State | Behavior |
|---|---|
| Empty | Step 3 shows a dashed drop zone; the process button is disabled. |
| Drag over | The drop zone is highlighted with the primary tokens. |
| File selected | The drop zone becomes a file card with name, size, replace and remove actions; the process button is enabled. |
| Rejected | A dropped file of another type is not emitted; `fileImporter.invalidType` is shown. |
| Processing | The process button shows the async-button spinner; replace and remove are disabled. |
| Disabled | Every action is disabled and `disabledHintKey` is shown as a notice. |

Preview, error after processing, and success are page states, rendered by the page below or instead of the importer.

## Layout

- Three equal-height cards (CSS grid `stretch`); each card pins its actions to the bottom (`margin-top: auto`),
  so the buttons of every step line up regardless of text length.
- Primary action (process) uses the primary variant; template download uses the secondary variant.
- Tablet: two columns with step 3 spanning the full row. Mobile: one column.

## Accessibility

- Steps are an ordered list; each step has a heading.
- The drop zone is a native `<button>`: focusable, Enter/Space opens the file picker. The native input is hidden.
- Replace and remove are icon buttons with translated `aria-label` and `title`.
- After removing a file, focus moves to the drop zone.
- The selection area is `aria-live="polite"`; the rejection message uses `role="alert"`; the disabled notice uses `role="status"`.
- Icons are decorative (`aria-hidden`); text always carries the meaning.

## i18n

Page-specific keys read from `keyPrefix`: `title`, `description`, `step1`, `step1Desc`, `downloadBtn`, `step2`,
`step2Desc`, `step3`, `step3Desc`, `selectFile`, `processFile`.
Shared keys: `fileImporter.dropHint`, `fileImporter.acceptedFormats`, `fileImporter.replace`, `fileImporter.clear`,
`fileImporter.invalidType` (es, en, pt).

## Theming

Only semantic tokens (`--zh-primary`, `--zh-primary-soft`, `--zh-surface-*`, `--zh-border-*`, `--zh-info-*`,
`--zh-danger*`, spacing, radius, typography) and the shared `card`, `focus-ring` and `truncate` mixins.

## Reuse guidance

Use it for every "template + upload + process" flow. Give the feature its own `<feature>.importer.*` keys and keep
parsing, preview and confirmation in the page or its facade. Do not add page-local step cards or `.btn` classes.
