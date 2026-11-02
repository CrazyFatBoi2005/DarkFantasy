# Stone Knockdown Implementation Plan

**Goal:** A testable thrown stone that knocks down head-hit zombies and pushes body-hit players.

**Architecture:** HeldItem emits pickup/throw lifecycle events; ThrownStone arms only on a throw and consumes its first valid collision. ZombieImpactReceiver classifies head hits and manages ground-plane push. ZombieRagdoll owns temporary fall/recovery and control snapshots. NetPlayer transports validated impact events. An editor setup builds the stone assets and a practice scene fixture.

**Tech Stack:** Unity 6.5 C#, PhysX, current humanoid ragdoll, NGO RPCs, URP/ASCII, NUnit/UnityTest.

- [x] Implement item lifecycle events and armed stone collision response using cached pre-step velocity.
- [x] Add living head zone, temporary ragdoll timer/impulse, input-state and cursor ownership restoration.
- [x] Add decaying controller push, target receiver and bounded server impact routing.
- [x] Build reusable stone asset and idempotent practice stones/zombie in the test scene.
- [x] Run targeted impact/control/physics/real-prefab regressions and the existing throw suite.
- [x] Integrate assets and code without unrelated edits; update accepted design and handoff.

Validation: 56 focused tests passed; two Metal graphics tests passed (one repeats the real-scene case). Verified real head and body collisions, two recovery cycles, player control restoration, unchanged cursor for the practice target, first-contact consumption and high-FPS push movement. No two-client network test was performed.
