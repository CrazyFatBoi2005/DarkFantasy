# Handoff: skull locomotion by threads

## Current State Summary

New Herdr branch codex/skull-thread-locomotion (workspace wCN) from main at 2b8f57fb, after PR #54 merged. It changes the shared skeleton gameplay and reuses the existing thread effect. No scene or prefab overrides.

## Important Context

The user reported that the resting skull still drew threads from the last place its dead body had been. They requested a new PR: WASD lets threads pull the skull and Space draws the threads together before the forward/upward jerk. Direction uses camera-relative WASD, with view forward as the Space default. Ground movement numbers and windup length are tuning hypotheses.

## Work Completed

Hide the neck binding when the owning body has ashed and reject ash-dead skulls as detached candidates for other neck bindings. The authority drives ground pull, windup, and launch and publishes the motion thread state. An interrupt (loss of ground, pickup, action lock, or a return) cancels windup. The short arrival-return effect uses the same resource and still takes priority. Source, tests, and design notes are scoped to this feature.

## Decisions Made

The input is camera-relative. A jump samples direction at key press, then waits for a short compression before launching. A resting skull has no movement threads or ghost tether from the old body. Normal living neck binding and revival remain part of the common presentation.

## Critical Files

- Assets/Game/Scripts/Skeleton/SkeletonBody.cs
- Assets/Game/Scripts/Skeleton/SkeletonPartView.cs
- Assets/Game/Scripts/Skeleton/SkeletonWorld.cs
- Assets/Game/Scripts/VFX/NecromancerHeadVfx.cs
- Assets/Game/Editor/Tests/FranksConveyorTests.cs
- docs/game-design/player-death.md

## Validation Performed

The diff passed whitespace checks. Unity 6000.5.10f1: all 30 targeted FranksConveyorTests and HeadBindingThreadTests passed. A scripted solo Play Mode probe in the real farm scene confirmed that the dead-body tether was hidden, the grounded skull moved in the requested direction, and the jump waited before rising and moving forward; live visual comparison and two-client validation remain pending.

## Blockers and Open Questions

Visual before/after evidence and a two-client test of input, jump timing and thread state are required for review readiness. There is no confirmed final windup duration until a player tries the result.

## Immediate Next Steps

1. Verify thread clarity and timing in the normal farm game camera, then attach before/after evidence in the draft PR.
2. Confirm two clients see the same phases and that interruption and lift-edge behavior remain correct.
3. Only after verified integration into pushed main, inspect this worktree for local files and then retry Herdr cleanup without force.

## Visual evidence follow-up

PR #62 includes [comparison and movement frames](../../docs/testing/skull-thread-locomotion/README.md), rendered using the FranksConveyor gameplay camera. The left rest frame replays the old neck thread with the existing renderer at the same pose; the right frame uses the new guard. The pull, windup and release frames are from the real movement code. Both GitHub-hosted JPEGs were downloaded and matched to the committed files. A second Herdr worktree, wCP (codex/skull-thread-client-check), is for paired runtime verification only; it has no unique feature commits. Do not push it.

The paired farm test reached a connected client and a grounded, detached remote skull on the host. The client did not confirm the same starting state; the host timed out without observed pull, windup or release. This does not establish the cause or prove a motion RPC failure. A run with no graphics also hit a native Unity particle-render crash unrelated to an observed movement attempt. Keep #62 in draft; next isolate registration and the initial death snapshot on the remote owner before testing input phases. The two supporting worktrees remain until integration and local file review.
