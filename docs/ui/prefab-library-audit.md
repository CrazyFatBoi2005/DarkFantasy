# UI prefab library — migration and verification record

Task: [ui-prefab-library](../team/tasks/nxvermind/ui-prefab-library.md). Branch: `zak/ui-prefab-library`. Base examined: `3ff3089e1`. Reference collection: 36 images in the current task, including the approved browser shop. This record distinguishes source inspection from native gameplay verification.

## Required behavior

Keep the accepted menu identity, equipment, physical inspection and illustrated Atlas. In dialogue, identify the speaker once, keep the available answers together, distinguish the local vote from the group result, and explain a disagreement at the wheel. One press reveals the current line; a later press answers. A participant who is still reading must not be forced to vote. Preserve server authority, weights, unanimous outcomes, cancellation and effect delivery.

Apply the readability and pacing guidance in [the project notes](../../notes/01_геймдизайн.md#уровни-пейсинг-читаемость): place information beside the action, remove duplicate explanation and check the actual transition, rather than treating shorter timers alone as a better experience. Exact timings remain playtest hypotheses.

## Screen inventory

| Screen | Owning source | Required states and checks | Initial implementation |
| --- | --- | --- | --- |
| Main / Play / class / room | `UI/AdaptiveMainMenu.cs`, `UI/MenuUi.cs` | RU/EN, connecting, selection, join code, back | Runtime uGUI; Departure Mono and terminal reveal |
| Settings / controls / quit | Same menu sources; `UI/ControlBindings.cs` | Volume, controls, current mappings, keyboard focus | Runtime uGUI; local element construction |
| HUD / empty hands / pickup / held item | `UI/Gameplay/GameplayHudView.cs` | Empty item section hidden; palm at reticle; primary/secondary actions | GameplayHud prefab, but children built in code |
| Microphone | Same HUD; `Voice/VoiceRuntime.cs` | Muted, signal, threshold, disconnected | HUD child widgets built in code |
| Equipment / owned list | `UI/EquipmentWindowView.cs` | Empty slot, occupied, selected, drawer, unavailable | Runtime uGUI; PT Serif equipment face |
| Shared Solo / Group conversation | `Dialogue/Group/DialoguePresenter.cs`, `SoloPanel.cs`, `GroupVotePanel.cs` | Revealing, revealed, selected, sent, accepted, waiting, chosen, closing | Runtime uGUI; Inter; duplicate explanation and phase restart |
| Legacy worker conversation | `Dialogue/WorkerDialogueView.cs` | Reveal, page advance, response, leave | Separate runtime view and page budget |
| Wheel | `Dialogue/Group/WheelView.cs` | Disagreement, spin, stopped, winner, reduced motion, cancellation | Runtime uGUI; separate lead-in, result hold and spoken choice |
| Inspection / reading / note | `Inspection/QuestSheetViewer.cs`, `InspectionWindowView.cs` | Rotate, reset, text, personal impression, back | Mixed uGUI/IMGUI; isolated model renderer |
| Farm / Intake Atlas | `Map/PlayerMapView.cs`, `MapScreenArt.cs` | Both floors, close markers, fresh lift fog, pan edges, ping | IMGUI controls over illustrated map renderer |
| Orb shop | `Castle/OrbShopMenu.cs` | Seven miniatures, selection, rotate/zoom, effect, price, balance, confirm/cancel, pending, receipt, owned | Runtime list/detail layout; approved prototype not ported |
| Sorting manifest | FranksConveyor station/manifest flow | Active shift, open/close, current arrival | Inspect runtime entry before migration |
| Voice F2 | `Voice/VoiceSettingsHud.cs` | Connecting, disconnected, devices, mute, both volumes | IMGUI scaffolding |
| World hints / keycaps | `Hints/HintWorldText.cs`, `HintWorldText.Keycaps.cs` | Current binding, visibility, distance, completion | World text and generated keycaps |
| Speech / wipe subtitles | `Dialogue/Group/DialogueSpeech.cs`, `FranksConveyor/PartyFailureCutscene.cs` | RU/EN, reveal/audio sync, safe area, end/restore | Runtime speech overlay; wipe IMGUI caption |

Source paths in the table are relative to `Assets/Game/Scripts/`. Laboratory debug controls and isolated model/map/world renderers are not substitutes for the corresponding gameplay UI.

## Findings and implemented corrections

- `DialoguePresenter.OnGroup` treats a revision change as a new NPC line. The server increments the revision from `Line` to `Voting`, so the existing line is played again when voting opens.
- `DialogueDirector.Schedule` blocks voting until `SpokenReading` expires, independently of a local reveal press. Fast readers cannot advance this phase themselves.
- The result has three consecutive presentations: unanimous banner or wheel result hold, chosen-line speech, then the next NPC line. Measure them together before changing the pacing.
- Group view repeats accepted/sent/waiting state in the counter, status, confirm button and footer. Reduced motion and cancellation occupy permanent rows.
- The wheel repeats the winning answer in its selected legend row and result text; its footer repeats cancellation and synchronization information.

## Evidence ledger

| Evidence | State |
| --- | --- |
| Current 36 reference images | Downloaded through Git LFS and inspected; historical task references, not new Play Mode proof |
| Matching native Solo before / after | Both nodes complete after the synchronous host revision fix. Baseline stalls on its second answer; 53.708 seconds observed. [Frames and measurements](evidence/2026-11-26-prefab-library/README.md). |
| Two native peers: unanimity / disagreement | Clean final Windows host/client completed both paths through production NGO RPCs, with exactly two voters and an eight-second second-reader wait. No client speech-label exception in the final run. |
| Input-to-reveal / answer-to-next / stop-to-continuation measurements | [Measured intervals and capture limitations](evidence/2026-11-26-prefab-library/README.md#dialogue-before-and-after); wheel stop to next line 4.923 → 4.004 seconds in the matching scenario. |
| Video with captured game audio | [Before](evidence/2026-11-26-prefab-library/dialogue-wheel-before.mp4) and [after](evidence/2026-11-26-prefab-library/dialogue-wheel-after.mp4); after is 26.45 seconds, H264 1080p / AAC stereo 48 kHz, non-silent game output. |
| Low/normal resolution; RU/EN; mouse/keyboard/remapping | Native 1920×1080 and 1280×720, both alphabets, mouse clicks, keyboard and F9 confirmation remap; source fonts and fallback additionally checked in Unity. This is glyph/layout coverage, not a claim that all existing content is translated. |
| Current native compilation and relevant EditMode checks | Native compilation and Windows review builds succeeded. Graphics suite: 303/305 passed, no skips; both corrected checks passed in a targeted 2/2 rerun. Later native regressions passed 15/15 and 12/12, including menu/input bounds, remapped controls, glyphs and overlay texture clipping. |
| Actual shared prefab assets and consumer coverage | Unity generated and saved 223 prefab assets plus `UiPrefabLibrary.unity`; native gallery renders both alphabets, fallback symbols, states and nested sources. Runtime coverage is recorded per screen below. |

New library source or generator code alone does not prove generation or runtime verification. The assets above were generated and saved through native Unity APIs.

## Native baseline, 26 November 2026

The Windows host/client baseline completed unanimity and disagreement with two actual participants. The Solo baseline revealed an additional confirmed bug: on a host, `SendSoloChoice` can synchronously deliver the next revision before returning. Storing the mutated revision as the answered revision blocks the second NPC answer. Capture the submitted revision before sending, and reset the guard for a new run.

The broad EditMode run crashed inside URP while the existing Castle walkthrough attempted a rendered capture (`Failed to set the active render target`, then render-pass attachment errors). It produced no result XML, so this is **not a passed test run**. A focused dialogue/UI run is being collected separately. No engine/rendering settings changes from this run belong to the UI migration.

The source-font binary audit covers eight installed font files. Departure Mono, Inter and PT Serif cover both alphabets. Inter supplies control-symbol fallback for the other text roles. None contains the old shop diamond character; currency now uses a nested icon in `Shop/Amount`. Source-file coverage and successful compilation do not replace runtime glyph and layout inspection.

Raw review recordings and logs stay under ignored `output/ui-prefab-library/`. [Curated evidence](evidence/2026-11-26-prefab-library/README.md) keeps the original baseline voice console visible and distinguishes fixtures, measurements and limitations.

## Follow-up regression checks

The graphics-enabled suite reached 303 passed out of 305 with no skipped tests. Earlier failures in remote speech labels, keycap/HUD node names and restart/snapshot fixtures have been addressed; the network fixture now waits in real time, matching the server RPC cooldown clock. The map occlusion fixture compares ray distance rather than assuming a positive world-Z direction. No authority, vote weights, purchases or rewards were replaced by UI simulation.

`DisplayCanvas` is a visual-only variant with its raycaster disabled. Both remaining checks passed in the graphics-enabled targeted rerun. A subsequent map integration rerun also passed after making the fixture wait for pending recompilation before entering Play Mode. The source corpus additionally covers fallback hand/reticle feedback, skull controls, standing clearance, dice presentation and the menu portrait text through shared prefab sources.


## Native screen review follow-up

The normal Lobby entry exposed inherited stretched-label geometry errors in menu buttons, illustrated Host/Join choices and text inputs. The adapters now use insets or explicit top-left geometry, with the illustrated title instantiated from `Text/Terminal33`. The expanded bounds regression covers Main, Play, Room and EntryClass, plus input text. F9 remapping was exercised in the Windows player: the previous Enter key leaves Main in place, F9 opens Play, and the footer displays F9. Resetting the mapping restores Enter in the regression check.

The first Atlas migration mixed Canvas labels with retained IMGUI art; native gameplay showed that the art obscured all controls. Map art textures, badges, leaders, labels and controls now share the prefab-backed overlay. The illustration and fog shader remain the same sources. Native Farm verified both floor controls and visible labels at 1080p, and fogged Intake plus actions at 720p. The overlay regression checks clipped UVs, sibling order and hiding unused entries.

A native Farm host and client started Frank through the displayed E prompt, revealed his line and retained an eight-second second-reader wait. An initial diagnostic cancelled on a changed roster after its client exited; that run is not counted as completion. A fresh two-peer rerun completed the brief, spoken answer and closing rules, ending in phase Completed on both peers. Approaching the NPC was accelerated by a temporary positioning fixture; starting, confirming, waiting and advancing used production input and RPCs. This supplements the matching laboratory recordings.

## Model and inspection regressions

Native shop inspection exposed missing catalog models: the old resolver produced seven white fallback images. Seven preview prefabs now contain the actual approved browser geometry, assigned to the equipment catalog through native authoring. All seven passed GPU visibility/transparency checks. No gameplay prefab is instantiated for a miniature, and previews do not run gameplay scripts. Prices, purchase authority, effects and rewards are unchanged.

Native inspection exposed an incorrectly anchored reading viewport. It now anchors at top left. The laboratory seal initially looked like a white fallback; rotating it and reading back its texture confirmed that it is the authored box geometry viewed head-on. No replacement art was introduced. URP previews now use the same explicit render-request path as equipment. The model/font/hints/inspection suite passed 61/62 initially; the remaining test failed on its own reflection call to a public method. After correcting the fixture, both inspection rendering/layout checks passed 2/2, with visible geometry and a transparent margin. Follow-up checks cover live binding labels and nested section visibility.

The native orb review displayed seven real models at 1080p and 720p, rotated and zoomed the selected mesh, showed no-budget and owned states, opened confirmation with one Enter, cancelled with Escape and with Enter on focused Cancel, and purchased through the production server request. The receipt reported Bought, balance 150 and Owned after a 50-cost purchase. A temporary server-only fixture bypassed corridor checks and granted 200 budget for this UI test; this is not a claim of completing the tutorial or earning that currency in play.

## Final source and native evidence

The focused inspection build succeeded with zero errors. Native R opened the door-issued note at 720p with its original drawing, readable title and separate impression. Native remapping displays RMB/F9/Q without reconstructing the view. The empty document section is hidden as a whole, and the title wrapper fills its framed panel. The final graphics-enabled run after removing the five temporary drivers passed 7/7. An earlier targeted acceptance run passed 16/16 and section regressions passed 2/2. [Run summaries and evidence](evidence/2026-11-26-prefab-library/README.md).

Native empty hands hide the item section. Intake exploration at the manifest desk displays the illustration, fog boundary, local marker, station label and controls. This lower-floor pass used a clearly scoped active-shift/positioning fixture. The original party-failure art and subtitle render together. Temporary recording, session bridge, audio capture and shader-stripping scripts are excluded from the PR, along with raw frames, builds and private logs.

The requested follow-up now covers aimed manifest activation, species/pen editing, rejected submission and720p F10 hints; a fresh campaign before/after a production E lift trip;16 corner/zoom/floor combinations with remapped pan; and the targeted pickup palm followed by an ordinary E pickup. [Frames, sanitized assertions and fixture boundaries](evidence/2026-11-26-prefab-library/README.md#completed-follow-up-checks). No new production bug was confirmed. Atlas events use the real native controller with no direct center/zoom mutation; physical desktop drag was unavailable. Temporary verification transport, capture and shader-stripping sources remain excluded.

After the accidental merge of PR116, main was restored to its exact pre-merge tree by59be3044b. The complete feature is reapplied in codex/ui-prefab-library-review for a new human review. Source media has scoped LFS exceptions; PR display now uses native private GitHub attachments after repository links failed again for the user. Online Relay and a complete two-player failure/checkpoint cycle remain unverified in this UI pass. No complete campaign or full resolution/language/device/state matrix is claimed. Human visual acceptance and merge remain with Stavr.

The clean follow-up map/library/HUD run passed41/42, with the remaining Play fixture initially interrupted by status-file I/O and then found to resume before Awake under fast Play settings. The isolated fixture now waits for actual Play initialization and its corrected targeted rerun passed1/1. Runtime HUD source is unchanged; failed attempts are preserved in the evidence summary.

## Style correction after user rejection — 27 November 2026

The user rejected the fonts and colours of the 26 November candidate and directed reuse of already approved scenes. That evidence is historical, not an approved style. Root AGENTS.md now routes every UI task through [visual-standard.md](visual-standard.md), also linked from the older font catalogue and UI context. Shared roles inherit the actual GameplayHud Departure Mono/ink/panel, cloth keeps PT Serif, and the shop heading uses the existing world-hint EN/RU source faces. Bundled glyph fallback keeps the authored typeface. Baked panels no longer receive a second dark RGB tint; decorative focus frames ignore layout/raycast. The wheel uses existing neutrals and chooses contrasting label ink. The new shared WorldHeading brings the library to224 assets.

[New native comparisons, game-audio video, fixtures and limitations](evidence/2026-11-27-style/README.md). Clean graphics-enabled tests after removing six temporary helpers passed32/32. Native review build passed with0errors; AI inference compute kernels were excluded temporarily, so no full release build is claimed. Solo, disagreement and unanimity completed on two real local peers with an8-second second-reader wait. Shop confirmation/cancel/purchase, EN/RU720p, note reading720p and approved HUD/equipment/Atlas sources were inspected. This remains a candidate in draft PR117, pending Stavr's visual review and merge.
