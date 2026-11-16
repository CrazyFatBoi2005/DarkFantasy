# Dark Cathedral — current in-game checkpoint

Native Unity6000.5.10f1, actual FranksConveyor solo host, shared Player/Watcher and its real starting lantern. These are game screenshots, not generated character/item art. Source/proof hashes matched for all nine changed C# files. The physical verification copy used the feature checkout; latest main was not merged.

- [Overview with actual lantern](inventory-before-drop.png)
- [Empty hand after real drop](inventory-after-drop.png), [final overview](inventory-final-overview.png)
- [Head inspection](held-focus-head.png), [torso](held-focus-torso.png), [forearm](held-focus-bracers.png), [pants](held-focus-pants.png), [amulet](held-focus-amulet.png), [hand with real lantern](held-focus-handprimary.png)
- Empty-hand equivalents are the focus-*.png files.
- [Second actual actor position near a wall](inventory-near-wall.png)
- [Actual held-item HUD](held-item.png), [eligible pickup / E prompt](pickup-prompt.png)

Final [native EditMode result](editmode-results.xml): **53 passed, 0 failed**,21:22:45 local. Final [Play report](play-report.txt): PASS at16:23:36Z;566 render samples, zero source-bone/replica position or angle drift, canonical standing=True, runtime errors0. Whole-body orthographic size0.9936089 before vs0.9996254 after dropping/displacing the real lantern12m. The harness also moved the actual actor1.2m, put a solid wall.65m ahead, checked stable framing, restored both, and verified actual pickup/E prompt/occlusion normally. [Geometry diagnostics](portrait-geometry.txt) record actual mesh scale/bounds and copied landmarks.

The first two experimental runs exposed double-applied Watcher importer×100 scale and unused modular vertices. They were corrected and are covered by a specific regression test. Old54/54 results from the previous live-rig implementation were insufficient and are not reused as acceptance.

## Open visual work / limits

The user now requires the frame artwork to match the game's **low-poly / PSX rendering**, with larger facets/coarser stone texture and less microscopic carving. Current stone artwork is a checkpoint; the user requested showing it now and continuing the stylistic pass later. Palette C and real game models stay canonical.

Some browsing captures (notably hand/pants) show intermittent clipping/missing strips of UI text/frame geometry. This is visible evidence despite passing logic tests and zero runtime exceptions; investigate the manual portrait render/UI clipping interaction in the next technical pass. The near-wall capture also shows a clipped title. Do not claim all visual states are release-ready or silently replace these images with cleaner ones.

Two-client multiplayer, latest-main integration, every player location and narrow/aspect-ratio variants were not validated here. PR remains draft. Proof-only bootstrap/cloud-voice isolation is not shipped; runtime preview/UI is the shared implementation.
