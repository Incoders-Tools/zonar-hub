# PublicCourtBackdropComponent

## Purpose

Decorative background of the public tournament heroes (round 4 S3): the tournament list header and the tournament detail hero. It paints a floodlit court: the darkened theme hero colour with two glows, one soft light beam, and a padel court (walls, net, service lines, centre service line) drawn in perspective with SVG lines.

## Inputs / Outputs

None.

## Usage

Place it as the first child of a positioned container (`position: relative; isolation: isolate`) and give the content a higher stacking order (`position: relative; z-index: 1`). The backdrop fills the container and takes its border radius.

```html
<header class="hero">
  <app-public-court-backdrop />
  <div class="hero__content">…</div>
</header>
```

## Dependencies

None (CSS and SVG only, no 3D library).

## Variants and states

One look. The court lines draw themselves once on load (1.8 s); with `prefers-reduced-motion: reduce` they appear at once.

## Accessibility notes

The host is `aria-hidden="true"` and the SVG is not focusable; it carries no text. The background is always dark, so content on it uses the white public ink tokens (`--zh-public-hero-ink`, `--zh-public-hero-ink-soft`), which stay above 4.5:1 on the darkened base of every theme.

## i18n considerations

No text.

## Theming considerations

Uses the public showcase tokens of `src/styles/_tokens.scss`: `--zh-public-hero-base` (theme `--zh-hero-gradient-start` darkened), `--zh-public-hero-glow` (theme `--zh-hero-gradient-end`), `--zh-public-court-line` and `--zh-public-glass`. Green in court-energy, clay in clay-match, indigo in night-arena.

## Reuse guidance

Only for public showcase heroes; backoffice screens keep plain surfaces.
