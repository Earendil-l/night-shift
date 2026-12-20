# Approved menu artwork

Installed the four approved PNGs in Assets/Nobet/Resources/Menu:

| Resource | Approved source |
| --- | --- |
| start | start-hq-lounge-v2.png |
| ending_good | ending-good-dam-v1.png |
| ending_mixed | ending-mixed-dam-v5.png |
| ending_bad | ending-bad-shore-v1.png |

All source/destination SHA256 hashes match. MenuArtImport keeps original non-power-of-two dimensions, uncompressed color, no mipmaps, bilinear filtering and clamped edges. RawImage uses EnvelopeParent to preserve aspect ratio while covering the screen. Existing ending selection/persistence rules are unchanged.

## Validation

- Unity Windows build succeeded, Builds/Windows/NightShift.exe updated.
- Standalone menu capture exercised all four actual resource/UI bindings at 1920x1080 and 1280x800: 8/8 passed texture identity and full-canvas coverage assertions. Original textures loaded at 1672x941.
- Screenshots visually inspected for the initial menu and all three endings; title/buttons remain readable.
- The menu-only capture uses an explicit artwork argument, without changing ending preferences, gameplay or checkpoint. Existing checkpoint hash remained unchanged.
- Normal desktop launch showed the HQ background at 2560x1440. Quit Game closed the window; player log contained no managed errors.
- Sandboxed automated runs completed all checks/screenshots, but returned native exit code 0xC0000005 during process shutdown (both DX12 and forced DX11). This shutdown behavior remains unclassified; it did not prevent the menu rendering checks. A clean normal-launch process exit code was not captured. No graphics API settings were changed.

Reproduce the isolated render check:

NightShift.exe -nobetMenuShots "<output-folder>" -logFile "<output-folder>/player.log"

This validates menu resource selection/rendering, not a full campaign playthrough.

## Upper-left menu layout

Removed the NIGHT SHIFT heading. MainOptions now anchors/pivots to the upper-left corner with 16 canvas-unit top/left margins and a vertical list spaced by 12 units. Main-menu button backgrounds now use the same FeatherPortrait edge-alpha effect as character cards, with no hard outline and 50% center opacity. Settings buttons retain their clipped frames. Actions remain unchanged. Windows build succeeded; standalone screenshots checked at 1920x1080 and 1280x800 with the heading absent and all four buttons visible inside the upper-left screen bounds. All four background resource checks still pass at both sizes.


