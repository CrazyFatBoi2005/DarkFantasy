# Item Hand Cursor Implementation Plan

**Goal:** Show an ivory open palm when the local player can pick up the aimed item.

**Architecture:** ItemHands owns target eligibility and overlay lifetime. A small ItemHandCursor helper owns a generated transparent texture and draws it after scene rendering. No prefab edits are needed.

**Tech Stack:** Unity C#, Physics sphere casts, IMGUI, NUnit EditMode.

- [x] Expose GetPickupTarget on ItemHands; share it with TryTake and LateUpdate. Reject occupied/reaching hands and missing socket/camera. Grow the cast hit buffer when full, ignore own colliders, choose nearest external hit and reject blockers and two-handed items.
- [x] Add ItemHandCursor with a procedural palm silhouette, ivory fill and dark edge; draw centred in camera pixelRect at 36 pixels per 1080 viewport height. Restore GUI state; release its texture from ItemHands.OnDestroy.
- [x] Gate overlay on enabled camera, locked cursor and live eligible target; prevent keyboard interaction through menus and refresh feedback after camera movement.
- [x] Add isolated EditMode physics tests for nearby items, walls, held/two-handed items, self colliders and dense collider sets. Run focused NUnit tests using Unity batch mode; inspect compile errors and test XML.
- [x] Commit implementation in the Herdr worktree and integrate the reviewed changes into the user's current checkout without touching unrelated changes.

## Validation

Unity 6000.5.10f1 batch EditMode run: 8 passed, 0 failed (ItemHandsTargetTests). The implementation compiles with the current project dependencies. Changes integrated into procedural-locomotion; unrelated package and project settings changes preserved. The main editor entered and exited Play Mode successfully. Visual confirmation of the palm while aiming at an item remains manual: the desktop tool accepted keyboard input but failed mouse actions with noWindowsAvailable.
