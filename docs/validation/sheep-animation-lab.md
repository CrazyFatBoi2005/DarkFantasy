# Sheep Animation Lab — usable Unity preview

2026-11-04. Open **Dark Fantasy → Sheep → Open Animation Lab**, then press Play. Scene: `Assets/Game/Scenes/Tests/SheepAnimationLab.unity`.

Controls: **Ходьба**, **Бег**, **Пауза / Продолжить**, playback speed0.1–2×, camera orbit and distance, **Показать человеческие глаза / Вернуть обычные глаза**. Eye switching is an explicit preview control, not a completed Charisma/quest mechanic.

## Assets

`Assets/Game/Art/Sheep/GaitV4/` contains the v4 walk/run FBXs, matte normal/human-eye materials, copied baked human-eye atlas, a two-state AnimatorController, `AnimatedSheepV4.prefab`, and isolated review rendering assets. The original static `WoollyWanderer.prefab` was not overwritten.

Walk duration1.25s at24fps; run0.8333s at36fps. Both loop. The preview wrapper normalizes imported bound height to0.9m, scale~101.71; original FBX/bone transformations remain within the visual child. This scale belongs to the review prefab, not an approved gameplay sheep size.

The controls temporarily select `ReviewPipeline.asset` during Play so ASCII/fog do not obscure the animation. Its renderer is an independent clone with features removed from the clone only. OnDisable restores the prior pipeline when still owned. Original project pipeline/settings/assets remain unchanged. The quest lab may reuse this review asset read-only.

Human-eye atlas source: `output/sheep-eyes/placement-v1/cursed-body-baked.png`, baked by the eye-placement agent onto the existing body UVs. No new eye geometry or shader dependency is needed for this toggle.

## Verified in Unity

- New controls/menu scripts compiled; loaded type resolved inside editor.
- Play Mode Walk→Run switch changes baked skinned mesh pose: measured maximum sampled vertex delta0.15427 in local baked units, 2881 imported vertices (UV/split-normal expansion of1582 source vertices).
- Pause sets Animator speed0; resume restores configured speed. Active Animator state reports looping.
- Human-eye toggle assigns `SheepV4HumanEyes`; normal toggle restores the normal material.
- Camera controls and panel visible in actual Game screenshot: `output/sheep-animation-lab/run-human-eyes-ui.png`, visually inspected.
- No C# compilation exceptions found. Console reported existing Unity/Metal messages: `Ignoring depth surface load/store action as it is memoryless`; the entire console is not claimed clean.
- Original `KostopravAccessoriesDemo` scene restored clean, outside Play. `PC_RPAsset` confirmed restored after the review override.

This is an animation/material review lab. It does not implement sheep AI, picking up, the farm, networking or the Charisma reveal. No broad gameplay tests were run for these isolated UI controls; validation used direct Play Mode behavior and real rendering.

New C# authored in Herdr worktree `codex/sheep-animation-lab`, copied to main; new Unity assets/scenes created through editor APIs. No commit/push.
