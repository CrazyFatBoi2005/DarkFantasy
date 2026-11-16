# Handoff: Three-eyed raven V19 publication

## Session Metadata

16 November 2026, Asia/Qyzylorda. Publication checkout C:/Users/zakor/.codex/worktrees/raven-three-eye-publish/Dark fantasy, branch codex/raven-three-eye-v19, based on origin/main 4505e0ed. User explicitly requested publishing the current raven in a PR. Prior PR 13 was merged on 15 November; this is a separate static asset update.

## Current State Summary

Prepared only the current three-eyed raven V19 and its exact master views, provider sources, budget copy, editable Blender file, actual mesh previews, scripts and verification reports. Unpublished prior concepts, rejected local rig/flight lab and unrelated edits remain in the original necromancer-hints-art checkout. No merge is authorized.

## Important Context

Accepted direction: slick rounded black raven, lean trickster, three natural dark corvid eyes and broken iron shackle on one leg. No tattoos, glasses, neck collar or eye emission. Views approved for generation; actual generated mesh appearance is not yet artistically accepted. Future displayed poses must hold at 8 fps, independently of route/camera/render rates. Palette C and game integration unchanged.

## Architecture Overview

Static source asset outside Assets. One real Meshy multi-image task 01a1e581-b68e-75ae-b411-64b54966a614 succeeded for 15 credits; provider GLB has 1048 triangles. Free local copy has 998 with original texture preserved. No new rig, Unity prefab, scene changes or replacement of the existing gameplay raven. Cuff and chain remain part of the common mesh, with 2 boundary and 7 nonmanifold edges retained from the source.

## Critical Files

- `output/necromancer-raven/meshy-three-eye-v19/README.md` — delivery, model links and limitations.
- `output/necromancer-raven/meshy-three-eye-v19/provider/model.glb` — untouched Meshy source.
- `output/necromancer-raven/meshy-three-eye-v19/budget-1000/Raven_ThreeEye_PSX_1000.glb` — 998-triangle delivery.
- `output/necromancer-raven/meshy-three-eye-v19/budget-1000/fbx-check.json` — actual prior Blender FBX reimport.
- `design/concepts/necromancer-raven/master-v19/README.md` — three exact generation inputs.
- `docs/game-design/necromancer-raven-trickster-proposal.md` — current direction and outstanding production work.

## Work Completed

Copied the selected current assets into a separate publication checkout and verified every copied file hash. Rechecked all provider, delivery, input and master hash manifests, independently counted GLB triangles (1048/998), confirmed UVs and identical embedded PNG textures, no skins/animations. Scanned selected textual files for credential/signature patterns. Prior FBX round-trip report passed 998 triangles, UVs and packed 2048-square texture. Protected-region drift was 0.0; frontal silhouette IoU 0.999346. These are technical asset checks, not native Unity or artistic acceptance.

## Files Modified

Added master V19, supporting V18 identity image/prompts, Meshy V19 output folder excluding private account balances/cache/logs, current art direction document and this handoff. Updated only current raven entries in GDD, decisions and design index based on fresh main; did not copy historical dirty document edits wholesale.

## Decisions Made

Created separate PR scope because the old flight PR is already merged and this model supersedes its visual direction. Kept source and reduced copy separate to preserve Meshy provenance. Publishing assets does not assign a new third-eye ability, physical scale or chain physics. No Unity tests were rerun because this publication changes no Unity code/assets/settings; native verification of the new mesh remains pending.

## Immediate Next Steps

Publication completed: draft PR https://github.com/CrazyFatBoi2005/DarkFantasy/pull/64 targets main from codex/raven-three-eye-v19. Asset commit 029539275db91d0e2082389ad59d0d48dc1faad6 is pushed and confirmed by the GitHub branch/PR API; LFS upload completed 29 objects, 26 MB. The PR is attached to this chat. No merge performed. Wait for review before further mesh restyling/production integration. If continuing integration, resolve cuff separation/topology, metric scale and foot pivot, native 224p/lantern readability, atlas size, then new rig and 8 fps poses. Do not reuse old 13 flight tests/GIF as validation of this mesh or submit another paid Meshy job.

## Assumptions Made

Only static asset publication is requested now. No merge or artistic acceptance inferred. Shared gameplay prefab and all scenes intentionally receive no change in this asset delivery PR.

## Potential Gotchas

Herdr is not installed. App create_worktree failed because a partial-clone blob was unavailable with lazy fetching disabled. Used a Git --no-checkout sparse worktree fallback, initialized its index from HEAD, populated selected text files and confirmed no unintended staged deletions before copying. Original dirty checkout remains untouched. Keep both working trees until their remaining work is accounted for and the publication is merged; do not force-delete or reset either.

## Environment State

Git LFS is available. No Unity, Meshy generation or paid follow-up launched for this publication. New model previews are actual local software renders of GLB, not Unity captures. Account balances and signed-URL envelopes are excluded. Cleanup must wait for PR merge and confirmation that no local work needs preservation.

## Publication Result

Draft PR #64 contains 70 scoped files, original Meshy source and 998-triangle GLB/FBX, reference views, editable Blender file, technical evidence and previews. All 31 source/delivery/input manifest entries matched committed blob hashes or LFS OIDs. Scoped JSON attributes preserve report bytes across checkout line-ending conversion. No staged deletions or unrelated Assets changes. Publication checkout is retained pending merge/review; original dirty source checkout retains superseded and unfinished work.
