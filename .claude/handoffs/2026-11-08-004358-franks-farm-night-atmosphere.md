# Handoff: FranksFarm revision 4 — night, mist and sleeping house

## Session Metadata

2026-11-08, Asia/Almaty. Branch codex/franks-farm-blockout, checkout /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout. No commit, merge or push.

## Handoff Chain

Continues from 2026-11-08-001553-franks-farm-gameplay-integration.md. This revision supersedes bright lighting and empty sky, not prior gameplay integration.

## Current State Summary

User still disliked exterior: empty house, no visible fog/mystery, too much interior light while Frank sleeps, absent sky. Added real moonlit HDR panorama, reduced ambient/moon/exterior lights, disabled all interior lamps except weak embers, filled selected blank spaces and authored scene-specific depth mist compatible with 224-line renderer.

## Important Context

Only edit the Herdr task checkout, never the main editor/project. Main has unrelated work. Existing task editor PID 96112 should be checked before use. Native C# editor methods handle scene/prefab/material saves. Unity MCP unavailable; explicit request-file polling is working. Requests must be sequential after compilation finishes. Old v2 Build regenerates the previous draft; to regenerate current scene apply v3 then v4, preserving manual edits first.

## Architecture Overview

FranksFarmAtmosphere.cs is a partial FranksFarmArchitecture editor implementation. ApplySleepingFarm preserves a native backup and updates lights/sky; dedicated dressing roots make repeated application safe. FogController drives FarmMist shader in a cloned Readable renderer; camera-specific index selects it. PC_RPAsset has exactly one appended renderer, existing defaults unchanged. FarmMist leaves interior surfaces unlit and lets the upper sky/moon remain visible.

## Critical Files

- Assets/Game/Editor/FranksFarm/FranksFarmAtmosphere.cs — atmosphere setup.
- Assets/Game/Rendering/FranksFarm/FarmMist.shader — depth/height-aware exterior fog.
- Assets/Game/Art/FranksFarmAtmosphere/ — HDR panorama, sky material, dedicated renderer, source/license record.
- Assets/Game/Editor/Tests/FranksFarmIntegrationTests.cs — new sleeping-light/sky/fog assertions plus previous farm tests.
- Assets/Game/Editor/FranksFarm/FranksFarmPlayReview.cs — output moved to v4, game-view capture with slight upward facade gaze and forest view.
- docs/levels/franks-farm-blockout.md — canonical current pass description.

## Work Completed

Downloaded genuine Poly Haven HDR including moon/clouds/stars (CC0), verified MD5, preserved original image. Skybox camera now active. Dark interior with ember only, existing player torch preserved. Lower moon/ambient and exterior light. Dedicated mist because ordinary built-in fog was too weak visually; original Readable renderer untouched. Added facade vines, service awning, repair lumber; cabinet/books/chest/bags/unlit chandeliers indoors.

## Files Modified

New scene-specific shader/assets/editor tools and untracked scene edits. PC_RPAsset renderer array appended natively. Prior SheepWanderAgent diff belongs to v3. ProjectSettings symbol reordering is automatic and should be restored if it appears. No source test scenes, existing art, shared renderer shaders or tone material edited.

## Decisions Made

Keep dark rooms dark instead of tinting all pixels with constant fog. Preserve upper sky and haze photographed terrain at horizon. Use reusable existing art to fill selected spaces without blocking route. Exposure and fog density are visual tuning candidates, not accepted final art direction. User requested a sleeping household, so all installed interior wall/candle lights are off.

## Validation

Targeted EditMode tests: 3/3 passed. Native player-sized traversal front steps -> key -> courtyard passed after dressing. Use output/franks-farm-v4/play-report.txt and tests-report.txt for latest results. Actual screenshots are from gameplay camera with pixel renderer, not a concept image. Final Play Mode review passed: 30/30 sheep moved, readable renderer active at 398x224, zero runtime errors. Final facade/forest/kitchen screenshots visually inspected. Test harness initially entered the empty scene left by TestRunner; fixed by explicitly opening FranksFarm before Play. This was a review-tool issue, not a scene runtime failure. Existing v3 unknown-surface render test failure (RGB5 vs3 even in empty scene) was not fixed here; current targeted tests cover farm integration and new atmosphere.

## Immediate Next Steps

1. Confirm final v4 native validation, test report and game-view screenshots before final claims.
2. Review atmosphere with user; continue from their visual feedback.
3. Keep Frank reveal/noise/chase separate until their integration task.

## Assumptions Made

Rogland Moonlit Night is suitable as a real source panorama with scene tint/exposure. Current source includes moon, no separate NASA lunar texture used. Ambient darkness must still permit exploration using existing player's torch.

## Potential Gotchas

Do not restore PC_RPAsset append as an unrelated edit; it is needed for the farm renderer. Shader uses scene bounds to suppress indoor haze and assumes current house footprint. RenderSettings.fog is intentionally false in final pass; actual fog is the dedicated renderer feature. Game world renders at 398x224 for current Game view aspect. Sky is Skybox/Panoramic; no UI backdrop image.

## Environment State

Unity task editor stays on FranksFarm. File requests output/franks-farm-v4/atmosphere.request, tests.request, play.request; play review exits automatically. Native log retains historical name franks-v2-review.log. No new credentials required.

## Related Resources

Sky: https://polyhaven.com/a/rogland_moonlit_night ; license https://polyhaven.com/license . Source checksum record in asset folder. Handoff predecessor contains sheep/player details.

## Palette verification follow-up — 8 November

User asked to verify approved C / Ashen Night and show exterior/interior. Found worktree's ReadableTone still used old ramp. Main checkout canonical docs/game-design/color-palette.md and ReadableTone.shader verified; copied only exact canonical shader file (eight stops plus nonzero ramp origin) and palette documentation/references to this worktree. Lighting/fog/exposure/materials unchanged. Native FranksFarmPaletteAudit confirms saved camera strength .91, grain .85, 224 lines and active farm renderer -> canonical tone material/shader; ShaderHasError=false. Fresh capture output is output/franks-farm-palette-c; PlayReview now uses that directory. Main renderer regression has since been fixed in main checkout per canonical palette docs; do not describe it as unresolved globally (this old worktree still has the old test). No merging or committing performed.

## Window moonlight follow-up — 8 November

User accepted C / Ashen Night and requested slightly more readable sleeping interiors. Added native editor pass `Assets/Game/Editor/FranksFarm/FranksFarmWindowMoonlight.cs`: seven cool window spots with soft aperture/mullion cookie and five short-range bounce lights under `Lighting | Sleeping house window moonlight`. Final spot intensities 4.2–6.3, bounce .48/range 5; bounce lights have no shadows to avoid point-light shadow-map cost. Ambient, exposure, palette and practical lamps are unchanged. Existing player torch remains active. Native scene saved with unique pre-pass backups.

Final actual Play Mode screenshots: `output/franks-farm-moonlight/play-kitchen.png` and `play-nursery.png`; visually checked after tuning. Report PASS: active readable renderer at 398x224, 30/30 sheep moved, zero runtime errors. Palette audit PASS, strength .91 / grain .85 / 224 lines, no shader error. Targeted approved-palette review found no additional defect: exact canonical eight-stop ramp, correct active material/camera chain, no added per-frame palette logic. No full test-suite or performance-budget claim.

Current PlayReview request/output directory is `output/franks-farm-moonlight`. Apply request `apply.request` runs the idempotent window pass; `play.request` captures and exits Play. If regenerating atmosphere, run this window pass afterwards because the older atmosphere pass retunes scene lights. Next step: user visual feedback; keep existing sleeping-house state and accepted palette.

## Furniture pass started — application pending

User authorized starting furniture detail, current lighting sufficient. Prepared `FranksFarmFurniture.cs` with table joinery/straps/repair, chest and cabinet fittings, doll limbs/collars; native pass not yet applied. `output/franks-farm-furniture/apply.request` remains queued. Current task editor PID 96112 is running Play (ongoing GlideBlackBox runtime logs); PlayModeReloadLock delays new scripts. Unity MCP reports no instances; CUA resolves unrelated main ReadablePixelLab editor, which must not be modified. User was asked asynchronously to stop Play in codex-franks-farm-blockout. Do not claim scene details saved before complete.txt and native validation exist.

Next: after user exits Play, check compile/failure/complete output, then run targeted tests.request and play.request sequentially in output/franks-farm-furniture, inspect actual kitchen/nursery images and correct placement. `FranksFarmPlayReview` now targets furniture output. Prepared sample card `docs/levels/franks-farm-furniture-pass.md` explicitly marks pending validation. All code/docs only in task worktree; main unchanged.

## Furniture and moon alignment completed — 8 November

Furniture pass applied after user stopped Play. Three tables, one chest, cabinet fittings and three dolls detailed; 80 decorative meshes, existing colliders preserved. Native route validation passed, targeted farm tests 3/3 passed; kitchen/nursery screenshots visually inspected. See docs/levels/franks-farm-furniture-pass.md.

User then reported shadows inconsistent with visible moon and requested keeping moon position. `FranksFarmMoonAlignment.cs` measures the actual rendered sky in five directions and refines the brightest moon pixel, then aligns Moonlight's forward to the incoming ray. Panorama material/rotation 110 unchanged; light changed from Euler (43,332,0) to (30.14,196.16,0), direction to moon (0.24070,0.50211,0.83063), dot alignment 1.000000. Native scene saved with backup; temporary probe destroyed. Existing local window fill is unchanged. Report output/franks-farm-moon-alignment/complete.txt.

Final Play Mode after alignment: zero runtime errors, 30/30 sheep moved, readable renderer active at 398x224. Facade and yard visually checked; output/franks-farm-furniture/play-facade.png and play-yard.png (replaces old forest capture). No full suite or hardware performance claim. Native editor restarted to load queued script changes; task PID now 9485, log franks-furniture-review.log. Main editor untouched. Prior pending-application note superseded: requests completed, no user action outstanding. Current next step is visual feedback and further furniture/art passes as requested.
