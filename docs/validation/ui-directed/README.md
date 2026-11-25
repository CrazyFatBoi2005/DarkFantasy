# Directed UI polish evidence

## Necromancer gift shop

[Open the gallery](../../../design/ui/necromancer-gift-review/index.html) locally. [Comparison sheet](shop-comparison.png) · [A](shop-a.png) · [B](shop-b.png) · [C](shop-c.png) · [D](shop-d.png) · [E](shop-e.png).

All five 1280 × 720 gallery frames show the same seven offers and prices. Chromium opened the gallery as a local file and checked both embedded fonts, all 35 images, the single row and keyboard selection at 1280, 1920 and 390 pixels wide. Model stand-ins and proposed rarity assignments are documented in the gallery.

## Unity

| Area | Before | New Unity Play Mode evidence |
| --- | --- | --- |
| Atlas | [Farm from #105](../map-ui/conveyor-pixel-after.png) | [Farm](farm.png) · [Intake](intake.png) |
| Inspection | [Historical note viewer](note-before.png) | [Model first](inspection.png) · [Reading open](inspection-read.png) · [Note and impression](note.png) |
| Controls | | [Additional reference page](controls.png) |
| Noise | | [Muted](microphone.png) · [Above threshold](microphone-signal.png) |
| Party failure | | [Red moon](moon-play.png) · [Material close-up](red-moon.png) |

The map uses the live atlas components and the production definition in the map lab. The capture reveals both floors to show the full plan. Farm relief and coastline use the terrain authoring functions. The existing Intake plan, exploration and markers use the original world coordinates.

The inspection viewer used the existing hat model and quest drawing, with sample copy to exercise the note and optional reading states. The controls capture uses the menu’s preview entry point. The microphone visualization used a simulated signal. The cutscene was triggered directly for the moon frame.

Unity 6000.5.10f1 Edit Mode passed 58/58 tests across atlas and shared exploration, inspection, gameplay HUD, responsive menu, tutorial labels, and the Conveyor. This includes the regression test that loads the production atlas and checks both floor frames and the terrain texture reference.

Hardware microphone input and a two-client death and checkpoint rollback need gameplay verification. Exact baseline captures for the old microphone HUD and party failure sequence remain open.
