# Handoff: shared modular zombie base and costume inventory

## Current State Summary

User explicitly wants ONE shared base model, then separately modeled hats, boots, belts and other class parts. Created four image_gen base reference views and a detailed per-class accessory list describing appearance and attachment. Images and zip saved; no runtime code, rig or game mesh changed.

## Handoff Chain

Continues class visual work from .claude/handoffs/2026-11-02-204952-class-master-references.md. Concurrent mesh integration/recovery/stone work in other chats is unrelated and must be preserved. Latest relevant user request takes priority over previous full-class generation workflow.

## Important Context

Shared zombie identity: very large smooth intact bald head, olive-yellow-green skin, asymmetric ivory eyes with tiny black pupils and dark socket rims, crooked teeth, thin limbs. Large eye is anatomical right (image-left when viewed from front), small eye anatomical left. Class bodies identical. Rogue's approved short silly bonnet ends above ears; do not return intersecting long hood side panels. Body perception and detached head mechanics are recorded in GDD, not implemented in this turn.

## Decisions Made

User chose shared base and separate class accessories. Working base reference assumption stated to user: simple common brown ragged tunic, no belt, both feet bare. Original plain brown shoe is a shared separate item for anatomical left foot; each class has one special boot for right foot. Bare feet in base do not mean final characters lose shoes. Separate head object/capped neck and split collar are proposed production requirements for Kostoprav, not guaranteed by images.

## Work Completed

Generated front master from smooth-head Strongman and actual textured original zombie. Then generated left/right/back from same canonical front. Side views correctly distinguish large versus small eye. Final images show full body, no accessories, no belt, two bare feet, plain light background. Full prompts saved. Prepared modular-character-assets.md with per-class tables and technical attachment rules; added latest decision notes to GDD, decisions and README.

## Critical Files

- [Asset inventory](../../docs/game-design/modular-character-assets.md)
- [Accepted design](../../docs/game-design/GDD.md)
- [Decisions](../../docs/game-design/decisions.md)
- [Reference README](../../output/base-zombie/master-v1/README.md)
- [Front](../../output/base-zombie/master-v1/front.png)
- [Left](../../output/base-zombie/master-v1/left.png)
- [Right](../../output/base-zombie/master-v1/right.png)
- [Back](../../output/base-zombie/master-v1/back.png)
- [Archive](../../output/base-zombie/master-v1/base-zombie-four-views.zip)
- [Prompts](../../output/base-zombie/master-v1/prompts.json)

## Architecture Overview

One skeleton, shared base/tunic, costume sets. Rigid headwear, books and short cuffs attach to appropriate bones; straps and shoulder capes need weights on shared skeleton. Shoes require foot-region hiding without scaling leg bones. Kostoprav upper collar follows head, lower collar stays with body. Existing HeadSelfHide must later handle head accessories for owner only. These are implementation proposals, not code written here.

## Validation Performed

Visually inspected all four generated views for original eye asymmetry, smooth bald scalp, complete framing, same intended identity/tunic, no belts/accessories and bare feet. Archive contains only front/left/right/back PNGs. Generated views can differ in minor silhouette/hem details and are concept references, not exact rendered rotations of an existing new mesh. No Unity tests, Meshy/Tripo generation, model fitting or animation validation performed.

## Immediate Next Steps

1. Present four view links/archive and summarize per-class inventory and attachment rules.
2. Generate ONE base model using the frontal reference plus additional views if supported; do not generate a separate body from each image.
3. Inspect actual mesh, rig and neck boundary, then model/fix accessories against that exact base.
4. Keep ability implementation and class assignment within their separately approved scope.

## Blockers and Open Questions

No blocker to reference delivery. Bare-foot/no-belt base is a stated production assumption. Exact geometry, mesh segmentation, fitting and cross-view consistency must be resolved on the 3D asset. No new design approval for selection rules inferred.

## Workspace Differences

Primary checkout procedural-locomotion already has scene, package/settings, design, .codex/output and other chat changes, including Assets/ai.meshy. Preserve all. This turn only adds output/base-zombie/master-v1, modular asset inventory, bounded design appendices/index entry and this handoff. No new branches or commits. Herdr remains mandatory for future branch work.

## Latest User Correction — Compact PSX, No Visible Dental Slots

Supersedes the earlier image delivery above. User rejected detailed gum holes/visible socket drawings and the sharp anatomical nose; supplied coarse PSX skeleton/knight art and a small low-stature zombie skeleton. Preserve zombie skin/tunic/identity, but use compact small proportions, coarse polygons, low-resolution pixel-painted textures. Nose is a small soft centered mark. Mouth is plain dark and toothless, with no visible slots/interior detail. Actual future tooth sockets are invisible authoring points. Eight slots never approved; same ordinary shared teeth randomly occupy free slots, no invented stats/currency rules.

Current references: output/base-zombie/master-v3-psx/ (front.png, left.png, right.png, back.png), prompts.json, README and archived user references. Latest GDD/decisions/teeth-and-mouth/modular-character-assets appendices preserve these instructions. Previous detailed-mouth front is rejected.

User says Meshy MCP enabled and wants generation on their commands ONLY, cheapest suitable model and 3000 polygon target for base models. Do not generate 3D on image-preparation turns. A 1500–2500 final triangle budget was suggested as an optimization trial, not a silent override. Read-only UnityMCP generate_model list_providers failed because no editor instances were connected; no paid Meshy task submitted and cheapest model not verified. Tool connection should be checked again when a generation is actually requested.

## November 3 — Meshy MCP verified and PSX views completed

Direct meshy_mcp_server is now callable; read-only balance check succeeded. Official API pricing and image-to-3D reference checked: T2/T2.5 Smart Topology single-image both 5 credits mesh-only or 15 with ordinary textures, independent of target triangle count. Default proposal T2 + Smart Topology + triangle + target 3000; no paid task launched. User's lower-count question answered as a later 1500–2000 triangle trial, not overriding 3000 standing instruction. Full notes in docs/game-design/mesh-generation-defaults.md.

Reused existing compact master-v3-psx/front.png rather than regenerating the front. Finished missing left/right/back views from it. Teeth sockets are invisible production points; no anatomical nose or mouth details in these references. Preserve other chats' game/rig integration work.

## November 3 — final archive and tooth rendering discussion

Resumed interrupted work and copied generated side/back PNGs from the built-in image output into master-v3-psx. Archive base-zombie-psx-four-views.zip now actually exists and contains all four PNGs. User asks whether teeth should be mesh or texture. Recommend simple shared low-poly 3D tooth over painted dark mouth; no visible sockets, detailed gums, physics or per-tooth materials. Texture masks are an alternative with poorer profile silhouette. Recorded as recommendation, not accepted decision, in teeth-and-mouth.md. No paid generation or runtime implementation performed.

## November 3 — right mouth silhouette fix

User rejected right profile's mouth as sealed/taped. Built-in image_gen corrected only the mouth: clearly open low-poly notch between upper lip and chin, dark recessed interior, no teeth/gums/slots. Visually inspected result. Saved to master-v3-psx/right.png, old image kept as right-before-mouth-fix.png, rebuilt base-zombie-psx-four-views.zip. Other three views unchanged. Modeling rule clarified in teeth-and-mouth.md: painted darkness must not replace an open mouth silhouette in profile. No 3D generation or runtime changes.

## November 3 — matching fingers, target reduced to 1000

User explicitly requests fingers on both hands after generation reproduced one claw and one fingered hand, and selects 1000 polygons. This supersedes older 3000 instructions in historical paragraphs. Updated defaults in mesh-generation-defaults.md and appended GDD/decision/asset-inventory notes. First generated a locally corrected v4 front with five simple separate fingers on both hands, visually checked. Updated left/right/back reference series uses that front as canonical hand anatomy while preserving existing view and corrected right mouth. Final directory output/base-zombie/master-v4-fingers-1000. Exact prompts alongside images; no Meshy generation or runtime changes in this image task. Image references do not establish actual triangle counts or guarantee generated hand topology.

V4 final delivery complete: four matching-finger reference PNGs saved, visually inspected, zip base-zombie-fingers-four-views.zip built with only those four files. Right profile preserves open mouth notch; back and front show separate digits on both hands. No mesh count or 3D geometry validation claimed.
