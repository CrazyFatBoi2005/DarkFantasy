# Handoff: Stone pickup stays attached to moving hand

## Current State Summary
Fixed held stone separation by suspending Rigidbody interpolation while attached to a socket. Changes copied into the main DarkFantasy checkout; no scenes or prefabs changed.

## Important Context
User reports stones floating far ahead of the hand after floor pickup. Item_Stone uses Interpolate. Kinematic physics interpolation was overriding the animated parent pose. Main checkout contains unrelated scene, package, design and character work; preserve it. Herdr branch codex/fix-pickup-stone owns this fix. RTK.md referenced by AGENTS.md was absent. Unity MCP bridge unavailable, so validation used batch Unity 6000.5.10f1 in the isolated worktree.

## Decisions Made
Save the body's interpolation mode on attach; disable it while held; synchronize the attached physics pose; restore mode after committing release pose. Repeated AttachTo must not overwrite saved mode. This is a technical correction, no design change.

## Work Completed
- Assets/Game/Scripts/Items/HeldItem.cs switches physics/render ownership at pickup and release.
- Assets/Game/Editor/Tests/HeldItemPickupTests.cs exercises three repeated pickup/release cycles with an interpolated body and moving/rotating socket.
- Fix and test including meta copied to original project.

## Validation
Regression passed with fix: /tmp/stone-pickup-tests.xml, 1/1. Same regression failed against original HEAD implementation: /tmp/stone-pickup-before.xml, 0/1. Fixed source restored after baseline check. Unity compilation successful; git diff --check clean. User scene visual check and multiplayer were not performed.

## Immediate Next Steps
1. Restart Play in the original project and verify floor pickup visually.
2. If another separation is reported, inspect the actual socket and grip transforms; interpolation regression covers this physics cause.

## Potential Gotchas
Standalone worktree import updated package files incidentally; those changes are excluded from the fix. Original project package changes predated this task. Regression uses a synthetic stone with the same interpolated root Rigidbody setup and checks grip/socket distance across rendered frames.

## Related Resources
- Assets/Game/Scripts/Items/HeldItem.cs
- Assets/Game/Editor/Tests/HeldItemPickupTests.cs
- Assets/Game/Prefabs/Item_Stone.prefab
