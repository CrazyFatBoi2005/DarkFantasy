# Handoff: Player model and renderer redirection

## Current State Summary
2026-11-05, DarkFantasy main checkout, branch procedural-locomotion. User rejects current rendering as unreadable/eye-straining and latest smaller-head concept as already artifact-ridden. Requested a Markdown production plan for new player model and established a new rendering direction. Documentation delivered; no50-image batch, model generation or renderer implementation performed.

## Important Context
Latest user instruction supersedes earlier head80% refinement and mandatory ASCII direction. New renderer from scratch, YAPYAP primary reference; preserve unknown/question texture gameplay and other rendering principles. Keep ASCII implementation/settings as a separate working option; do not delete it. Dark Souls and Bloodborne inform new character art. New zombie design must come from research then50 distinct reviewed concepts and team selection, not agent choice or the rejected Gloom Sprout sheet.

## Work Completed
Created docs/game-design/player-model-redesign-plan.md and render-rebuild-yapyap.md. Updated README index, GDD, decisions and visual-direction supersession note. Model plan covers popularity evidence, appearance/proportions, responsiveness, mouth/voice implementation evidence, 50 unique candidates with quality gate, team voting, coherent turnaround, generation and rig/animation integration. Render plan covers reference study, separate renderer, inventory of knowledge/question masks, fog, particles, fire, eyes, trajectory, inspection and UI; resolution/motion/comfort/performance checks.

## Decisions Made
Research →50 concepts→team chooses→approved model sheet→new3D asset. Current model stays working prototype. Existing rig/animations are reuse candidates, not an excuse to keep defective anatomy or a guarantee of compatibility. Earlier concept image is not approved for production. ASCII is no longer mandatory but must be retained. YAPYAP implementation details remain unknown; distinguish observable reference behavior from guessed rendering algorithms.

## Critical Files
- docs/game-design/player-model-redesign-plan.md
- docs/game-design/render-rebuild-yapyap.md
- docs/game-design/visual-direction.md
- docs/game-design/README.md
- docs/game-design/GDD.md
- docs/game-design/decisions.md
- Assets/Game/Rendering/UnknownMaskFeature.cs
- Assets/Game/Rendering/UnknownMask.shader
- Assets/Game/Editor/UnknownPatternBuilder.cs
- Assets/Game/Scripts/Knowledge/ItemIdentity.cs

## Immediate Next Steps
1. User can hand the model plan to a production/research agent; do not treat plan as completed research.
2. Gather verified popularity data and character/animation footage with sources/timecodes; technical mouth internals require primary evidence, not guesses from video.
3. Produce50 distinct quality-controlled zombie concepts after research, present all to team; do not select final or generate3D prematurely.
4. Independently inventory renderer contracts and study actual YAPYAP footage before implementing new renderer.

## Pending Work
All substantial research,50 concepts, team selection, new model/rig and new renderer remain outstanding. Candidate games and family batching scheme in plan are proposals, not a verified popularity ranking. Exact target hardware/FPS/poly budgets and mouth technique remain open.

## Validation
Checked existing project context and found actual unknown-mask paths. Official YAPYAP Steam reference verified: https://store.steampowered.com/app/3834090/YAPYAP/. No claims about proprietary shader internals or popularity ranking made. Documentation-only changes; no Unity tests necessary this turn. No scene, material, gameplay code or model changed. No commit/push.

## Potential Gotchas
Shared main checkout has extensive unrelated edits. Preserve them. Old skill text claiming64-column mandatory ASCII, devils-vs-zombies undecided, and no replacement renderer is stale; current user direction takes priority. Earlier handoff2026-11-05-004502-physical-carry.md describes working carry/crawl code and video if needed, but is not authority to continue polishing the rejected concept instead of this new direction.
