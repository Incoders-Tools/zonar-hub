# DrawShuffleComponent (`zh-draw-shuffle`)

## Purpose

Animated draw (round 4 S5): it shows how the papers were mixed and drawn by hand. Folded papers with the participant
labels shuffle in a glass bowl, then one paper at a time is drawn, unfolds and flies to its slot in the grid. The host
renders the final grid first; the slots stay transparent until their paper lands, so the grid fills up one entity at a
time, in slot order.

## Inputs

None. The host starts a run with `play(run: DrawShuffleRun)`:

| Field | Type | Meaning |
| --- | --- | --- |
| `seed` | `string` | Draw seed (or any stable string): the shuffle moves the same way for the same draw. |
| `papers` | `DrawShufflePaper[]` | `{ id, label, announcement }` in slot order. Build them with `drawShufflePapers(draw, translate)`. |
| `target` | `(paper, used) => HTMLElement \| null` | The paper's slot in the rendered grid; null skips it. `findDrawSlotTarget(root, paper, used)` covers the shared bracket. |

`play` returns `false` (and emits `finished` at once) when nothing animates: reduced motion, no Web Animations API or
no paper with a slot. `skip()` ends a run at once. `running` is a read-only signal.

## Outputs

| Output | Payload | When |
| --- | --- | --- |
| `placed` | `DrawShufflePaper` | A paper reached its slot. |
| `finished` | `void` | The run ended: every paper landed, "Saltar", reduced motion or nothing to draw. Emitted once per `play`. |

## Timings (`drawShuffleTimeline(count)`)

| Phase | Duration |
| --- | --- |
| Shuffle ("Mezclando…") | 1.5 s, papers tumbling with seeded offsets and turns |
| Between two landings | 700 ms at most; `(12 s − 1.5 s − 650 ms − 200 ms) / (count − 1)` when that is shorter (16 papers ≈ 643 ms, 24 ≈ 419 ms, 64 ≈ 153 ms) |
| One flight | 1.1 × the gap, between 240 and 650 ms: rises out of the bowl unfolding (first 36 %), then flies to the slot |
| Landing | the slot fades in (180 ms) under the paper, which fades out and is removed |
| Whole run | never more than 12 s (8 papers ≈ 7.3 s) |

## Dependencies

`I18nService`, `TranslatePipe`, `draw-shuffle.sequence.ts` (papers, slot lookup, timeline, seeded random, motion check).
No animation library: the Web Animations API (`Element.animate`) and CSS.

## Variants and states

- Idle: nothing rendered (`[data-draw-shuffle]` is `hidden`).
- Shuffling: bowl with up to 14 folded papers, status "Mezclando…", count "0 de N".
- Drawing: one flying paper at a time (flights may overlap for large draws), the status is the last placement.
- Finished / skipped: every paper, animation and timer removed; every slot shows again with its own opacity.
- Below 600 px the panel is a compact row (small bowl, text and a full-width "Saltar").

## Accessibility notes

- The panel is a labelled region ("Sorteo animado"); the status is a polite live region that announces each placement
  ("Los Halcones al grupo A").
- "Saltar" is a native button with a descriptive accessible name; it never takes the focus by itself.
- Papers are `aria-hidden`; the grid underneath keeps its own semantics.
- `prefers-reduced-motion: reduce`: no run at all, the grid is final at once (also hidden by CSS if a run was going).

## i18n considerations

Keys `drawShuffle.region`, `drawShuffle.shuffling`, `drawShuffle.skip`, `drawShuffle.skipLabel` and
`drawShuffle.count` (`{placed}`, `{total}`) in es, en and pt. The announcements come translated in the papers
(`adminDraw.animation.*` for the planner).

## Theming considerations

`ViewEncapsulation.None` (the papers are created outside Angular's view), so every class is prefixed `zh-draw-shuffle`.
Only tokens: the panel is a regular card (`card` mixin, `--zh-elevation-lg`); the bowl takes the public floodlit court
hue (`--zh-public-hero-base`, `--zh-public-hero-glow`, `--zh-public-glass*`, `--zh-public-court-line`); papers use
`--zh-surface-card`, `--zh-text-primary` and `--zh-border-default`; the drawn paper carries the ball-yellow edge
(`--zh-public-ball`). Layer and panel sit on `--zh-z-popover`.

## Performance

Only `transform` and `opacity` animate. A flying paper gets `will-change: transform, opacity` and drops it when it lands.
Slot positions are read once per flight (`getBoundingClientRect`); a slot off screen or under the bowl is scrolled into
view first.

## Reuse guidance

- Use it for any "draw reveal" over a grid that is already rendered: give it the papers in the order the grid shows the
  slots and a `target` lookup.
- Mark new slot elements with `data-draw-slot="<participantId>"` so `findDrawSlotTarget` finds them without relying on
  titles or table rows.
- Never block the host's actions while it runs; end it (`skip()`) when the grid it animates changes.
