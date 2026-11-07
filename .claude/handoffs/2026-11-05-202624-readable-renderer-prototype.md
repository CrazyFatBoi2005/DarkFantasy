# Handoff: Readable renderer prototype source

## Session Metadata
- Created: 2026-11-05 20:26
- Project: /Users/1nternetdirector/Unity/DarkFantasy
- Branch: procedural-locomotion; no commits or branch operations

## Handoff Chain
Continues from [previous direction](./2026-11-05-200336-player-render-redirection.md). Supersedes no design decisions.

## Current State Summary
User authorized starting a new renderer based on YAPYAP, preserving old ASCII and gameplay rendering principles. Implemented isolated prototype source only. Unity bridge unavailable, so builder, camera integration, compile confirmation and visual checks remain unfinished.

## Work Completed
Created ReadableUnknown shader/feature (existing knowledge layer, opaque override before fog), ReadableTone shader (continuous highlight shoulder, saturation/exposure), editor builder, and reversible single-camera preview. Added status to canonical render plan.

### Critical Files
- `Assets/Game/Rendering/Readable/ReadableUnknown.shader`
- `Assets/Game/Rendering/Readable/ReadableUnknownFeature.cs`
- `Assets/Game/Rendering/Readable/ReadableTone.shader`
- `Assets/Game/Editor/ReadableRendererSetup.cs`
- `Assets/Game/Scripts/Rendering/ReadableRendererPreview.cs`
- `docs/game-design/render-rebuild-yapyap.md`

## Decisions Made
Keep original ASCII renderer intact. Build independent features and material assets; clone fog and billboard passes without sharing mutable feature instances. Native resolution is the first prototype baseline. No claim of matching YAPYAP's actual technical pipeline.

## Pending Work
### Immediate Next Steps
1. Restore Unity MCP connection, refresh and confirm compilation. Both lowercase and uppercase namespaces failed.
2. Run builder, attach preview to a single camera in an isolated lab scene copy. Do not overwrite active FullClassOutfits scene.
3. Verify questions conceal unknown albedo; review unlit question brightness in darkness, shadows/SSAO leakage and transparent identity handling.
4. Compare visuals and motion, preserve fog, fire, eyes, throw preview, UI/inspection; measure performance at several resolutions.

### Blockers/Open Questions
Unity process runs but MCP has no registered session. CUA sees window title yet screenshot unavailable and click returned noWindowsAvailable. Latest script compilation not confirmed. Logs contain asset version mismatch during edit, not a confirmed C# error.

## Context for Resuming Agent
### Important Context
Main checkout extensively dirty from other chats. Only the five new source files and canonical status update belong to this implementation. Preserve all unrelated changes. Builder has NOT run: no Readable renderer/material assets, no camera or pipeline integration yet. Old Gloom Sprout art rejected; do not generate characters as part of this task.

### Architecture / Potential Gotchas
Existing ItemIdentity uses UnknownMaskLayer.Bit. Legacy questions depended on ASCII; new feature separates them. WorldFog runs before transparents. AfterAsciiBillboardFeature is still needed for special fire/eyes despite name. Disabling AsciiRuntimeController releases fixed canvas, not FogController on same object. Preview supports one world camera only and disables scene legacy controllers; multi-camera production support is pending. Unknown pass currently unlit and opaque only.

## Validation
Shader imports observed in Logs/Editor.log. No new CS/shader errors observed at scan time, but NOT proof of final compilation. No runtime tests, screenshots, motion checks or performance measurements. Do not report prototype as visually finished.

## Environment State
Unity 6000.5.10f1 running, FullClassOutfits scene title. Logs at project Logs/Editor.log. No environment secrets changed. CUA app binding exists but UI automation failed.

## Related Resources
Canonical spec: `docs/game-design/render-rebuild-yapyap.md`. Official visual reference: https://store.steampowered.com/app/3834090/YAPYAP/
