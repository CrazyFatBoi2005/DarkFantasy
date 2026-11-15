# Handoff: Necromancer raven A — collar and modeling views

## Session Metadata

Date: 14 November 2026. Project: separate Git worktree for DarkFantasy. Branch: codex/necromancer-hints-art, based on origin/procedural-locomotion at b22d20ab. Current request: prepare views of chosen raven A, with added character details, before any 3D model generation.

## Current State Summary

User explicitly requested Meshy generation after selecting A and collar/seal. One task SUCCEEDED, charged 15 credits, source GLB/FBX/albedo and pre-remesh downloaded. Actual 1013 triangles, one material/2K texture; structural checks and source renders complete. Main current result: output/necromancer-raven/meshy-v01/README.md. Raw model has open/nonmanifold edges and simplified feet; no rig or Unity verification. Credential issue resolved from the exact user-authored message, key only in memory.

## Important Context

Task card was read from main at 76fe9c48, including its appended full spec and the 11 November indoor-hatch clarification. Local main card only differed in todo becoming doing; main and procedural-locomotion remote hashes were verified on GitHub in this chat. User owns art: raven, font and magic effects. Misha owns events, routes, barriers, damage detection and camera integration. Do not take over those systems. Indoor raven pushes a black flap with its head, talks, then retreats. Keep beak, wings and feet usable.

## Immediate Next Steps

1. Review actual source renders and retained raw GLB, inspect wing/foot topology and collar/seal attachment.
2. Keep the raw source, perform local modeling as needed, agree hatch/world scale, then rig and verify deformation.
3. Import via native Unity with project material and inspect real 224-line/lantern views when editor access and LFS assets are available. No Unity check has run here.
4. No more paid job/retry is implicitly authorized. Existing task is complete; never call create again. Future character animation uses 8 fps poses, independent of game fps.

## Architecture Overview

Only design artifacts and continuity documentation changed. Canonical form is the three-view turnaround; standalone views are image_gen reframings and are not exact pixel crops. Extended-wing images are supplementary rig/anatomy references, not interchangeable poses for multi-image input. Collar and plaque should remain separate modeling elements.

## Critical Files

| File | Purpose |
| --- | --- |
| docs/game-design/necromancer-raven-art.md | Accepted direction, proposed details, limitations |
| design/concepts/necromancer-raven/a-collar-v1/README.md | Pack index |
| design/concepts/necromancer-raven/a-collar-v1/turnaround.png | Primary front/left/back form reference |
| design/concepts/necromancer-raven/a-collar-v1/wings-open.png | Wing reference |
| design/concepts/necromancer-raven/a-collar-v1/prompts.json | Exact prompts and input mapping |
| design/concepts/necromancer-raven/a-collar-v1/manifest.json | Copy hashes |
| design/concepts/necromancer-raven/raven-a-collar-modeling-pack.zip | Portable pack |

## Files Modified

Added the image pack and art document; appended a concise accepted-direction entry to docs/game-design/README.md, docs/game-design/GDD.md and docs/game-design/decisions.md. Added this handoff after running the project scaffold script. Assets, scenes, scripts, shaders and settings were not edited. No commits, push, merge or deployment.

## Decisions Made

User accepted: recognizable black corporeal raven, angular silhouette, restrained eeriness; A's stocky proportions and heavy beak; worn leather collar with a small bone seal. Rationale: add a readable sign of the messenger's owner without losing the raven identity. Current exact hexagonal plaque, incised mark, left-side buckle and flush attachment are art proposals shown by the new images, not yet approved as a final model master.

## Assumptions Made

Neutral folded-wing pose serves form reference; a separate spread-wing sheet supports later modeling. No real-world dimensions or final triangle/texture count chosen. The carved mark is a decorative graphic, with no new language, key item or magical behavior implied.

## Validation Performed

All generated deliverables were visually inspected inline for silhouette, whole body, accessory side and no rear plaque. All 11 copied PNG files were SHA-256 checked against their source files. Fine feather patterns vary across separately generated views; they are not precise engineering orthographic drawings. Package and handoff checks are run separately before the final reply. No Unity import, compilation, gameplay, collision, network, animation or performance checks performed.

## Potential Gotchas

Herdr not installed. App create_worktree failed on config/read timeout without creating a checkout. Git fallback created this branch and worktree; app attach rejected it as unmanaged. Continue using its absolute path explicitly; original app working directory may remain the older checkout.

Checkout used LFS-smudge disabled so it could be created offline without downloading all assets. Needed old LFS resources may still be pointer files: hydrate selectively before Unity work. The saved new pack contains real PNG files. Normal Git/LFS status needs elevated execution on this host; a sandbox attempt failed with a Git sh CreateFileMapping error. A subsequent normal elevated status was clean before adding this pack.

The source procedural-locomotion lacks Event Focus and Dialogue components located in main. Full necromancer spec and some linked docs are unpublished; the task card has the full spec. No raven lab or attachment contract from Misha was found. The first/third user images were inspiration, skeleton master was STYLE, saved gameplay was PROJECT; the second user image was entirely black and unused. The package preserves reference illustrations with their source markings and does not claim their rights.

## Environment State

Unity project version 6000.5.10f1. No Unity session was started or changed. Branch worktree lives at C:/Users/zakor/.codex/worktrees/necromancer-hints-art/Dark fantasy. Main and original working checkout had extensive pre-existing unrelated changes and were preserved. No CodeGraph index existed, none created. Task ongoing: do not archive this worktree while its images and future work are needed.


## Historical preparation — superseded by successful Meshy task below

User explicitly instructed launching Meshy following the modeling Markdown and later said the API key had already been sent. Prepared neutral open-wing references and a one-submission guarded runner in output/necromancer-raven/meshy-v01. Read its README, request.json and preflight.json before proceeding. All three PNG inputs are real 1672 by 941 images, hashed and below 20 MB. prepare succeeded. Settings: multi-image meshy-6-lite, explicit meshy-7 2K texture, no PBR/Ultra, triangle target 1000, save pre-remesh, GLB/FBX. Documented price is 15 credits. No task ID, submission or debit exists.

The known local configs and process environment contain no Meshy key; plugin search found none, and browser discovery was unavailable. Prior Frank chat was identified as “Изучить референсы Фрэнка”. Automatic review rejected extracting its stored Meshy credential and using it externally as credential probing from a source not specifically authorized. DO NOT bypass or retry via an indirect path. Required next step: get explicit user approval for reading the existing Meshy key from that identified chat and using it only at api.meshy.ai for balance and this single 15-credit generation, or use another credential source the user specifies. Key must stay in process memory, never project files/output.

After access is approved, run balance then a single create; never resubmit if submission-started.json exists, reconcile first. Follow through to completion/download and actual mesh inspection. New views are preflight inputs, not validated topology; side wing projection and toe anatomy need actual mesh checks. Character animations later follow 8 fps poses, separate from game frame rate; no animation request has been submitted. User authorization for this generation is already explicit; do not ask for the same generation permission again. Only the distinct credential-source access remains pending.


## Latest Update — Meshy completed and source inspected

Task 01a1daf7-7bcf-7696-b164-913bf491cc47 SUCCEEDED; actual cost 15 credits, balance 695 to 680. Source and report are in output/necromancer-raven/meshy-v01. Read its README.md, inspection.json, task.json, status.json and files.json. Downloaded GLB/FBX/albedo/pre-remesh source, unmodified. Final actual-front/left/back/threequarter PNGs render the real GLB, not concept art.

Access problem resolved: exact user-authored Frank message held the key across two lines. Broader matching was initially rejected; after proving the intended source, a narrower source-specific read was permitted. Rejoined user-supplied wrapped key authenticated correctly. No user needs to send or configure the key again for this existing task; do not print or persist it. No new permission question remains pending.

Actual 1013 triangles, 2467 UV-split vertices, one material, 2048x2048 embedded JPEG. Valid finite GLB arrays/indices, normal lengths approximately one, no degenerates at area threshold 1e-12. At six-decimal position welding, 46 boundary and 23 nonmanifold edges, one component. Feet simplified; collar/seal not separate objects. These are production cleanup/deformation concerns, not proof of a completed rig. Source renders inspected front, side, threequarter, preserved beak/wings/collar/chest seal. Unity import/gameplay/rig/hatch checks NOT performed.

Only own task tree changed; original live project and other chats preserved. No commit/push/merge. Future steps are local cleanup and native Unity validation, not another automatic paid generation.
