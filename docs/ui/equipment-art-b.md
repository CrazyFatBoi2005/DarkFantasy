# Equipment UI — accepted variant B

8 November 2026: user selected **B** (separately pixel-styled UI over the pixelated world) and specified a **real view of the player in the hub** instead of the generated background. This supersedes any earlier document describing A/B as awaiting selection. Exact production font sizes and small-screen behavior still need validation.

Implemented artwork foundation on `codex/ui-equipment-art`: ten point-filtered transparent PNG sprites, reusable EquipmentArtPreview prefab built by EquipmentArtBuilder, and a transparent EquipmentArtView. The view has no background illustration, world camera, inventory writes, cursor ownership or input interception. It is an art preview, not the finished equipment menu. It does not yet position the actual hub camera to frame the player.

800×448 design grid, whole-pixel scale and point font atlas preserve variant B's separate pixel aesthetic. English preview available via Inspector. Eleven art cells are not bound to equipment data. Integration must reconcile current EquipmentSlot enum with newer canonical slot decisions rather than treating this artwork as a new item model.

Entry point: Dark Fantasy → UI → Equipment Art → Build Assets and Prefab; then Add Preview to Current Scene and Play. Undo supported, scene not automatically saved. This workflow is intentionally opt-in and does not change existing menus.

Validation evidence: `output/equipment-art/` in this worktree. Read actual result files before claiming tests or visual acceptance. Generated browser reference remains in `design/ui/equipment-pixel-study/`; it is not game content.

## Verified Unity result — 2026-11-08
Unity 6000.5.10f1 compiled the added scripts and imported 10 PNGs as point-filtered, uncompressed sprites without mipmaps. Builder created EquipmentArtPreview.prefab. BuildAndVerify passed. Focused EquipmentArtTests run: 1/1 passed, including actual Play Mode entry, 11 cells, no camera/input raycaster ownership, hide/re-enable without canvas duplication. Captured and visually inspected output/equipment-art/unity-preview.png through a dedicated test camera/RenderTexture; dark background is the capture clear color, not a baked game backdrop. Final tests.xml records the passing rerun after fixing test cleanup.

No full suite, live hub integration, network behavior or EN capture performed. English strings are implemented but not visually verified. The live editor on codex-franks-farm-blockout was untouched. Test-generated ProjectSettings define removal restored. Work remains isolated and uncommitted in codex/ui-equipment-art.

Shared panel and opening animation: [Ashen Panel](ashen-panel.md). Final focused tests 2/2 passed; motion preview in output/equipment-art/panel-open.mp4.
