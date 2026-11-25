# Inspection and atlas in Unity

## Reading sections

The follow-up slightly darkens the camera still and gives each piece of reading a compact, translucent section. A note and a personal impression have separate headings and backings. Reading a regular item shows the impression section alone.

| View | Before | With sections |
| --- | --- | --- |
| Item, reading closed | [Previous background](inspection.png) | [Slightly darker background](reading-sections-closed.png) |
| Item, reading open | [Previous layout](inspection-read.png) | [Impression section](reading-sections-item.png) |
| Note | [Previous layout](note.png) | [Note and impression sections](reading-sections-note.png) |

The follow-up captures use the same 1512 × 741 Conveyor Solo Playtest setup, models and sample copy.

The latest pass reuses the shared Ashen UI framed panel and typography helpers for reading. Conveyor Solo Playtest verified zero, one and two visible shared frames, a long note that scrolls, and removal of the visible panels when inspection closes. [Shared panel for an item](shared-reading-item.png) · [Shared panels for a note](shared-reading-note.png) · [Reading closed](shared-reading-closed.png).

## Inspection and atlas baseline

| View | Before | After in Conveyor Solo Playtest |
| --- | --- | --- |
| Item inspection | [Scholar’s Cap](../ui-directed/inspection.png) | [Scholar’s Cap](inspection.png) |
| Reading | [Item and text](../ui-directed/inspection-read.png) | [Item and text](inspection-read.png) |
| Note | [Quest drawing](../ui-directed/note.png) | [Quest drawing](note.png) |
| Farm | [Framed atlas](../ui-directed/farm.png) | [Fullscreen atlas](farm.png) |
| Intake | [Framed atlas](../ui-directed/intake.png) | [Fullscreen atlas](intake.png) |

The prior captures use the same inspection models, copy and map definitions in a lab. The new 1512 × 741 captures use the shared components in Conveyor Solo Playtest. The [gameplay camera frame](world.png) shows the source for the inspection backdrop. The test harness opened inspection directly with the two sample objects and revealed both atlas floors.

Inspection takes a still from the world camera on open and applies blur to it. The item uses the existing Ashen Night palette at reduced preview resolution. The atlas applies ordered dithering to parchment, terrain and route textures. The edge gradient is drawn before markers and text. The farm task and equipment prompts yield to the map.

Unity 6000.5.10f1 passed 56/56 targeted Edit Mode tests for item inspection, maps, the Readable renderer, the HUD, the Conveyor and responsive menus.

[Quest Inspection Lab](lab.png) also opened and closed inspection with a camera that had no render target. The background was captured from the screen and blurred.
