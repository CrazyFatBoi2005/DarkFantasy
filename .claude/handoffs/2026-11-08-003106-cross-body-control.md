# Handoff: cross-body control implementation

## Current State Summary
System 04 implemented in Herdr branch `codex/cross-body-control`, checkout `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-cross-body-control`. Runtime and editor compile externally; 20/20 pure NUnit logic cases pass outside Unity. No Unity session touched, scene not generated yet, no main integration or commit/push. Source main HEAD was 45b175e2.

## Important Context
User wants a skeleton player, one interactive session, no automatically stopped or extra sessions. Earlier system03 was accepted and transferred to main. System04 is separately authorized for implementation, not main transfer. Main has unrelated dirty work: preserve it. This checkout copied 184 baseline dirty/untracked files from main to include system03/event focus/grip integrations. Baseline hashes: `/tmp/cross-body-main-baseline.json`. Do not commit all status entries as this feature.

## Decisions Made
Camera and independent world-space gaze stay with own skull. Every ordinary action goes to original body, direction/aim from head installed there. R alone detaches own skull from any body, never from carrier. Free/carried own skull or headless original body blocks ordinary body actions; free-skull hop/self-install E remain. Resident-owner disconnect invalidates dependent routes; explicit reconnect binding. A/B/C follows same mapping. All approved by user, no renewed design questions needed.

## Work Completed
- Added pure SkeletonControlRoute/SkeletonRouteStamp, network SkeletonControlRouter and opt-in shared adapters.
- Added own-skull release validation and tests; action RPC route stamps in world and NetworkEquipment.
- Integrated mover, independent head gaze, own skull visibility/camera, item action proxy, stealth, inspection/equipment input and reserved R.
- Cross-only item late actions resolve after skull pose at Body execution order 400; legacy ItemHands order remains 175.
- Added single-window CrossBodyControlLab and menu builder, retaining source scene and palette.
- Reviewer approved spec and found three issues: R collision, stale action pose, equipment F bypass. All fixed; runtime/editor rebuilt afterward.
- Tests: 20/20 pure route/assembly cases executed via reflection runner with actual NUnit, outside Unity. Compile logs and runner under `/tmp/cross-body-compile`. Unity NGO processing, physics and networking were not executed.

## Critical Files
- `Assets/Game/Scripts/Skeleton/SkeletonControlRouter.cs`: connection/gaze/eligibility/route cancellation.
- `Assets/Game/Scripts/Skeleton/SkeletonControlRoute.cs`: pure route identity and request stamp.
- `Assets/Game/Scripts/Skeleton/SkeletonWorld.cs`: server stamped requests, own skull release.
- `Assets/Game/Scripts/Skeleton/SkeletonBody.cs`: camera and action origin adapters.
- `Assets/Game/Scripts/Skeleton/CrossBodyControlLab.cs`: virtual A/B/C demo, explicit participant reconnect binding.
- `Assets/Game/Editor/CrossBodyControlLabSetup.cs`: menu generates fresh scene via Unity APIs.
- `Assets/Game/Editor/Tests/SkeletonControlRouteTests.cs`: new logic cases.
- `docs/game-design/cross-body-control-runtime.md`: canonical launch/integration/validation notes.
- `docs/superpowers/specs/2026-11-08-cross-body-control-design.md`: approved design.

## Immediate Next Steps
1. When user is ready to change sessions, open this checkout and use Dark Fantasy → Skeleton → Open Cross-Body Control Lab. No automated session stopping.
2. Validate NGO post-processing and Play: swap, cycle, original-body actions, independent camera, release, partial assemblies and no held-input replay. Menu creates scene with fresh GUID; currently file does not exist.
3. Real distinct-client authority/disconnect/reconnect validation remains pending; one-host demo is not multiplayer validation. Never launch extra sessions without user instruction.
4. Transfer feature-only changes to main only when authorized; compare copied baseline to preserve unrelated work. No commit/push yet.

## Pending Work
Runtime interactive/network validation, source scene generation and later integration are pending as above. No unresolved product question. Ordinary HeldItem retains existing replication limits; no new combat system added.

## Potential Gotchas
SkeletonWorld state is authoritative only on server; clients derive route from views. Body identity is NetworkObjectId+1 while spawned, part id is body*3+slot. Do not move whole-player ownership for head swaps. NGO orphan-to-host transfer is not a reconnect; router stores original participant client until BindParticipant. Local virtual selection uses SkeletonBody.Local, not IsOwner. Lab source has NetPlayer removed. Main uses approved C palette; no rendering changes here.
