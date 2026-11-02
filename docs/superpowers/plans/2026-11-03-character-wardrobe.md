# Character wardrobe implementation plan

**Goal:** Equip simple test clothing on replaceable models through authored sockets.
**Architecture:** WardrobeItem definitions + socket components + transactional CharacterWardrobe. Editor builder generates items and isolated demo.
**Tech Stack:** Unity C#, ScriptableObject, prefabs, NUnit.

- [x] Runtime worker: implement scripts under Assets/Game/Scripts/Wardrobe with Equip/Unequip/Rebind and explicit validation.
- [x] Demo worker: implement WardrobeDemoSetup generating persistent assets, humanoid and generic test stands, independent scene and camera.
- [x] Root: write integration tests for replacement, failed changes, rebind, missing/duplicate sockets, scaled/head anchors.
- [x] Build with Unity in isolated Herdr checkout; inspect generated demo and run focused tests.
- [x] Review APIs, fix failures, document setup and limitations; merge only scoped artifacts preserving concurrent changes.
