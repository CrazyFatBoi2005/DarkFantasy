# Handoff: FranksFarm ProBuilder architecture revision

## Session Metadata

- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout
- Branch: codex/franks-farm-blockout
- Created: 2026-11-07

## Handoff Chain

Continues from and supersedes architectural status in `2026-11-07-232009-franks-farm-blockout.md` in this directory. Earlier draft was rejected by user.

## Current State Summary

User asked to maximally improve the farm using ProBuilder. Rebuilt native scene into a two-storey farmhouse with wings, real apertures, timber framing, pitched roofs, furnished rooms and forest approach. 794 editable PB meshes. Saved/reopened and tested physical upper-floor route. Current scope is architecture, not complete gameplay. No commit/push/merge.

## Codebase Understanding

## Architecture Overview

Native editor generator creates objects and dedicated assets, preserving original shared models/materials. All work is in Herdr checkout, not main project. Unity 6000.5.10f1 used in batch mode because MCP unavailable.
## Critical Files

- `Assets/Game/Editor/FranksFarm/FranksFarmArchitecture.cs`: current generator, BatchBuild, VerifySaved, OpenForReview.
- `Assets/Game/Scenes/FranksFarm.unity`: current scene.
- `docs/levels/franks-farm-blockout.md`: layout and limits.
- `output/franks-farm-v2/`: ten screenshot views, test results.
## Key Patterns Discovered

Imported props need source FBX root rotation preserved before height normalization. Flat shelf models were unsuitable and replaced with PB shelving. Pine material originally sampled wrong atlas; dedicated clone now uses correct Leaf_Pine texture. First offscreen URP render was corrupt; render twice before capture.

## Work Completed

## Tasks Finished

- [x] Rebuilt farmhouse/forest/courtyard through native Unity API.
- [x] Preserved editable ProBuilder meshes as persistent assets.
- [x] Added furnishing, warm lamps/hearth, cool exterior light.
- [x] Checked nine floor landmarks and capsule traversal up/down stairs and gallery to key/back.
- [x] Reopened saved scene and visually checked renders.
- [x] MovementSpeedTests passed 4/4 in the revised checkout.
## Files Modified

New scene, editor generator, dedicated mesh/material folders and backups; existing assets unchanged. All task files remain untracked, including previous revision artifacts.
## Decisions Made

Main 24x24 m two-storey volume plus low wings instead of giant box. Dogleg gallery gives route to far key near bedroom. Dimensions are implementation proposals subject to playtest, not proven pacing.

## Pending Work

## Immediate Next Steps

1. Get user visual/walkthrough feedback on this revision.
2. Refine room dressing, forest terrain/boundaries and lighting based on feedback.
3. Integrate separately specified key/door, Frank, sheep/noise, focus and disassembly mechanics.
## Blockers/Open Questions

No working Unity MCP connection. No multiplayer or full 20-minute playtest. Final Frank/sheep/doll/story assets missing.
## Deferred Items

Gameplay systems belong to separate briefs/sessions. Current sheep and dolls are placeholders. Actual lock not implemented. Forest has flat base and unfinished boundaries.

## Context for Resuming Agent

## Important Context

Do not edit main checkout or its unrelated open Unity scene. Worktree created by Herdr, use it for all branch work. Main Unity process contains sensitive launch arguments, never print full command line. Previous simple blockout was rejected; do not present it as current. Preserve user's 15 min comfort / 5 min anxiety intent. Wife left with daughter; no invented deaths. Existing docs/game-design/farm briefs may exist only in main checkout; read-only consultation is okay.
## Assumptions Made

Existing AssetReview models are suitable temporary dressing. Current architectural dimensions are hypotheses.
## Potential Gotchas

Build method replaces scene objects after unique backup; manual edits must be ported into generator or preserved separately. Do not run old builder/PolishPresentation on new scene. Native scene assets only, no YAML edits. Capture temporarily hides roofs/upper floor for plans and restores them. Main and worktree editors can be confused by CUA.

## Environment State

## Tools/Services Used

Unity native batch editor, ProBuilder, Herdr checkout, Python handoff validator.
## Active Processes

Main project Unity stays untouched. Task editor may be opened for review after tests; inspect only project path without dumping credentials.
## Environment Variables

No special environment variables or credentials required.

## Related Resources

`docs/levels/franks-farm-blockout.md` is the concise current architecture reference. `franks-v2-build.log` and `franks-v2-verify.log` record native validation.
