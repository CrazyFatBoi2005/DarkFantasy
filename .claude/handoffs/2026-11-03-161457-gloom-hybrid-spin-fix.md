# Handoff: Gloom hybrid rotation fix

## Current State Summary

User supplied Gloom Sprout as shared base and reported all zombies rotating. Current HEAD already contains native base migration in da0766f plus teeth and wardrobe integration from another chat. This work preserves that integration and fixes two rotation sources in Herdr branch codex/gloom-base-player.

## Important Context

Gloom source assets are already in Assets/Game/Art/Animations/GloomSprout and reusable base in Assets/Game/Art/Models/GloomSprout. NetPlayer and all three ProceduralRig scene instances use the native prefab (GUID 003c634b966c64830a2483574afb17d0). Do not duplicate imported files or replace supplied skin weights. Main has unrelated dirty PortalFloor, HeldItem, package/settings and design changes; preserve them. User explicitly leaves long/manual gameplay tests to themselves.

## Work Completed

HybridLocomotionPose receives the rig's BoneSpring array and resets those bones as well as humanoid-mapped bones before additive composition. This prevents repeated rotation on an unmapped Chest, including idle frames at zero authored weight. ProceduralRig passes its springs. DebugMover only reads player keyboard when acceptKeyboardInput is explicitly enabled; otherwise NPCs retain gravity/grounding and scripted Autopilot but ignore shared A/D. Added short unmapped-spring regression to GloomSproutTests and documented fixes in docs/game-design/gloom-sprout-integration.md.

## Decisions Made

Preserve the existing native Gloom skeleton, 1544-triangle mesh, fingers, walk/run/get-up clips, tooth sockets and wardrobe slots. Keep procedural support/hips/IK and additive springs. No new clothes or class logic. A clean per-frame base must include non-humanoid spring bones; merely changing avatar mappings would leave legacy rigs vulnerable.

## Validation Performed

Runtime and editor sources compile with Unity 6000.5.10f1 bundled Roslyn using current project assembly references, with existing deprecation warnings. The unrelated untracked main-only HeldItemPickupTests source was excluded from the worktree compiler input. This is C# compilation only, not Editor import, IL postprocessing or gameplay verification. The new regression was compiled but not executed. Read-only source review identified original unmapped Chest accumulation and enabled NPC DebugMover keyboard controls. Scene source reference inspection confirms three native base prefab instances.

## Immediate Next Steps

1. User restarts Play in DarkFantasy_Test and checks stationary bodies plus A/D movement.
2. Check walk/run on slopes, get-up and held items visually; do not claim final animation quality from compilation.
3. For a manually controlled dedicated DebugMover bench, explicitly enable Accept Keyboard Input. Normal NPCs must keep it disabled.

## Blockers And Open Questions

No implementation blocker. Unity MCP remains disconnected; do not claim a live scene refresh or rendered acceptance. Primary editor may still hold a stale unsaved scene; preserve edits rather than force-reloading it. Canonical prior context is .claude/handoffs/2026-11-03-041258-gloom-sprout-teeth-and-class-kits.md.
