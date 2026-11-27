# Handoff: UI fonts and colours corrected from approved scenes

## Session Metadata
- Created: 2026-11-27
- Project: C:/Users/zakor/.codex/worktrees/ui-prefab-library/Dark fantasy
- Branch: codex/ui-prefab-library-review
- Session duration: approximately two hours including native builds and evidence

## Handoff Chain
- **Continues from**: [2026-11-26-221544-ui-library-repeat-review.md](2026-11-26-221544-ui-library-repeat-review.md)
- **Supersedes**: predecessor's visual acceptance/readiness status only; previous functional checks remain historical evidence.

## Current State Summary
User rejected the fonts and colours shown in draft PR117 and directed reuse of approved scenes. The correction and native evidence are published in 4a6ae8761, with publication metadata in 0b45b8eb2. Clean graphics-enabled tests passed 32/32. The user then reported screenshots invisible again: the previous verification checked Git-file bytes and tags, not actual attachment delivery. All 18 PNGs and the game-audio MP4 are now uploaded as native private GitHub attachments in the SAME PR description. GitHub renders 19 images and one video. All attachment responses were HTTP 200, SHA-256 matched the local 7,108,238 bytes, and all PNGs decoded. PR117 remains draft; no browser visual/artistic acceptance or merge is claimed.

## Architecture Overview
UI sources live in Assets/Game/Resources/UI/Library. Runtime controllers bind data/state to those sources. UiApprovedVisualStyle authors changes through native PrefabUtility/SerializedObject APIs, invoked at the end of UiPrefabLibraryBuilder. WorldHeading is a shared variant selecting raw world-hint Fonts by alphabet. Missing glyphs use the Departure Mono importer's bundled Inter reference, preserving the rest of the line. Baked panel images use white multiplication; a separate shared frame shows focus and ignores layout/raycast. Solid-fill MenuUi.Panel uses the Icon primitive, preserving explicit fill semantics.

## Critical Files
| File | Purpose |
| --- | --- |
| AGENTS.md | Mandatory visual-context routing for future sessions |
| docs/ui/visual-standard.md | Approved sources, colours, grid and acceptance status |
| Assets/Game/Editor/UiApprovedVisualStyle.cs | Native authoring and repeatable rebuild |
| Assets/Game/Scripts/UI/UiTextFallback.cs | Preserve authored face and point filter |
| Assets/Game/Scripts/UI/UiWorldHeading.cs | Shop EN/RU world-hint face |
| Assets/Game/Scripts/UI/UiWidgetStates.cs | Untinted baked panel and focus frame |
| Assets/Game/Scripts/UI/UiWheelStyle.cs | Existing neutral palette and contrast-based text |
| Assets/Game/Editor/Tests/UiApprovedStyleTests.cs | Source, glyph, state and contrast regressions |
| docs/ui/evidence/2026-11-27-style/README.md | Native comparisons, video, fixtures and limits |

## Key Patterns Discovered
Only terminal Departure Mono was decided in the old font catalogue; other candidates did not approve a global Inter body face. Actual GameplayHud uses Departure Mono, F1E6CC primary and BDBAA9 secondary. Cloth keeps PT Serif. Shop title was explicitly assigned the existing world-hint face: Grenze Gotisch EN, Bona Nova SC RU, loaded as raw Font resources. Dynamic Font.HasCharacter can report OS fallback; explicit importer fontReferences must be persisted with SetDirty and WriteImportSettingsIfDirty before SaveAndReimport. A focus-frame child must set LayoutElement.ignoreLayout or it occupies a choice-list column.

## Work Completed
- [x] Applied game-design-theory, Unity editing/scripting, design-system and session-handoff guidance; no subagents.
- [x] Added root visual routing and canonical source table, with links from old context/catalogue.
- [x] Corrected shared fonts/ink/panel and glyph fallback; added WorldHeading. Library now224 prefab/variant assets.
- [x] Restored neutral wheel palette and contrasting sector labels; preserved game authority, weights and reader waits.
- [x] Native Solo, disagreement and unanimity on two local Windows clients, including8-second second-reader wait.
- [x] Native shop models, rotation/zoom, one-press confirmation, focused Cancel, Escape, purchase, balance200to150 and Owned; EN/RU720p heading sources inspected.
- [x] Native HUD, cloth equipment, Atlas, manifest and local inspection/note720p screenshots inspected. Paper issued with ordinary E, opened with R after correcting actual aim.
- [x] Clean GPU EditMode32/32, no skipped tests. Earlier style18/18 superseded. Native review build4scenes Succeeded0errors.
- [x] New26-second H264/AAC video with actual non-silent game sound: mean-34.1dB, peak-16.7dB.
- [x] Removed six temporary helpers plus meta from Assets before clean tests; restored own import/build settings noise.

## Files Modified
| Files | Changes / rationale |
| --- | --- |
| Shared UI prefab sources and DepartureMono importer meta | Approved font/ink, bundled glyphs, focus, panel, wheel and world heading |
| DialogueSpeech, WheelView, AshenUi, MenuUi, UiWidgetStates | Bind common visual sources without changing votes/purchases/rewards |
| GroupDialogueLab | Removed busy-time debug notice from conversation captures; lab controls remain outside conversation |
| Root AGENTS and UI/design index/catalogue/task documents | Durable approved-source routing and explicit rejected/candidate status |
| New evidence directory and .gitattributes | Private PR-visible ordinary Git images/video |

## Decisions Made
| Decision | Rationale |
| --- | --- |
| Reuse approved scene fonts AND colours | Explicit latest user instruction; do not invent a replacement font set |
| Preserve cloth/menu/world-hint identities | Existing accepted scene decisions; common roles are not one arbitrary font everywhere |
| Keep PR117 draft | User rejected previous appearance; tests do not establish artistic approval |
| Keep previous four-check evidence as historical | Manifest, fog/lift, Atlas corners and pickup palm were completed previously; not falsely rerun in this style pass |

## Immediate Next Steps
1. User reviews the new visual candidate and merges PR117 personally. Keep draft; do not merge automatically.
2. If the user identifies an issue, update the same branch and preserve the common approved sources. Do not interpret acknowledgement as a new font/palette choice.
3. Functional/style/media work is published. Images/video use native attachment URLs, not Git-file links. See native-attachment-check.json for the current delivery verification. Earlier Git-source-only verification is superseded for image visibility.

## Blockers/Open Questions
No implementation blocker. Human visual acceptance remains open. Online Relay, full network death/checkpoint cycle and the full language/resolution/device matrix were not completed in this UI task. Review build excludes Unity AI inference compute kernels temporarily and is not a full release build. Previous broad305test history includes failed attempts; new32/32 does not erase that record.

## Important Context
PR117: https://github.com/CrazyFatBoi2005/DarkFantasy/pull/117. PR116 was accidentally merged and reverted on main by59be3044b; replacement branch restores the complete feature. Main must not be reset or force-pushed. User reviews and merges personally. Repository-relative image links failed again for the user: use NATIVE GitHub attachments, not ../blob or raw host links. Never change privacy or upload publicly. The root AGENTS changes reach other checkouts after those checkouts update to a containing commit; main does not already contain them.

## Media Delivery Correction
GitHub CLI now supports --attach (since 2.99). Official portable 2.106.0 was downloaded under ignored output/ui-prefab-library/media-fix/gh and its archive SHA-256 matched the official release digest. No system install or new credentials. gh pr edit initially failed BEFORE upload because its reviewRequests query asks for read:org. The official gh issue edit handles PR node IDs and uploaded all 19 files to the same private PR with existing repo-scoped authentication, without expanding scopes or posting a comment. CLI exit 0. The resulting body uses github.com/user-attachments/assets/... and the rendered sources are private-user-images.githubusercontent.com with short-lived signed URLs. Those signed URLs and authentication material are NOT in committed evidence. Only sanitized status/hash/dimension checks are saved.

The available in-app browser was logged out (private PR returned404). No browser sign-in was requested because CLI completed the authorized fix. Browser display of the PR was not verified; direct delivery/decoding of the ACTUAL attachment sources was. Do not repeat the earlier claim that Git-byte checks prove UI display. Normalized line endings and table rows after the CLI rewrite; removed a nested video poster link that created a duplicate player. Final markup: 19 image elements, 18 unique PNGs, one video player. The exact failed requests in the user's viewer were not observable, so do not invent a more specific browser/cache diagnosis.

## Assumptions Made
Dialogue/common game roles derive from the approved HUD because the user directed reuse of completed approved scenes; this application remains a candidate. Existing rarity/player/impression colours retain their semantic roles rather than recolouring all text with them. No new mechanical/balance decision is accepted.

## Potential Gotchas
Use explicit workdir and git -c core.fsmonitor=false. Other checkouts have unrelated dirty work. Shelf.fbx has a pre-existing stat/LFS flag with no relevant content change; exclude it. Native font importer/prefab edits were made through Unity APIs, not YAML edits. Unity serializes trailing spaces in empty YAML fields; do not hand-rewrite assets to silence diff whitespace. Only two Unity Editor roots machine-wide; no task editor/player should remain after verification.

Hidden player windows produced black frames and were discarded; visible native players render correctly. Switching an already connected NGO scene can lose its manager; fresh scene-specific player processes avoid that. QuestInspectionLab is intentionally offline, so wait_ready expecting a network director times out there. Its seal is a smooth cube, not a missing render. The note aiming fixture initially looked below the sheet after gravity settled; native mouse deltas corrected the gaze and R opened the actual note. Those failed captures are not curated evidence.

## Environment State
### Tools/Services Used
Unity6000.5.10f1 native batch authoring/build/test; standalone Windows local peers and real Input System events; GitHub connector; Python FFmpeg for timestamped video and sound validation. Computer-use skill read for checking native windows, with no external side effects. Unity MCP/CodeGraph/Herdr tools unavailable; no claim they ran.
### Active Processes
Task players quit; clean test editor exited. Confirm current processes before a new editor launch. Temporary code/metas archived precisely under ignored output/ui-prefab-library/verification-source/style-review. Raw logs/builds/frames stay ignored and are not for publication.
### Environment Variables
GIT_TERMINAL_PROMPT and GCM_INTERACTIVE may be used for non-interactive existing Git credential-helper access; no values or credentials persisted here.

## Related Resources
- docs/ui/evidence/2026-11-27-style/test-results.json
- docs/ui/evidence/2026-11-27-style/screen-checks.json
- docs/ui/evidence/2026-11-27-style/media-check.json
- docs/ui/evidence/2026-11-26-prefab-library/remaining-checks.json
- docs/ui/prefab-library-audit.md
- docs/team/tasks/nxvermind/ui-prefab-library.md
