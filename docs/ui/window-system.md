# Equipment UI

Bloodborne-inspired Ashen Cabinet built on the existing authoritative equipment state.

## Approved cloth / open composition — 2026-11-16

The latest selected reference supersedes the arch/stone checkpoint below. Two narrow charcoal cloth strips carry four clothing cells and three equipment cells; a small matching tab carries the native Cyrillic title. No central arch, heavy stone rims, long header/footer rules or cloth panel behind the right description. Empty reserve remains unlabeled. UI/Cloth/Backing is decorative transparent artwork only; EquipmentClothArt imports a point-filtered sliced sprite. Item and player pixels still come from actual game meshes/materials.

The wider compatible-item drawer uses full-width rows with a real model thumbnail beside a readable name. EquipmentHudLayout.DrawerShift uses existing left-side space before shifting the complete portrait/slot group enough to clear the drawer. Camera focus, retained inspection card, Back/reopen and authoritative equip/hand actions retain their existing semantics. The portrait render aspect matches its UI rectangle; the redundant portrait RectMask2D is removed. Only the item scroll viewport clips its children. UI-only background shade/vignette are lighter; world palette and lighting remain unchanged.

Approved concept/spec: [cloth implementation contract](../superpowers/specs/2026-11-16-cloth-equipment-implementation.md). Readable cell labels, explicit selection feedback and distinct equip actions follow [readability/feedback reference ideas](../../notes/01_геймдизайн.md#игрок-и-обучение); cloth and openness are the user's artistic choices. Native verification for this revision is recorded separately from historical checkpoint results below.

Current native focused tests: **63/63 passed**. Overview body occupies58.67% of the full viewport. Whole-skull focus fits actual drawn skull geometry rather than only head/neck pivots. A UI-only contact shadow grounds overview without world lighting changes. Header/help stay at safe screen edges while the complete paperdoll shifts. [Current resolution-specific frames, reports and limits](evidence/2026-11-16-cloth/README.md).

Following the user's crop report, the portrait raster extends beyond all four screen edges. Its actual aspect/owned RT resize independently of the logical framing aspect, preserving overview size, focus zoom and center. This removes the internal rectangle cutting torso/arms; a close-up can still extend past the screen edge. RT changes redraw the same frozen geometry without changing live bones. The equipment font has a fixed48px PT Serif glyph atlas (dynamic fallback is prewarmed); the unmasked description has a separate non-pixel-perfect Canvas batch to avoid chooser clipping leakage, with explicit focus/alpha/raycast handling. Regression tests cover raster extent/projection invariance, texture aspect changes, current glyph UVs after populated hand selection and both focus groups.

Explicit native review commands: output/gameplay-hud-live/request.txt = tests / play / play-1080 / play-720 / state / stop. Fixed-resolution runs restore the prior Game view selection. Never sync C# into a running proof editor in Play Mode. [Cloth sprite and built-in generation prompt](cloth-art.md). Two-client and later-main integration remain open; draft PR56 is updated rather than merged automatically.

## Selected Dark Cathedral — 2026-11-16

The user selected B — «Тёмный собор»: carved dark stone, pale bevels, architectural tracery, substantial character arch and matching cells/panels. Decorative RGBA frames live in Resources/UI/Cathedral; Cyrillic labels, statistics and actions remain native UI. Sprite imports are idempotently configured by EquipmentCathedralArt. The four clothing cells and three equipment cells remain functional and shift with the character when the compatible inventory opens. Reserve remains blank when empty. [Selected contract](../superpowers/specs/2026-11-16-dark-cathedral-implementation.md).

EquipmentCharacterPreview copies actual visible meshes, materials, render bones and installed owned parts. It receives the settled standing data from WatcherClipAnimation on its own transforms, restores the copied head scale and mounts the real external skull and held item. Skins are baked on the replica only. BakeMesh(false) output receives no second importer scale (Watcher uses x100); bounds use drawn triangle indices rather than unused modular-part vertices. Explicit mesh-to-world bounds also work while the replica is inactive. No gameplay controller, collider, network object or Animator is cloned. The live rig is never temporarily posed. Portrait lights/camera are separate owned resources; all replica visuals/lights are inactive except during their synchronous render request, so they cannot leak into the world or item thumbnails.

The transparent portrait has its own stable orthographic viewport inside the arch. It fits frozen geometry independently of scene walls, world position and discarded items. Explicit category confirmation smoothly focuses copied anatomical landmarks; missing parts fall back to overview. Back/reopen restores overview and retains the inspected card. Once a focus settles, the frozen portrait reuses its texture. Actual equipment/hand/part changes rebuild visual data. A separate subdued location capture stays at the real eye position with a level horizon; it does not reuse a downward inspection gaze or reset the actual gameplay look. Closing restores the eye mask and releases all owned resources. Global world palette C, animation clocks and 8-fps character pose cadence are unchanged.

Final native focused result: **53/53 passed** at21:22:45. Actual FranksConveyor solo review passed at16:23:36Z with566 source/replica samples, zero transform drift and runtime errors0. Real drop, source gaze, held/empty six-category focus, all seven cells, Back, pickup and a second actual player position near a wall were checked. [Screenshots, reports and explicit limits](evidence/2026-11-16-cathedral/README.md).

This is a checkpoint, not final artistic acceptance. The user's latest direction is to make the detailed stone UI match the game's **low-poly / PSX** style; show current images now and continue that pass later. Some browsing screenshots reveal intermittent clipping/missing strips in UI labels/frame geometry despite passing logic tests. That visual/render integration issue remains open and the PR stays draft.

## Earlier rejected Gothic implementation — 2026-11-16

The user approved more Gothic decoration after finding the minimal version too empty. A pointed architectural arch surrounds the character, with an outer double rule and shaped corner tracery. Individual cells retain thin simple borders and captions. A peripheral vignette subdues the live location without changing global grading, lights or materials. [Approved design](../superpowers/specs/2026-11-16-gothic-equipment-focus-design.md).

Opening starts at a frontal overview; explicitly opening a slot focuses its actual rig landmarks. Head, torso, usable forearm, pants, amulet and hand have anatomical framing. Bracers use the actual usable arm rather than a wide shot of both spread arms. Hover does not change focus. Back/reopen restores overview independently of the retained inspected-item card. Both columns remain interactive and the existing group shift preserves all seven cells while browsing.

Focus center/size smooth with unscaled time and remain constrained by walls and the actual gap between slot columns. Missing/invalid landmarks fall back to overview; discarded items are excluded. The user additionally requested a still character. The existing clip layer caches one actual healthy standing pose before gaze/carry layers; inventory holds that presentation and restores every live local transform/scale after bounds sampling and camera rendering. Installed parts and held-item attachment follow the frozen visual hand. If a standing sample is unavailable, the current neutral visual pose is held until it is ready. No gameplay component or animation clock is paused.

Standing bounds are cached in actor space for the window, updating only when body geometry or the presentation-pose revision changes. Hand/drop refreshes do not recalculate the body from changing animation bounds. This removes camera jitter as well as body idle motion. Only actual render bones/meshes participate in the frozen hierarchy; camera/UI transforms are excluded. Other cameras/gameplay recover the exact current pose; actor position, real gaze, network equipment and global 8-fps pose cadence remain unchanged.

The live world is contained between the heading/footer and subdued at the periphery. Validated player/camera availability replaces the old hardcoded scene-name whitelist; no separate scene implementation is authored.

Historical focused EditMode result: **54/54 passed**; subsequent user screenshots reproduced tiny scale and broken head/arm poses, so this is not acceptance evidence. [Current native screenshots, Play report and limits](evidence/2026-11-16-gothic/README.md). The 43-test result and screenshots below belong to the earlier minimal revision.

## Earlier minimal revision — 2026-11-16

User requested a more minimal presentation: remove the decorative rails, diamonds, connectors and ornate slot corners. The current view uses single thin borders and preserves slot captions, actual model thumbnails and the unlabeled empty second hand. The large decorative character surround is removed. This direction supersedes the earlier paperdoll tracery; it does not change the seven-slot composition, owned-item filtering or equipment rules.

Character framing now filters cached renderers by current attachment and excludes physical held/dropped items. Installed external skeleton parts are included by their actual body target so the separate skull is part of the frame. The camera reserves vertical space for the heading/footer and never moves the gameplay actor. Regression tests cover a far-away dropped cached renderer and a large held item. Farm objective overlays hide while a routed UI window is open.

Fresh validation: 43/43 selected native EditMode tests and a real FranksConveyor solo-host capture. After dropping and displacing the same actual lantern 12 m, the camera stays with the character and the actor does not move. [Screenshots, report and remaining checks](evidence/2026-11-16/README.md). The pair shows stability before/after drop; a comparable old ornate layout capture is still missing.

- Seven cells: head, torso, bracers, pants, amulet, and two positions for one usable hand. Only one hand item is active. Empty second position has no caption or invented icon.
- Actual player/world render and thumbnails made from real game meshes/materials. No test clothing, amulet or stone is granted. The current torch prototype is a cylinder.
- Selecting a slot opens its owned compatible items. The complete character/slot group shifts right; all seven cells remain visible and interactive. The last inspected item card remains on the right. Inspection and explicit equip actions are separate. Back restores the base composition before closing.
- Shared WindowRouter/GameplayInputGate owns focus, Escape, cursor and local input, without pausing physics/network/NPCs. Existing EventFocus action locks and skeleton body-control restrictions are retained.
- Class assignment precedes hub entry through EntryClassPayload. No class picker in inventory. Snapshot v3 preserves old slot IDs and extends future clothing/amulet storage.
- First-person eye placement uses Watcher's separate skull bounds; the equipment camera includes its layer and restores the source eye when closed.

## Evidence and validation

The original working checkout passed128 selected native Unity6000.5.10f1 EditMode tests on2026-11-11. [Preserved result](evidence/2026-11-11/native-tests.xml) · [equipment](evidence/2026-11-11/equipment.png) · [open browser, seven visible cells](evidence/2026-11-11/inventory-open.png).

This publication is based on existing upstream9bee1339. Only UI, its input/equipment/camera integration, tests, font/legacy UI atlas, specifications and evidence are added. Farm/Watcher/UHPA dependencies already exist in that base and are not republished. Integration preserves the base's skeleton controls, grip/throw side selection, event-focus locks and stair smoothing. Runtime and UI editor source compilation is checked separately in the publication checkout; the unrelated Playground stage setup requires its own native Unity assembly import and is excluded from this isolated check; the historical128native result does not represent a fresh native integration run on this base. Newer main76fe9c48 has further player changes and is not merged here.

## Editor review

Use Dark Fantasy → UI → Validate HUD on Franks Farm in Edit Mode. The editor-only harness starts a loopback host on an OS-assigned port, supplies class2 before spawn and binds UI to the existing Player/Watcher for review, with no granted equipment. It captures both screens under output/ui-windows/live-validation. Runtime bindings in this harness are not a completed production player-prefab migration.

Fixed request commands in output/ui-windows/live-validation/request.txt: farm, farm-tests, stop, refresh, gameplay. Stop remains available during queued compilation. Never edit scripts in Play. Dirty open scenes are saved as copies before scene switching. The obsolete art importer/atlas is historical; current slot/card graphics use model renders. Future equipment comes from EquipmentDefinition/Catalog/Visuals and existing server ownership commands.

Canonical target is16:9 /1920×1080. Final native tests63/63 and Full HD Play review passed with runtime errors0 and599 source-pose samples with zero drift. Model cropping is corrected. **Remaining draft limitation:** intermittent prefixes are still missing in some right-card labels in head/torso captures, despite current glyph UV tests and the fixed atlas; this renderer issue is not declared fixed. See the complete evidence pack.
