# Dark Cathedral frame artwork

The user selected **B — Тёмный собор**. [Selected concept and production prompts](../../output/ui-concepts/2026-11-16-stone-gothic/README.md) record the reference roles and built-in image-generation provenance. The concept image is not an in-game capture.

Production art is decorative only: carved charcoal stone, pale bevels and architectural Gothic tracery. No character, item, Cyrillic text, statistics or selection state is baked into these assets. The actual player and equipment are rendered from game meshes/materials; live labels remain UI Text.

| Resource under UI/Cathedral | Use | Import border, pixels L/B/R/T |
|---|---|---|
| Slot | Seven equipment cell surrounds | 230/230/230/230 |
| Panel | Item card and compatible-item browser | 170/240/170/240 |
| Arch | Character pointed arch, simple full image | 0/0/0/0 |
| Outer | Window perimeter, sliced | 160/100/160/100 |

Canonical files: Assets/Game/Art/UI/AshenEquipment/Resources/UI/Cathedral. All four PNGs have genuine RGBA transparency, including their openings. EquipmentCathedralArt configures native single-sprite import, alpha transparency, no mipmaps, clamp wrapping and uncompressed textures. Runtime pixelsPerUnitMultiplier preserves logical border thickness when slicing. Keep original generated files in the user's generated_images directory; copied production files and native metadata are versioned here.

The game world's palette C, renderer stops, exposure and lighting settings are unchanged. Portrait-only neutral lights are active just for the synchronous isolated draw and the scene sun is restored in finally. The dark surrounds preserve readable cell contents and labels, applying the [readability/feedback principle](../../notes/01_геймдизайн.md#игрок-и-обучение).
