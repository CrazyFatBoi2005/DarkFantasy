# Handoff: Magical wayfinding sign

## Current State Summary
Implemented candidate reusable sign in existing Herdr checkout codex-franks-farm-blockout. First prefab built and captured; reverse inscription showed through. Builder fix sets TMP material CullMode=2; final build queued and waiting for Play Mode to end. User asked asynchronously whether current game may be stopped. Do not interrupt without response.

## Important Context
User approved living fully magical sign, darker blue, lettering inspired by Bloodborne and Demons Souls. No wooden board or painted arrow. User explicitly requested prefab targeting a point with flowing magic, faint glow and particles. Public portal network/private access seals approved. Main palette C unchanged. Current editor is local process for this worktree; MCP unavailable. Existing editor update bridge consumes output/magical-sign/build.request only outside Play Mode. Assets refresh through native UI may be required.

## Work Completed
Runtime horizontal target tracking supports Transform or world coordinate, two labels, turn rate. URP transparent flow shader, sparse local particles, Cinzel Decorative font with OFL license. Idempotent editor prefab builder and isolated preview capture. Initial native heading assertions passed. Seven NUnit cases authored; not run. No scene placement or environment reconstruction.

## Decisions Made
Arrow +X points toward horizontal target; text does not billboard independently or deform. Target coincidence retains heading. Existing branch used; no commit/push. Concept approval is not feature acceptance.

## Critical Files
- Assets/Game/Scripts/Wayfinding/MagicalWayfindingSign.cs
- Assets/Game/Editor/Wayfinding/MagicalSignBuilder.cs
- Assets/Game/Editor/Wayfinding/MagicalSignTestRunner.cs
- Assets/Game/Editor/Tests/MagicalWayfindingSignTests.cs
- Assets/Game/Art/Wayfinding/LivingSign.shader
- docs/game-design/magical-wayfinding.md

## Validation Performed
Initial native build and preview succeeded. Five direction checks plus coincidence and prefab composition checked in builder. Latest C# changes imported without observed compiler errors. Final prefab rebuild and NUnit still pending. Existing preview is stale and has overlapping mirrored text; do not present as finished.

## Immediate Next Steps
1. Resolve user Play Mode question; do not stop current play unilaterally.
2. Refresh assets if needed. build.request already queued. Verify Inscription.mat exists and preview text is single readable inscription from both sides.
3. Create output/magical-sign/tests.request after test runner compiles; inspect tests.txt and XML. Add motion/back-side captures and 224p check.
4. Update documentation and handoff with actual validation; show native preview and explain farm not yet rebuilt.

## Workspace Differences
Many pre-existing farm assets and documents untracked and unrelated changes retained. This turn adds Wayfinding runtime/editor/art folders, test, docs and handoff; appends README. No scene save, merge or push. Native Unity is currently playing as of latest editor log.

## Blockers and Open Questions
Awaiting safe end of Play Mode. Art match and scene integration still need visual review. No claim that entire portal/forest has been completed.

## Update after authorization
User allowed stopping Play Mode. Editor now in Edit Mode. Fixed prefab rebuilt; Inscription.mat exists with CullMode=2. Front image has single readable inscription. 7/7 NUnit cases passed in output/magical-sign/tests.xml. No observed C#/shader errors. Back-side capture added to builder. Remaining: actual motion recording and in-scene 224p art review. No scene modifications or portal integration. Earlier waiting/blocker notes superseded.

## Visual revision
User rejected papery arrow and font outline. Replaced fill with seven moving translucent streams, irregular thickness/gaps, converging tip; TMP full Distance Field outline/glow; 48 max particles, rate14. Added MagicalSignVideo native preview capture with isolated material and deterministic shader clock/particle time, 144 frames 24fps. output/magical-sign/comparison.html and magic-flow.mp4 are deliverables. Concept copied into design/concepts/portal-wayfinding/approved-concept.png. No scene changes. Art acceptance, 224p in-scene validation and GPU profile remain open.
