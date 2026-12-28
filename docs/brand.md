# Brand sheet

WinZoomDraw has its own dialect of the dot-style family: **Cuentahilos**.

## Idea

A cuentahilos, or linen tester, is the folding loupe a printer stands on a sheet. You unfold it, look closer, and fold it away. WinZoomDraw is that gesture on a screen: it lasts as long as you hold the key.

## Symbol

The loupe half folded, seen from the side: two plates, each with its opening, and the arm between them. It is one path on a 16-unit grid with a two-unit margin, in `assets/_build/build.ts`.

- Light: ultra on offwhite. Dark: pale on ink. Mono: `currentColor`.
- Clear space: a quarter of its side. Minimum size: 16 px.
- Lockup: the symbol and the name in Unbounded 800.

## Colour

| Token | Hex | Use |
| --- | --- | --- |
| ink | `#0C0B0B` | Dark ground; text on light |
| offwhite | `#EEEAE4` | Light ground; text on dark |
| ultra | `#12078F` | Symbol, labels and art on light; avatar ground |
| pale | `#C5C2EB` | Symbol, labels and art on dark |
| muted | `#A39D96` / `#5B5650` | Secondary text and rules, on dark / on light |

The app's red, `#FF3B30`, is product ink. It appears only in real captures of the app.

## Type

Unbounded 800, tracking -0.045em, for display. Schibsted Grotesk for everything else; labels are 600, uppercase, tracked 0.14em. Nothing under 13 px.

## Art

One subject: the loupe on a sheet, enlarging the stroke that runs under it. It is ray-marched in `assets/_build/loupe.js` and printed with a 4x4 ordered dither, one ink on transparency, at 2x.

## Voice

Dry developer English. Say what a gesture does, with its number.

## Files

| Path | What |
| --- | --- |
| `assets/readme/hero-*.png` | README hero, 1600x880 |
| `assets/demo/demo.gif` | A real recording of the app over `scene.png`. Screen captures leave the pointer out, so it is painted in |
| `assets/social/social-preview.png` | GitHub social preview, 1280x640 |
| `assets/brand/` | Symbol, lockup, avatar |
| `assets/art/` | The dithered loupe, one file per ground |

No favicon: there is no web surface.

## Rebuild

```powershell
bun assets/_build/build.ts      # everything but the demo; needs Bun and Chrome
.\assets\_build\demo.ps1        # the demo; run it as administrator with the app running
```

`demo.ps1` also needs ImageMagick 7 and a 1920x1080 screen.

## Family statement

Carries D1-D13 of dot-style. Nearest sibling: opencode-remote-cd. Differs on: metaphor, header device (a ruled gesture list), display weight, hero composition. Borrowed: nothing. Owner approval: pending.
