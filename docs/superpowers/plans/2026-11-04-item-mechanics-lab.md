# Item mechanics lab implementation plan

**Goal:** Implement approved fixed-slot equipment with class modifiers and a reusable experimental scene.
**Architecture:** Extend existing wardrobe; separate immutable class/effect definitions from per-player selection. Recompute totals and checks from current sources.
**Tech Stack:** Unity 6, C#, ScriptableObject, EditMode NUnit, IMGUI lab controls.

- [x] Add EquipmentRules and tests: recognized slot/type pairs, invalid types, one canonical slot.
- [x] Add characteristic value/class definitions and additive/effect contracts; test conditional bonuses and dice arithmetic.
- [x] Extend WardrobeItem and CharacterWardrobe with validation and snapshots; retain transactional visual replacement and legacy compatibility.
- [x] Add PlayerCharacteristics reading class and equipped definitions; test replacement, removal, class switching and player isolation.
- [x] Add ItemMechanicsLab controls and idempotent editor asset/scene builder with two test mannequins.
- [x] Import into live project, compile, run focused EditMode tests, build scene and verify runtime operation; preserve unrelated changes.
- [x] Update design index/accepted decisions and validated handoff with paths, evidence and limitations.

Scope excludes the deferred free placement and stitching ideas. It also excludes production networking/lobby selection, random-affix generation and narrative knowledge outcomes.
