# Handoff: Readable renderer live comparison

## Current State Summary
Connected Unity, built prototype assets, integrated a separate test lab, captured matched paused Play Mode frames. User is now to review images; finished artistic YAPYAP look is not claimed.

## Important Context
Project /Users/1nternetdirector/Unity/DarkFantasy, branch procedural-locomotion. Extensively dirty shared checkout. No commit/push or branch creation. Continues from [prototype source](./2026-11-05-202624-readable-renderer-prototype.md). Original main renderer preserved; PC_RPAsset has one appended renderer. FullClassOutfits was initially dirty and finally reported clean after tests/play operations; do not claim unsaved status was preserved. Original external root active states restored (10 roots). No deliberate save of FullClassOutfits was issued.

## Work Completed
- HTTP Unity connection restored through temporary one-shot editor helper using existing Bridge.StartAsync API, then helper deleted via AssetDatabase. UI coordinate clicks failed although menu actions worked.
- Built Readable renderer/material assets and appended renderer index 1 to current pipeline.
- Created lab copy of DarkFantasy_Test with ceiling, disabled secondary cameras and copied fog route, enabled copied ASCII baseline, attached preview to Player camera.
- Captured matched 1920x1080 images in paused Play Mode.
- Added and passed meaningful GPU render regression for knowledge concealment and occlusion.

## Critical Files
- `Assets/Game/Scenes/Tests/ReadableRendererLab.unity`
- `Assets/Game/Rendering/Readable/Readable_Renderer.asset`
- `Assets/Game/Rendering/Readable/UnknownSurface.mat`
- `Assets/Game/Rendering/Readable/ReadableTone.mat`
- `Assets/Game/Editor/Tests/ReadableRendererTests.cs`
- `Assets/SourceFiles/Settings/PC_RPAsset.asset`
- `docs/game-design/render-rebuild-yapyap.md`
- `output/readable-renderer/legacy-play.png`
- `output/readable-renderer/readable-play.png`

## Decisions Made
Use a separate lab instead of changing original test scene. Keep authored dark lighting/fog; disable copied route for fixed conditions. ASCII baseline uses 240 columns and 1080 canvas, equal to capture target. Native new rendering is only a baseline, not a claim to reproduce YAPYAP shaders.

## Validation
Both shaders compiled. Test job d5c6a0652841464592aa0db611cae305 passed 1/1: known colour retained, unknown source colour concealed, actual pass contribution and wall occlusion. Earlier test request discovered zero tests before asset refresh and does NOT count. Fixed test namespace collision with project RenderPipeline by qualifying UnityEngine.Rendering.RenderPipeline. Runtime new/legacy switch confirmed controller enabled states true/false respectively. No rendering/C# errors at final scan, but two Unity audio-device/allocator errors were present. No video, multi-resolution or GPU timings.

## Immediate Next Steps
1. Review matched images with user before artistic tuning.
2. Open ReadableRendererLab alone; enter Play and toggle Readable on Player Camera preview component.
3. Improve lighting/material treatment; unknown questions are currently unlit. Test fog effects/fire/trajectory and inspection, then motion and resolution consistency.

## Pending Work
YAPYAP stylistic refinement, light response of question material, multi-camera isolation, performance and motion. Existing character lighting has harsh low-angle highlights.

## Environment State
Unity 6000.5.10f1 connected through lowercase unityMCP HTTP namespace. FullClassOutfits active, stopped Play Mode, new lab saved and closed. Temporary reconnect helper removed. No secrets stored.

## Related Resources
Canonical spec and current status: `docs/game-design/render-rebuild-yapyap.md`.

## Follow-on milestone: matte studies
The newest task delivered three selectable looks in Assets/Game/Scenes/Tests/ReadableMaterialLab.unity. Setup, controls and verification are in docs/game-design/render-rebuild-yapyap.md (Material studies). Source files: Assets/Game/Rendering/Readable/MatteStudy.shader and Assets/Game/Scripts/Rendering/ReadableMaterialStudy.cs. Matched gameplay renders and a short camera-motion comparison are in output/matte-studies/. The editor is stopped on the new study scene. Await selection before integrating a look into production. B is a lab default only. Original renderer lab is preserved. No performance claim or full-game lighting conversion.

## Follow-on milestone: selected B, temporal rendering
B is now selected. The player camera in ReadableMaterialLab has ReadablePsxMotion; the matte shader and its depth pass use ReadablePsx.hlsl and bounded affine surface mapping. Paired video output/psx-painted-tile/comparison.mp4 shows matching still and moving camera phases. The idle component is an artistic addition, independently disableable. See render-rebuild-yapyap.md for scope, default settings and verification. Next: user reviews motion strength before wider integration.

## Follow-on: hacktic reference and fixed world pixels

User suggested hacktic's Unity tutorial WKTZgf7ZDGs and explicitly requested delegation. See docs/game-design/psx-render-reference.md for sourced research, four reference frames and a controlled test; output/psx-reference/index.html presents the frames with commentary. The tutorial renders the entire world at 256×224, then point-scales the resulting image; this differs from snapping only projected vertices. The new experiment lives in Assets/Game/Scenes/Tests/ReadablePixelLab.unity and uses ReadablePixelCanvas on the player camera. Default widescreen comparison runs at 398×224 at 16:9; the 8:7 framing is separately selectable. Existing B scene and ASCII mode remain available. Treat this as an unapproved candidate. Next: review the matched walk/turn with the user; test a simpler painted stone texture separately if the ornate tile still breaks up.
Matched comparison: output/psx-pixel-lab/matched-frame.png and native-vs-224p.mp4 (4 seconds, paired native vs 224p). In Play Mode the agent verified the 8:7 variant, integer ×4 presentation, native-pixel overlay, disable/re-enable and external render target ownership. Unity stopped after capture. No performance measurement.

## November 6: stable seams, model style

The user likes 224 lines but rejects texture swimming, wavy courses and visible screen bands. ReadablePixelLab now disables ReadablePsxMotion, keeps the 224-line raster, adds a weak static brightness grain, and uses a pixel boundary coverage shader at fractional presentation scale. The masonry course offset no longer pollutes footprint derivatives. Verified both game shaders and presentation shader compiled, captured 49 camera angles around Pillar_05 in Play (output/psx-stable/pillar-orbit.mp4) and inspected native 2560×1440 Game View (output/psx-stable/game-view.png). No player acceptance yet for these fixes. Team model selection remains open.

Requested shared project skill: .agents/skills/darkfantasy-model-style/SKILL.md. Concept, character and accessory workflows point to it. Includes a reproducible master, scale/hinge/silhouette constraints, source-to-import comparisons, and in-game review. docs/game-design/psx-render-reference.md records developer sources and separates polygons in historical reports from actual imported triangles. No Meshy jobs were placed. Next: test the standard on the next chosen asset, compare to an accepted neighbour in the 224p lab, and keep deviations for review.

## Mike Klubnika reference board
User explicitly wants Mike Klubnika as a reference for discomfort, lighting and shadows. Local board: output/moodboards-approved-selection/mike-klubnika/index.html, linked from the existing moodboard and visual-direction.md. Covers all 24 titles/entries in the author's catalogue plus the anthology-exclusive Tartarus Engine. Images and source manifest are local. Outcast was captured from the WebGL game; captures from third-party gameplay are labelled. User has not approved individual new lighting settings. Next: stage the lit workplace / dark threshold comparison and profile the shadow pass on the same path before spending the GPU budget.

The user accepted the Klubnika level-staging principles; see docs/game-design/location-direction-proposals.md. Their separate art question targets shifting colour on surfaces, not spatial composition. docs/game-design/psx-render-reference.md records measured palette concentrations in three original Concrete Tremor PNGs and a proposed art test; no change to runtime grading is approved or made in this step.
