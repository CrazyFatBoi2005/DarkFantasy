# Immersive dice check prototype — 2026-11-04

## Delivered

Reusable `Assets/Game/Scripts/Checks/ImmersiveDiceCheck.cs`; local demonstration `DiceCheckDemo.cs`; idempotent editor builder `Assets/Game/Editor/ImmersiveDiceCheckSetup.cs`; four focused test methods in `Assets/Game/Editor/Tests/ImmersiveDiceCheckTests.cs`.

Saved scene: `Assets/Game/Scenes/Tests/ImmersiveDiceCheckLab.unity`. Menu: **Dark Fantasy → Checks → Open Dice Check Lab**, Play, click the roll button or press Space. Select one of six characteristics. The existing PlayerCharacteristics.Check computes the outcome once, using current class/equipment rules and relevant context. Initial class is the existing Mage asset when available. This is a local laboratory, not the farm quest.

Sequence: lids close → original characteristic icon and animated d20 on black → natural die, modifier, total, DC and success/failure → eyes reopen. Timing is serialized. During rolling the thought asks the zombie to concentrate. No copied BG3 artwork, no voice recording, no character facial animation. `StrainChanged` provides a future body-animation hook; the lab does not contain an animated zombie body.

## API and limits

`TryPresent(stat, resolvedResult, completion)` accepts a previously resolved outcome; it never rolls dice. Demo randomness is local and explicitly not authoritative. Current dice arithmetic is reused, including advantage/disadvantage and no special natural 1/20 outcomes.

Input readers are configured explicitly via serialized array / SetInputReaders; their previous enabled state and cursor state are restored. Networking and physics must not be included in that array. The component is not automatically installed on NetPlayer and does not independently enforce owner identity. A production caller must attach/open it only for the local owner and have the server validate/resolve the gameplay action first.

Esc advances to reopening, not a reroll. Cancel/disable delivers the already committed result after restoring input, once. Reentrant event listeners cannot overwrite the previous callback's result. Caller must not interpret cancel as refund or authorize another attempt. On teardown, callbacks must tolerate destroyed world targets. No game time pause occurs. Input interruption by other concurrent overlays still needs a shared input arbitration system before production integration.

## Actual verification

- Unity refresh compiled the new runtime/editor scripts; execute_code resolved their actual loaded types. Console query after final direct tests returned zero errors.
- Four focused test methods passed when directly invoked inside the Unity Editor: phase/eyelid sequence, cleanup and committed outcome delivery, reuse of provided advantage result, and reentrant follow-up check preserving previous completion.
- Test Runner jobs reported initialization timeouts despite later writing XML. Earlier XML recorded 3/4 passing; failure was a test harness `SendMessage` call asserting on a non-running EditMode MonoBehaviour. Replaced that call with direct reflection invocation of the lifecycle method; reran all four methods directly successfully. **Do not report a green final Test Runner run.** No broad suite was run.
- Play Mode presentation was exercised and result captured: [charisma-result.png](../../output/dice-checks/charisma-result.png). 17 + 2 = 19 versus DC 12 displays success. This capture uses a provided deterministic result for visual review, not evidence of random distribution.
- Screenshot review caught incorrect line transforms at scaled GUI resolution; fixed composition. A subsequent capture made while Game view was unfocused omitted text; focusing Game view and requesting repaint produced the complete verified image. Final screenshot shows all title, icon, die, arithmetic, threshold and result labels.
- Original `DarkFantasy_Test` scene was clean before testing and restored afterward, outside Play. No existing gameplay scenes, prefabs, controllers or equipment files were edited. New lab scene and Unity-generated meta files exist in main project.

## Workspace

Implementation authored in Herdr worktree `codex/immersive-dice-checks`. Existing uncommitted Equipment source was copied there read-only as a dependency snapshot. Only owned new implementation/test files were copied back; Unity created the new scene via editor APIs. No commit, push or merge.

Remaining: game-specific authority/attempt rules, local-owner integration, shared input arbitration, real character strain animation, sound, farm/eye-reveal integration, and standalone/multiplayer testing.
