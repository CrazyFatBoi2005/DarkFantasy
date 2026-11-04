# Handoff: identical-body class master references

## Current State Summary

Latest user request refines the four class concepts for Tripo: source-zombie eyes, identical bodies, smooth intact bald heads, original shoe plus costume-specific second shoe. Existing costume directions are liked. This turn works on images and documentation only; class foundation code remains pending design approval.

## Handoff Chain

Continues from 2026-11-02-175931-class-system-concepts.md in this directory. Other recent stone/audio handoffs are unrelated and must be preserved.

## Important Context

Latest human instruction overrides older proposal text about class-specific physiques, head scars or full matching shoe pairs. Bodies should share the same anatomy. Eye reference is the actual source GLB with its texture, not the earlier faceless average-texture preview or invented symmetric eyes. Original eye on image-left is large and tall, image-right much smaller; both ivory with tiny black pupils and dark rims. No tuft/hole/scalp crack. Kostoprav head stays attached in model reference. No class ability or lobby-policy approval inferred from appearance feedback.

## Work Completed

Rendered original source GLB with per-pixel UV sampling to recover actual face. Created strongman master using original eyes and smooth scalp, then used this image as a common identity/anatomy reference for Mage, Rogue and Kostoprav. All share original plain brown image-right shoe; image-left gains a costume boot. Mage received an additional proportion correction because its first pass shrank the head to fit the hat. Final image delivery and inspection are recorded below.

## Decisions Made

Use one isolated full-body character per image, empty hands, near-frontal A pose, plain light background. Preserve approved costume directions. Reuse a common base during actual 3D integration; generated references cannot guarantee identical topology from separate Tripo generations. Runtime assets unchanged.

## Critical Files

- [Master folder](../../output/class-concepts/master-v2/README.md)
- [Accepted appearance](../../docs/game-design/GDD.md)
- [Decision rationale](../../docs/game-design/decisions.md)
- [Class proposal](../../docs/game-design/class-system-proposal.md)

Final image paths are under output/class-concepts/master-v2: strongman-master.png, mage-master.png, rogue-master.png, kostoprav-master.png. Source render is original-zombie-textured-reference.png; mage-draft.png is a discarded proportion draft. Full generation prompts are saved alongside these files.

## Validation Performed

Inspect final images for asymmetric source eyes, intact smooth scalp, matching base anatomy, two shoes with unchanged original shoe, readable costumes, empty hands, full framing and plain background. No Unity tests, Tripo generation or mesh integration in this turn. No runtime code changes or new branch.

## Immediate Next Steps

1. Use the four final master PNGs for separate image-to-model conversions if user chooses to proceed in Tripo.
2. Review generated meshes and fit accessories to a single shared base rig/body for truly identical anatomy.
3. Resume class architecture work only within approved scope; selection policy and complete abilities still need confirmation.

## Workspace Differences

Pre-existing modifications to PortalFloor, packages, ProjectVersion, design documents, .codex, output and other handoffs remain untouched except bounded design appendices for latest appearance instructions. Primary branch procedural-locomotion. Herdr still mandatory for implementation branch work. Existing concurrent game/audio work must not be reverted.

## Blockers and Open Questions

No image-generation blocker. Exact 3D topology and rig compatibility are untested. User asked for master references, not model generation or class runtime implementation in this latest turn.

## Final Delivery Update

All four master PNGs are saved and visually checked. Mage head proportion refinement is final. User then requested a shorter sillier Rogue hood ending at ears; generated and inspected the corrected bonnet, both ears fully visible without cloth intersection. Saved as rogue-master.png; old hood retained in rogue-hood-draft.png. Archive output/class-concepts/master-v2/zombie-class-masters.zip contains only the four final master images. User now asks where to generate models. Official Tripo and Meshy pricing/help pages were browsed: recommend Tripo first for image-to-3D and segmentation, Meshy as alternative. Tripo Free is noncommercial; Pro pricing page displays $20/month with annual billing ($240/year). Meshy Pro official help lists $20/month, 1,000 credits, unlimited model downloads; free generated-model downloads unavailable. No model quality comparison on our references performed.
