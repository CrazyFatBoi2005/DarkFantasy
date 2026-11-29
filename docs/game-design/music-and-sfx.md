# Music, sound effects and volume settings

## Accepted behavior

- Master controls music and effects together.
- Music affects only music; Sound Effects affects only effects. Each slider preserves the other two saved values.
- Settings apply immediately, persist locally and survive scene transitions. Existing `DarkFantasy.MasterVolume` preferences remain valid.

## Implementation

`GameAudio.mixer` has Music and SFX groups feeding Master. Exposed `MasterVolume`, `MusicVolume` and `SfxVolume` gains use linear-to-decibel conversion with a -80 dB floor. Menu settings use the mixer; AudioListener starts at unity so it does not apply a second copy of the master gain. Existing cinematic listener fades can still operate independently.

`GameAudioConfig.asset` stores group/clip references and the authored track gain. `GameAudioRuntime` starts one persistent, looping 2D AudioSource and applies saved gains in Start before playback. Static state resets support disabled domain reload. Disk saves are debounced in unscaled time and flushed on leaving Settings, pause and quit.

The existing `Assets/SourceFiles/SoundFX/Music_Suspenseful.ogg` is the prototype music, at source gain 0.2. It was selected from files already present in the project; it is not a user-approved final soundtrack or mix balance.

The settings menu uses the existing shared Slider prefab and UiSoundSlider, preserving the terminal font, palette, navigation and adjustment cues. Current interface, world, dialogue, event and cutscene effect sources route through SFX. Voice chat retains its Vivox controls. Spatial one-shots use a routed source and reclaim it when playback finishes, including while game time is stopped; listener pause preserves unfinished clips.

New persistent effects should call `GameAudioSettings.RouteSfx(source)` during source setup. For detached spatial sounds use `GameAudioSettings.PlaySfxAtPoint(clip, position, volume)`.

## Authoring

Run **Dark Fantasy → Audio → Setup Music and SFX** to create/repair the native mixer and resource configuration. Setup preserves an existing track selection and gain and is idempotent. Internal mixer-creation APIs are isolated in the editor utility; runtime code uses public Unity audio APIs.

## Verification

The source-checkout prototype passed 44 targeted native EditMode tests including Play Mode integration. This publication integrates the feature against main `35a2dd3f8` using its current shared UI library and scripted sound emitters.

The four runtime audio C# files compiled successfully with Unity 6000.5.10f1's compiler and cached Unity reference assemblies. Scoped diff checks passed. This checks the audio runtime compilation, not the full integrated game or editor test suite.

Fresh-checkout Unity validation was attempted but Package Manager did not finish resolving dependencies, so it never reached game compilation or the capture method. Only the task's canceled validation/copy helpers were stopped. The new shared-UI integration, effect routing and added tests still require native checks on this branch. Before/after captures of the integrated revision are also pending; source-checkout prototype images must be labeled as such. Keep the PR draft until this verification and media review are complete.
