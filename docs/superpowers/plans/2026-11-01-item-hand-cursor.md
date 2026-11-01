# Item Hand Cursor Implementation Plan

**Goal:** Show an ivory open palm when the local player can pick up the aimed item.

**Architecture:** ItemHands owns target eligibility and overlay lifetime. A small ItemHandCursor helper owns a generated transparent texture and draws it after scene rendering. No prefab edits are needed.

**Tech Stack:** Unity C#, Physics sphere casts, IMGUI, NUnit EditMode.

- [ ] Expose GetPickupTarget on ItemHands; share it with TryTake and LateUpdate. Reject occupied/reaching hands and missing socket/camera. Grow the cast hit buffer when full, ignore own colliders, choose nearest external hit and reject blockers and two-handed items.
- [ ] Add ItemHandCursor with a procedural palm silhouette, ivory fill and dark edge; draw centred in camera pixelRect at 36 pixels per 1080 viewport height. Restore GUI state; release its texture from ItemHands.OnDestroy.
- [ ] Gate overlay on enabled camera, locked cursor and live eligible target; prevent keyboard interaction through menus and refresh feedback after camera movement.
- [ ] Add isolated EditMode physics tests for nearby items, walls, held/two-handed items, self colliders and dense collider sets. Run focused NUnit tests using Unity batch mode; inspect compile errors and test XML.
- [ ] Commit implementation in the Herdr worktree and integrate the reviewed changes into the user's current checkout without touching unrelated changes.
