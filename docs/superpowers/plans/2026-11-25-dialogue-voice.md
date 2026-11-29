# Dialogue Voice Implementation Plan

**Goal** — Reveal spoken dialogue one character at a time with a voice per character and a tempo per line.

**Architecture** — Build one Unicode reveal timeline that also schedules the synthesized audio. The client presenter owns playback and consumes reveal input before processing choices. Subtitle queues use the same player for closing lines and hints with no recorded audio.

**Tech stack** — Unity 6, uGUI, Netcode for GameObjects, Unity Test Framework.

- Implement the timeline and editable voice profiles in `Assets/Game/Scripts/Dialogue/Group/`. Check timed pauses, grapheme boundaries, tempo scaling and the deadline for revealing a full line.
- Pass optional `voice_speed` from `DialogueGraph.cs` into the existing group and solo messages. Zero and omitted values use the profile default.
- Connect `DialoguePresenter`, both dialogue panels, the winning group label and the subtitle overlay. Keep an NPC line alive across voting snapshots, finish it on one local reveal input, and clean up the clip when leaving the line.
- Check network and UI regressions in the existing Edit Mode suites. Capture the existing Dialogue Lab during reveal and after opening the full text.
