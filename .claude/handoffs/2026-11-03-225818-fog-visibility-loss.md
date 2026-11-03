# Handoff: fog reduces outlines and detail

## Current State Summary
User rejected the previous haze because outlines became clearer. Corrected the rendering to attenuate distant contrast and soften post-ASCII detail. Validated63 renderer tests, controlled near/far character captures and standalone resolution/motion checks. Main integration follows this commit.

## Important Context
Herdr branch codex/fog-visibility-loss, checkout /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-fog-visibility-loss. Main /Users/1nternetdirector/Unity/DarkFantasy has unrelated local scene/item/package/design edits. Preserve them. Existing main commits may advance from other user work; merge main into Herdr branch before fast-forwarding. No new hand-authored object/lighting placement is changed by this task.

## Decisions Made
Fog2–14m,0.98 strength, colorRGB(0.28,0.31,0.38), softness8 fixed-canvas pixels. Sky and distant geometry now converge; excluding sky had emphasized silhouettes. Unknown bodies/marks also attenuate physically, but source identity stays concealed. Nearby face and native UI remain clear. ASCII B240/45% unchanged. Earlier bright/excluded-sky settings are superseded by user visibility feedback.

## Work Completed
Added ColdFogDiffusion fullscreen pass after ASCII, with depth-aware8-tap filtering and foreground rejection. Controller supplies per-camera globals, bypasses presentation camera and clears on disable. Added persistent material/renderer feature plus installer hook. Fixed extra .linear conversion on fog color upload, matching actual Color property behavior in this pipeline. Updated canonical table/prefab/legacy test settings. Editor capture explicitly supplies globals because legacy Camera.Render does not emit begin-camera callbacks; a red probe verified pass execution and diffusion-on/off frames verified real effect.

## Critical Files
- Assets/AsciiRenderer/Shaders/ColdFogDiffusion.shader
- Assets/AsciiRenderer/Materials/ColdFogDiffusion.mat
- Assets/AsciiRenderer/Runtime/AsciiRuntimeController.cs
- Assets/AsciiRenderer/Shaders/AsciiGlyph.shader
- Assets/Game/Editor/ColdFogDiffusionSetup.cs
- Assets/Game/Editor/ColdFogReview.cs
- Assets/Game/Editor/Tests/ColdFogDiffusionTests.cs
- Assets/SourceFiles/Settings/PC_Renderer.asset
- docs/game-design/fog-visibility-loss.md
- output/fog-visibility-loss/index.html

## Validation Performed
63/63 scoped renderer tests pass. Tests cover pass order/depth/color fetch, lifecycle uniform cleanup and direct fog color upload. ThrowRenderTests now sets fog strength0 to isolate its existing trajectory/ASCII/depth contract; fog attenuation is separately verified. EditMode lifecycle test invokes disable callback explicitly because non-ExecuteAlways components do not receive that engine callback there.

Controlled12m character test: same distance/camera/lighting, other renderers hidden temporarily and FOV narrowed to retain comparable screen size; no scene saved. Fixed-crop mean edge response33.505 without fog versus1.376 with fog (ratio0.041); near-face ratio0.994. Old/new game-scene shots inspected. No universal perceptual guarantee implied by these image-specific metrics.

Standalone macOS development app completed actual720p,1080p,1440p,4K and2560×1080 captures,60 camera-motion frames, native UI and disable/re-enable checks; no logged errors/exceptions. Video generated. Added pass has no hardware GPU-budget claim. Initial editor blur looked inactive because Camera.Render skipped callbacks; explicit capture globals corrected that before final validation.

## Immediate Next Steps
1. Integrate preserving unrelated main changes and copy output/fog-visibility-loss artifacts.
2. Show the controlled12m comparison directly to user, plus actual-scene gallery.
3. User assesses density/range; tune if requested without restoring silhouette-enhancing sky exclusion or unattenuated world hints.

## Blockers/Open Questions
No implementation blocker. Subjective density remains adjustable;14m is a tuning choice. Restart Play/reload scene to pick up new feature/parameters if the main editor was already running. No fresh main-editor live state is claimed by standalone/editor-batch validation.

## Final Integration Outcome

Main procedural-locomotion fast-forwarded to2d99356, retaining newer user clothing work already in the branch base. Every pre-existing tracked local edit hash-checked unchanged before routine design additions; manifest /tmp/fog-visibility-loss-preservation.json. Main README/GDD/decisions received the current visibility rule without committing existing user content. Review images, control comparison, validation JSON,63-test report and standalone motion/resolution artifacts copied to main output/fog-visibility-loss. No required integration work remains. Next action is user assessment, with Play restart/reload if necessary to load the new pass and parameters.
