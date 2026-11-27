# Castle hub v12 — concept-art style alignment

2026-11-28. User explicitly requested `concept-art` and all prior instructions after positively reviewing v11. v11 remains the layout/object reference; v12 is a new style candidate for review, not an automatic new canon.

## Skill and goal

Applied the [current task-worktree concept-art skill](../../../../.agents/skills/concept-art/SKILL.md), [model-family standard](../../../../.agents/skills/darkfantasy-model-style/SKILL.md) and [Ashen Night palette](../../color-palette.md). The older primary checkout skill still describes 64-column ASCII/B1. The current source skill explicitly supersedes those legacy requirements: skeleton-based material/shape continuity, 224-row game context, no automatic ASCII validation or arbitrary retro noise. No nested Codex/CLI generation or API key was used; built-in image_gen produced both edits.

Goal: retain the accepted castle routes and eerie darkness while simplifying sculpted/painterly microdetail into angular 3D volumes and broad painted material patches consistent with the available skeletal-player captures. The central portal is the clear destination; the lower landing has two readable neighboring room entrances. Dimensions in metres were not established by the concept and are not invented here; relative v11 scale is preserved.

## Exact inputs and roles

| Input | Role and transfer |
|---|---|
| [Main hall v11](hub-concept-v11.png) | LAYOUT/MOOD, main edit target: camera, room proportions, portal/window placement, route, darkness. Its material detail is not style authority. |
| [Lower landing v11](hub-lower-landing-v11.png) | LAYOUT/OBJECT, lower edit target: pile, iron door, mail receiver and adjacent door arrangement. |
| [Watcher arms comparison](../../../testing/creature-pens/watcher-arms-comparison.png) | STYLE, available real in-game skeleton capture: angular mesh, coarse diffuse detail and material scale. Pen, signs, UI and screenshot artifacts are excluded. It is a stored project capture, not a fresh Unity run this turn. |
| [Native conveyor portal capture](after-front.png) | PROJECT/PORTAL OBJECT, main view: actual extracted portal VFX and stone/iron family. Outdoor environment and incidental clipping are excluded. |
| [Main hall v12](hub-concept-v12.png) | SERIES CONTINUITY input to lower view, after visually checking the first keyframe against the project references. This generated candidate is not promoted to canon. |

The skill's named approved-visual image and psx-stable/game-view.png were absent in the inspected checkout/known paths. Available real game captures were used explicitly; no unseen reference was claimed as studied. No scene was modified to obtain a substitute.

## Invariants carried forward

- One rear-central story portal, faint farm destination, existing blue-gray conveyor VFX identity; left Gothic window with bridge view.
- Tall Gothic hall and upper gallery. No upward stair immediately left of portal. Right descent remains; replacement access to gallery is unresolved.
- One worn central floor rug; no wall rug/sheep plaque/side runners. Dust on walking/running is a future runtime requirement, represented only subtly in concept art.
- Below: immense disorderly heap of mostly unlit lanterns, not orderly rows. Short common landing remains clear.
- Adjacent closed boxy all-iron door with straight top and letter-only slot/flap/receiver. Existing pointed masonry ornament above the straight lintel is wall decoration, not the door shape.
- Desaturated ash shadows, limited warm local light from visible candles/lanterns and blue portal; no new global lighting change or saturated necromancy effect.

## Output and checks

[Main hall v12](hub-concept-v12.png), [lower landing v12](hub-lower-landing-v12.png), [exact main prompt](hub-concept-v12-prompt.txt), [exact lower prompt](hub-lower-landing-v12-prompt.txt). Created sequentially: keyframe first, connected room second with the same skeleton reference.

Visual review: composition and routes retained; stone/statues/iron/wood simplified to larger planes and painted patches; portal, mail slot and heap remain identifiable; two views use a coherent material family. The cloth wear is painted in broad areas rather than photographic fibers. This is a visual concept assessment, not proof of exact texel density, shader/VFX equivalence or final material response. v12 simplifies some surface detail noticeably; style/exposure still need user review and eventual in-engine comparison at the actual game camera/resolution.

No Unity scene, prefab, shader, gameplay, animation cadence or global exposure edited. No new tests, Play Mode, build, B1 pass, 224-row engine validation, Meshy generation or runtime mail/dust implementation performed. Previous 11/11 tests apply only to the earlier prefab extraction. PR integration limits are unchanged.
