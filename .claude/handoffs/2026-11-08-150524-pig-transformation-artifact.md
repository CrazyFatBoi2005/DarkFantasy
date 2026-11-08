# Handoff: pig transformation artifact

## Current State Summary

8 November 2026. User requested reusable artifact aimed at another player, never self: small pig for 5 seconds, cooldown15 seconds, stealth bonus, carry away. Implemented with existing artifact system in a NEW Herdr worktree. 11 targeted tests pass, 11 Play Mode checks pass, one real host/client/late-join network test passes. Editor left in PigArtifactLab Edit Mode. No commit/push/merge or main integration.

## Important Context

Worktree `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-pig-transformation`, branch `codex/pig-transformation`, created through Herdr from main HEAD b22d20ab. Main checkout has UNCOMMITTED newer artifact/skeleton systems absent from old farm worktree. Copied current main Assets/Packages/ProjectSettings/docs into this separate checkout using APFS clone copy. Therefore git status contains MANY inherited main differences, NOT all this task's changes. NEVER integrate the entire checkout or restore unrelated copied changes. Main and original farm runtime untouched by this implementation.

Farm lore doc in old farm worktree was updated only to record this accepted artifact and the user's correction: no guaranteed revelation in hub, players may or may not infer daughter identity, no rescue. Five-second player form versus daughter's fate remains an open lore question.

## Architecture Overview

- PigTransformationEffect extends existing ArtifactGameplayEffect; validates another player and delegates authority to PigTransformation.
- PigTransformation is preattached NetworkBehaviour on player objects, server-controlled expiry NetworkVariable. Client cannot authorize its own form. Late join receives remaining expiry.
- Captures capsule/render/collider/control states; shrinks capsule, hides humanoid render through forceRenderingOff, disables auxiliary colliders, shows visual prefab, lowers local camera. Restores at five seconds. Local pig visual hidden from own first-person camera.
- Existing movement/look retained. ItemHands and ArtifactInput temporarily disabled, held item released through carry authority. Skeleton disassembly artifact rejects pig form.
- If full-height capsule cannot fit at expiry, returns local controlled body to last safe standing point. Prototype choice, needs user evaluation.
- IStealthForm interface supplies bonus and low sample points to StealthTarget; modifier added to existing dice check, not invisibility. Ctrl still requests sneaking. Test bonus +3 is not approved balance.
- Definition: infinite primary, 15s cooldown from successful commit, self disabled, shared pig-transformation cooldown group. Aim/LOS/range8m; target capability pig-form.

## Files Modified — task-owned delta

New directories: Assets/Game/Scripts/Artifacts/Polymorph/ and Assets/Game/Art/PigArtifact/ (including native-generated assets/meta).
New: Assets/Game/Scripts/Stealth/IStealthForm.cs; Assets/Game/Editor/PigArtifactSetup.cs; Assets/Game/Editor/PigArtifactReview.cs; Assets/Game/Editor/Tests/PigTransformationTests.cs; Assets/Game/Editor/Tests/PigNetworkTests.cs; Assets/Game/Scenes/Tests/PigArtifactLab.unity; associated metas.
Existing changes relative to COPIED MAIN: StealthTarget.cs form hook; ArtifactSkeletonDisassembly.cs pig guard. Do not replace main with their git diff against older HEAD: inherited skeleton changes are also present.
Docs: docs/game-design/pig-transformation-artifact.md, appended README and decisions entries. Output reports under output/pig-transformation.

## Decisions Made

User specified 5s/15s/infinite/other-player-only/carry/small/stealth. Implementation assumptions: range8m, bonus+3, cooldown from commit, no refresh while pig, temporary hands restriction, safe-position return under ceiling. All documented as prototype settings. Daughter is not rescuable; playable artifact does not imply reverse effect or plot solution.

## Work Completed

Prefab artifact, definition/effect assets, pig visual prototype, standalone duplicated lab with3 prepared skeleton bodies and artifact near starting position. Dedicated prefab catalog. Existing pickup E / primary LMB retained. No final pig model, transformation VFX or audio. No scene-to-scene carry persistence test.

## Validation

output/pig-transformation/tests-report.txt: Passed11 failed0. Tests include self/nonplayer rejection, normal target, duration boundary, invalid duration, shrink/restore/bonus removal, prior hidden renderer preservation, safe relocation under low ceiling, actual stealth sample and bonus, actual artifact service application/cooldown/infinite charges/settings.
play-report.txt:11 PASS, real NetworkArtifact.BeginUse offline pipeline on existing skeleton, self rejection,5s restoration, early cooldown refusal, reuse after15s, infinite resources, no runtime errors. Held-item pickup is bypassed by parenting in this automation; do not claim it verifies manual pickup UX.
network-report.txt:Passed1 failed0. UnityTransport host, client and late client in same process: rejects unauthorized client transform, replicates pig/capsule/bonus, late join receives remaining form, all restore after expiry. Not a multi-machine manual cooperative playtest.
Screenshot pig-form.png inspected: shows provisional pig; review camera has laboratory lighting, not final farm visual quality.
Scoped git diff --check passes for changed existing gameplay files. Global diff reports two inherited trailing-whitespace lines in copied DarkFantasy_Test.unity; left untouched. No compiler/shader errors in latest pig-validation.log. Earlier8-test pass was stale before final refresh; final11-test report is authoritative.

## Pending Work

User tryout; final model/animations/sound; full hand/camera/physics edge-case playtest; eventual controlled farm integration after its missing dependencies are reconciled. No promise of polished visual quality. Existing farm hub camera issue not part of artifact work.

## Immediate Next Steps

1. Open PigArtifactLab in this worktree for user testing (E pickup, aim at another skeleton, LMB). Do not rebuild while playing.
2. Gather feedback on speed, visibility, stealth bonus, safe-position fallback and timing.
3. If integration requested, transfer explicit delta only against current main; preserve all unrelated uncommitted work and test again.

## Potential Gotchas

Do not add PigTransformation after NetworkObject spawn; every peer must have matching behaviours. Do not share live Library folders across editors. Current test runner bridge handles tests.request, network.request; PigArtifactReview handles play.request (automated and exits). Do not edit scripts during Play. Standard Unity MCP still did not target isolated editor; all scene assets built with native editor APIs. No scene YAML edited.

## Environment State

Current editor log pig-validation.log, task project path above. Original farm is separate old worktree. Main project source copied as baseline remains authoritative for artifact core; this branch supplies only pig delta. Tests generated/deleted temporary NetworkTestTarget prefab through AssetDatabase. Handoff validator to run after final write.

## Blockers/Open Questions

No permission blocker. Temporary pig artwork and +3 bonus require refinement. Daughter lore does not mandate reversal or permanent player form. Cross-portal carrying not verified.
