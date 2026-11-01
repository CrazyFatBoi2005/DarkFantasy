# Throw Trajectory Implementation Plan

**Goal:** Add oscillating throw power, a collision preview and a per-hero strength input to the existing E interaction.

**Architecture:** ItemHands owns press/release/cancel state and shares ThrowLaunch with the predictor and HeldItem release. ThrowMath integrates gravity/damping. ThrowTrajectory reuses bounded query/point buffers; ThrowPreview owns two world-space LineRenderers using one resource material. HeroStats supplies strength without introducing progression or perks.

**Tech Stack:** Unity 6.5, URP, existing ASCII fullscreen renderer, Input System, NUnit/UnityTest.

- [x] Add `Assets/Game/Scripts/Characters/HeroStats.cs` with a nonnegative strength multiplier defaulting to 1.
- [x] Add `ThrowMath.cs`: `PowerFraction(t, period) = (sin(2*pi*t/period - pi/2)+1)/2`; integrate `(velocity + gravity*dt) * max(0,1-damping*dt)` before moving position.
- [x] Add `ThrowTrajectory.cs`: initial-overlap detection and sphere sweeps, at most 64 segments, three fixed physics steps per segment, preallocated arrays, conservative stop on query saturation, exclusion of triggers/owner/item/ignored layers.
- [x] Extend `HeldItem.cs`: cache collider geometry before holding, preserve authored collider enablement, expose COM/gravity/damping/radius, share launch velocity, temporarily ignore owner collisions until separation, restore collision pairs and enable speculative CCD on release.
- [x] Extend `ItemHands.cs`: snapshot the item at press, defer release until after rig/camera updates, resolve taps versus holds, cancel safely on focus/menu/pause/disable/item change, throttle preview to 30 Hz and dispose it on destruction.
- [x] Add `ThrowPreview.cs`, `ThrowPreview.shader` and `Resources/ThrowPreview.mat`: world-space line/contact ring, depth testing, shared material referenced through Resources so it survives player shader stripping.
- [x] Add `ThrowTests.cs` and `ThrowPhysicsTests.cs`; run with existing item tests in Unity batch EditMode. Verify waveform, strength, launch agreement, collision detection, cancellation, owner restoration, physics-step accuracy, bounded points, lifecycle and zero hot-path managed allocation.
- [x] Add `ThrowRenderTests.cs`; run on Metal without `-nographics`. Verify line/marker visibility before/after the real common ASCII pass and complete occlusion by a blocking wall. Save frames under `Library/ThrowValidation`.
- [x] Integrate commits into the original checkout and preserve unrelated package/project settings changes.

## Validation

35 focused item/throw tests passed, including an isolated Play Mode physics simulation and 100 warmed prediction calls with 0 managed bytes allocated. The separate Metal rendering test passed: common ASCII processing changes the frame while retaining both colours, and a foreground wall removes both preview colours. No runtime performance claim is made for GPU milliseconds; the preview uses two LineRenderers and updates its prediction at most 30 Hz while charging.

Implementation integrated into the original checkout as `7a974b0` (spec) and `4ef8c80` (feature). Existing package/project-settings changes and the newly added user AGENTS.md were preserved. GPU diagnostic PNGs copied to `output/throw-trajectory/` in the original checkout.
