# Native UI review · 26 November 2026

[Repeat review PR117](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/117). Repeat review branch: `codex/ui-prefab-library-review`. PR116 was accidentally merged and reverted by commit59be3044b; this branch reapplies the complete UI work on top of that revert, preserving the original branch. [Task](../../../team/tasks/nxvermind/ui-prefab-library.md), [migration inventory](../../prefab-library-audit.md), [shared sources](../../shared-library.md).

## Dialogue before and after

These are real Windows players, using the same authored GroupDialogueLab conversations before and after the change. The group recording uses two independent NGO peers, not injected vote snapshots. A second participant deliberately waits eight seconds before voting; the first vote does not advance the conversation. Unanimity and disagreement both complete on host and client. A separate Solo run completes both answers; the baseline stalls on its second answer.

- [Before video with game audio](dialogue-wheel-before.mp4): first eight seconds of Solo, followed by the baseline disagreement. The original development voice console remains visible in some baseline frames.
- [After video with game audio](dialogue-wheel-after.mp4): complete short Solo and disagreement. Game output was captured as PCM and encoded as AAC; the microphone was muted through the normal F2 control during capture, then restored. The final two-peer run reported Connected on both clients and no speech-label exception.
- [Recorded timings](timings.json), in seconds. Values are observations of this scenario, not a universal latency guarantee.

| Interval | Before | After |
| --- | ---: | ---: |
| Solo confirm → fully revealed text | 0.086 | 0.142 |
| Solo answer → next NPC line | 2.142 | 1.883 |
| Unanimous last vote → next NPC line | 5.500 | 4.474 |
| Disagreement last vote → next NPC line | 8.123 | 7.204 |
| Wheel stop → next NPC line | 4.923 | 4.004 |

The Solo baseline remained blocked for 53.708 observed seconds after its second answer. The corrected run ended 1.394 seconds after that answer. Reveal times are sampled input-to-frame measurements; they do not demonstrate a reveal-speed improvement. Group transitions use the recorded server timeline. Capture targets 15 images per second with actual timestamps, so frame intervals vary. An Editor build ran alongside the after capture: the initial unanimous line took 2.814 seconds to reach choices; the later disagreement took 0.111 seconds, compared with about 6.75 seconds in both baselines. This resource contention limits a performance comparison. Reader time and synthesizer duration remain part of the measured intervals.

| State | Before | After |
| --- | --- | --- |
| Solo, revealed | ![Before Solo](before/solo.png) | ![After Solo](after/solo.png) |
| Group choices | ![Before choices](before/group.png) | ![After choices](after/group.png) |
| Wheel spinning | ![Before wheel](before/wheel.png) | ![After wheel](after/wheel.png) |
| Group result | ![Before result](before/result.png) | ![After result](after/result.png) |

The stopped wheel retains one highlighted answer and the selected speaker. The [client result](after/result-client.png) was captured after layout settled; an earlier capture taken during the transition is excluded. The source answer, local vote, waiting participants and group result remain distinct. First confirm reveals, later confirm answers. Opening the pause menu does not submit; holding cancel cancels both peers. Reduced motion and [1280×720 Russian text](after/dialogue-720-ru.png) were exercised separately.

## Other native screens

The evidence uses native rendering, including the shared-prefab gallery with both alphabets and fallback symbols. Screen-specific coverage and remaining gaps are recorded in the [audit](../../prefab-library-audit.md). Temporary recording drivers, raw frames, diagnostic logs and generated players are excluded from the change.

| Native screen | Evidence |
| --- | --- |
| Shared sources, RU/EN and symbols | [Prefab gallery](after/prefab-gallery.png) |
| Terminal menu / Host / class | [Main 720p](after/menu-720.png), [Play 720p](after/play-720.png), [RU class 720p](after/class-ru-720.png) |
| Settings and current confirmation binding | [Settings](after/settings.png), [F9 remap](after/remapped-menu.png) |
| Cloth equipment | [720p](after/equipment-720.png) |
| Illustrated Atlas | [Surface](after/atlas-surface.png), [unvisited Intake 720p](after/atlas-intake-720-ru.png) |
| F2 voice and mute | [Connected](after/voice.png), [microphone off](after/microphone-off.png) |
| Seven-model orb shop | [All models](after/shop-seven.png), [confirmation](after/shop-confirm.png), [receipt / owned](after/shop-receipt.png), [RU 720p](after/shop-ru-720.png) |
| Physical inspection and issued note | [Rotated item](after/inspection-item.png), [live remapping](after/inspection-remapped.png), [note and impression at 720p](after/inspection-note-720.png) |
| Empty hands | [Item section hidden](after/empty-hands.png) |
| Lower-floor exploration | [Intake at the manifest desk](after/atlas-intake-explored.png) |
| Party failure | [Native art and subtitle](after/wipe.png) |

The shop UI fixture bypasses corridor checks and supplies 200 Favor. It does not award tutorial completion. Selection, confirmation, cancellation, authoritative purchase and inventory receipt use production code. The no-budget state was captured before granting the fixture budget. All seven thumbnails render actual approved mesh geometry; the selected viewport supports rotation and zoom.

[Automated run summaries](test-results.json) retain the initial failures and corrected reruns. Counts overlap between runs and must not be added as unique tests. The large graphics suite passed 303/305, followed by the two corrected checks passing 2/2. Later targeted runs passed 15/15, 12/12 and 16/16. Inspection section checks passed 2/2. After removing all five temporary drivers, the final shared-source and inspection checks passed **7/7**, including title bounds and live keycaps. No skipped tests in these recorded runs. The complete review build succeeded with eight inherited missing-ASCII-prefab messages; the final focused inspection build succeeded with zero errors.

The clean-source follow-up ran42 map/library/HUD cases:41 passed, one was interrupted by WatcherMotionLab status-file I/O on entering Play Mode. A serial rerun exposed the HUD fixture resuming before runtime Awake. The fixture now waits for recompilation, starts an empty scene, respects the current domain-reload option and waits for actual Play initialization. Its final targeted rerun passed **1/1**. Earlier failed attempts remain in test-results.json; these are overlapping runs, not additional unique cases. Runtime HUD code was unchanged.

## Completed follow-up checks

[Sanitized assertions and input method](remaining-checks.json) record all four requested follow-up checks. No new production defect was confirmed in this pass.

| Check | Native evidence and result |
| --- | --- |
| Manifest | [Aimed desk/editor](after/manifest-editor.png), [changed species and pen](after/manifest-changed.png), [rejected submission remains correctable](after/manifest-rejected.png), [F10 remapping at720p](after/manifest-remap-720.png). Normal arrow and E input uses the production controller. |
| Fresh fog | [Before the trip](after/atlas-fresh-before.png) and [after landing](after/atlas-fresh-after.png). A new disposable campaign has zero lower-floor reveal circles before the trip, then one12m circle near the lift. Ordinary in-cabin E starts the production lift request; the player arrives alive with100 health. |
| Atlas edges | [Surface boundary](after/atlas-edge-surface.png), [Intake boundary](after/atlas-edge-intake.png), [remapped pan](after/atlas-pan-remapped.png), [720p](after/atlas-edge-720.png). All four corners at1× and8× on both floors:16 combinations; seven controls stay inside the viewport and labels fit. |
| Pickup palm | [Targeted Ring lantern](after/pickup-palm.png), [held after ordinary E](after/pickup-held.png). The palm replaces the plus; after pickup it disappears and the held section is shown. Empty hands remain covered by the earlier native frame and regression. |

The manifest uses an active-shift fixture. The lift fixture marks the flock checkpoint Delivered and positions the player inside the upper cabin; it gives no delivery rewards. The trip itself uses the ordinary aimed lever and production server route. These are UI checks, not a full flock/sorting playthrough.

Atlas boundary input is delivered as native Unity GUI events to the actual map controller, after GUI-matrix projection, with no direct center/zoom assignments. The first temporary transport lost its injected drag delta during reprojection; only that excluded verification transport was corrected. Physical desktop dragging was not exercised because desktop automation stopped on URL verification. The rendered boundary, fog isolation, current bindings and controls are checked; this is not a claim that every physical device was exercised.

Review PNGs and MP4s in this evidence directory are stored as ordinary Git binary files. The PR embeds use repository-relative `../blob/<commit>/...png?raw=true`, following [GitHub’s documented private-repository image format](https://docs.github.com/en/get-started/writing-on-github/getting-started-with-writing-and-formatting-on-github/basic-writing-and-formatting-syntax#images). They replace the broken absolute media.githubusercontent.com links. No public repository or external image host is used. Browser visual verification was unavailable. GitHub API verified15 rendered image tags, all using github.com repository links, and exact source-byte hashes for all15 images and both videos. [Sanitized verification](pr-media-check.json).

Online Relay joining, a complete two-player failure/checkpoint cycle and every device/language/state combination were not rerun. These remain verification limits, not claimed passes.

Human visual acceptance and final merge remain with Stavr. The 1.2-second minimum for a short spoken group answer remains a playtest hypothesis; neither the recording nor automated tests establishes final balance.
