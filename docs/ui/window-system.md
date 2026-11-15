# Equipment UI

Bloodborne-inspired Ashen Cabinet built on the existing authoritative equipment state.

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