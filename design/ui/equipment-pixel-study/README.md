# Equipment A/B — 2026-11-08

User requested two equipment versions on an identical background, followed by production of drawings, textures and sprites. Both candidates exist; no winner approved. No runtime UI replacement performed.

## Preview
Open index.html in a browser (serve over localhost for export). Use the side-by-side/full-width toggle and muted/bright selection toggle. A: composite world and UI at 400×224, upscale 4×. B: identical world at 400×224, separate UI at 800×448, upscale 2×. Point upscaling. Departure Mono in both; generated text is not used. Browser implementation approximates the rendering choices; not a Unity render, gamma/grain and motion not reproduced. Default 224-line world is an experiment, not an approved UI budget.

A/B PNGs are 1600×896. comparison.png shows both plus the asset sheet. The original background is AI-generated concept art, not the actual game scene. Source edited through built-in imagegen: preserve central skeleton, camera, courtyard, light and palette; remove every UI element/text/icon, fill behind it. Original source was the session equipment concept. This background is for design review only, not a shipped game backdrop.

## Asset production
`Assets/Game/Art/UI/AshenEquipment/` contains ten original deterministic PNG assets: panel, idle/hover/selected/disabled slots, keycap, divider, selection marker, lantern icon and grain texture. Transparent pixels preserved. Procedural drawing code lives in index.html; export.cjs exports the same assets used in preview. import-settings.json records point filtering, no mipmaps/compression, alpha, nine-slice borders and usage. Nothing is automatically wired into existing scenes.

Run export.cjs with Playwright available through NODE_PATH and Chrome installed. It serves only this local directory on an ephemeral loopback port and exits after export. `validation.json` records export result. Export uses browser Canvas, not image manipulation of generated text: the UI is drawn from code and a real font over the clean generated plate.

## Review observations / limitations
A visibly loses tiny slot labels and fine Cyrillic shapes. B preserves the pixel aesthetic and more legibility. B is agent recommendation, NOT acceptance. Avoid selecting a winner solely from a scaled browser screenshot; inspect full size and later real game motion. Small labels remain candidates for enlargement/removal in both. Layout and dummy slots are demonstration only, not the canonical eleven equipment slots. No new equipment mechanics, stat values or color accents approved.

Palette uses #12151D, #595B59, #BDBAA9, #F1E6CC. Selection differs by border, left marker and fill, not color alone. Follow docs/game-design/color-palette.md before changing palette. UI-specific gamma/contrast and all supported screen sizes still require Unity checks.

Next: user selects rendering direction, then bind artwork to real slots/data and verify RU/EN, input locks, movement, pixel grid and import in Unity. Architecture remains View/Presenter/services/window routing; no changes to gameplay services here.

## Accepted follow-up
User selected B and specified that the background will be the real player in the hub. This supersedes the earlier pending-choice status above. The generated background remains review-only. Runtime art must not embed that plate.

## Unity artwork preview
`Dark Fantasy > UI > Equipment Art > Build Assets and Prefab` imports ten PNGs with pixel-art settings and saves `Assets/Game/Art/UI/AshenEquipment/EquipmentArtPreview.prefab`. `Add Preview to Current Scene` adds it with Undo support, without saving the scene. Enter Play Mode to display. Existing world/hub camera remains untouched, center is transparent. This is a noninteractive artwork preview, not an inventory replacement. It has eleven unbound cells; current equipment enum and newer design documents disagree on some slot roles, so binding awaits reconciliation rather than guessing.

Separate UI grid: 800×448, integer display scale, centered in safe area. Below 800×448 the preview can clip; no production small-screen support claimed. Point-filtered Departure Mono, fixed integer layout coordinates. No RenderTexture or world-render modification required for this sprite/font-grid implementation of B. It does not mean arbitrary smooth UI becomes pixelated.

Properties: existing font, sliced sprite references, design dimensions and English preview toggle are serialized. No fake stat values or equip actions. No generated character image in Assets.
