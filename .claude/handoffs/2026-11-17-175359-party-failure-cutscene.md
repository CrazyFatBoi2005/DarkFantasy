# Handoff: Full-party failure cutscene

## Current State Summary

Draft [PR 83](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/83) targets main from ff065e0b. The authoritative wipe hook, twelve-second montage, portal raven framing, provisional audio, and two-process proof are implemented. macOS build, all eight checkpoint tests, both cooperative runs and the recording are complete. The PR contains the full recording with game audio and labelled frames. GitHub rendered the storyboard and served matching bytes for both artifacts.

## Handoff Chain

Continues from [Calm raven gaze](./2026-11-17-173331-raven-gaze-cadence.md) for the source raven; it is a separate PR and does not revise gameplay gaze.

## Important Context

The user specified the exact raven already perched before the FranksConveyor portal in main. Use the scene's RavenArrivalLook visual root, current materials and perch animation. The portrait stage has its own camera; neither the world raven nor the gameplay camera during a fall is changed. Only the server's existing all-dead gate decides when to reset the world. Presentation never acknowledges or completes that reset.

## Architecture Overview

ConveyorLevel latches one rollback on all-dead, sends a server-only start message through the existing FarmSheepRound, and restores once after the blackout. PartyFailureCutscene handles graphics, audio and its own local action leases through cleanup on completion, disable or disconnect. The existing checkpoint snapshot continues to own world, gear and body restoration.

## Critical Files

| File | Purpose |
|---|---|
| Assets/Game/Scripts/FranksConveyor/ConveyorLevel.Checkpoints.cs | Wipe authority and existing reset |
| Assets/Game/Scripts/FranksConveyor/PartyFailureCutscene.cs | Timeline, portal raven portrait and cleanup |
| Assets/Game/Resources/PartyFailure/Montage.shader | Shards, orbit, red ring and three-second return |
| Assets/Game/Scripts/FranksConveyor/FarmSheepNetworkProof.cs | Optional host/client and interrupted tests |
| docs/game-design/party-failure-cutscene.md | Accepted brief and test commands |

## Files Modified

Read the PR diff for the canonical changes. Unity-generated material, registry and settings changes were removed. Temporary recording instrumentation is backed up outside the worktree and was excluded from the commits.

## Decisions Made

Use the live scene raven model and shared eye coordinates. Use the impact and a complete blackout during the first half second; the user removed the failure caption. Ease the reveal from black, frame the perched raven from farther away, and use the actual scene inversion pass on the portrait camera. The user approved retaining the two synthesized lines for now.

## Assumptions Made

The scene’s existing server definition of a dead player and its checkpoint scope are authoritative. No global color or lighting settings are part of the change.

## Potential Gotchas

The task has one Herdr worktree. The machine-wide limit is two Unity Editors. Standalone players do not count toward it. First-time Metal variant compilation is slow; consult the build log before restarting. The PR is a draft for review; the footage and both network checks are attached. Final text and casting of the two spoken lines are separate. After merge, verify integration and remove this worktree and branch under the project's cleanup rules.

## Validation Performed

Unity 6000.5.10f1 built the macOS player; FarmPartyCheckpointTests passed 8/8, including the no-repeat check. Two standalone processes passed with one survivor, then after the last death. A second run disabled the remote presentation before rollback; both bodies still restored. The [logs](../../docs/game-design/references/party-failure/coop-results.txt), [frames](../../docs/game-design/references/party-failure/sequence.jpg) and [full recording](../../docs/game-design/references/party-failure/full-cutscene.mp4) are in the PR.

## Immediate Next Steps

1. Review the 12-second cutscene and choose final voice/text separately if desired.
2. Once the team merges the PR, verify the target contains the final changes, preserve needed local artifacts, and remove the Herdr worktree and local branch according to the project rules.
