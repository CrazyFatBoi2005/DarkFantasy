# Portal arrival integration — completed scoped candidate

Owner: `/root/arrival_integrator`, sole Unity editor operator. Checkout: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout`.

Unity observed in FranksConveyor, Edit Mode, clean at initial inspection. No Play Mode interruption. Source Wayfinding files untouched; prefab instantiated only.

Scope correction: existing `Assets/Game/Editor/FranksConveyor/ForestApproachPass.cs` (mtime 2026-11-08 17:42:08) already supplies terrain/road from z=-89.36 toward x=-4 at z=-80. New portal ground therefore stops at this real boundary. No ForestApproach source or root modifications intended. Original portal handoff predated that work.

Implemented candidate: separate structural stone texture/material and planar UV; irregular paved landing thinning into continuous earth; normalized reused foliage and rocks, grouped outside carriage lane; v2 sign prefab targeted toward actual forest road. Capture and clearance checks are running. Do not treat early captures as final.

Known scope remaining: full cliff opening, departing cart encounter, wind motion/audio and full 20–30s route are outside this portal slice. No sign source fixes or visual approval claimed.

Boundary audit compared original pine/trail active states outside z=-89.36 with the untouched first backup: 0 differences, no restore was needed. Portal capsules and 2.4m cart envelope pass after narrowing to actual junction. Shader audit is added. Baseline re-capture is in progress because an early bridge request ran before recompilation and overwrote its nominal before file with an intermediate state; only forthcoming verified baseline should be used.

Verified baseline recovered by opening untouched pre-change backup `Assets/Game/Scenes/Backups/FranksConveyor_before_portal 2.unity` additively, temporarily disabling current roots, rendering same camera and closing backup. Current state restored afterward. Final pair paths are `output/portal-arrival/r2-before.png` and `r2-after.png`. Shader report has no messages on materials used by the pass. Non-sign TMP world labels are suppressed only during captures, then restored; player actor remains visible, so these are explicitly editor-rendered gameplay-height views, not live player-view screenshots.

## Final candidate — brief r2, correction cycle 1

Saved in Unity at 18:24 local. Final sign mount: (3.4, 2.45, -91.7), world destination (0, 0, -89.36). Existing v2 prefab source untouched. Sign is readable at 398×224 in `after-arrival-sign-224.png`; the outer glow reaches the right edge in `after-exit-224.png`. Arrow silhouette remains soft as in source VFX. No user art approval is implied.

Files authored: `Assets/Game/Editor/FranksConveyor/PortalArrivalPass.cs`; generated `Assets/Game/Art/PortalArrival/R2_*.asset`, `StructuralStone.mat`, `StructuralStone.png` (+ Unity metadata); `Assets/Game/Scenes/FranksConveyor.unity`. Backups are in `Assets/Game/Scenes/Backups/`. Stable R2 mesh paths update existing assets on subsequent runs instead of generating new meshes. Pre-existing portal/source files and scene were already untracked; no commit, push or branch creation performed.

Evidence root (absolute): `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout/`

- `output/portal-arrival/r2-before.png`, `r2-after.png`: identical 1280×800 technical camera, position (11,3.1,-88), target (0,2.6,-101), FOV58; baseline recovered from untouched initial backup. Existing scene lights/renderer unchanged.
- `output/portal-arrival-r2/after-exit-224.png`, `after-arrival-sign-224.png`, `after-bend-224.png`: native 398×224 through existing Readable renderer, eye height1.65m, FOV65. Labels temporarily suppressed for clean presentation only. Not live gameplay footage.
- `functional-validation.txt`: five capsule lanes clear; thirteen cart envelope overlap positions clear (2.4m width,3.2m length,2.2m height; hypothesis, no cart vehicle test); original return seal retained at (-2.98,1.45,-100.15).
- `spawn-serialized-check.txt`: Player prefab transform overrides match original backup (0,.15,-94), identity rotation. Runtime spawning/return interaction not exercised.
- `shader-validation.txt`: no shader messages on pass materials. Native editor recompilation completed and pass executed. No full test suite run.
- `boundary-restoration.txt`: zero original active-state differences outside scoped boundary.

Unity left in Edit Mode with FranksConveyor saved. Console status showed a harmless pre-existing-style generated ProBuilder mesh-name/filename mismatch warning; no shader or C# errors observed on this pass. No runtime interaction or new video verified. No changes to C stops, exposure, lighting settings, Readable global defaults, ASCII renderer, ForestApproach source, or Wayfinding source. Full scene still has an unfinished flat horizon, no newly authored cliff vista, no departing wagon encounter, no new wind audiovisual system. This is a reviewable portal-stop improvement, not completion of the whole approved location concept.

## Targeted Play smoke — completed after still review

`output/portal-arrival-r2/play-smoke.txt` supersedes the earlier statement that Play was not entered. Native Play Mode observed Player spawn at (0,.04,-94). Test temporarily disabled only PlayerZombieMover in runtime (avoids competing input), relocated controller to (0,.15,-99), and performed170 real CharacterController.Move steps (0,-.05,.06). End (0,.09,-88.8), Y min/max .04/.10, crossed the apron→ForestApproach seam without a catch or fall: PASS. This tests actual controller collision movement, not keyboard locomotion or driving a wagon.

Existing `ConveyorInteraction.Use()` on the return seal was invoked with normal Arrival prerequisites (no sheep). Phase remained Arrival and the existing expected message was returned: «Заказ: живая овца с человеческими глазами. Вернитесь с ней к этому порталу.» Gate PASS. No quest flags or gameplay rules changed, no completion forced. Successful return teleport remains outside this smoke.

Play was stopped automatically; subsequent CUA screenshot confirms Edit Mode, original scene camera and clean scene title. Runtime state discarded by Unity. No new art captures were necessary after this test because no editor art state changed. `PortalArrivalPass` contains the explicit request-triggered smoke helper for repeatability; it never runs automatically without `output/portal-arrival/play-smoke.request`.
