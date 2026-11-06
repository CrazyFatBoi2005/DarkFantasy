# Equipment integration verification — 2026-11-04

- Unity 6000.5.10f1, NGO 2.13.1, live main project; implementation branch codex/network-equipment in Herdr worktree.
- Combined scoped run 9628135285054e399b4120828634d8fa: 82 cases, 81 passed. One new extended-slot test incorrectly read the catalog hash before initialization; corrected test setup. All network/wardrobe/throw/portal cases passed in that run.
- Final core rerun e19ae4d662b948a3b944f377e08c45e0: 25/25 passed. Includes all 11 slots, v2 network serializer, v1 validation, JSON, effects, atomic rejection and allocation measurement. Together the scoped cases have passing results; not represented as one 82/82 run.
- Warm 10,000 Get + Check iterations: zero managed allocated bytes. UI/visual spawning are excluded.
- Network test: actual UnityTransport host + 2 clients in one process. Ownership, independent state, late join, unowned/wrong-sender rejection, owner-only complete result, range rejection, single pickup grant, respawn restore, disconnect cleanup. Separate machine/build and adverse network conditions not tested.
- Live NetworkEquipmentLab: real NetPlayer spawned as host; Strongman class accepted, ScholarHat server grant/equip accepted, wardrobe instance present, strength multiplier 1.3, visual adapter error null. No console errors during smoke check.
- External camera screenshot live-player.png inspected. Owner first-person head hiding was temporarily lifted for capture and restored; no prefab/scene edits from capture. Existing Gloom Sprout and MageHat used. Play stopped afterward; network lab left open.
- Existing regression failures elsewhere in project are outside this scoped run. Entire game not certified release-ready.

Evidence: output/network-equipment/final-core-results.xml, host-client-results.xml and live-player.png. Source tests: EquipmentMechanicsTests.cs and NetworkEquipmentTests.cs.
