# Head-impact Gameplay Implementation Plan

**Goal:** Natural recovery, local sensory feedback, physical one-click cannon test and elevated manual throws.
**Architecture:** Separate recovery, feedback and cannon components; existing ragdoll/impact/throw entry points remain canonical.
**Tech Stack:** Unity 6, C#, Humanoid Playables, URP ASCII shader, NUnit batch tests.

## Task 1 — Recovery agent
Files: Assets/Game/Scripts/Locomotion/ZombieRagdoll.cs, new ZombieRecovery.cs, optional ZombieHeadCamera hook, recovery-specific tests and clip wiring editor.
- [x] Sample and render three existing clips; choose suitable recovery poses.
- [x] Preserve world pose across root relocation; animate supported rise and smooth head camera; restore prior control states.
- [x] Validate transitions and repeated cycles with frame captures and meaningful tests; report limitations.

## Task 2 — Feedback agent
Files: new Scripts/Feedback/HeadImpactFeedback.cs, Assets/AsciiRenderer/Shaders/AsciiGlyph.shader, Assets/AsciiRenderer/Runtime/AsciiRuntimeController.cs, ZombieImpactReceiver.cs and feedback tests.
- [x] Add local accepted-knockdown signal and bounded gameplay-time effect envelope.
- [x] Add quiet audio and camera-scoped shader bands/flicker; cleanup every exit.
- [x] Verify owner gating, normal image restoration and allocation behavior.

## Task 3 — Cannon agent
Files: new StoneCannon.cs, StoneCannonSetup.cs, cannon tests/prefab. Scene integration belongs to root only.
- [x] Implement physical ballistic launch to current local head and obstruction checks.
- [x] Add discoverable test button and bounded projectile lifecycle.
- [x] Provide idempotent builder root can run on DarkFantasy_Test and verify real collision.

## Task 4 — Root integration and Astra acceptance
Files: ItemHands.cs, ThrowTests.cs, DarkFantasy_Test.unity, docs/game-design/stone-knockdown.md, handoff.
- [x] Add configurable 15-degree upward pitch around camera-right to shared launch velocity, preserving camera-relative origin.
- [x] Integrate builders, run focused physics and GPU tests, preserve original dirty files.
- [x] Astra independently reviews final code and captures, fixes shortcomings, reruns affected checks.
- [x] Integrate feature commit into user checkout and document actual validation and remaining limits.
