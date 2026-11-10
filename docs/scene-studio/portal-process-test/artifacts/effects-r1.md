# Portal effects cue-sheet · r1

ID: portal-effects@1.0. requirements_revision: brief-r1. Deliverable: spec.
Status: text-ready; VFX/audio **not generated, not integrated, unverified**.
Owner: /root/studio_effects_test. Budget: 0; provider jobs: none; expenses: 0.

## Accepted input and real peer exchange

Accepted portal-visual@1.1, visual-r1.md SHA256 `5c435ea4b70fa02cb18b99529f1c26ec185d5d85a71a432bcd74d96823d9e56f`.
Effects sent QUESTION to /root/studio_visual_test about attachment/volume, Ready timing and cancellation. Peer sent 1.0, then refined 1.1 with Z volume and Disable rule. Effects read the file and sent ACCEPTED for 1.1, explicitly naming anchors, volume, logic-only Ready and cleanup. Version 1.0 is superseded. This records actual tool messages, not role-play. Root receives the handoff separately.

Unity local +Y up/+Z toward hub; root pivot=(0,0,0), scale=(1,1,1). Surface and SFX anchors=(0,1.6,0). VFX volume X±1.2, Y0..3.2, Z±0.1 m, clipped to aperture in X/Y. Width 2.4 m / height 3.2 m are exercise hypotheses, not user-approved sizes. VFX creates no collision or transition. Palette C / Ashen Night retained; no accent, exposure or global renderer changes.

Experience → signal → behavior: ominous but readable transition → restrained surface and a separate confirmed-transit impulse → player can recognize the available route without confusing ambient decoration with successful transport. Sound complements silhouette/state; no gameplay information relies solely on hearing.

## Cues (all timing/numbers are untested hypotheses)

| Trigger / ID | VFX proposal | SFX proposal / synchronization |
|---|---|---|
| Dormant / VFX.Portal.Dormant | Frame only; no surface or emitters | SFX.Portal.Dormant intentionally silent; no separate particle sounds |
| ReadyEntered / VFX.Portal.Ready | Surface rises over 0.2 s inside mask; threshold remains legible | SFX.Portal.ReadyLoop: low, dry mineral resonance with sparse air texture; soft 0.2 s attack, no voice/music/electrical sci-fi buzz. Single spatial loop at Portal.SFX |
| ReadyExited | Stop emission; fade surface ≤0.3 s | Fade existing loop ≤0.3 s, never spawn a release cue implicitly |
| TransitConfirmed / VFX.Portal.Transit | One restrained surface impulse, peak at event+0.08 s, total ≤0.3 s; no screen cover | SFX.Portal.TransitOneShot: compact stony attack + low body + short diffuse air tail; attack at confirmed event, body aligned to visual peak. No impact implying injury or reward fanfare |
| Cancel | Immediately stop new cue scheduling; visible tail ≤0.3 s only while instance alive | Cancel pending onset; fade currently audible voice ≤0.3 s. Cancel does not undo authoritative travel |
| Disable / pool return / scene unload | Immediate emitter stop and clear particles/trails/material state; no tail | Stop and clear all owned voices, timers and queued callbacks immediately; no detached source |

ReadyEntered comes only from existing logic, never an elapsed animation timer. TransitConfirmed carries a unique event ID; presentation must suppress duplicate host/observer delivery. Repeated ReadyEntered does not create a second loop. Transit does not force Ready afterward: use next authoritative state. Re-entering/reusing an instance requires a fresh lifecycle token so an old delayed callback cannot spawn a cue. Concurrent Cancel/Transit: already accepted gameplay event remains authoritative; presentation cancellation prevents new local playback. These are presentation contracts, not a new implementation of portal logic or networking.

## Audio delivery brief

Future deliverables: seamless ReadyLoop and TransitOneShot, dry source plus optional tail stem, provenance/provider/model/job and dated usage terms, duration/channels/sample rate and measured peaks. No audio file or licensed asset has been selected. Existing portal audio reuse has not been inspected; inventory it before production, avoid duplicate voices. No provider prompt has been submitted.

Spatial proposal: world-space source at Portal.SFX, distance attenuation tuned in the actual forest/hub approach; no invented final distance/gain budget. Test both sides, threshold crossing, wall occlusion and maximum approach distance. Route to existing ambience/SFX mixer groups after inspecting the project; dialogue/player feedback outranks the ambient loop. One loop and at most one transit voice per portal instance; repeated transit replaces/fades the owned previous voice within the same cap. Reset state on pool return. Variation should not alter event timing; select licensed/authored variants only after actual delivery. Avoid arbitrary pitch randomization until mix review.

## Verification contract (all pending, not PASS)

- Loop: inspect waveform boundary and audition several cycles in isolation and in the game mix; no seam, click, beat or level jump. No source audio exists to measure now.
- Clipping: measure sample/true peaks as available, inspect the combined loop+transit+environment bus, test overlapping portal instances. No universal normalization target is assumed; zero clip count and sufficient mixer headroom must be demonstrated.
- Space: verify falloff, occlusion and source attachment from both sides; no abrupt near-field gain jump or detached source after pooling.
- State/cancel: repeat entry/exit/duplicate event; Cancel before onset and at peak; Disable/re-enable/pool/scene unload. Confirm no late callback, stale trail, double loop or leaked voice.
- Visual: game-camera motion with character and local light, masks/depth sorting/near clip/overdraw; no obstruction of portal threshold. Performance requires actual target/device and concurrent-instance budget.
- Evidence: synchronized in-engine video with audio plus Console/import observations and measured audio report. A muxed off-engine sound track or textual cue sheet cannot prove sync or auditory quality.

## Blocker and next owner

See blocker-r1.md. Free spec preparation is complete, audio-production remains blocked. Integration and artistic acceptance remain unverified. Root owns registry/status. Any size/anchor revision invalidates this spatial spec; require a fresh peer contract and effects revision. Do not spend or generate without an explicit changed scope/budget.
