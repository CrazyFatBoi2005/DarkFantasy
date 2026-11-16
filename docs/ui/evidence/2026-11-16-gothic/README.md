# Gothic equipment and anatomical focus — 2026-11-16

Unedited Unity6000.5.10f1/DX11 Game view captures from the actual FranksConveyor solo host. The shared Player, real starting lantern and existing location are used. No generated item artwork, test clothing or scene-specific UI implementation.

## Comparable inventory views

[Previous minimal inventory](../2026-11-16/inventory-after-drop.png) → [Gothic inventory after drop](inventory-after-drop.png). Same authored farm entrance, actual player, empty clothing/amulet and dropped lantern. The camera/framing, neutral presentation, vignette and outer decoration are the intentional visible differences. Animated pose, particles and flickering light are not frozen.

[Inventory before drop](inventory-before-drop.png) → [after drop](inventory-after-drop.png) checks that the discarded actual prop12m away does not pull the camera after it. [Return to overview](inventory-overview-return.png) follows all six closeups.

## Explicit slot focus

| Slot | Actual game view |
|---|---|
| Head | [Head and shoulders](focus-head.png) |
| Torso | [Chest and waist](focus-torso.png) |
| Bracers | [Usable forearm and hand](focus-bracers.png) |
| Pants | [Waist, legs and feet](focus-pants.png) |
| Amulet | [Neck and chest](focus-amulet.png) |
| Hand | [Actual hand region](focus-handprimary.png) |

The character/slot group shifts right for the compatible-item list; all seven cells remain available. Empty lists and bare body are intentional. The right card retains the last inspected slot/item; selecting a category alone does not equip or fabricate an item.

## Verification

[Native EditMode XML](editmode-results.xml): **54 passed,0 failed**, including frozen-pose retention and nested live-transform/scale restoration, actor independence, exclusion of camera/UI from root-level animators, rotated/scaled bounds, anatomical framing, missing/invalid anchors, usable-hand mapping, frame-rate-independent response, Back/reopen focus, retained inspection and existing camera/drop/HUD/targeting regressions. [Summary](tests.txt).

[Real-farm Play report](play-report.txt): real model thumbnail pixels, six focus views, seven accessible cells, Back to overview, actual actor position unchanged, preserved gameplay yaw/pitch/skull gaze, dropped prop displaced12m, eligible pickup, wall occlusion, actual pickup and zero collected runtime errors. The fixture deliberately starts inventory after looking40° down and25° sideways; only inventory presentation is neutralized. The report identifies the actual configured Player asset and UTC review start.

The still-pose probe samples head, hips and hand immediately after inventory applies its render pose, across the six camera views. The report records sample count and maximum position/rotation drift. The overview-distance check also rejects resizing after drop. These checks do not freeze the actual gameplay animation or physics.

Final result: **782 rendered frames, position drift0 and rotation drift0**. Overview distance is **5.36276m before and after drop**. `canonicalStanding=True`; the pose comes from the actual game standing layer. [First-frame native probe](pose-probe.txt).

Verification copy authored files are physically independent. SHA256 matches primary for all changed/new C# files and the canonical Player prefab. Native installation is idempotent. Voice login is disabled only during the solo review; background rendering is temporarily enabled and restored. No fixture placements are saved into the scene.

Limits: one host, no live second client, narrow-screen visual capture or every-level run. Source now uses validated player/camera availability instead of hardcoded scene names, so the shared panel can open its view in other locations; those locations are not claimed as fresh Play tests. Later main changes require integration and revalidation. PR56 remains draft for these integration checks.
