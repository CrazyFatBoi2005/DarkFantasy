# Castle tutorial, orb shop and sortie checkpoints — runtime notes

Status: second build, 13 November 2026. Code is written and **type-checked with Unity's bundled Roslyn against the checkout's compiled assemblies** (runtime, editor and test sources compile without errors). **Nothing was run in Unity**: no EditMode test, no network test, no builder, no Play. Sections "Not verified" and "Known limits" are part of the deliverable. All prices, rewards and distances are hypotheses until a playtest.

Binding sources: the card [`docs/team/tasks/mikael-mclay/castle-tutorial.md`](../team/tasks/mikael-mclay/castle-tutorial.md) (incl. the 11 November change to checkpoints), the owner decisions in [dialogue-castle-decisions.md](dialogue-castle-decisions.md) (13 November addendum: the assumptions below are NOT approved).

## What the player experiences

Order (assumption, see decisions addendum): jump → crouch → pick up / put down / throw → skeleton taken apart and put together → stealth → meeting hall with the group dialogue → necromancer's orb (mandatory purchase) → inspect and equip the bought item → exit lane to the hub. A side niche holds the secret. Every player has their own corridor (1–4 players: the unused corridors stay empty). A newcomer to a trained group walks their own corridor and makes their own first purchase; the others stay free in the hub and the exit waits only for the newcomer.

Quests are **hidden**. The only tutorial feedback on screen is the reward toast (`+15 · Наставление Некроманта`, it does not say which action was paid) and the balance in the corner. Nothing lists tasks, goals or progress. Any mistake (falling into the pit, being detected, losing the stone) returns the player to the start of the CURRENT obstacle; currency, completed stages and rewards are untouched, a reward is paid once per quest per player.

## Obstacles: what really detects completion and mistakes

Evaluation is on the server only (`TutorialObstacle.ServerTick`). A client has no message that can pay a step.

| Obstacle | Teaches | Completion is read from | Mistake is read from |
|---|---|---|---|
| Jump (`JumpObstacle`) | move, jump | body in the landing volume across a gap that is wider than 4 capsule radii and narrower than a walking jump; the mover's own physics makes the jump the only way | body inside the pit volume |
| Crouch (`CrouchObstacle`) | crouch | body in the volume behind a beam whose underside is above the crouched capsule and below the standing one; the owner's CharacterController can enter only with the real `CrawlCapsule` crouch (Ctrl) | none (cannot be failed) |
| Pick up, put down, throw (`PickupThrowObstacle`) | E take / E put / hold E throw | the stone is a networked item (`NetworkArtifactCarry`, accepted by the server). 1) carrier snapshot names the player; 2) last release was a put-down by this player and the stone rests inside the pedestal volume; 3) last release was a throw by this player and the armed stone (`ThrownStone.Armed`) enters the server-owned target trigger (a real physics event on the server) | the stone left the arena (lost); it is put back |
| Skeleton (`SkeletonObstacle`) | skull and body | `SkeletonWorld.Installed(body, Skull)` is true again after the device detached it (`SkeletonWorld.Detach`, the trusted server API) | the loose skull is outside the bounds or loose for more than 120 s |
| Stealth (`StealthObstacle`) | sneak | the player is in the finish volume and never reached `DetectionStage.Detected` on the server's `NpcVision` of this corridor's watcher | `NpcVision.StageChanged` reports `Detected` for this player inside the stealth area |
| Inspect and equip (`EquipObstacle`, after the orb) | R inspect, Tab equip | the owner opened the real inspection screen (`QuestSheetViewer.IsOpen`) while looking at THEIR pedestal (owner report, validated: bought item, distance, once) AND the confirmed `NetworkEquipment` snapshot has the bought item in its slot | none |
| Secret (`TutorialSecretObstacle`) | — | body in the niche volume; the ledge needs a jump (height between the automatic step and the jump apex) | none |

Sizes (`CastleDimensions`, pure, unit-tested) come from `CastleCapabilities.Read(player prefab)`: capsule height and radius (scaled), `PlayerBodyMover` walk, sprint, takeoff speed and gravity, `CrawlCapsule` ratio, `ItemHands` maximum throw speed and elevation, step offset. The throw target stands at 55 percent of the full-power range: a tap falls short, a charged throw reaches it.

## Real systems the hub player does not have (important)

The networked hub player (`NetPlayer.prefab`) is the zombie body. It has **no `SkeletonBody`, no `StealthTarget`, no item inspection**, and the hub scene has no `SkeletonWorld`. The second build handles this honestly:

- `CastlePlayerKit` (runtime, every peer) adds the real `StealthTarget` (which brings the real `CrawlCapsule` crouch and makes the body visible to `NpcVision`) and, on the owner, the real `ItemInspectionInput`. Side effect: hub and maze zombies gain Ctrl-crouch while a castle controller is alive.
- The skeleton obstacle and death-based wipe detection need a player body with a registered `SkeletonBody` and a spawned `SkeletonWorld`. The builder adds a `SkeletonWorld` (harmless without bodies). **With the zombie player the skeleton obstacle is reported "not available" and skipped after 3 s (warning in the log, no reward, its barrier opens)**; the rewards are tuned so the first item stays affordable without any single step (`PreShopMainPathWithoutLargestStep >= StarterPrice`, tested).
- The lab (`BuildLab`) composes `CastleLabPlayer.prefab`: a variant of the single-player Watcher prefab (which has the skeleton system) plus the zombie player's network layer (NetworkObject, owner-authoritative NetworkTransform, `NetPlayer`, `NetworkEquipment` with the same catalog and visuals). It never touches shared prefabs. **This composition is untested.** If it fails the builder logs a warning and uses the zombie player.
- `StealthTarget` has one new method (`SetRemoteSneaking`): the server copy of a remote body has no input, no lowered capsule and no ground contact, so the owner reports its sneaking state (named message `castle.sneak`) and the server copy uses it. Without this a remote client could never be seen as sneaking.

## Orb shop

`NecromancerOrb`: F near the orb → `EnterOrbRpc` (server checks distance, not departing, not caught, not dead). The server lists occupants in a `NetworkList<ulong>`; every peer hides the occupant's renderers and plays a separate ghost (`OrbBodyGhost`, baked meshes with the body's materials) that spirals into the orb and back. The body's transform, animator and procedural rig are never driven. Several players can be inside at once; a disconnect inside removes the occupant (server) and every peer restores the renderers. The local player gets a `PlayerActionLocks` lease (own lease only; disposed when the menu closes or the orb is disabled) and an unlocked cursor.

`OrbShopMenu` (uGUI in code, project font with a Cyrillic coverage check and fallback, `CastleUiFont`): offers on the left with price and state ("уже есть", "не хватает N"), selected item on the right with name, slot, plain-Russian stats and effects from the real definition (`CastleItemText`), price, balance, why the purchase is refused, buy button. Up/Down + Enter or mouse; Esc or the button leaves. A line says the purchase is mandatory and that opening the menu is not enough. The server (`PurchaseRpc`) re-validates everything; the first bought item is remembered for the inspect-and-equip lesson.

## Departure, checkpoints, wipe, vote, success

State: `CastleSessionState` (pure, server) inside `CastleSessionRuntime` (on the NetworkManager object, survives scene loads).

- **Departure** (`PortalSessionFlow.Depart`) is allowed only when every connected player has really received an item (per player, permanent: a newcomer is waited for). `CastleHooks.Departed` captures the first checkpoint ("departure"): balance, owned and equipped items and class, first-pick flag per player.
- **Level checkpoints**: `CastleHooks.CheckpointSaved(string id)` captures the economy again; an id already used in the sortie, an empty id, or a call outside a sortie does nothing. `CheckpointRestored()` restores currency, owned/equipped items and ownership to the LAST checkpoint and counts the fall and the return; a second signal for the same checkpoint within 1 s does nothing. Wired with two lines in `ConveyorLevel.Checkpoints.cs` (see list below).
- **Statistics** (`SortieStatistics`: falls, returns, checkpoints saved) belong to one sortie and are never rolled back.
- **Team wipe, real detection**: the server polls every connected player's `SkeletonBody.AshDead`. When all are dead for 1.5 s (`TeamWipeTracker`; a body without a skeleton system counts as unknown and prevents a wipe) the runtime reacts: in a level WITHOUT own checkpoints the economy returns to the last checkpoint (= departure) and the team goes back to the hub; in a level WITH checkpoints it waits up to 8 s for the level's own `CheckpointRestored()` and only then falls back to the hub. `MazeGame` reports `MonsterWon` as a team wipe and `SurvivorsWon` as success (hooks below). F9 (host, editor and development builds only) forces a wipe.
- **Voluntary return**: Enter opens the vote (or agrees), Backspace declines. The HUD panel shows how, who voted and "N из M". Unanimity of connected players; one "no" rejects; a vote nobody finishes expires after 30 s; a leaver no longer has to confirm. A passed vote restores the DEPARTURE state and returns the team to the castle (not counted as a fall).
- **Success**: `CastleHooks.ReportSortieSucceeded()` commits the loot (nothing is restored), later failure signals are ignored, the team returns to the hub.
- **Idempotency**: restore signals are keyed by the target checkpoint and a 1 s window; a re-entrant call inside a restore is a no-op; failures while a return is pending are ignored.
- Currency awards from a level: `CastleHooks.AwardCurrency(client, key, amount)`, once per key per player per checkpoint segment; it vanishes with a restore to the checkpoint it followed.

## Authoring: files and builds

Runtime, `Assets/Game/Scripts/Castle/`: pure core `CastleTypes`, `CastleRules`, `CastleDimensions`, `WalletLedger`, `RewardLedger`, `TutorialProgress`, `CastleShop`, `TeamCheckpoint`, `CastleSessionState`, `TeamWipeTracker`, `VoluntaryReturnVote`, `CorridorAllocator`, `CastleText`, `CastleItemText`; data `CastleTuning` (+ `Assets/Game/Data/Castle/CastleTuning.asset`); network/scene `CastleSessionRuntime`, `CastleTutorialController`, `CastleHooks`, `CastleEntry`, `CastleBody`, `CastlePlayerKit`, obstacles (`TutorialObstacle` and `Jump`, `Crouch`, `PickupThrow`, `Skeleton`, `Stealth`, `Equip`, `TutorialSecret` obstacles), `TutorialStoneTracker`, `TutorialThrowTarget`, `TutorialWatcher`, `TutorialItemDisplay`, `TutorialGate`, `TutorialExitPortal`, `TutorialVolume`, orb (`NecromancerOrb`, `OrbBodyGhost`, `OrbShopMenu`, `CastleUiFont`), `CastleHud`, lab (`CastleLabSortie`, `CastleLabHud`), `CastleLayoutTag`, `CastleTutorialDialogue` (unchanged glue). Editor: `CastleTutorialBuilder` (+ `.Lab`), `CastleHubInstall`, `CastleDialogueWiring` (unchanged), `CastleTestAssets`. Tests: `CastleCoreTests`, `CastleTuningTests`, `CastleDimensionsTests`, `CastleItemTextTests`, `CastleBuilderTests`, `CastleNetworkTests`.

**Install into the hub**: `Dark Fantasy > Castle > Install Tutorial And Dialogue Into Hub (saves scene)` opens `PortalFloor`, removes an older tutorial root (layout tag), adds the current one, wires the dialogue, saves. Manual: open `PortalFloor`, `Add Tutorial To Hub` (idempotent, undoable, does not save), `Remove Tutorial From Hub`. The committed `PortalFloor.unity` still contains the FIRST build's root (old layout, old components); run the install once. Root at world (0,0,140), the exit teleports to the hub's usual portal area.

**Lab**: `Dark Fantasy > Castle > Build Tutorial Lab Scene` creates and saves `Assets/Game/Scenes/Tests/CastleTutorialLab.unity` (new asset, GUID from Unity; rebuilding overwrites it and keeps the GUID) and appends it to the Build Settings. It contains the same tutorial, a castle area with a departure pad, a sortie area with a checkpoint pad (blue), a die pad (red) and a succeed pad (green), a NetworkManager, an offline preview camera and an on-screen Russian instruction with Host / Client buttons (several instances: one host, others clients, port 7796). The die pad kills through the real death (`SkeletonBody.TryDie`) when the body has a skeleton system, otherwise the death is only simulated and the log says so. Whole team on the departure pad → sortie; checkpoint pad → checkpoint; die pad → wipe → the lab restores its own world and calls `CheckpointRestored` (with a checkpoint) or the castle runtime brings the team back (without); succeed pad → success.

Hierarchy for the hints system: `Castle Tutorial/Corridor N/Obstacle <Step>/Start|End|HintPerch|HintText|Barrier` for Jump, Crouch, PickupThrow, Skeleton, Stealth, Secret and InspectEquip (the inspect pedestal of corridor N stands in the shared orb room). Barriers are plain colliders without any renderer.

## Public API for other systems

On `CastleTutorialController` (server unless noted): events `ServerStepCompleted`, `ServerMistake`, `ServerObstacleEntered` (each `Action<ulong, TutorialStep>`), `GroupDialogueStageReached`; `ObstacleStart(int corridor, TutorialStep step)`, `ObstacleEnd(...)`; every peer: `CorridorOf(ulong)` (-1 = none), `StepDone(ulong, TutorialStep)`, `EveryoneHasFirstPick`, `GroupDialogueDone`, `PassOpen(corridor, step)`, `HallGateOpen`, `GateOpen`. Gates: `UseExternalGate(TutorialStep, int corridor)` / `ReleaseExternalGate`, `UseExternalExitGate()`, `UseExternalHallGate()` (the plain collider stays off, the `*Open` properties still say when it would open). Dialogue glue (unchanged): `ServerCompleteGroupDialogueStage()`, object `GroupDialogueAnchor`, serialized `requireGroupDialogue`. Hooks: `CastleHooks.DepartureAllowed/Departed/CheckpointSaved/CheckpointRestored/ReportTeamDown/ReportSortieSucceeded/AwardCurrency`.

## Tunables (hypotheses)

`CastleTuning`: step rewards (Jump 10, Crouch 10, PickupThrow 15, Skeleton 15, Stealth 20, InspectEquip 15 paid after the shop, Secret 80), offers (items 1–6 at 50, Charisma id 7 at 90), orb pull time 0.8 s, wipe grace 1.5 s, level restore grace 8 s. Invariants tested: the pre-shop main path funds a starter item even without the largest single step; the whole main path (85) stays below Charisma (90); the secret makes starter + Charisma affordable. Controller serialized values: mistake cooldown 1.2 s, "system missing" grace 3 s, inspect reach 6 m. Obstacle values: padSeconds, restSeconds, maxLooseSeconds, watcher sweep (±55°, 9 s), vision range from `NpcVision`. Keys: Enter / Backspace for the vote (Y is taken by artifact recharge).

## Tests

EditMode (`Castle*Tests`): every row of §8 of the card including the 11 November change (restore to the last checkpoint, statistics survive, voluntary return restores the departure, duplicates, success commits and ignores later failure), hidden-quest rule (no step names or task words in any fixed string, no text API takes a step), mistake costs nothing, corridor allocation for 1–4 players, newcomer to a trained group, wipe tracker, vote, rules invariants, dimensions invariants, item text, builder contract (anchors, barriers without renderers, references assigned, geometry equals the computed dimensions). Network (`CastleNetworkTests`, in-process host + clients, test prefabs from `CastleTestAssets`): purchase authority, server-only steps and mistakes with events, disconnect inside the orb, late join state, wipe restore on all peers with duplicates and success, voluntary vote. Network tests move a body by teleporting its server copy; real jumping and crouching on an owner are not simulated.

## Not verified

- Nothing was compiled by Unity or run: the type check used the bundled Roslyn with a stub for NUnit, so attribute semantics and Unity's own analyzers (NGO RPC source generators, serialization rules) were not exercised.
- All EditMode and network tests are unrun. They were written against the real APIs but may need fixes at first run.
- The builders were not run: geometry, lights, camera room, the stone prefab variant, the lab player composition, the build settings change were never looked at in the editor.
- Real jumping over the gap, crouching under the beam (capsule heights, step offset), throwing with the real charge cycle, the skull reassembly, the watcher's sneak dice, the orb ghost (baked skinned meshes, materials) and the uGUI layouts were never played.
- The font: whether the project's pixel font has every Cyrillic glyph is checked in code at runtime and by a test that is inconclusive without the asset; the fallback path was not exercised.
- `NetworkArtifactCarry` for a stone in a hub scene, in-scene NetworkObjects under a non-networked parent, `SkeletonWorld` in the hub scene: designed from source reading only.

## Known limits

- The skeleton lesson is the skull: the skeleton rules let an arm be installed only on ANOTHER body, so a lone player cannot reassemble arms.
- "Inspect" is an owner report (the inspection screen is a local UI) cross-checked on the server with the bought item, the player's corridor and the distance to their pedestal; the equip half is fully server state. A modified client could claim it without looking at the item.
- The sneak state of a remote player comes from its owner (cannot be derived on the server). Crouching is not replicated as a pose, so a crouching remote body is seen at standing height; the stealth lane therefore does not rely on low cover.
- Movement and the corridor lane are decided from replicated owner transforms; a modified owner could teleport past a gate. Gates are collisions, not anti-cheat.
- The player of the hub is the zombie: the skeleton obstacle is skipped and a death-based wipe never fires there; both work only for a body with a skeleton system (lab composition, or a future networked Watcher). The castle falls back to explicit `ReportTeamDown` (used by `MazeGame`).
- `ConveyorLevel` is not networked; its hooks are no-ops outside a running server and the economy restore for the farm is therefore untested end to end.
- Reconnecting players are new clients: they lose wallet, first pick and corridor and walk the tutorial again.
- No consumable system exists; the extension point is documented in `CastleSessionState`.
- Greybox only: no art, no audio, no animation for the device, the watcher, the orb exit or the gates; barriers are invisible until the hints system supplies them.
- Secret ledge, gate widths and lane lengths are untuned numbers; the 4-player layout is about 150 m long.

## Lines touched outside the castle folders

- `Assets/Game/Scripts/Net/MazeGame.cs`: two lines. After `phase.Value = RoundPhase.MonsterWon;` in the clock-out branch: `DarkFantasy.Castle.CastleHooks.ReportTeamDown();`. After the end-of-round assignment in `CheckEnd`: `if (escaped > 0) ...ReportSortieSucceeded(); else ...ReportTeamDown();`.
- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.Checkpoints.cs`: `partyCheckpoint.Capture(...)` in `SaveCheckpoint` is now `if (partyCheckpoint.Capture(...)) CastleHooks.CheckpointSaved(id.ToString());` and `ResetCaughtParty` calls `CastleHooks.CheckpointRestored();` after its `Say(...)`.
- `Assets/Game/Scripts/Stealth/StealthTarget.cs`: a `bool? remoteSneaking` field, `SetRemoteSneaking(bool?)`, and `IsSneaking` returns it when set (8 lines changed).
- Unchanged since the first build and still in place: `Net/PortalSessionFlow.cs` (departure gate check and `Departed` in `Depart`, `ReturnToHub()`, `Departing = false` on hub load, runtime creation in `Bind`) and `Net/LobbyState.cs` (`ReopenForRetry`).
