# Stone knockdown prototype

Open **DarkFantasy_Test** and restart Play Mode. Two stones, **Practice_Stone_1** and **Practice_Stone_2**, are placed close to the player's feet; **Stone_Target_Zombie** is about four metres forward from the spawn.

1. Tap **E** to place the starting torch and free the hand.
2. Aim at a stone and tap **E** to pick it up.
3. Hold **E**, aim using the existing trajectory and release to throw.
4. A head hit triggers ragdoll; a body hit only pushes. The target begins getting up after 3 gameplay seconds, followed by an approximately three-second authored get-up with a smoothed head-follow camera.

The reusable item is `Assets/Game/Prefabs/Item_Stone.prefab`. **Dark Fantasy → Build Stone Knockdown Test** rebuilds its assets and adds missing practice objects without moving existing ones. The target uses grounded autopilot with zero movement input, so it does not respond to the player's keys. Its camera and audio listener are inactive. The ordinary camera-relative 12 m/s/sinusoidal throw system is unchanged.

## Tuning hypotheses

- Stone radius 0.09 m, mass 0.8 kg; minimum arming/impact speed 1 m/s; maximum armed flight 5 s.
- Body push: incoming planar velocity × 0.35, capped at 6 m/s, decelerating at 12 m/s².
- Head: incoming velocity × 0.35, capped at 6 m/s across ragdoll bones; 3 s before recovery.
- These defaults require gameplay balance testing. They are not an approved progression curve.

The stone arms only through HeldItem's explicit throw event, caches pre-solver velocity, ignores its thrower and consumes the first other solid contact. Pickup disarms it. Head contacts use the living head collider/current skull sphere; body contacts use the normal controller collision. No hit points or death are added.

## Implementation and validation

`ThrownStone` owns flight qualification and collision handling. `ZombieImpactReceiver` owns head/body classification, controller push and practice autopilot. `ZombieRagdoll` owns living-head physics, temporary fall/recovery and control-state snapshots. `PlayerZombieMover` cursor changes are gated to a local active view. `NetPlayer` bounds/validates incoming impact reports and broadcasts accepted effects; body displacement occurs on the owning client.

Validated with 56 focused tests (including real scene collisions, two knockdown/recovery cycles, once-per-throw rules, cursor preservation, restored local controls, body push and previous throw/movement regressions). Two Metal GPU tests also passed: the real-scene knockdown test was repeated with an ASCII screenshot and the shared trajectory renderer test passed. This corresponds to 57 distinct test cases; the real-scene case was run in both modes.

The real-scene test waits against gameplay Time.time; EditMode coroutine WaitForSeconds does not provide the intended delay after EnterPlayMode. The controller push accumulates movement below CharacterController.minMoveDistance, which matters in very high-FPS batch runs as well as high-refresh gameplay.

Network code compiled but was not tested in a two-client session. Projectile flight remains local, impact events are server-routed and skull poses are simulated independently on replicas. Do not treat this prototype as authoritative anti-cheat or late-join ragdoll synchronisation.

Trajectory sweeps refresh physics transforms before querying, including moved Rigidbody objects and CharacterControllers. Current positions are tested; future obstacle movement is not predicted. All 31 trajectory tests passed, including dynamic/character position regressions and allocation checks.

## Head-impact gameplay test

DarkFantasy_Test also contains **Stone_Cannon_Test**. Press Esc to free the cursor and click **Выстрелить мне в голову** in the test panel. The cursor returns to gameplay and the cannon fires one physical stone at the current head position. Keep still for a repeatable hit; moving targets can dodge. Obstructions prevent the shot with a status message. A head hit adds quiet fading ringing and horizontal whole-view glitch bands; body hits stay push-only. Ordinary E throws now launch 15 degrees above the view, shared by prediction and release.

The menu **Dark Fantasy → Build Head Impact Gameplay Test** rebuilds missing test setup and wires recovery clips. Future automatic cannon fire based on radius and visibility is an accepted game rule, outside this single-shot testing slice.

Latest head-impact validation: 79 distinct cases passed across the full GPU suite and the final affected cannon rerun. Cannon scene test confirmed two real head impacts, positive local FX, complete cleanup and controls restored after both rises; rolling spent stones preserve their slots while allowing another shot. Source and runtime recovery frame sequences were independently reviewed. Audio was not auditioned and two-client multiplayer remains untested.

## Stone contact audio and idle correction (2026-11-02)

StoneImpactAudio emits a short spatial clack from the stone itself on solid impacts, including unthrown drops and rebounds. Volume follows normal relative contact speed; small contacts and rapid chatter are filtered. Pickup/relaunch resets the voice; ordinary listener volume and pause are respected. The current clack is synthesized and has not been subjectively auditioned.

Recovery now samples its destination from the current ProceduralRig stationary solver at the landing position and facing, rather than returning to a pre-impact walking/clip snapshot. Feet/planner and spring motion reset to that destination. HeadYawLook recognizes its own last output instead of accumulating gaze rotation every frame; recovery clips' head/neck deviation from neutral is bounded. Fifteen latest distinct focused tests pass, including real dropped-stone contact, repeated head hits/recovery and deterministic idle despite a deliberately corrupted incoming pose. GPU external/first-person frame sequences were captured and external frames inspected.

## Look during recovery

Look input unlocks when get-up begins, after the three-second down phase. Walking, jumping and item use stay disabled until the full recovery finishes. Mouse uses normal sensitivity/easing; the camera no longer inherits an unrelated get-up head turn, and chosen world gaze survives restoration. Esc still releases cursor.

Head classification currently uses the dedicated skull collider or skull-sphere contact proximity; the first solid collision consumes the throw. The movement capsule extends above/around part of the head and can intercept a top-down shot before its contact qualifies as head. This reported miss remains an open hit-zone issue, separate from the recovery-look fix.

A reproduced early false contact with nearby cannon geometry has been fixed by using ContinuousDynamic sweep CCD while a stone is launched. Pickup/pool relocation switches back to the kinematic-compatible mode before parking. ThrownStone.LastImpactCollider, LastImpactWasHead and LastImpactReported describe the first consumed contact, instead of a later visible bounce. This does not enlarge the head hit zone. Final combined Metal test run:87/87 passed, including look input through get-up, real repeated head/body contacts, physics/audio/rendering regressions and safe CCD pickup.

## Actual standing-idle handoff correction

Recovery now restores settled standing foot plants in the landing frame, places the controller using its actual capsule-ground offset, and refreshes ground contact before enabling the procedural rig. This prevents a false airborne/landing transition from folding the legs again. Motion/yaw/landing sensors reset without changing the player's chosen gaze, so a changed get-up heading cannot fling the arms as if the body had suddenly spun. Rest-pose and standing-plant caches survive script reload, and disabled-rig sampling rebuilds its interface/probe rather than returning an old snapshot.

New regression compares the real standing character before and after recovery on the same flat ground at a deterministic60Hz: standing head height1.055658m before/after, torso/head/arm orientation error0degrees, knee bend does not increase. Replanted foot/leg angles may differ; the test measures body posture and knee flexion instead of requiring identical foot twists.13 targeted Metal tests passed,96 locomotion math tests passed (2 existing GPU-dependent tests skipped in the headless math run), then3 affected reload/idle tests passed after cache persistence changes. External recovery frames inspected.

## Stone sound playback follow-up

On user report of inaudible stones, contact sound now loads a pre-authored mono PCM resource at Audio/StoneImpact and assigns it on initialization. The normalized220ms clack has a stronger body than the earlier very short runtime transient. The stone remains the3D source; near-distance2.5m and max-distance24m improve audibility at ordinary throwing distances. Contact qualification also retains pre-solver velocity and a no-contact fallback for collider changes during knockdown. Listener/source mute settings are respected.

User explicitly requested that manual listening/gameplay tests be left to them and long runs avoided. No new Unity gameplay or listening run was performed after this patch. Earlier attempted offline capture confirmed contact playback was requested, but yielded silent batch mixer output and did not establish the cause of the user's silence. New PCM file header/data and diff were checked only; subjective playback is pending user verification.

## Separate Meshy recovery clips — 2026-11-03

Imported the 15 separate FBX animations supplied from `Meshy_AI_Goblin_Squire_biped-2` into `Assets/Game/Art/Animations/MeshyZombie/Separated/`. Recovery now uses `Stand_Up1` and `push_up_to_idle` instead of Mixamo in NetPlayer and the test scene; the setup menu preserves these assignments. Existing pose selection, three-second rise duration, recovery look control and live standing destination remain. Other supplied clips are library assets only. The earlier `Meshy_Biped_All` file was a different export, not the complete separate collection.

Unity import/compilation and serialized clip-reference checks passed: both recovery clips resolve as humanoid motion (8.267s and 3.067s source lengths). Skinned exports include SmartRigArmature, so importer rest skeletons were rebuilt from their actual hierarchies. Validation is limited to those checks; no gameplay run or visual acceptance. User performs manual testing. In particular, pose selection, grounding on the large-headed model and the shortened playback of the longer Stand_Up1 still need visual assessment.
