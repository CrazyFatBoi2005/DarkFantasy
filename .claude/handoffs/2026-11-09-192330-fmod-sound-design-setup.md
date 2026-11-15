# Handoff: FMOD authoring setup and pending Unity integration

## Session Metadata
- Date: 2026-11-09, Asia/Qyzylorda.
- Project: C:/Users/zakor/.codex/worktrees/sound-design/Dark fantasy.
- Branch: codex/sound-design, base/HEAD 9bee133972536d0c86c2b69a38dc1fb9d5a385d7.
- Goal: configure FMOD and the audio directory structure so sounds can be authored, added and pushed in the Sound Design branch.
- Work is not fully complete: the official FMOD for Unity package is still required. No implementation commit or push has been made in this setup task.

## Current State Summary
FMOD Studio 2.03.15 is installed and its CLI works. A real clean Studio project was generated through the official scripting API, with a Master bank, SFX bank and a diagnostic event. Desktop banks were built successfully, then copied to the final sound-design worktree and successfully rebuilt there. Git LFS and ignore rules are configured for audio authoring. Unity integration is pending the official 2.03.15 unitypackage; do not report Play Mode or integration as verified.

## Important Context
The original shared checkout remains on codex/project-snapshot-2026-11-05 with unrelated UI/gameplay changes preserved. All new setup changes are in this separate Git worktree. The managed create_worktree tool created it but failed registration after a stalled AGENTS.override.md scan; the scan was stopped, and attach_worktree rejected the resulting ownerless attachment. It is not attached to this chat in the app. Its creation is verified by the create operation, git worktree list and final branch selection. Use explicit paths with git -C; do not switch or clean the original checkout.

Herdr is not installed. The current checkout's AGENTS.md and team instructions were read. No CodeGraph index exists. The session-handoff CREATE scaffold ran from this project directory and this document replaces its placeholders.

The user is downloading official packages. Only the signed Studio installer was found in Downloads; it was installed after verifying Firelight Technologies' valid Authenticode signature. The user reported msedge.exe exception 0x80000003 while downloading the Unity package. Google Chrome is installed and was launched to the official FMOD download page as an alternative. Do not automate authentication or assume the package downloaded. Browser/computer-use helpers timed out. Public Unity registry metadata exists for package 2.3.14, but downloading it requires authentication; no package dependency was added as a workaround.

## Architecture Overview
- Audio/FMOD/DarkFantasyAudio: authored fspro, Assets and Metadata; outside Unity Assets.
- Audio/Build/Desktop: canonical, versioned Master.bank, Master.strings.bank and SFX.bank. Integration should copy these to StreamingAssets as generated files.
- Audio/Sources/CREDITS.md: source and license records.
- Audio/Tools/build-banks.ps1: official CLI build and required-bank checks, including rejection of unresolved LFS pointers.
- Audio/Build/GUIDs.txt: generated event and bank identifier export.

Only event:/Setup/SmokeTest is present. It is a 2D diagnostic event in SFX using the existing StoneImpact.wav copied from the original project; source and imported SHA-256 match. It does not replace gameplay sounds or imply approval of a new sound selection. Late metal A, Flesh C, Torch/Burn and sheep sounds are still unavailable on this device.

## Critical Files
- Audio/README.md: quick start, target configuration and accurate integration status.
- Audio/FMOD/DarkFantasyAudio/DarkFantasyAudio.fspro: real Studio project.
- Audio/FMOD/DarkFantasyAudio/Metadata/Workspace.xml: relative bank path ../../Build.
- Audio/Sources/CREDITS.md: diagnostic clip provenance, no invented CC0 designation.
- Audio/Tools/build-banks.ps1: accepts an optional FMOD CLI location.
- .gitattributes and .gitignore: audio and cache rules.

## Files Modified
Modified .gitattributes and .gitignore; added Audio with the project, one diagnostic WAV, generated banks/GUID export, README, credits and build script; added this handoff. Nothing under Unity Assets, Packages or ProjectSettings was changed in this setup task. The 43-track audition workbench remains in the original checkout and is not copied into this branch.

## Decisions Made
- Pin the intended Studio/integration pair to 2.03.15 to match prior work.
- Share original Studio assets/metadata plus canonical Desktop banks so teammates can run audio without installing Studio.
- Keep WAV/OGG using existing LFS rules; add bank/fsb/flac LFS rules and text/LF rules for fspro and Metadata XML.
- Ignore Studio cache/user/unsaved directories, Unity FMOD cache and generated StreamingAssets bank copies. Do not ignore canonical Audio/Build banks.
- Use a separate diagnostic event for verification; preserve existing game audio.

## Validation Performed
- FMOD CLI reports 2.03.15; Studio installer signature valid.
- Studio project loads and saves through official API; bank build succeeds.
- Build script succeeds again at the final worktree path and confirms Master, Master.strings and SFX are real nonempty bank data.
- GUID export contains event:/Setup/SmokeTest and all three banks.
- All 20 FMOD Metadata XML files parse; build PowerShell script has zero parser errors.
- git check-attr confirms LFS for WAV/bank and ordinary LF text for fspro/XML.
- git check-ignore confirms caches and generated bank copies are ignored; canonical banks are not ignored.
- git diff --check for tracked config edits passed, with ordinary LF/CRLF conversion warnings only.
- Unity compilation, Unity MCP, EditMode/PlayMode and subjective listening were not performed. The Unity plugin is not yet installed.

## Immediate Next Steps
1. Obtain the user's official FMOD for Unity 2.03.15 unitypackage path, using Chrome if Edge still crashes.
2. Hydrate necessary LFS assets in this worktree: the managed checkout was created with smudge disabled. Prefer git lfs checkout for locally cached files, then pull required missing objects. Do not import unresolved pointer files as real assets.
3. Open this worktree in Unity 6000.5.10f1. Use the Unity MCP workflow where available, import the official plugin, set Single Platform Build / Audio/Build/Desktop and Streaming Assets, preserve Unity AudioSource usage and existing scene state.
4. Check compilation, Event Browser, runtime bank loading and the diagnostic event in an isolated test; report actual checks only. Follow the existing editor skill and preserve .meta files.
5. After integration, update Audio/README.md status, review only audio setup changes, and commit/push when authorized. Current remote branch still points to its baseline main commit.

## Blockers and Deferred Work
The official Unity package has not arrived. Its website download requires user authentication, and the user's Edge download crashed. Missing previous-device selected sounds remain a separate transfer task. Do not replace them with the diagnostic sound or describe all candidates as approved.

## Assumptions Made
Desktop is the initial bank platform because this workstation and intended Unity editor are Windows. Platform-specific bank strategies may be added later. No audio balance or gameplay rules were changed.

## Potential Gotchas
FMOD ManagedObject ToMany relationships must use event.relationships.banks.add(bank); direct assignment or event.banks.add is invalid. The successful final project uses the correct API. The CLI can create a blank project with a script and studio.project.save(path), but new-project save creates a named subfolder; only the resulting real project data were copied to the final canonical path. Do not copy the one-off nested staging folder or demo sounds. The Audio/README gives the final paths.

Full-project Git scans in this environment were slow. Temporary per-process LFS overrides were used only for scaffold metadata collection; persistent filter configuration was not changed. Use explicit targeted path checks and preserve unrelated changes.

## Environment State
The official installer remains in the user's Downloads. FMOD Studio is installed under C:/Program Files/FMOD SoundSystem/FMOD Studio 2.03.15. The original workbench server was started earlier on localhost:8766; verify it before relying on it. No credentials or personal MCP configuration were copied. Setup scripts and an unpacked official example used as a schema reference remain under the original checkout's ignored .utmp; the final project contains no example audio.

## Related Resources
- https://www.fmod.com/docs/2.03/unity/user-guide.html#using-source-control
- https://www.fmod.com/docs/2.03/studio/using-source-control.html
- https://www.fmod.com/docs/2.03/studio/advanced-topics.html#fmod-studio-command-line-tool
