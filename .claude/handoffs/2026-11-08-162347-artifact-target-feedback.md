# Handoff: artifact target feedback

## Current State Summary

Continuation of [pig artifact](2026-11-08-150524-pig-transformation-artifact.md). User requests conditional central interaction dot, thin white valid-target outline, activation tint and fix floating head/arms during pig transformation. User selected cold magical accent **for comparison first**, not approved permanent colour. Current saved colour remains bone #F1E6CC; candidate #8ABBC7.

## Important Context

Worktree `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-pig-transformation`. Inherited copied main changes are extensive; never integrate entire git diff. No commit/push/merge. Farm/main untouched. Module is in PigArtifactLab only. Preserve C/Ashen Night ramp and global exposure; comparison alone uses cold candidate.

## Work Completed

PigTransformation hides/restores external installed SkeletonPartView renderers by Target body ID, including swapped ownership. Preview eligibility separated from server application authority. ItemHandCursor hand image replaced by conditional dot. New ArtifactAimFeedback/ArtifactPreviewRules renders valid visible targets, aimed fill, dot; respects cooldown/range/LOS/effect restrictions and locks. New TargetFeedback shader uses depth-tested outline and separate fill draw. NetworkArtifact exposes read-only readiness and replicates shared cooldown deadline. Effect CanPreview supports client eligibility without authorizing application.

## Files Modified

Runtime: Assets/Game/Scripts/Artifacts/Feedback/, Artifacts/Polymorph/PigTransformation.cs, PigTransformationEffect.cs, Artifacts/Network/NetworkArtifact.cs, Artifacts/Effects/ArtifactGameplayEffect.cs, DisassembleSkeletonEffect.cs, Items/ItemHandCursor.cs.
Shader: Assets/Game/Art/ArtifactFeedback/TargetFeedback.shader. Builder adds feedback material/component to three lab players. Editor PigArtifactReview captures matched shader colour comparisons and tests real external parts. Setup Poll supports refresh.request, tests.request, network.request; review play.request. Native editor API only, no scene YAML edits.

## Validation

Latest completed checks: 11 targeted EditMode pass; 14 runtime assertions pass (including external installed head/arm hidden and restored); real UnityTransport host/client/latejoin test passes. No full multi-machine playtest. Initial old runtime test failed to register SkeletonWorld because an inactive NetworkManager exists; review now explicitly registers offline bodies so it actually tests installed parts. Held-item pickup remains bypassed in review. Comparison uses actual runtime shader through dedicated native review camera, not an actual interaction screenshot.

## Decisions Made

Cold colour pending visual approval. Default bone retained. Dot currently covers existing pickup and artifact use, not all farm interactions. No new lore or balance changes.

## Immediate Next Steps

1. User inspect shared ArtifactLab and colour comparison output/pig-transformation/comparison.html. Cold #8ABBC7 remains unapproved; saved default bone.
2. Full manual pickup/aim/cooldown and multi-machine cooperative playtest still needed. No automatic claim all farm interactions are covered.
3. Integrate explicit delta only if requested; preserve newer main work. No per-artifact test scenes going forward.

## Latest completed work

User requested unified catalogue and specified card fields. ArtifactCatalogSetup builds existing ArtifactLab into 6 zones, 11 pedestals and live cards (ArtifactDisplayCard); PigArtifact prefab moved with GUID preserved to Assets/Game/Prefabs/Artifacts, ten LAB prototypes in Prototypes/. Old task-owned PigArtifactLab removed. Existing physics/skeleton targets retained. Builder also discovers additional configured prefabs in catalogue folder. Overview captured and inspected. Runtime shader skinned alignment fixed: BakeMesh(useScale:true) with renderer matrix; actual captured torso/arms now highlighted. Same native camera comparison uses Readable index1 and palette strength .91 temporarily, without modifying global palette assets. Final runtime review 14 PASS. Environment connection.state_change MCP failure excluded from gameplay error assertion; not a gameplay failure. Existing network test 1 PASS.

User changed conveyor to two information groups for 2–4 players. Updated canonical farm-worktree concept/mechanics docs and copied those two docs here; updated GDD/decisions. Group1 sees animal, operates platform, no pens. Group2 sees pens, classifies/fills paper, no animal. 1+1/1+2/2+2 is proposal, not explicit staffing mandate. Conveyor code/scene unchanged. Important risk: animal visibility during docking; solo operator per side must perform both tasks sequentially.

## Environment State

Task editor log pig-feedback-final.log. Latest process launched for this exact worktree only. Refresh via output/pig-transformation/refresh.request in Edit Mode. No pending CUA session. Other editors must not be touched.

## Blockers/Open Questions

No permission blocker. Colour requires user's comparison selection. Final artwork and farm integration still pending; no broad source overwrite. Skinned alignment visually confirmed; full gameplay performance not profiled. Pig model is primitive prototype.

Final post-move EditMode run: 14/14 pass (PigTransformationTests + ArtifactNetworkTests), output/pig-transformation/final-tests.xml. Final runtime 14 PASS, comparison and overview inspected. Scoped whitespace check passes.
