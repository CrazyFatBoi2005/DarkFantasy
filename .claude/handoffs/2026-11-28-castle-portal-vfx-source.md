# Castle hub: conveyor VFX prefab and darker concept

## Superseded checkpoint

Current implementation and native validation are in [2026-11-29-castle-hub-unity.md](2026-11-29-castle-hub-unity.md). The room is now built; 19/19 targeted EditMode and positive Play checks completed. Remaining sections below are historical extraction/art records, not current runtime status. Old in-progress process/helper instructions are removed to prevent repeating them.

## Latest artwork steering — 2026-11-28
NEW v13 complementary reverse view: user requested camera from portal toward big dark entrance gates. Generated hub-reverse-gates-v13.png plus prompt, using v12 main hall and real skeletal Watcher STYLE. Gate rear-center on carpet axis, physical double timber/iron castle entrance, portal behind camera, descending stair left/window and table right in reverse view. Upper galleries, one rug and sparse lights retained. Complements v12 main/lower views; no room/story change. Primary copy output/castle-hub/concepts/castle-hub-reverse-entrance-gates-v13.png. Material/closed state are proposals; no opening/lock rules, new runtime or tests. Exact two-view geometry requires future blockout verification; next user reviews reverse-wall design. Prior integration limits remain.

CURRENT v12 style candidate: user explicitly requested concept-art and all previous instructions after positive v11 feedback. Applied CURRENT task-worktree skill (skeleton canon/Ashen Night; legacy primary ASCII skill superseded). Used stored watcher-arms-comparison.png as STYLE and after-front.png as portal PROJECT reference; v11 as layout/object only. Main keyframe then lower view generated sequentially. All v11 layout/objects preserved. Saved hub-concept-v12.png, hub-lower-landing-v12.png, exact prompts and v12-brief.md with inputs/roles/checks/limits. Primary copies output/castle-hub/concepts/castle-hub-concept-art-style-v12.png and castle-hub-lower-concept-art-style-v12.png. Geometry/material simplification visually checked; exact style/exposure acceptance pending. No new Unity/tests/B1/224-row engine checks or Meshy. Next: user reviews these two style candidates; previous integration limitations remain.

CURRENT v11 supersedes v09/v10: single portal moved to rear center in old window bay, Gothic bridge window moved left. User removed upward stairs left of portal; right downstairs access retained. Lantern storeroom now contains huge chaotic floor heap, not neat shelves. Necromancer neighboring door replaced by flat-top square/boxy all-iron slab with integrated letter-only slot/flap/receiver. Final images hub-concept-v11.png and hub-lower-landing-v11.png; v10 intermediate inputs and all exact prompts saved alongside. Primary final copies output/castle-hub/concepts/castle-hub-central-portal-no-left-stairs-v11.png and castle-hub-iron-letter-door-v11.png. Only art/docs changed; new runtime objects, mail rules, replacement gallery access and lighting/physics budgets are not implemented/validated. User visual review is next. Prior integration limits remain.

CURRENT v09: user replaces upstairs necromancer door with stairs DOWN. At bottom, lantern storeroom and neighboring necromancer door. Generated two connected art views: hub-concept-v09.png and hub-lower-landing-v09.png with exact prompts in same references folder. Lower view proposes open storeroom left with mostly unlit lantern stock, closed skull-motif necromancer door right. Main view retains one portal/farm, central rug, no wall rug and separate original upstairs-gallery stairs. Door positions/step dimensions remain proposals, not a validated 3D plan. Art-only, no Unity edits/new tests. Primary copies output/castle-hub/concepts/castle-hub-downstairs-v09.png and castle-hub-lantern-necromancer-landing-v09.png. Next review these two frames with user; prior integration limits remain.

CURRENT v08: user withdrew wall-rug joke. Removed wall rug/rail, restored masonry, kept ONLY central floor rug. v07 CIS/wall-rug requirement is withdrawn. Saved hub-concept-v08.png and prompt beside earlier references; primary output/castle-hub/concepts/castle-hub-central-rug-v08.png. Visually checked wall clear and one floor rug; art only, no Unity changes.

Current v07 supersedes v06 carpet layout: user wants exactly one central floor rug and one tidy wall rug as a CIS homage. Generated/visually checked: side runners removed, small patterned rug on wall right of portal, Gothic door/one portal/farm/darkness preserved. Primary art output/castle-hub/concepts/castle-hub-central-wall-rugs-v07.png; repository image/prompt in docs/game-design/references/castle-portal-vfx. Footstep dust applies to central floor rug only. Art-only change, no new runtime tests.
User requested old worn dusty carpets, a Gothic door to the necromancer, and dust particles when players walk/run on carpet. v06 generated with built-in image_gen from v05 and native after-front.png (includes actual skeleton). Added carpets and closed door under right gallery; preserved portal/farm/darkness. Saved docs/game-design/references/castle-portal-vfx/hub-concept-v06.png and exact prompt; primary copy output/castle-hub/concepts/castle-hub-carpets-necromancer-v06.png. Visually checked single portal, door and faded carpets/dust. Footstep dust is an accepted future behavior requirement, not runtime implementation. No Unity edits or new tests for this art-only turn. Next: user visual review, then scoped runtime planning only if requested. Prior integration limits still apply.

## Current State Summary
2026-11-28: User requested reusing actual FranksConveyor portal VFX in the castle-hub concept, extracting one prefab if needed. User then requested less general hub lighting and removing the sheep plaque. Native prefab extraction and scene relinking completed; 11/11 targeted EditMode tests passed. Artwork v05 generated and saved. Published draft PR #124: https://github.com/CrazyFatBoi2005/DarkFantasy/pull/124, asset commit f9fb3ab6c. Artwork and extraction complete. Integration into moving main remains open; no merge authorized.

## Important Context
Task worktree: C:/Users/zakor/.codex/worktrees/castle-portal-vfx/Dark fantasy, branch codex/castle-portal-vfx, base e454644de. Herdr is not installed; git worktree fallback used. Source reference worktree e767 was inspected, its scene/assets/code were not edited. It has five pre-existing dirty assets, preserved. Chat's older primary workspace is C:/Users/zakor/Documents/ChatGPT/Dark fantasy; concept copies and earlier decisions live there. Do not confuse it with this task's newer source branch.

User requirements already settled: ONE story-directed portal; opens when quest available, whole party travels together, return only after field objective. Actual source VFX selected explicitly. External Gothic decorations can be refined. Current hub request is concept art, not building the hub runtime or implementing group travel. Darker ambient lighting and sheep-plaque removal apply to the hub artwork; original conveyor lighting remains unchanged. Source VFX is opaque; runtime destination preview is not implemented by this extraction.

## Architecture Overview
QuestPortalVFX prefab contains existing R6 fitted cloud/backing meshes, existing R4/R6 materials/shaders/Texture3D and two original spill lights. Its root is normalized; source FranksConveyor has one connected instance preserving world pose. Stone arch, road, return seal, colliders and quest logic remain outside. The one-off helper used native Editor APIs and is archived in output/castle-portal-vfx/authoring, outside delivered Assets; no scene YAML authored manually and no gameplay code added.

## Work Completed
- Verified in Unity that Portal R4 volume had no prefab source. Native source position is (-6.75,-6,-100.8), rotated about 90 degrees Y; screenshot cameras were corrected to use its Transform.
- Created Assets/Game/Prefabs/VFX/QuestPortalVFX.prefab via PrefabUtility, remapped external object references, saved scene and reloaded it.
- Compared native world/render/light snapshots: identical before/after. Two render surfaces and two lights retained. Default light color .26/.38/.57, intensity6, range5.2, no shadows.
- Captured before-front, after-front and isolated prefab using real Camera.Render, with temporary shader CaptureTime2 restored afterward. No Play Mode footage claimed.
- Added four asset integrity tests; these and existing PortalGatheringTests passed: 11 passed,0 failed. Initial obsolete instance-ID API compile error fixed using objectReferenceEntityIdValue.
- Created hub artwork v04 using actual isolated prefab and source scene captures as references, then v05 with lower ambient/window light and no sheep plaque. Farm remains faintly visible. These are generated concept images, not hub engine captures.

## Critical Files
- Assets/Game/Prefabs/VFX/QuestPortalVFX.prefab and meta.
- Assets/Game/Scenes/FranksConveyor.unity: native prefab instance, expected diff79 additions/476 deletions replacing loose render/light nodes.
- output/castle-portal-vfx/authoring/PortalVfxPrefabTool.cs: temporary native helper, archived outside Assets.
- Assets/Game/Editor/Tests/PortalVfxPrefabTests.cs and meta.
- docs/game-design/castle-hub-portal-reference.md and README index entry.
- docs/game-design/references/castle-portal-vfx/: source before/after, isolated prefab, hub-concept-v04.png, hub-concept-v05.png.
- output/castle-portal-vfx/: inspection.json, roundtrip.txt, dependencies.txt, editmode-results.xml, tests.txt, native-final.log, rollback/FranksConveyor.before.unity.
- Primary workspace art: output/castle-hub/concepts/castle-hub-conveyor-vfx-dark-v05.png.

## Validation Performed
Native compilation, prefab export/reimport, scene reload and world snapshot equivalence. Thirteen unrelated saved flicker intensities were restored through native APIs; 89 authored rows matched, with two old portal light IDs replaced by prefab. Temporary helper removed from Assets and tests decoupled from it. Final clean CLI results: output/castle-portal-vfx/final-editmode-results.xml, Passed, 11 passed, 0 failed. Test editor exited. EditMode11/11; prefab origin, geometry/material persistence, shader compilation, no cameras/physics/gameplay controllers and no dangling/scene-only references verified. Full build, gameplay, multiplayer, destination-render integration and GPU performance not run. Unity AI licensing entitlement404 messages occurred but did not prevent export/tests; do not claim globally error-free console. Before/after screenshots have matched camera pose; vegetation time may vary, so no full-frame pixel identity claimed.

## Files Modified
Only task-owned files listed above should be staged. Isolated worktree preparation materialized8067 LFS files from source local assets and preserved timestamps; those copies are not intended content changes. Mutable Unity databases and script/code cache files were copied privately; immutable artifact payloads reused via hardlinks. Source Asset/scene files are separate physical files. Do not broadly stage import noise or local configs.

## Decisions Made
User selected the source, so no renewed approval needed for extracting its VFX. Geometry/materials/light parameters preserved; artwork adapts decoration around source cloud silhouette. No source shader transparency change was made merely to match the concept. No automatic feature-review triggered: this is a request, not acceptance of finished feature.

## Assumptions Made
The original source scene is the user's intended local reference. origin/main advanced to efe5c7647; fetch completed. Relevant remote diff against e454 includes FranksConveyor scene, but not PortalArrival assets, ProjectVersion or MagicalSignR4Review. Check mergeability before publication; preserve remote scene edits rather than manually resolving YAML.

## Potential Gotchas
No Unity MCP tools were exposed; applicable newer unity-editor-ops skill permits native Editor APIs. Machine-wide two-editor limit applies. Owned final test editor PID19420 exited. Count machine-wide editors before another launch.

Automatic handoff scaffold was attempted but stalled in Git/worktree inspection on this large checkout; stopped only its owned process tree and filled this concise handoff manually. Validate it with the installed session-handoff validator. Do not mistake old native.log compile failure or old camera screenshots for final results: native-final.log and final docs captures are authoritative.

## Immediate Next Steps
1. Review v05 art with user. No runtime hub or party-travel implementation was requested in this phase.
2. Draft PR #124 is published. Main advanced to b98d22287 at PR creation. Ordinary merge-tree reports scene/index conflicts; native Unity Smart Merge read-only trial combined the scene, leaving only the Markdown index conflict. No reconciliation was applied to the branch. A rebase attempt stopped before mutation because of unstaged import/material changes and LFS stat noise. Checks cover e454 source base, not current main.
3. Before integration, preserve local import noise/ignored diagnostics, fetch main, use Unity Smart Merge/native APIs for scene reconciliation, keep both index entries, then repeat relevant checks. Do not hand-edit YAML. Native GitHub media attachments are not verified; committed private repository evidence is available.
4. Retain branch/worktree codex/castle-portal-vfx because PR is unmerged and ignored authoring/rollback evidence still needed. No cleanup or merge authorized. Herdr unavailable; git-worktree fallback recorded.