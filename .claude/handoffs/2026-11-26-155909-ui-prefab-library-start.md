# Handoff: UI prefab library — preparation and baseline pending

## Session Metadata
- Created: 2026-11-26, Asia/Qyzylorda.
- Project: C:/Users/zakor/.codex/worktrees/ui-prefab-library/Dark fantasy.
- Branch: zak/ui-prefab-library; base and remote head examined: 3ff3089e1.
- The user's complete task remains active. This document preserves intermediate context; it is not a completion report.

## Handoff Chain
- Context predecessor: [dialogue voice](2026-11-25-115625-dialogue-voice.md), read fully and checked with the skill staleness script (FRESH).
- Also read [directed UI polish](2026-11-25-114805-directed-ui-polish.md); the current board task supersedes its next steps.

## Current State Summary
The user requested the entire UI migration in one PR, starting with Solo dialogue and two-player voting/wheel, before/after evidence, measured pauses and a short video with game sound. Current task and standard were read from main through GitHub, the branch fetched, and a separate checkout created. New library foundations and an editor generator compile, but no library prefabs have been generated and no gameplay UI has been changed. Native Unity is completing its first full asset import. Baseline gameplay, two peers, tests and recordings are all pending. Do not report the task as done.

## Architecture Overview
Existing UI is mostly runtime construction or IMGUI. Dialogue/Group owns the authoritative machine, director and client presenter. The user's approved synth/letter reveal uses one DialogueVoiceTimeline. Preserve it. The palette, canonical GameplayHud, AshenPanel, equipment, inspection, Atlas and approved shop prototype are the references. The inventory of screens and source findings is [the audit](../../docs/ui/prefab-library-audit.md).

## Critical Files
- Assets/Game/Editor/UiPrefabLibraryBuilder.cs: new native generator; currently about 22 element prefabs, not yet executed.
- Assets/Game/Scripts/UI/UiPrefabLibrary.cs: Resources-based prefab instantiation, with edit-mode native prefab links.
- Assets/Game/Scripts/UI/UiKeycap.cs: displays ControlBindings action; UiTextFallback.cs selects bundled fallback; UiWidgetStates.cs stores visual states.
- Assets/Game/Scripts/Dialogue/Group/DialoguePresenter.cs: existing voice restart bug at Line to Voting. Existing gameplay files are still identical to HEAD.
- Assets/Game/Scripts/Dialogue/Group/DialogueDirector.cs: timed gate before Voting; separate result and answer durations.
- Assets/Game/Scripts/Dialogue/Group/DialogueDirector.Solo.cs: selected answer uses the full minimum reading timer.
- docs/team/tasks/nxvermind/ui-prefab-library.md and docs/ui/prefab-standard.md: actual requirements.

## Work Completed
- Downloaded and inspected all 36 images in the current task (the prompt mentioned 42; current main intentionally retains 36).
- Read current AGENTS, team/shared-prefab rules, relevant design docs, notes and superseded-advice notes.
- Applied game-design-theory, session-handoff, unity-editor-ops and unity-scripting. No substantial new mechanic has been approved or implemented.
- Prefetched 860 missing current-tree blobs after the managed checkout initially failed on partial-clone objects. Git LFS assets, fonts and screenshots downloaded; 21 remaining SourceFiles assets were subsequently pulled too.
- Initial generator compile failed on a helper named Image and a newly enumerated UiWidgetStates source. Renamed the helper MakeImage. The next native log records successful script compilation (12.8 s); full import and tests remain pending.
- Prepared drafts outside Assets: output/ui-prefab-library/DialogueWidgets.next.cs, GroupVotePanel.next.cs, SoloPanel.next.cs, UiNativePeerProbe.next.cs. They are NOT active implementations. Footer/List prefab recipes are still missing, so do not copy these into production yet.

## Decisions Made
Use actual nested shared prefabs and variants, generated only through Unity APIs; no handwritten YAML. Keep menu terminal type, accepted equipment face, HUD pixel face and bundled Inter fallback as explicit roles. For the dialogue caption variant, disable the panel's content-opening delay and stretch its native frame with the layout. Preserve other panels' animation. Existing behavior remains intact until matching baseline media is recorded.

## Validation Performed
- Clean new branch initially; unrelated dirty original workspaces were preserved.
- Current task reference images decoded and inspected; contact sheet is output/ui-prefab-library/reference-contact-sheet.jpg.
- Native C# compilation succeeded after the generator fix; see output/ui-prefab-library/editor-current.log. No EditMode suite or native Play run has happened.
- No before/after gameplay, two-peer results, timing measurement, audible WAV/video or user visual acceptance exists yet.

## Immediate Next Steps
1. Inspect output/ui-prefab-library/editor-current.log and wait for ready.txt/status.json. Check actual current errors before changing behavior. Do not start another editor on this locked checkout.
2. Drive the temporary file bridge: write output/ui-prefab-library/command.json with id, action=invoke, type=UiPrefabReview, method=OpenLab. Wait for Play; invoke Solo, Press with argument Enter, Capture with a filename; record a real matching baseline. UiPrefabReview.Record and StopRecording write frames and actual listener PCM audio (verify nonzero samples).
3. Copy the pending UiNativePeerProbe source into a temporary runtime script, compile and build GroupDialogueLab for a second native peer. Its development build takes --ui-peer-folder followed by a task-owned absolute output folder; communicates through that folder/command.json. This is not yet built or run.
4. Generate prefabs, finish missing List/Footer/Cancel recipes, activate the pending widgets only after baseline. Fix presenter voice continuity across Line/Voting, remove the timed gate to nonterminal voting while preserving unlimited human vote time. Measure and overlap result hold with selected-answer speech rather than adding consecutive reading waits. These are implementation plans, not completed changes.
5. Migrate the rest of the screens (including IMGUI, key bindings and the approved shop), add gallery and relevant tests, run resolution/RU/EN/input/network checks, produce evidence, update docs and this handoff, then commit/push/open ONE PR against main. Never merge it; the user reviews and merges.

## Blockers/Open Questions
No user answer is required. The first import is slow. Windows automation failed (unified service_info timeout twice; sky.list_windows timeout); use the native editor bridge rather than claiming a visual UI pass. No Unity MCP server is running. The editor bridge is the permitted native-API fallback. The font and timing values still need native validation.

## Important Context
Every original checkout is dirty or unrelated. All writes for this task belong in the branch checkout above. The starting cwd C:/Users/zakor/Documents/ChatGPT/Dark fantasy remains on an old dirty snapshot and was not switched. The main e767 worktree also has unrelated edits. Herdr is absent. Managed create_worktree first failed on missing blobs, then Git checkout succeeded but Codex registration hung while reading AGENTS.override.md; its read-only Git subprocess was stopped. attach_worktree rejected this ownerless worktree. It is a valid Git worktree on the correct branch, but not attached to the chat: use the explicit absolute workdir in every call and preserve this route for later turns.

## Assumptions Made
The current board card is authoritative for scope and references; the user authorizes commits, pushes and one PR, not merge. All character poses remain 8 fps; this task does not change rendering, input or physics rate. Generic status copy can be simplified without rewriting authored quest content.

## Potential Gotchas
- Do not stage output captures, logs, download archives or temporary bridge sources wholesale. Review and select deliverables. Raw editor logs contain local machine details and are not PR evidence by themselves.
- Temporary verification scripts in Assets/Game/Editor: UiPrefabSessionBridge.cs, UiPrefabReview.cs, UiReviewAudioCapture.cs. Exclude these and their metas from the feature commit or move a deliberate reusable harness under tools.
- The generator is incomplete as a full library. Pending .next.cs files require additional prefab recipes and voice/director changes before use.
- A cancelled early LFS operation left Shelf.fbx empty. Restored only that task-created artifact using git restore; subsequent tracked diff was clean. Preserve unrelated Unity import rewrites and exclude them from staging.
- UPM initially had transient DNS errors. All packages eventually resolved; dependencies were not downgraded or edited. A separately downloaded official Vivox tgz in output matches the registry SHA-1 and is just a cache artifact.
- The native editor limit is two total, including batch. We started zero/one at a time and stopped only our own startup editor. Count again before any launch.

## Tools/Services Used
PowerShell, Git/LFS, connected GitHub, native Unity 6000.5.10f1. Python executable: C:/Users/zakor/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe. PIL, imageio_ffmpeg and fontTools are installed. The bundled ffmpeg path can be obtained with imageio_ffmpeg.get_ffmpeg_exe(). Actual binary font coverage is recorded in `output/ui-prefab-library/font-file-coverage.json`: Departure Mono and PT Serif cover RU/EN; Inter covers the fallback ✓ and arrows missing from some preferred roles.

## Active Processes
The earlier live editor PID 13456 imported the project, generated the initial 32 shared assets and ran GroupDialogueLab in Play. Its Game View was set to 1920×1080 and focused through native Editor APIs; this fixed a stalled audio DSP clock in the hidden Game View. A real baseline Solo clip with PCM game audio exists in `output/ui-prefab-library/before-solo-v1/` (nonzero samples verified). `before-solo-readable.png` is a valid native Full HD capture. Earlier `before-solo-raw` and `before-solo-initial.png` were failed diagnostics, not deliverable evidence.

The GUI editor was stopped during a slow build. GUI restart PID 8684 blocked before Mono startup and was stopped. Both CUA and sky access timed out; a fresh attempt also failed, so do not depend on desktop automation. Native batch startup works. Last observed task-owned batch editor is PID 16820, building the baseline peer via `UiPrefabReview.BuildClient`, log `output/ui-prefab-library/build-baseline-2.log`. Verify actual PID/state. No second player has yet been launched. A first batch attempt failed on a new renderer's unqualified RenderPipeline name; fixed by the existing fully qualified Unity API, then restarted. Current build reached shader serialization with no C# errors. Inference compute shader import is still slow; `UiReviewShaderStripper` only applies inside the review build and ordinary builds remain unaffected. Shader progress may precede the build callback.

## Pending implementation and verification
The full runtime migration is prepared under `output/ui-prefab-library/next-source/` (28+ sources), and a direct Roslyn compile using Unity's player response file **passed with exit 0**. This is a static check, not native Play/test acceptance. These candidate files are intentionally outside Assets while the unchanged baseline is captured. After the baseline peer build and two-player recordings, copy candidates to their matching `Assets/Game/Scripts/` paths, then run native library generation and gallery generation before tests and an after build.

Candidate changes cover Line→Voting voice continuity, immediate availability of voting with indefinite participant reading, result voice overlapping the visual hold, lower floor for short spoken answers, reset of solo submission guard across runs, compact common Solo/Group/Wheel views, current bindings and RU/EN controls; MenuUi/CastleUi/AshenUi/DialogueUi factories; HUD, equipment, inspection, native voice settings with WindowRouter; Atlas text/controls and farm statuses; world hint text/keycaps; worker dialogue/subtitles; seven-item orb prototype with real model previews and confirmation/pending/receipt. None of these consumer changes has been claimed verified or complete. Several remaining checks/cleanup are noted in the active chat; inspect them before activation.

Active new source assets/helpers under Assets include the shared library runtime components, expanded native generator, gallery builder and `UiPrefabLibraryTests`. Expanded assets have **not** been generated yet (only initial 32 exist). Runtime `UiItemModelPreview` reuses mesh-only copying from EquipmentItemPreviewCache; this changes its CopyVisuals accessibility to internal. The new class still requires native visual validation. Temporary `UiNativePeerProbe`, `UiReviewAudioCapture`, editor bridge/review and shader-stripper are verification tooling and should not be published as gameplay code accidentally. Probe now supports native host/client, source start, input, screenshots, audio/frame capture and quit through explicit review flags. It is inactive in ordinary launches.

Python orchestration scripts in output prepare candidate changes; **do not re-run transforms on already transformed candidates**. `check_candidates.py` compiles them using Unity's real response file. The old `activate_dialogue.py` is not the current truth; use next-source copies, which include subsequent fixes/localization. `drive.py` targets a live editor bridge only; current batch build blocks it. A peer command driver still needs to be created for native standalone processes. All acceptance evidence except native Solo-before, binary font coverage and static candidate compile remains pending. No commits, push or PR have occurred; do not report completion.

## Environment Variables
No persistent environment changes. GIT_NO_LAZY_FETCH was used only in temporary shell processes to prefetch missing objects.

## Related Resources
- [Task](../../docs/team/tasks/nxvermind/ui-prefab-library.md)
- [Standard](../../docs/ui/prefab-standard.md)
- [Audit](../../docs/ui/prefab-library-audit.md)
- [Design notes](../../notes/01_геймдизайн.md#уровни-пейсинг-читаемость)
Import session uses command-line-only OutOfProcessPerQueue with two workers; ProjectSettings were not changed. Import-worker process arguments contain licensing identifiers: do not print, copy into evidence or commit those arguments. A baseline-lab command is queued for UiPrefabReview.OpenLab after the native bridge becomes ready.
