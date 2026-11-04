# Handoff: Immersive dice and sheep turnaround

Continues from: [farm design](2026-11-04-124227-farm-sheep-design.md).

## Current State Summary
User approved fluffy sheep v2 and specified physical inspection, then explicitly ordered dice implementation. Four actual concept views delivered for user to build/animate sheep externally; no Meshy usage. Dice local prototype implemented by agent in Herdr and copied to main, local validation completed; final screenshot verified by parent.

## Important Context
One hand holds sheep head, second holds movable torch/candle (explicit clarification). E turns sheep toward player. Normal sheep struggle chaotically; cursed sheep stands still staring BEFORE check — intentional clue supersedes earlier no-behavioral-clue proposal. Player closes eyes, sees stat icon/dice/modified outcome, opens eyes. Successful Charisma on cursed sheep reveals human eyes and human-like “Бее”. Intelligence applies to thoughts, not this check.

## Decisions Made
User creates sheep model and animations himself, overriding initial tentative Meshy request. Four separate front/left/right/rear concept images use approved fluffy v2, normal eyes. These are image concepts with small wool-shape variation, not exact 3D projections. No model import or sheep animation implemented. Dice visualization reuses existing equipment calculation; standalone lab is local, not authoritative network gameplay.

## Work Completed
Updated farm mechanics, sheep animation brief, GDD, decisions, index and new immersive-dice-checks.md. Parent inspected four images. Dice worker owns new Checks scripts, editor builder, tests and validation; other existing modifications preserved. Parent reviewed input/cancel semantics and requested committed outcomes survive early closure. Independent agent found reentrant Finish result overwrite and exception handling issue; implementation agent received fixes.

## Critical Files
- docs/game-design/farm-sheep-quest.md
- docs/game-design/immersive-dice-checks.md
- docs/game-design/sheep-art-animation.md
- output/sheep-concept/turnaround/sheep-front-v2.png
- output/sheep-concept/turnaround/sheep-left-v2.png
- output/sheep-concept/turnaround/sheep-right-v2.png
- output/sheep-concept/turnaround/sheep-rear-v2.png
- Assets/Game/Scripts/Checks/ImmersiveDiceCheck.cs
- Assets/Game/Scripts/Checks/DiceCheckDemo.cs
- Assets/Game/Editor/ImmersiveDiceCheckSetup.cs

## Validation Performed
Parent read code and images, independent review of lifecycle. Worker reported zero compile errors before final regression fixes; four focused tests passed by direct editor invocation. Standard runner had initialization delays and a test lifecycle assertion; test dispatch corrected. Screenshot exposed scaled GUI line transforms, corrected by worker; final image shows complete die, icon, Russian labels, modifier and success. Original DarkFantasy_Test restored and Play stopped. Handoff validator: 92/100. Do not treat handoff as final test report; consult docs/validation/2026-11-04-immersive-dice-checks.md if present and final conversation report.

## Immediate Next Steps
1. Consult docs/validation/2026-11-04-immersive-dice-checks.md for final validation and limits.
2. User reviews local dice prototype via Dark Fantasy/Checks/Open Dice Check Lab; Space starts check.
3. Inspect supplied Woolly Wanderer model/animation status; user supplied FBX + PNG during this turn.
4. Implement world sheep interaction, moving light, authoritative check and reveal/audio against accepted design.

## Blockers and Open Questions
Sheep grip/light controls, repeat policy, reveal persistence and mission delivery remain to be implemented/designed. User subsequently supplied Downloads/Meshy_AI_Woolly_Wanderer_20261104_texture_fbx with FBX + PNG; imported prefab and review scene; 3162 triangles/2881 vertices, one static MeshFilter, no rig or clips. Local dice lab does not prove NetPlayer input, network authority or multiplayer outcomes. Do not silently claim ready farm mission.

## Workspace Differences
Main checkout contains extensive unrelated dirty work. Dice branch codex/immersive-dice-checks created using Herdr, no commits/push. Only owned additive scripts/scenes transferred to main. No existing game scene or core controller changes authorized as side effects. References and docs in main preserved.

## Sheep import completion

Prefab: Assets/Game/Art/Sheep/WoollyWanderer/WoollyWanderer.prefab. Scene: Assets/Game/Scenes/Tests/WoollyWandererReview.unity. Root inspected output/sheep-import/front-clean.png. Texture 2048² Point, URP/Lit, original FBX preserved. No skeletal animations present; await user rigged/animated model. Sheep gameplay not implemented by this import.

## Manual rig revision and render
User supplied animated Walking FBX then manually edited bones in output/sheep-rig/WoollyWanderer-bone-edit.blend. At request exported latest live snapshot (copy, no source overwrite) to WoollyWanderer-corrected-review.blend then WoollyWanderer-corrected-walking.fbx frames1–31. Render walk-review.gif/mp4 uses frames1–30 loop. Only render scene parent scales ×100 to make tiny original legible; FBX retains supplied scale. Read docs/validation/sheep-corrected-rig.md:23 bones,4 unweighted vertices,583 incomplete effective weight sums, removed tail-bone groups, Hips scale~0.73. Parent reviewed two rendered frames: conspicuous elongated rear geometry. No weight repairs made, user must review before further correction. Original live Blender stays Edit Mode. Dice prototype complete local; inspection/door/farm runtime still not built. Final FBX roundtrip check must use latest31-frame export, not earlier30-frame attempt.

## Latest: leg repaired at user request
Canonical repaired asset now output/sheep-rig/repair/WoollyWanderer-leg-fixed.blend and .fbx. Four orphan-weight hindleg verts repaired from connected valid neighbors;583 weight sets normalized, four orphan groups removed. User's bone placements/action/scales unchanged.31-frame audit and FBX roundtrip pass zero unweighted vertices; tear edge stretch23.89x→1.38x. Root inspected render frames9/24: spike gone. Review walk-fixed.gif/mp4. Source/live Blender untouched, Unity still static imported prefab. See docs/validation/sheep-leg-weight-repair.md.

## Latest gait v3
User moved bones again; saved live snapshot bones-v3. Authored separate walk24fps/run36fps under output/sheep-rig/gait-v3 (blend+FBX), preserving latest bone placements and repaired weights. Final worker audit reports19 bones after missing terminal groups merged into matching lower segments. 31frames each, lower local flex locked; four-beat walk and distinct run phase/trajectory. Root rendered quarter+side and reviewed frames1/8/16/24; no prior spike. Watch walk-review.gif/run-review.gif. Not installed in Unity, no locomotion/ground contact guarantee. User also requested cursed eye texture; agent preparing output/sheep-eyes, integration pending.

## Eye texture delivered
output/sheep-eyes/cursed-eyes-pair-v1.png is transparent RGBA1774x887, visually reviewed by root, prompt and numeric alpha report alongside. Docs: docs/game-design/sheep-cursed-eyes.md. Separate eye atlas only, no mesh/UV/material integration. Faint alpha<16 specks need cutoff during material setup. Walk/run renders now complete quarter+side GIF/MP4. All agents done.


## Current milestone: generic inspection, conditional metal door, sheep v4
This section supersedes older pending import/eye/inspection statuses above. User now requests reusable inspectable physical items and a large metal mailbox door whose issue/receive permissions can be changed by external events. Farm refs are being chosen by user; do not invent or build final farm now.

Sheep v4: output/sheep-rig/gait-v4 contains walk/run BLEND+FBX, revised front-hoof counterrotation, actual run body lift, and repaired torso weights. Original live Blender file/user bone edits preserved. Root reviewed side frames and generated walk-review/run-review GIF+MP4. See docs/validation/sheep-gait-v4.md. Unity SheepAnimationLab is playable via Dark Fantasy > Sheep > Open Animation Lab; walk/run/pause/speed and normal/cursed-eye toggle verified by agent. See docs/validation/sheep-animation-lab.md.

Eyes are now actually applied and baked: output/sheep-eyes/placement-v1/cursed-body-baked.png. Root visually reviewed cursed-quarter.png; UV bake validated by art agent. Static atlas and Unity toggle do not implement gameplay reveal.

Inspection worker owns Assets/Game/Scripts/Inspection and QuestInspectionLab editor builder/tests. Actual HeldItem + InspectableItem; R opens visual-only rotating preview, right thoughts panel; E physical interactions. Door uses SetCanIssue/SetCanReceive and successful transfer UnityEvents. Physical sheet and seal demonstrate reuse, wrong item stays held. Worker reported live E/R/Esc smoke, external acceptance toggle and 3/3 EditMode tests. Independent read-only review confirmed fixes for preview root scale, rotated door issuance, runtime configuration and ragdoll R guard. Root inspected code and screenshot. Consult docs/validation/quest-inspection-lab.md for final checks/current controls; Final worker smoke complete: 3/3 tests passed; actual input rotation 52.5 degrees leaves held object unchanged; disabled collider preserved and dynamic Rigidbody restored after issuance. Editor restored DarkFantasy_Test clean, Play off, PC_RPAsset. No network personal copies, farm loop or final door art claimed.

Team: quest_door implementation and final testing complete; inspection independent code review complete; sheep_concept baked eye integration complete. Branch work uses Herdr; only owned additive files copied main, no commits or pushes. Huge unrelated dirty workspace must be preserved. Do not overwrite the user's current DarkFantasy_Test scene or Blender edits. Next: review final lab report, let user play and provide visual/interaction feedback; integrate multiplayer and farm only as separately scoped work.


## Latest: approved drawing style and item metadata
User approved naive childlike charcoal style of output/quest-paper/quest-parchment-v2.png, asked to remember it for future maps, and requires transparent PNG ink layers separate from paper so manual edits never damage paper. Canonical reusable prompt/rules: docs/game-design/quest-map-art-style.md (linked in README and decisions). New layout left/right/left/right/center: house by farm → pen → sheep → human eyes → sheep ritual. This is approved artwork; ritual gameplay still unspecified.

Output output/quest-paper/quest-drawing-v3.png is genuine RGBA1024×1536 with77.4% fully transparent pixels. Raw RGB looks dark in some viewers; compositing using alpha confirms clean strokes and no paper. Exact built-in image_gen prompt in prompt-v3.md. Agent applied in Unity: Assets/Game/Data/QuestInspectionLab/QuestInkV3.png and QuestParchmentBase.asset remain separate; derived QuestDrawingV3.asset is material texture. Legacy back material/texture unchanged; builder retains new art. Root inspected real Play screenshot output/quest-paper/quest-drawing-v3-unity-inspection.png.

User additionally requested types and names for all game items, presentation TBD. Added HeldItem displayName/category metadata, independent of inspectable capability; no new UI. ItemCategory covers material, light source, document, quest item, weapon, tool, container, miscellaneous. Inspectable title reads shared name. Existing IDs untouched. Metadata migration traversed31 HeldItem instances, filled26, repeat0 changes;3 tests passed. Independent concurrent TeethPickupLab introduced Meshy teeth names; agent completed exact-name fallback correction:14 tooth instances updated; final4/4 tests pass, migration repeat0 changes/0skips. See docs/validation/item-metadata.md. All three agents completed their assigned tasks. Consult current docs/validation report for final result. Never overwrite unrelated HeldItem physics changes. User said exited Play; agents preserve any later live changes. Last restored TeethPickupLab clean, Playoff, PC_RPAsset. No commits/pushes.

## Latest: QuestGuide test placement and walkaround scene
QuestGuide prefab now in DarkFantasy_Test on crate (2.59,.535,-6.10). Player has generic viewer/input/stats; root Play API smoke Open/Close verified movement+hands disable/restore. Existing patrol GlideBlackBox/memoryless errors remain unrelated. New SheepWalkaroundLab scene uses v4 walking sheep on circle, first-person WASD/mouse, P pause, H eyes. Agent verified movement1.326m in11.12s, animation, W/P/H, compile. Root reviewed code and screenshot. See docs/validation/sheep-walkaround-lab.md. Last observed user intervened: SheepWalkaroundLab open, PlayOFF, DIRTY; do not save/rebuild/close over user edits. Agents stopped Unity mutations. Farm/grip/light/check-reveal/audio/network/fullquest remain pending.

## Latest: 20 wandering sheep
SheepWalkaroundLab now saved with20 sheep. User original height-.055/scale1.54 preserved along with other scene edits. Independent4–10s walk/1.5–5s rests/directions, smooth turns, arena bounds and simple neighbor spacing. P pauses flock, H toggles all eyes. New SheepWanderAgent.cs, controls coordinator, builder AddTwenty. Live21.39s audit:20 moved, max2.723m,0outside, minspacing2.219m,19 distinct rounded directions;P/H verified. Root inspected code and screenshot flock20-player-view.png. Current clean scene, PlayOFF, PC_RPAsset restored. Rest freezes Walk pose (no idle clip yet). See docs/validation/sheep-walkaround-lab.md.

## Latest paper correction / NPC design pending
User rejected white technical paper. Recovered blank aged gold parchment from approved v2 via image_gen: output/quest-paper/quest-paper-base-v1.png, copied QuestGuide_Paper.png. Builder now composes separate actual Drawing/Paper into both QuestGuide_Albedo.png and lab QuestDrawingV3.asset; backs use blank paper, white material tint. Root inspected composite. Live revealed world fullscreen renderer corrupting preview; quest agent fixed QuestSheetViewer cameraType Preview plus disabled HDR/postprocess/volumes/shadows only there. Actual corrected screenshot questguide-aged-paper-isolated-preview.png; PC_RPAsset world unchanged, DarkFantasy_Test clean PlayOFF. Source style/prompts documented.
NPC user requested production brain weighted/ordered, idle/walking/eat_grass, idle variations and random bleats with mouth. Design pending user approval docs/game-design/npc-brain-sheep-proposal.md; read-only audits only. Rig19bones NO jaw/mouth morph, onlyWalkRun clips, no assigned bleat. Do not claim NPC implementation started.

## 2026-11-05 — Fire implemented and alternative B
AnimatedBillboard→Fire + LightSourceFuel implemented on Candle/RingLantern/Torch. Real player-copy pickup/walk2.25m/turn145deg/throw all3 validated; candle actual1.5m drop extinguishes, lantern/torch staylit, controlled torch burnout passes. Fog own distance1/5/9m verified. Independentreview clock/profile/shader/bounds/disable fixes and preview snapshot resourceownership completed. Current14/14tests include A/Btoggle and preview lifecycle. UI styling request still pending; NPC brain onlyproposal.
User requested alternative fire bypassASCII while KEEPING currentA. AfterAsciiBillboardFeature pass601 afterASCII600 usesworldcolor+depth; noextraCanvas, preservesfixed1080canvas. B detailed photographicflame, originalAdefault maintained. Rootreviewedfeaturecode and compare-B.png. Actual compare-AB.mp4 leftA/rightB, compare-A.mp4, compare-B.mp4; B occlusion and9mfog confirmed. Inspector Fire Override Rendering Mode→After Ascii, restore Ascii Integrated/overrideoff; sharedprofile option too. See docs/game-design/photographic-fire.md. User has NOT chosen defaultB yet. Agentfinishingearlyout/docs, preserveuserPlay and scenechanges.
