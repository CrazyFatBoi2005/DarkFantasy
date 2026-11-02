# Camera Throw Origin Implementation Plan

**Goal:** Make throw feedback visible and accurate by using one camera-relative origin and base speed 12 m/s.

**Architecture:** ItemHands constructs a camera-relative ThrowLaunch using the cached ThrowTrajectory queries for obstacle safety. HeldItem.Release(ThrowLaunch) relocates its COM then uses the existing safe release path. ThrowPreview shares the same predictor buffers. Placement remains unchanged.

**Tech Stack:** Unity 6.5 C#, URP/ASCII, physics sphere queries, NUnit/UnityTest.

- [x] Add bounded origin-fit/sweep queries to ThrowTrajectory, with owner/item/trigger/layer filtering and conservative refusal on buffer saturation.
- [x] Add camera-relative offset and speed 12 to ItemHands, update scene/prefab speed, and use the same safe origin for forecast and release.
- [x] Add HeldItem.Release(ThrowLaunch), preserving recent pose synchronisation and collider restoration fixes; share predictor with ThrowPreview.
- [x] Cover origins, camera pitch, walls, blocked throws, placement and release agreement; run the focused suite and physics landing test.
- [x] Run the real common-renderer GPU test; integrate without unrelated scene/settings/design changes and update continuity documents.

Validation: 43 focused item/throw tests passed. The Metal common-renderer test passed with the held prop behind the camera, confirming the visible arc, physical release origin and wall occlusion. The warmed allocation test additionally covers camera-origin queries and reports 0 managed bytes across 100 calls. No GPU timing benchmark is claimed.
