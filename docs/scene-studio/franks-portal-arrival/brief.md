# Franks portal arrival — brief r2

## Goal
Implement approved first location slice: public portal stop and first roughly 20m of forest/cart-road approach. Unsettling but functioning daily infrastructure; readable broad route, cliff height, layered forest, coherent material scale. User explicitly invoked scene-studio on 8 Nov 2026 after iterative concept work. No new concept generation required for accepted direction; implementation refinements stay within it.

## Accepted decisions and sources
Source: current conversation, summarized .agents/skills/scene-studio/references/franks-farm-session-context.md; supplemental latest VFX state in references/vfx-audio-context.md.
- Public portal network, private seals of admission, not a new gameplay access minigame.
- Darker muted blue portal/sign accent; retain C/Ashen Night grading and exposure.
- Fully magical living Frank's Farm sign, Gothic letters with two F-scythes; VFX v2 is candidate not approved final.
- Cart-capable road; later departing wagon encounter. Full 20–30 second route, wind, branching return path and repellent house are wider plan, not all delivered in this slice.
- Concept approval precedes expensive modeling. No paid generation authorized by this packet.

## Art target and rejected outcomes
Approved concept source: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout/design/concepts/portal-wayfinding/approved-concept.png.
Reject crude isolated portal on flat plane, stretched arch textures, uniform paving rectangles, random scattering, obvious cloned trees. VFX rejects paper plate, sine wires, generic type. Match composition/material relationships, not just asset names.

## Contract
Checkout: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout. Existing Herdr branch; no new branch/merge/push.
Scene Assets/Game/Scenes/FranksConveyor.unity. Coordinates metric +Y up +Z forward. Portal currently near (0,0,-101); clear width4.8m is implementation hypothesis. Preserve player's spawn and return interaction. Keep broad obstacle-free passage; no stairs across cart lane. Arrow points local +X; Wayfinding ownership stays with VFX author; instantiate only after version/status check. Mount is Portal arrival | art pass/VFX sign mount - reserved, world position currently (4.15,3.8,-100), not fixed canon.
No new gameplay event/state/network authority/audio trigger. Existing return seal remains. No new audio clips promised; sound and full route are next stages. Native script path acceptable if MCP unavailable. Do not overwrite user unsaved scene. Single Unity operator is arrival_integrator; root and auditor are read-only to editor. Agent owns PortalArrival pass/art and scene changes, not Wayfinding files.

## Deliverables / acceptance
- Coherent portal stop architecture/materials: inspect actual same-camera before/after, no stretched wedge UV or obvious new overlaps.
- First approach segment: clustered vegetation, believable terrain/road blending and clear route; preserve cart passage, visually communicate edge/cliff where possible.
- Function: collider clearance, preserved return interaction and spawn; state actual verification limits, don't call capsule test wagon simulation.
- Evidence: actual gameplay-height view through Readable renderer, plus overview comparison; label Edit/Play origin, no generated result disguised as Unity.
- No new C#/shader errors in owned files; retain C/exposure. Separate external VFX errors if observed.
- Independent judge examines artifacts, max two fix cycles. Anything unverified remains so; art approval belongs to user.

## Current ownership / dependencies
Root owns packet and orchestration; art_audit read-only assessment; arrival_integrator sole editor/operator and environment author. Judge assigned after evidence exists. Separate VFX chat owns sign source; v2 snapshot reports11 tests, captures and video but no art approval.

## Budget and open questions
No paid jobs. Forest/cart route timings and exact branch geometry need broader playtest. Full soundscape, wagon, house rebuild excluded from this slice. Actual target performance budget unspecified; do not claim benchmark success.

## Revision 2 — integration boundary correction
Integrator discovered newer existing ForestApproachPass, start z=-89.36 with route x=-4 at z=-80. Prior first20m assumption is stale. Preserve ForestApproach source/geometry and adapt only portal apron-to-existing-junction segment. No duplicate route, no re-authoring external forest. Existing forest may be evaluated as context, but not claimed as work produced in this packet. Anchor sign toward actual path. Check external editor activity before applying. Overall wider route goals unchanged.


## Revision 3 — user rejection and concept gate
User rejected r2 after delivery: portal must be denser and opaque; sign poorly readable, flat, and points away from road/wrong direction; road texture dead and boring. Prior scoped reviewer PASS does not establish user acceptance and is superseded for current art requirements. No further location section should hide these unresolved defects.

Accepted constraints: preserve C; whole sign is a volumetric magical arrow to Frank’s Farm with readable Gothic scythe-F lettering; portal conceals the background with dense magic. Stone portal needs an improved concept and explicit approval before Meshy API use. No Meshy API calls or spending made in r3.

Proposed corrections (art proposals, awaiting concept review): heavy deep stone jambs and arch with broad carved recesses, asymmetrical wear and visible side mass; dense layered blue magical depth; substantial arrow body with a stable readable text region and clear tip; cart wheel ruts, compressed middle, damp depressions and irregular vegetation boundaries. No global palette/exposure changes.

Direction acceptance: the actual visible arrow tip must align with a reachable forward waypoint along the farm road from arrival, including bends. Check local mesh axis, instance rotation, target position and parent transforms. A direct vector to the farm or an arbitrary seam coordinate alone does not prove correct wayfinding. Readability must hold while walking past, from both sides, at 224 lines. Portal and sign volume require moving-camera evidence.

Next paid action proposed, NOT authorized: one 2D stone-arch concept via Meshy text-to-image, explicit model gpt-image-2-5-flare, 9 credits according to currently exposed connector pricing. User approval required before call. No 3D/model/refine job included. Model stage follows separate image approval and scoped credit confirmation. Alternative built-in image generation remains possible if user prefers; do not silently substitute provider.


### User clarification — concept provider
User explicitly corrected the r3 provider proposal: generate the concept first with built-in GPT Image, show it for approval, then use the relevant object-generation skill for 3D. Meshy text-to-image proposal is superseded and not authorized. No Meshy call needed for this concept.


## Approved stone portal concept — 2026-11-08
User approved the GPT Image concept with “Да, прикольено”. Canonical image: design/concepts/portal-stone/approved-portal-r3.png. Accepted visual direction: substantial deep stone arch, broad worn masonry and buttress-like bases, dense opaque muted-blue magical veil, worn level cart passage. Approval is of this concept, not the prior Unity r2 implementation or a generated 3D model. Stone geometry and magical curtain must remain separate; prepare a clean empty-opening stone master before image-to-3D. Meshy generation and spending remain unauthorized. Sign readability/direction/volume and road refinements remain outstanding.


## Continued production authorization
User explicitly requests continued work toward completion and visual dressing of entire level, asking substantive questions while continuing independent work. Approved mesh-only Meshy job complete at5 credits, model at main design/concepts/portal-stone/meshy/portal-r3.fbx. Integrator owns import/arch/scene and waypoint correction; independent_judge now authors portal-curtain VFX only and cannot judge own VFX; art_audit inventories whole level. Existing C and gameplay preserved. No further paid jobs authorized. Wagon characterization and route branching questions pending. Other project threads checked idle before editor lease.


## 2026-11-08 — route and cart approval
User chose quiet unsettling everyday traffic: silent driver, covered cargo, creaking wheels. User approved two connecting paths between portal and house: wide winding cart road and shorter narrow forest path. Both join before house/near portal; no bypass to backyard. House-approach paintover design/concepts/franks-house-approach/proposal-r1.png is awaiting user response.


2026-11-08: User approved house approach concept design/concepts/franks-house-approach/proposal-r1.png with “Да, переносим в сцену”. Implement heavy dark porch, worn plaster/timber, ruts/puddles, purposeful facade props and left cliff glimpse, preserving house layout and interactions.


2026-11-08: User approved descent as a freight magical room: doors close and room transfers the team below. Preserve bidirectional team/sheep transport; do not substitute mechanical chain elevator. Visual concept and interaction/timing still require implementation and checks.


2026-11-08 freight revision: user accepted exact symmetrical circular floor geometry (r6) but rejected neon appearance. Black stone floor; magic must originate from underneath, not walls/door/lever. Root generated soft intermittent underfloor light r7; idle-vs-active intensity question pending. Do not use rejected wood-dominant room or luminous wall bands.


## 2026-11-08 21:05 — user requests reference reset before production
User rejects current location correspondence: insufficient island elevation, spatial boundaries, and world behind portal. Resend existing location references for user to identify scope BEFORE further scene implementation. Portal foundation to be regenerated via Meshy, target 2000 polygons, smart topology retained from prior direction; new budget 5 credits geometry +10 credits texturing (15 additional, separate from prior spent5). Master image MUST be reapproved before paid API. Actual provider price/options must fit this cap; no job submitted. Existing stone-only image is historical input for renewed review, not newly approved. Do not infer approval from prior portal concept. Proposed master corrections (pending): full-depth rear and sides, empty opening, no attached road slab to avoid prior ground overlaps. Current sign accepted; preserve palette C.


## 2026-11-08 — renewed location direction and master gate
User explicitly chooses reference1 portal-wayfinding/approved-concept.png as primary spatial architecture: spawn on road beside steep descent to river; route continues through dense dark low-light forest, used for escape from Frank. Reference2 approved portal shape remains; reference4 house approach strongly endorsed. User requests regenerate master3 and show before Meshy. New portal-master-r5.png generated via built-in GPT Image, pending approval; empty passage, no attached pavement, legible deep masonry. Prior budget5 geometry+10 texture remains gated on image approval.
User requests wind-driven bending trees and foliage; existing sea/wind sound praised and should be preserved. Water should use layered hand-drawn 2D cyclic waves optimized for pixelized screen. Occasional distant 2D ships are optional, not required scope. Geography specified river by spawn; exact river/sea connection unresolved, do not silently substitute ocean. Render seems to compress color too strongly: inspect matching captures with grading/pixel effects isolated before proposing changes; preserve palette C until concrete comparison approved. These are accepted directions, not implemented or verified behavior.

User approved portal-master-r5 and explicitly authorized Meshy2000 Smart Topology5+10 textures. Completed task01a1bbf6-7d82-70de-895a-3fe1e0d927b2 consumed15; actualGLB1757tri. FBX/GLB/basecolor saved in main design/concepts/portal-stone/meshy-r5. Integrator owns Unity, environment and wind agents own new source files; location first-reference production authorized. No additional paid call budget.


## Current user steering — scene postprocessing
User explicitly asks to implement/apply postprocessing to scene and explain useful adjustable effects. This supersedes preview-only gate for local postprocessing/strength adjustments; preserves approved C eightstops and separate ASCII/pipeline. New FranksConveyorLook controller/profile source by independent_judge, native integration by arrival_integrator. Initial C strength.70 vs.91, restrained bloom/vignette; exposure initially unchanged, neutral manualcontrast/saturation/temperature controls. Need matched actualplayer-camera capture and accessible Inspector root. No claim applied until native verification.


## 2026-11-08 22:31 user visual rejection / wind architecture discussion
User rejects portal side connections visible close-up: unnatural stepped join, deep groove showing blue effect. Prior1990tri manifold check does not establish visual acceptance; model requires local sidewall/coping reconstruction and UV continuity, not more blanket decimation. User reports no convincing strongwind/tree sway and asks tradeoff between reusable wind system vs one-off tilt+animation. Root inspected current source: GPUheight² bend, fixed direction(.91,.415), bendcap.85m andfluttercap.065m; materials_capturetime=-1. This is limited authoredGPUmotion, not complete configurableglobalwind. Proposed next architecture (NOT yet approved): shared direction/strength/gust controller + perassetGPUresponse, authoredbaselinewindlean, limitedtransformmotion for selectedprops and LOD; no universalphysics. Need nativeplayer-distance motionvalidation and timings, not countofconfiguredplants. No scene changes or paidcalls in this discussion.


## Current dispatch — portal side join and strong shared wind
User approved team implementation of preceding portalrepair/sharedwind proposal. art_audit owns versionedoffline sidewall/coping+UV repair (~2000tri, no paidcalls); independent_judge owns configurable commonwinddirection/strength/gusts with perassetGPUresponse and anchoredroots; arrival_integrator soleUnityoperator checksactualcurrentsettings and preservesuserLookadjustments. New suppliedgraygloom image is a FEASIBILITY discussion, notapproval to replacepalette/globalrender. Root suggests sameframehouse preview with softovercastlight/depthfog/mutedmaterials/warmwindow, preserving Cstops; forest typequestion pending. Do not infer baretree replacement from referencealone.

Newgrayreference clarification: user says «густые деревья, но более серые». Preserve denseforest, no replacement with deadbaretrees. Proposed matchedUnitygraypreview: mutedgrey-greenfoliage/coolgrey-browntrunks, softovercastlighting and depthfog, retainwarmlocalfire/window andbluemagic, unchangedCstops. Integrator may temporarilypreview and restoreuseractualcurrentsettings; permanentlookacceptance pending comparison.
