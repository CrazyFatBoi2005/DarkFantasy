# Session Handoff: Scene Studio level r3 — active production

## Current State Summary
User explicitly requested continuing until whole FranksConveyor level is visually improved and populated, asking substantive questions asynchronously rather than stopping after each asset. Work is ACTIVE, not complete or paused. Portal/forest/house local changes integrated with partial validation; cliff correction and lift tests pending. Unity exclusive lease belongs to /root/arrival_integrator, do not operate editor concurrently.

Continues from: 2026-11-08-182832-scene-studio-portal-r2.md.

## Important Context
Main checkout M=/Users/1nternetdirector/Unity/DarkFantasy; production W=/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout. No new branches, commits, push or merges. Other project chats last checked idle. Existing extensive changes preserved. Main owns packet docs/scene-studio/franks-portal-arrival; worktree owns actual scene/code.

User rejected r2: transparent/flat portal, unreadable flat sign wrong direction, dead path texture. Approved new stone portal concept M/design/concepts/portal-stone/approved-portal-r3.png. Clean master portal-r3-stone-only.png. One authorized Meshy job meshy-t2 smart-topology1000target, should_texture=false,5credits; job01a1bb6d-de14-71cc-bf93-dc24f49f6264 SUCCEEDED5 consumed. Raw FBX at M/design/concepts/portal-stone/meshy/portal-r3.fbx. No further paid jobs authorized. Actual raw998tri missing UV excessive depth. Integrator headless corrected depth/UV/closed thickness,2068tri final,9.6×6.257×1.8m. Initial solidify even-offset exploded bounds108m; fixed, clearance now passes. Do not regenerate model.

## Decisions Made
- C Ashen Night preserved, no global exposure/render tuning.
- Silent cart driver, covered cargo, creaking wheels accepted. Cart approach should convey unsettling everyday life, no captive noises or self-driving alternative.
- Two connecting portal-house paths accepted: wide winding cart road and shorter narrow forest path. Both join before house; no backyard bypass.
- House approach concept M/design/concepts/franks-house-approach/proposal-r1.png approved 'Да, переносим в сцену'. Existing door/steps/layout preserved.
- Freight room mechanism approved: closed doors, magical room transfers whole team below. User requested more stone, then magic more visible, then clarified magic FROM UNDER BLACK STONE FLOOR. Wall/door luminous bands rejected. Random polygon floor rejected. Symmetrical circular floor requested; first circular version felt crooked. Latest GPT Image exact flat circle proposal is pending approval via async question.
- Current level canon is W/docs/game-design/Конвеер Фрэнка/Конвеер Фрэнка.md, not old main20min farm. New one-day/hour hypothesis, underground sorting,2groups, new family canon documented. Do not inject old wife-escaped letter.

## Work Completed
- scene-studio r3 tracked,5credit budget spent/reserved0.
- root edits W MagicalSignBuilder.cs, LivingSign.shader, new MagicArrowVolume.shader: real elliptical3D shaft/head, blunt capped tail, subdued veils, reduced halo, labels separate carrier. Builder adds MagicalSignLabelFacing.
- /root/independent_judge authored PortalCurtainBuilder and new VFX shader: opaque cloudy depth/parallax then directional folds, no global settings. Also MagicalSignLabelFacing runtime per-camera carrier rotation, restored after render, arrow heading unchanged;7tests.
- /root/arrival_integrator owns PortalArrivalPass, model/art/scene, sole Unity. Route target(-4,0,-80), instance scale.8; local road broken wet ruts/shoulder embedded fragments, native model/curtain, local blue stone spill, fixed clearance. Native motion video captured.
- /root/art_audit authored ForestApproach source1.5, narrow west path~7m shorter in scoped segment; same main route; new grasses reuse FarmAmbientMotion no duplicate audio. Applied1.3 native before latest cliff changes.
- /root/art_audit authored HouseApproachDressing.cs; applied in Unity, safe root + local facade materials, porch fittings/crates/wood/axe/rake/damp patches. No collider/gameplay changes.
- /root/art_audit new ForestCliffReveal.cs source ready: old road was30m from cliff, camera alone cannot fix; now coastline cuts toCentre+6 nearbend, window[-67,-40], replacement top/collider/drop30m/rail; old plateau disabled preserved. Coupled ForestApproach1.5 clips same edge/foliage. Integrator has handoff, not yet verified.
- /root/independent_judge fixed RuneFreightLift passengers: floor-derived bounds exclude roof/include edge, loose Rigidbody cargo and sheep moved, carried child not double translated, enabled/kinematic/velocity restored;8cargo tests. Existing carried quest sheep was already parented to camera; do not claim it was proven broken. Native tests pending.

## Validation Performed
-18sign tests passed0failed, includes7camera-facing tests (native output/magical-sign-v2/tests.txt/XML). Root extended same runner filter to RuneFreightLiftCargoTests+FranksConveyorTests for next native run.
- Forest1.3 native1356floor samples0issues, not final1.5.
- R3 Play smoke19:16: spawn(0,.04,-94), apron170controller steps pass, main553 and shortcut553 deterministic CC steps pass, expected missing-sheep portal gate pass. Not keyboard run/time/wagon/full quest. Integrator improving start-103 to actually cross arch (previous-99 only apron).
- W/output/portal-arrival-r3/portal-sign-r3-motion.mp4 shown user:192native398×224 frames24fps8s, editor camera moving, shader time+particles, no audio/Play input. Surface shader not actual volume raymarch for sign.
- Root viewed latest r3-after + house-front224 + forest-cliff224. Remaining visual defects: stone too dark, terrain/path still too smooth/flat, cliff was obscured. Latest cliff source addresses latter, not yet reviewed. No final artistic acceptance.

## Critical Files and Evidence
- M/docs/scene-studio/franks-portal-arrival/{brief.md,packet.json,artifacts/level-audit-r3.md,artifacts/production-roadmap.md,artifacts/integration-r3.md}.
- W/output/portal-arrival/r3-after.png (overwritten latest), W/output/portal-arrival-r3/{house-front-224.png,forest-bend-224.png,forest-cliff-224.png,portal-sign-r3-motion.mp4,route-play-smoke.txt,play-smoke.txt,model-import.txt,shader-validation.txt}.
- M/design/concepts/freight-room/: proposal-r1 wood, r2-stone, r3-magic walls (rejected), r4-underfloor irregular (rejected), r5-circular (crooked), latest r6-flat-circular.png not yet copied as of handoff. Actual latest generated source /Users/1nternetdirector/.codex/generated_images/01a1ba81-0458-7332-8b46-4f4bb7e76b03/exec-2ac119ba-95e7-4226-933b-df24b183cb38.png. Copy it, don't regenerate unless user requests. Async question pending whether flat circle approved (also option neon critique).
- M/output/wagon-model-audit/oblique.png and geometry.json: reusable Prop_Wagon1672tri1.95wide4.02long,2wheels/shafts, empty cart, no cover/driver/horse. No wagon concept generated yet.
- Headless Blender /Users/1nternetdirector/Library/Application Support/Steam/steamapps/common/Blender/Blender.app/Contents/MacOS/Blender. /tmp/portal_r3_audit.py and /tmp/wagon_audit.py. Do not use live Blender concurrently.

## Immediate Next Steps
1. Continue active work, not final acknowledgement. Receive async floor choice, preserve latest correction. Don't resurrect rejected luminous wall bands.
2. Integrator apply ForestCliffReveal+ForestApproach1.5 per owner contract, validate visible cliff from main route and collision; run lift tests and extended actual-arch smoke. Keep editor single-owner.
3. Independent cross-review: art_audit can judge portal/sign/curtain (not own forest/house); independent_judge can judge forest/house (not own curtain/lift/sign-facing). Max2fix cycles per review then present issues honestly.
4. If floor concept approved, assign safe cabin dressing new helper to art_audit or root: geometry-centered circular black slabs, below-floor blue emission, stone vault/walls; everything moving under Cabin, same gates/interactions. No full scene rebuild.
5. Continue wagon concept+reuse existing base, other areas backlog. Driver/animal art unresolved; no paid generation budget. Finish surface then yard/lower farm/conveyor and continuous walkthrough. Don't claim entire level done from local reports.
6. Maintain packet reports/hashes/owners/leases; current task statuses not yet fully updated to all subwork. Handoff active snapshot, no release of live integrator lease yet.

## Pending Work
Final portal art acceptance, actual cliff correction, house fidelity/forecourt, wagon model+driver+motion/audio, freight visual approval/implementation, interior/yard/lower farm/conveyor dressing, full route day/night review. Many unique NPC/creature placeholders remain. No multiplayer certification, performance benchmark or full build yet.
