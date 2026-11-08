# Portal effects · r2

ID: portal-effects@2.0; requirements: brief-r2; deliverable: spec.
**Not generated / not integrated / unverified.** Budget 0, jobs none, expenses 0.

## Version acceptance

Real peer exchange: sent STALE/clarification request; received HANDOFF portal-visual@2.0; read visual-r2.md; sent ACCEPTED explicitly confirming spatial/event compatibility and replacing artistic cues. Accepted input SHA256: `f4225f690eb48d50b89072353ef4215d59b93a123f2b881ea62fb748605741b4`. Visual@1.1 and effects-r1 artistic cues are stale; this file replaces them for r2. The brief's “less magic, more anxious mechanics” is an exercise revision, not user artistic approval.

**Unchanged:** forest approach/farm ↔ safe hub purpose, no new mission; 1 unit=1 m, +Y up/+Z toward hub, pivot (0,0,0), scale 1; aperture 2.4×3.2 m; Surface/SFX=(0,1.6,0), Crown=(0,3.2,0); volume X±1.2/Y0..3.2/Z±0.1, mask X/Y. Dimensions remain hypotheses. C / Ashen Night, warm local light and exposure preserved; no renderer edits. States, event IDs and authoritative logic are unchanged; VFX owns no collision/transport.

## Revised cues — proposals, not production

| Trigger / preserved ID | VFX, rhythm and SFX |
|---|---|
| Dormant / VFX.Portal.Dormant; SFX.Portal.Dormant | Empty aperture, static frame, silence. No aura or sparks. |
| ReadyEntered / VFX.Portal.Ready; SFX.Portal.ReadyLoop | Remove luminous surface. Rare brief settling dust strictly inside mask; long quiet pauses. Quiet sustained mechanical tension under intermittent dry creaks; no magical shimmer, electrical hum or voice. One spatial loop at Portal.SFX with 0.2 s attack hypothesis; timing never establishes readiness. |
| TransitConfirmed / VFX.Portal.Transit; SFX.Portal.TransitOneShot | One short compression of dust, dry restrained click at confirmed event, muted low body at event+0.08 s; tail ≤0.3 s then pause (timing hypotheses). No flash, vortex, rune, extra light, colored accent or new moving shutter. |
| ReadyExited / Cancel | Stop scheduling/emission immediately, fade existing particles/voice ≤0.3 s while instance alive; no new cancel sound. |
| Disable / unload / pool return | Immediate stop/clear particles, trails, owned voices and callbacks; no detached tail. |

Ready only follows existing gameplay signal, not a timer. Repeated ReadyEntered retains one loop. Transit is deduplicated by event ID; next state is authoritative, never forced Ready. Lifecycle token invalidates old callbacks after cancellation/pooling. One loop plus at most one transit voice per instance; replace/fade previous transit within cap. Cancellation affects presentation, not already-confirmed transport. Attenuation/gain and material variants remain unassigned pending an actual mix; ambience is below dialogue/player feedback priority. New material images or sound files are not supplied.

## Pending evidence and limits

Loop boundaries must be inspected and auditioned across repeated cycles; quiet gaps must not expose clicks. Measure actual clip and mixed-bus peaks/headroom, including overlapping instances; no measurement performed. Check source at both sides/threshold, attenuation and occlusion with real geometry; no hearing claim. Test duplicate events, cancel before onset/at peak, disable and reuse for stale callbacks/leaked voices. Game-camera video with synchronized sound must demonstrate dust mask, depth, near-clip, preserved threshold and readable states; especially Ready vs Dormant without audio is unresolved. Performance requires real target and concurrent-instance budget. None is PASS from this spec.

Future delivery requires actual loop/one-shot/stems with source/license or authorized provider provenance. Inventory existing audio first. See blocker-r2.md; independent preparation complete, production blocked.
