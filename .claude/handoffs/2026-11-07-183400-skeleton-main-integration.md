# Handoff: Skeleton assembly integrated into main project

## Session Metadata

- Date: 2026-11-07, Asia/Almaty
- Project: /Users/1nternetdirector/Unity/DarkFantasy
- Main branch: procedural-locomotion; source: codex/skeleton-body-parts (Herdr worktree retained).
- No commit, push, branch merge or worktree removal performed.

## Current State Summary

User manually accepted detached-arm ragdoll ("вроде все окей") and explicitly requested transfer to the main project. Skeleton runtime, scene, split meshes, tests and design docs have been transferred. Six shared classes were combined with current dirty main files using three-way merges, then reviewed for semantic compatibility with current grip profiles and event-focus locks. Main is authoritative for the integrated version.

## Codebase Understanding

## Architecture Overview

SkeletonAssemblyState holds part identity/location/revisions; SkeletonWorld validates and replicates changes; SkeletonBody bridges player input, camera and item capacity; SkeletonPartView manages skin/parts/equipment. SkeletonArmRagdoll supplies scale-one upper/forearm/hand physics and replicates lower-segment poses. SkeletonAssemblyLab is isolated diagnostic input, including R. No shared player prefab or existing gameplay scene was rebuilt.
## Critical Files

- Assets/Game/Scripts/Skeleton/SkeletonWorld.cs — authority and snapshots.
- Assets/Game/Scripts/Skeleton/SkeletonBody.cs — interaction, local control and focus integration.
- Assets/Game/Scripts/Skeleton/SkeletonPartView.cs — attachment lifecycle and equipment scale restoration.
- Assets/Game/Scripts/Skeleton/SkeletonArmRagdoll.cs — detached arm physics.
- Assets/Game/Scenes/Tests/SkeletonAssemblyLab.unity — accepted test scene.
- docs/game-design/skeleton-assembly-runtime.md — canonical accepted behavior and validation limits.

## Work Completed

- Transferred 60 reviewed files; contents matched the transfer manifest, imported GUID collision check passed.
- Preserved unrelated main changes (Watcher, noise, grip workshop, event focus, scenes/settings).
- Review fixes: restore attachment local scale when reattaching/restoring equipment; unsubscribe lab's network callback on destruction.
- Integration fixes: preserve authored right-palm grip path, reset active carry bones to right when adapter removed; detached-skull input respects existing event-focus locks and retains focused view direction.
- Updated farm 03/05 to the accepted no-detachable-legs decision; 04 remains future work.
- External Roslyn compilation of combined runtime and editor/test assemblies passed using main project's Unity references. No Unity editor or extra game session launched.
- Transfer hashes, relevant whitespace check and GUID collision check passed. Global diff check has whitespace in pre-existing scene edits; those were not touched.

## Files Modified

Transfer manifest: output/skeleton-assembly/main-integration-manifest.json.
Common code: ItemHands, HeldItemGrasp, ItemThrowMotion, PlayerZombieMover, ZombieRagdoll, StealthTarget. EventFocusPlayer has one additional call forwarding focused rotation to SkeletonBody.

## Decisions Made

Head and arms detach; legs stay attached. Player begins whole, assembly target begins detached. R disassembles the local player or releases their skull from a foreign body. E picks up/installs/releases parts. Detached arms have three articulated segments; carrying fixes their pose. Cross-body input routing and artifacts are deferred.

## Pending Work

## Immediate Next Steps

1. Let the user control their active Play session. Do not stop/restart it or launch extra game sessions without a new request.
2. When the user is ready, verify the imported SkeletonAssemblyLab in the main editor and run focused Skeleton tests outside their active session.
3. Attach the approved system to specific gameplay scenes/prefabs only when requested; transfer into the main project did not rebuild those assets.
## Blockers/Open Questions

Unity IL postprocessing, EditMode execution and Play verification of the final integrated code were not run because the user forbids switching ongoing sessions. Compilation alone is not physics/network proof. User manually accepted source ragdoll before the small review/integration fixes.
## Deferred Items

Cross-body control (04), artifact runtime (05/base artifact design), host migration, persistent save, and a new two-process ragdoll replication test.

## Context for Resuming Agent

## Important Context

User was frustrated by multiple automatically launched sessions and interruptions. No new Unity/game process or Play toggle was used in this integration. Main has extensive unrelated dirty work from other chats; never restore all files or copy source versions over it. Main-only event-focus integration means the source worktree is no longer a byte-identical authoritative copy.
## Assumptions Made

"Закидывать в основной проект" authorized transferring code/assets into main, not committing/pushing or rebuilding existing player prefabs/scenes.
## Potential Gotchas

Main editor MCP identity is DarkFantasy@c4cfbd70b011593e. A read-only query reported GripWorkshop in Play but stale state; don't infer that it is idle. Latest console contained audio-device/memoryless-depth messages, not a clean full verification result. Source worktree still exists. Backups and merge staging are in /tmp/skeleton-main-integration; source and main were compared before overwrite to detect concurrent changes.

## Environment State

## Tools/Services Used

Git merge-file for reviewed three-way composition, Unity's Roslyn compiler in a separate output directory, read-only MCP project/state/console checks. Logs: output/skeleton-assembly/main-integration-runtime.log and main-integration-editor.log.
## Active Processes

Existing user Unity editors remain under user control. No new editor/game processes created by this integration.
