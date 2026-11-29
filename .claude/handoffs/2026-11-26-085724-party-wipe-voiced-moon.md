# Party wipe · voiced red moon

## Current State Summary

The user found the static red moon too slow and asked to restore the original lines with the project's dialogue synthesizer. The revision is in PR #114 for review. The party wipe runs on the farm and ends at 8.6 seconds. The preceding menu and microphone changes belong to the same open review. Do not merge without team approval.

## Important Context

The wording was recovered from the previous English cutscene in ef231cbb5. The accepted visual subject is a red moon with an eye. The proposed choreography uses the Necromancer timbre, a snapped thread and a dive into the pupil. The user rejected the fade-in pupil on the first cut. The revised eye is awaiting visual review. The two lines remain readable even at zero dialogue volume. The scene ducks world audio and applies the previously active master volume to the synthesized voice.

## Architecture Overview

ConveyorLevel.Checkpoints schedules the shared start and performs server rollback under blackout. PartyFailureCutscene owns local visuals, the input lease and two dialogue cues. It uses DialogueVoicePlayer's reveal clock, gain and optional timeline offset. Existing group and solo dialogue callers use the original defaults.

## Critical Files

- Assets/Game/Scripts/FranksConveyor/PartyFailureCutscene.cs
- Assets/Game/Resources/PartyFailure/RedMoon.shader
- Assets/Game/Scripts/Dialogue/Group/DialogueVoicePlayer.cs
- docs/game-design/party-failure-cutscene.md
- docs/validation/menu-mic/party-failure.mp4 and wipe-comparison.jpg

## Decisions Made

Use the exact historical English lines. Keep the round moon, opening into a pupil, and the existing impact clip. Display a single caption at a time; the typewriter uses the same synthesized sound clock. Restore control together with farm audio after the final approach.

## Verification

Play Mode in FranksConveyor recorded the actual Game View and stereo AudioListener mix. The solo player died through TryDie, the sequence played both generated voice clips, and the actor returned alive. The final video runs for 12 seconds including gameplay. All 29 focused dialogue, farm checkpoint and Conveyor EditMode checks passed.

The built macOS player passed normal and client-interrupted wipes in two independent processes, both windowed and GPU-enabled batch. Both peers retained control with one survivor, saw one wipe on the final death, and revived at the checkpoint. One earlier windowed client failed the timing assertion; this did not repeat. A null-graphics build run cannot exercise this visual probe. All three PR comparison images and the edited MP4 were retrieved from GitHub and matched the originals.

### Eye opening revision

The previous shader blended the entire pupil into a visible disc between 2.7 and 4.3 seconds. The revised iris texture contains the pupil from frame one. The two halves of an authored closed-lid texture slide apart over the iris and veined sclera; the gaze moves beneath the same aperture. All three textures are loaded by the existing PartyFailureCutscene. Captured a fresh solo run in FranksConveyor from the last death through checkpoint return at 1280×720, with game audio. Compare the strips in docs/validation/menu-mic/eye-opening.jpg. The two-player runs above belong to the preceding cut.

### Sound revision

The user requested a stronger eye effect and specifically asked to try FUN SFX. A local 12-second audition places a 1.46-second excerpt from its cinematic whoosh collection over the previous Unity recording. The catalogue marks its recordings as rights-unverified. The version in PR #114 uses the project's existing impact, wood, mud, stone and intake bell, plus original procedural layers authored with procedural-sfx. The game plays MoonEyeSequence against the cutscene clock; DialogueVoicePlayer still supplies both spoken cues. The updated party-failure.mp4 is a fresh 720p solo Play Mode recording of the stereo listener until checkpoint return.

### Chamber revision

The user wants the enormous eye to feel like an encounter in a huge enclosed room. The hall and the eye now enter the local Watcher camera before its normal pixel presentation. Distant columns frame the eyelids, which approach faster than the hall. A restrained image shake follows the first exhale and final approach; dialogue stays stationary. The stereo score adds two breaths, reflected drops, a steady bass fundamental and a 4.25–7.29 s sweep tied to the push. The earlier capture showed the farm raven aura over the iris; the cinematic now writes depth. The new solo capture includes the checkpoint return. The standalone checks above predate this revision.

## Potential Gotchas

In the Herdr checkout Unity generated unrelated asset and settings changes, recovery scene files, and tool outputs during capture/build. Keep them out of the review and inspect them before post-merge cleanup. The presentation should use the network clock even for delayed participants, while rollback and death authority stay on the server.

## Immediate Next Steps

Review the 720p recording with sound, especially the reading hold after each line and the cut back to the checkpoint. The team owns the merge decision for PR #114. After integration, check the local checkout for Unity-generated work before Herdr cleanup.
