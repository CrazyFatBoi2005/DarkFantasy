# General noise events and laboratory — 2026-11-07

Development branch: codex/farm-noise. Copied into the main checkout at the user’s request. Laboratory scene: Assets/Game/Scenes/Tests/NoiseLab.unity. No integration with specific NPCs.

## Implemented
NoiseGate normalizes and smooths level, applies sustained threshold and hysteresis. One event per sustained crossing, rearmed by silence: provisional rule.
NoiseLab provides synthetic RMS input, microphone permission request, device selection/restart, sequential 20ms capture windows including ring wrap and channel-aware RMS, disconnect feedback, and three-second background calibration. Calibration uses the 90th percentile plus margin, suppresses noise events and resets the gate. Ceiling expands if needed; all balance values remain hypotheses. No audio playback or disk recording.
NoiseNetworkRelay uses NGO reliable named messages. Client sends sequence and intensity only. Server validates finite range, sequence, interval and connected player; derives position from server PlayerObject, time from server clock and identity from transport sender. Disconnect clears sender state. Audio is not transmitted by this subsystem. Server validation cannot prove the client actually heard a sound.

## Run
Open the main DarkFantasy checkout in Unity 6000.5.10f1. Open Assets/Game/Scenes/Tests/NoiseLab.unity, enter Play. Alternatively Dark Fantasy → Labs → New Noise Lab generates a new scene with a new GUID. Slider represents raw RMS, so the default ceiling .15 reaches full normalized level. Press Calibrate while quiet; then raise input. The bar shows current level and threshold.
Start microphone explicitly, grant permission, choose a device and restart when needed. Synthetic input remains available without permission. Start host or connect a second instance to host address on UDP port 7789; the server shows accepted/rejected counts. Laboratory networking disables automatic game lobby and voice bootstrap locally, so it does not join Vivox.

## General event contracts
NoiseChannel is an instance component, not a static global: scenes/tests can own separate channels. NoiseEvent contains NoiseKind, source identity, world position, timestamp and normalized intensity. Invalid values are rejected at the channel boundary.

Sources call Submit; adapters validate/route and call Confirm; subscribers listen to Confirmed. Confirmation never submits again. Authoritative simulation can directly call Confirm without any microphone or networking component. If using Submit, install a routing adapter: NoiseNetworkRelay confirms offline, sends microphone requests to the server, and confirms world sources only on the server. Confirm is a trusted in-process API, not a client RPC. Network-confirmed events are consumed on the server, not automatically broadcast to clients.

NoiseEmitter is reusable on steps, impacts, creatures, mechanisms or Other sources; Configure binds a channel and category, Emit uses the source transform and configured intensity. In gameplay, invoke it from the authoritative action/collision/animation system. Laboratory buttons simulate these triggers; no real footstep or collision integration is claimed.

NoiseLab remains the microphone/synthetic capture adapter. Its old NoiseRaised event remains local feedback compatibility; general consumers use NoiseChannel.Confirmed. NoiseNetworkRelay.ServerNoiseRaised remains compatibility for accepted server events.

NoiseListener demonstrates independent category/intensity filtering and lifecycle-safe subscription. The laboratory contains an all-events journal, impact-only listener and loud-event monitor. Toggle a listener off/on to check detach/reattach without duplicated calls. There are four world-source buttons with distinct world positions plus the microphone. No specific NPC or AI dependency exists.

Client microphone packets remain sequence+intensity only; the server assigns category/identity/position/time. World sounds are emitted by server simulation: clients cannot choose arbitrary world source identity or position. Dedicated-server simulation may also publish trusted events directly through the channel.

## Remaining product integration
Game-specific producers and reactions, production UI, no-microphone gameplay fallback, long-noise retrigger policy and acoustic occlusion remain separate. No Frank integration is planned for this subsystem. Physical microphone permissions, speakers and Vivox simultaneous capture require device testing. Calibration values are session-local and should be remeasured after device or gain changes.

## Voice audit — confirmed from current source
1. VivoxVoiceService joins fixed darkfantasy-dev group channel. Separate game sessions can share voice. Replace with session-scoped channel identity and lifecycle tied to the lobby.
2. Connect awaits initialization/login/join without cancellation or generation checks. OnDestroy unsubscribes only when IsConnected is true. Destruction during connect can leave subscriptions and a late join alive. Serialize lifecycle, invalidate pending operations, always unsubscribe and explicitly leave the owned channel.
3. VoiceRuntime exposes concrete VivoxVoiceService despite IVoiceService abstraction. HUD also calls global Vivox directly. Route state/device operations through a stable service API.
4. PlayerVoiceReady/PlayerVoiceLost have no consumers under Assets/Game. Taps remain children of the service, with no player/head mapping. Add authenticated player mapping, head/skull attachment, distance curves and participant cleanup. Do not infer wall occlusion is already supported.
5. ZombieVoiceChain applies distortion, chorus and reverb unconditionally; no per-player intelligibility/accessibility setting. Tune in a multi-speaker playtest and provide independent voice volume and effects strength.
6. VoiceSettingsHud stores device names, starts asynchronous selection without awaiting errors, and restores mute after connection. Apply mute before transmission where supported, await device changes, surface failure and recover when devices disappear.
7. ZombieVoiceMicTest plays microphone through speakers, waits indefinitely for capture and ends default capture on destroy. Keep it developer-only, add timeout/ownership checks and avoid simultaneous independent capture consumers.

## Proposed shipping behavior, not approved decisions
A clear microphone meter and short calibration should make the danger predictable. Keep capture permission, voice transmission mute/PTT and gameplay sensing explicit and distinguishable in settings. Offer a deliberate no-microphone interaction fallback; do not secretly punish denied permission. Final input-sharing design must test Unity microphone capture alongside Vivox on supported platforms. Speaker echo suppression needs real device testing; no claim that the current lab eliminates acoustic feedback from game audio. Proximity, dead-player voice, walls and skeleton voice debuff require separate design decisions.

Priorities: session isolation and lifecycle first; identity/spatial attachment second; device recovery and privacy-visible controls third; effects and accessibility polish after intelligibility testing.

## Verification — 2026-11-07
Unity 6000.5.10f1 batch mode completed compilation and generated NoiseLab.unity/NoiseLabPlayer.prefab in this isolated checkout. No C# compile errors. Targeted Unity Test Runner run: 6 passed, 0 failed, 0 skipped; XML at output/noise-validation/results.xml. Includes EditMode rules/calibration tests and an EnterPlayMode host integration test exercising the NGO named-message path, server identity and position. This is host loopback, not a separate remote client. Full project suite was not run. Headless graphics warnings are not visual acceptance. Physical microphone, permission dialogs, hot swap, speakers and Vivox coexistence remain unverified.

Unity automatically registered the lab player prefab in Assets/DefaultNetworkPrefabs.asset; that single additive registration is retained for network spawning. Unrelated automatic ProjectSettings define change was restored to its original value.

## Generalization verification — 2026-11-07
Rebuilt the owned NoiseLab.unity with four emitters and three listeners through Unity editor APIs. Unity compilation succeeded. Latest targeted run: **10 passed / 0 failed / 0 skipped**, including Play Mode subscriber lifecycle, offline routing and network-host microphone plus four world sources. XML: output/noise-validation/common-results.xml. First run had two incorrectly EditMode lifecycle tests; these were moved to actual Play Mode and the complete targeted set rerun successfully. Remote two-process and physical microphone limitations above still apply. No Frank integration belongs to this system.

## Main checkout transfer
Copied the lab scene, player prefab, runtime scripts, editor generator and tests with their original GUIDs into /Users/1nternetdirector/Unity/DarkFantasy at the user’s explicit request. No existing files were overwritten during transfer. Unity MCP was unavailable, so no additional compilation or test run is claimed in the main checkout. The ten-test result above belongs to the isolated development checkout. NGO may auto-register the lab player prefab on import; the original shared prefab registry was not overwritten.

## Main checkout verification — 2026-11-07
Unity 6000.5.10f1 compiled the main checkout and ran all 10 targeted noise tests: 10 passed, 0 failed, 0 skipped. Result: output/noise-validation/main-results.xml. Includes Play Mode lifecycle and host transport tests. Opened NoiseLab.unity in the main interactive Unity Editor and verified its active-scene path and window title. Temporary scene-opening helper removed. Existing unrelated compiler warnings and Unity AI subscription messages are not noise test failures. Physical audio and two separate computers remain untested.

## Scene opening recheck
Added Dark Fantasy/Labs/Open Noise Lab to open the existing scene, preserving modified scenes through Unity’s save prompt. Reopened in the main interactive editor: 0 missing scripts, 4 world emitters, 3 listeners, 1 channel, 1 microphone adapter. Verified active window path NoiseLab.unity. This is a scene inspection, not a rerun of the test suite.

## Acceptance and feature review — 2026-11-07
User confirmed laboratory works and accepted adding the general system to the main project. Runtime/editor assets and tests are present in main; no specific NPC integration. Review covered producer/consumer boundaries, numeric validation, network identity/position ownership, subscription lifetime, microphone/calibration lifecycle and hot paths. Fixed confirmed first-frame network startup event loss by ensuring registration before sending; outgoing sequence no longer resets when the adapter detaches. Added startup-event regression assertion. Unity compile and 10/10 targeted tests passed in isolated development checkout with the same corrected relay/test (output/noise-validation/review-results.xml copied to main). Main editor was running another scene; not interrupted. Main had already passed 10/10 before this fix and will compile it after Play ends. No performance speedup claimed; remaining device/remote-client limits remain above. No commits, pushes or merges performed.
