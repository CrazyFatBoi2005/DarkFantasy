# Skinned wardrobe implementation plan

**Goal:** Weighted shirt deforms on the existing body's shared skeleton during movement and falling.
**Architecture:** Add opt-in attachment mode and explicit per-renderer bone mapping; preserve rigid API. Garment transforms/bindposes remain authored. Editor generator creates isolated test assets and scene.
**Tech Stack:** Unity SkinnedMeshRenderer, ScriptableObject, NUnit/PlayMode.

- [x] Runtime worker implements validation/binding and transactional wardrobe integration.
- [x] Shirt worker generates fitted weighted mesh, persistent garment and isolated interactive demo.
- [x] Root writes actual geometry/missing bones/bindpose/rigid regression tests and physical ragdoll PlayMode checks.
- [x] Independently review implementation, run Unity builds/tests, inspect renders, fix failures.
- [x] Document setup and limits, preserve unrelated main work, integrate through Herdr branch.
