---
name: darkfantasy-setup
description: Rebuild the greybox test scene, the ASCII fullscreen pass, the glyph atlas, the palette or the movement testbed via the Dark Fantasy editor menu. Use when the scene/renderer looks wrong or empty, after pulling changes, or when a design/04-05 value changed.
---

> Legacy setup guide: ASCII-specific menus and palette instructions below were retired on 2026-11-11. Do not recreate ASCII assets or run broad old scene rebuilds. For the current renderer use ReadableRendererSetup and the approved color-palette document; preserve existing scene edits.

# Dark Fantasy setup menu

Everything the project builds procedurally lives in `Assets/Game/Editor/DarkFantasySetup.cs` and `AsciiAtlasBuilder.cs`, exposed as `Dark Fantasy/*` menu items. **Every step is idempotent** — re-running after a failure is the intended recovery, not a risk. Run them with `execute_menu_item`.

| Menu item | Does |
|---|---|
| `Dark Fantasy/Full Setup` | all of the below, in order, then saves + refreshes |
| `Dark Fantasy/Build Test Scene` | writes `Assets/Game/Scenes/DarkFantasy_Test.unity` (greybox + monolith) |
| `Dark Fantasy/Install ASCII Feature` | adds exactly one `ASCII Renderer B1` `FullScreenPassRendererFeature` to `PC_Renderer.asset` (keeps SSAO) + one `AsciiRuntimeController` in the scene |
| `Dark Fantasy/Clean Tutorial Content` | deletes leftover Unity Learn assets |
| `Dark Fantasy/Apply Retro Render Settings` | renderScale 0.5, point upscale, no MSAA/HDR |
| `Dark Fantasy/Add Monolith Embers` | ember VFX on the monolith — needs the test scene first |
| `Dark Fantasy/Build Movement Testbed` | gap lane, coyote ledge, steps, slopes, heights, sprint lane |
| `Dark Fantasy/Rebuild ASCII Atlas` | regenerates `Assets/Game/Art/ascii-atlas.png` — 16 tiles: 12 ramp glyphs sorted by *measured* pixel coverage + 4 directional (vertical, slash, horizontal, backslash). The package's own `Assets/AsciiRenderer/Textures/ascii-glyph-atlas.png` is the upstream default and is **not** what the project uses |
| `Dark Fantasy/Apply Design 04+05` | pushes `design/04-palette` + `design/05-render-artifacts` values into the controller: desaturated palette, tinted near-black void (A9), measured atlas (A8/A14), depth fade (A6), per-cell dither (A1) — needs `Install ASCII Feature` first |

Order matters where a step attaches to something: scene → ASCII feature → embers/testbed → palette.

**Coupling to remember:** `ApplyDesignPalette` copies `AsciiAtlasBuilder.GlyphCount` / `RampCount` (16 / 12) into the controller settings. Change the atlas layout → rebuild the atlas → re-run `Apply Design 04+05`, or the shader maps luminance onto the wrong tiles.

## Batch mode

The active scene in `-batchmode` is an empty untitled one, so batch entry points must open the test scene themselves. `BatchBuildMovementTestbed` exists for that; if you add a batch entry point, follow the same pattern.

```
"C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe" -batchmode -quit -projectPath C:\unity\darkFantasy\DarkFantasy -executeMethod DarkFantasy.EditorTools.DarkFantasySetup.FullSetup -logFile -
```

Close the editor first — batch and the editor fight over the project lock.

## After running

`read_console` and look for the `[DarkFantasy]` / `[AsciiAtlas]` summary lines — they report counts (features installed, assets removed, glyphs built). A `LogError` there means a prerequisite step was skipped, not that the tool is broken. Then run the EditMode suite (see `unity-editor-ops`).

## Changing behaviour

Edit the C# tool, not the scene or the `.asset` by hand — a hand-edited scene is wiped by the next rebuild. Values that come from design docs belong in `ApplyDesignPalette`, keeping the `design/04`+`05` reference in the comment so the two stay traceable.
