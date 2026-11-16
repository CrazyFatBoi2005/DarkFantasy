# Lower mine seam repair — 2026-11-17

Scope: FranksConveyor lower lift landing, cave-to-room thresholds, sleeping room and storeroom door headers. Shared source: LowerBunkerMineCorridorPass, in LowerBunkerMineDescent.cs and LowerBunkerRoomFinish.cs. No runtime mechanics or palette changes.

## Fixes

- Extended the existing south shaft wall below the lower dock; removed the obsolete invisible front gate. North corridor exit stays open.
- Connected corridor edges to room floors and door reveals using the same sampled cave profile. Adjusted visible floor edges to clear the old structural slabs, preserving the walkable colliders.
- Recessed the tunnel-facing masonry surface behind the shale without moving the hall surface or collider.
- Limited vertical roughness on short door headers. Previously the irregular rows folded over each other, creating backface holes that exposed the old brickwork. Both room shells now use the corrected builder.

## Verification

- Unity 6000.5.10f1: scripts compiled; 10 EditMode tests passed, 0 failed/skipped (8 lift cargo tests, 2 new geometry regression cases). See media/frank-lower-seams/editmode.xml.
- Hosted solo Play Mode: actual lift arrived at lower landing (0, -23.90, 89.50). Rear-wall rays hit the visible shaft wall; normal exit stayed accessible.
- Automated movement with the real player CharacterController: lift to deck and back, both east room thresholds in both directions, inspection stairs up/down; 2818/2818 grounded steps, no blocked segments.
- Matched Game View captures use the same camera locations and rendering settings before/after; captured at 866×419 with a 464×224 internal render target. Dithering remains enabled. Images are direct Unity captures.
- Visual inspection of lift, wooden floor joint, storeroom sign and both upper door corners. Mesh front-face ray audit found no exposed masonry in the checked doorway samples after repair.
- No multiplayer client or standalone build validation in this repair. Existing Unity Search/UIElements indexing exception, account warnings and shadow-atlas warnings appeared during editor sessions; this is not a claim of a clean entire console.

## Serialization and boundaries

Unity saved the scene through its editor API. It also serialized existing raven defaults and default URP additional-light components on existing lower-level lamps. Existing light values, player settings, surface layout, user main checkout and unrelated dirty materials/prefabs were not edited as part of this change. The temporary capture driver is kept outside Assets and is not part of the production commit.
