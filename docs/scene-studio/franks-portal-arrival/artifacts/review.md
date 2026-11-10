# Independent review — portal arrival, brief r2

Reviewer: `/root/independent_judge`, not implementation author. Files/images only; no Unity access. Reviewed final correction-cycle-1 evidence dated 2026-11-08 18:24 local. **Scoped still-image visual gate: PASS. Overall verification: PARTIAL, not full acceptance.** Artistic approval belongs to the user. One correction cycle used; no second visual correction requested.

Scope: portal apron to existing ForestApproach junction at z=-89.36. External forest is context, not production credited to this packet. Basis: brief r2, input art audit, approved concept, scene-studio and project palette/model-style criteria.

## Evidence

Paths relative to `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout`:

- `design/concepts/portal-wayfinding/approved-concept.png`.
- `output/portal-arrival/r2-before.png` and `r2-after.png`: same technical-camera overview. Earlier r2-before was invalid; final version is recaptured from original backup2, as reported by integrator. Final original baseline and final after independently viewed.
- `output/portal-arrival-r2/after-exit-224.png`, `after-arrival-sign-224.png`: final independently viewed native398×224 frames. Eye height1.65m through existing Readable renderer, **editor-rendered cameras, not Play Mode**. Earlier `after-bend-224.png` also reviewed; final reverse shot not needed to establish arrival-facing readability.
- Same r2 folder: `functional-validation.txt`, `shader-validation.txt`, `spawn-serialized-check.txt`, `boundary-restoration.txt` read. These are author-produced reports, not independently repeated runtime tests.

## Confirmed visual results

- Original radial masonry texture streaks are removed in the final overview. Arch reads as discrete structural blocks. No obvious new arch overlap at supplied resolution.
- Original uniform paving carpet now thins into earth, with an irregular transition and a broad visible approach lane. The main route is legible in the exit view.
- Sign moved from portal opening to roadside near exit. Frank's Farm is now readable at224 in both exit and approach views. Final overview shows filled Gothic lettering and distinctive curved F tops. It is recognizably magical, not a physical wooden/paper board.
- Presentation debug labels removed. Actor remains for scale. Integrator reports label state restored afterward.

## Correction cycle 1 resolved

Initial evidence lacked a visible arrival sign, contained debug labels, and used an invalid before image. Integrator corrected instance placement and capture setup and recaptured the original baseline. All three evidence issues are resolved for the limited still-image gate. Outer sign glow remains cut at the right edge in the exit frame; text and leftward tip remain visible. This is a composition limitation, not a demonstrated navigation failure.

## Fidelity mismatch / subjective proposal

The scene remains substantially more open, sparse and flat than the approved concept's enclosed forest, strong bend and cliff. Current portal/material work is a partial realization, not a finished recreation of the concept. Forest/cliff/wagon are outside r2, so this is a contextual fidelity mismatch, not a demand to overwrite external work.

The arrow tip reads softly within the flowing ribbons; a slightly stronger directional silhouette could improve instant recognition. This is a subjective refinement proposal for the sign owner, not a confirmed source defect or permission to rewrite VFX. The user must judge final concept fidelity, Gothic character and relative sign prominence.

## Reported functional checks

- Five capsule lanes clear;13 cart-envelope overlap samples clear for a hypothetical2.4m wide ×3.2m long ×2.2m tall box. Supports sampled geometric clearance only, not swept cart travel, steering or wheel behavior.
- Return seal retained at(-2.98,1.45,-100.15); serialized player transform matches original backup, position(0,.15,-94), unchanged rotation. This confirms retention in reported editor state, not successful spawn/return behavior.
- Report says destination(0,0,-89.36) matches the junction; forest outside-boundary state audit reports0 restorations needed.
- No messages on shaders used by portal pass renderers. This is narrower than a clean whole-project Console or successful build.
- Author reports palette, exposure, lighting and shader globals unchanged. Changed shadows from repaired asset scale are compatible with the new geometry; images alone do not verify settings.

## Unverified gates

The subsequent targeted Play Mode smoke below supersedes the initial lack of runtime evidence. Normal player-input locomotion, successful return teleport and actual cart travel remain **UNVERIFIED**. No in-scene motion recording was supplied for this revision: shimmer, particles, two-sided readability while moving, audio and target performance are unverified here. Separate historical sign preview/tests do not prove current scene behavior.

Full20–30s route, wind, cliff reveal and departing wagon are outside this slice. No new artistic proposal is accepted by this review. Present this as a reviewed portal/apron candidate with clear runtime limitations.

## Targeted runtime addendum — 18:27 local

Read actual `output/portal-arrival-r2/play-smoke.txt` and current integration report. The smoke log supersedes that report's earlier statements that Play Mode was not entered. This was reported evidence review, not an independent repeat in Unity; no second visual cycle used.

- **PASS, observed runtime spawn:** initial Player position(0,.04,-94), consistent with the retained serialized spawn after grounding.
- **PASS, limited collision traversal:** `CharacterController.Move` ran170 steps from(0,.15,-99) to(0,.09,-88.80), Y range approximately .04–.10. This supports collision continuity across the new apron and junction on that tested line. Mover was temporarily disabled to avoid competing input; this is not keyboard locomotion, steering, all route lanes, or a played walkthrough.
- **PASS, missing-object return gate:** existing `seal.Use()` without quest sheep left phase Arrival unchanged and returned the expected request to bring the sheep to the portal. The interaction was invoked directly, so input targeting/use detection is not covered. No quest completion was forced; successful return teleport remains untested.
- Cart evidence remains sampled hypothetical box clearance, not a vehicle simulation. Integrator separately reports Play stopped and Edit Mode/camera restored; the smoke file itself records intended restoration, not an independent confirmation.

Updated conclusion: **scoped visual gate PASS; targeted spawn/collision/denied-return smoke PASS within the stated conditions; overall verification PARTIAL.** No further visual correction requested. Retain the unverified successful-return, ordinary controls, cart, motion/audio and performance limitations when presenting results.
