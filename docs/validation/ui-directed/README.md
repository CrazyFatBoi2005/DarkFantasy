# Directed UI polish evidence

## Necromancer gift shop

[Open the gallery](../../../design/ui/necromancer-gift-review/index.html) locally. [A](shop-a.png) · [B](shop-b.png) · [C](shop-c.png) · [D](shop-d.png) · [E](shop-e.png).

All five 1280 × 720 gallery frames show the same seven offers and prices. Chromium opened the gallery as a local file and checked both embedded fonts, all 35 images, the single row and keyboard selection at 1280, 1920 and 390 pixels wide. Model stand-ins and proposed rarity assignments are documented in the gallery.

## Unity

- [Farm baseline](../map-ui/conveyor-pixel-after.png) from PR #105.
- [Historical note screen](note-before.png) from the inspection lab.
- [Red moon material](red-moon.png) rendered in Unity. The moon uses a circle that stays round on widescreen. Scene timing and the checkpoint rollback implementation are preserved.

The farm and intake still use the project’s simple route artwork. The new display uses that data for the plan, exploration and markers.

Hardware microphone input and a two-client death and checkpoint rollback need gameplay verification. Existing project captures provide historical references. The draft stays open for comparable captures of the old microphone HUD and party failure sequence.
