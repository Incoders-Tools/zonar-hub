# SocialSharePreviewComponent

## Purpose

Dialog that previews and downloads a shareable image (tournament, registration or general) for social networks. The preview is the same canvas that is downloaded, so the file is exactly what the operator sees.

## Inputs

| Input | Type | Default | Description |
|-------|------|---------|-------------|
| `payload` | `SocialSharePayload` | — | Required. `type`, `title`, optional `subtitle` and `details` (`{ label, value }`, already translated and formatted). Details with an empty value are not drawn. Optional `sportKey` (`padel`, `tennis`...) decides the court lines. |

## Outputs

| Output | Type | Description |
|--------|------|-------------|
| `close` | `void` | Close button, overlay click or Escape. |
| `shared` | `void` | The image was downloaded. |

## Dependencies

- `social-share-layout.ts`: `layoutShareImage` (one layout for preview and export), `renderShareImage`, `wrapText`, `formatDateRange`, `shareFileName`, `SHARE_FORMATS`.
- `ContentService.flyerBackgrounds()` for the optional image backgrounds.
- `I18nService`, `NotificationService`, `AsyncButtonComponent`, `TranslatePipe`.
- Logo `/uploads/zonar-hub/zonar-hub-logos/logo_horizontal_white.png`, cropped to its visible pixels.

## Layout

- Formats: Story / Reel 9:16 (1080 × 1920, default), Post 4:5 (1080 × 1350), Square 1:1 (1080 × 1080).
- Blocks, top to bottom: eyebrow pill (`share.eyebrow.<type>`), title (up to 4 lines), subtitle (organization, up to 2 lines), accent divider, then a label and a value per detail. The Zonar Hub logo sits in the footer.
- Every line is measured and wrapped; a word wider than the line is split, extra lines end with an ellipsis. Each block starts below the previous one. When the content does not fit, the type shrinks step by step; at the smallest size the last details are dropped.
- Safe margins keep text away from the edges; stories keep the top and bottom 250 px free for the platform interface.
- Content is left-aligned and centered vertically between the top margin and the footer.

## Variants and states

| State | Description |
|-------|-------------|
| Format | One of the three formats; the preview canvas and the hint change with it. |
| Background | Zonar Hub brand background (default, always available) or an active flyer background of the payload category or `general`, drawn with cover fit and a dark scrim. Flyer backgrounds carry no text: the facts are drawn over them. |
| Court lines | A faint padel court drawn under the text (`shareShowsCourtLines`): on every background when `sportKey` is `padel`; never for another sport; without a sport, only on the brand background. The preview and the download use the same render, so they always match. |
| Downloading | The download button shows its loading state. |
| Error | A background served without CORS blocks the export; `share.downloadError` is shown. |

The download name is `zonar-hub-<type>-<title-slug>-<format>.png`.

## Accessibility

- `role="dialog"`, `aria-modal="true"`, labelled by the dialog title. Escape closes it.
- Format and background buttons use `aria-pressed`; background swatches carry the background name as `aria-label`.
- The canvas has `role="img"` and an `aria-label` with the image text (empty details left out).

## i18n

`share.previewTitle`, `share.close`, `share.download`, `share.selectFormat`, `share.format.*`, `share.formatHint.*`, `share.selectBackground`, `share.background.brand`, `share.eyebrow.*`, `share.downloadError` in es, en and pt. Callers translate detail labels (`share.detail.*`) and format dates before building the payload.

## Theming

The dialog uses `--zh-*` tokens. The image uses the fixed `ZONAR_BRAND` colors on purpose: a shared image carries the brand and must look the same under every theme.

## Reuse guidance

Render `<app-social-share-preview [payload]="payload" (close)="...">` inside an `@if`. Put facts in `details` instead of composing text with emojis; leave a value empty to skip it. Organization logos are planned for later.
