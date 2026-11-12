# Castle tutorial economy and sortie rollback — runtime notes

Status: implemented as code on 2026-11-11. **Nothing here was compiled, run or play-tested.** Spec: [castle-tutorial-spec.md](castle-tutorial-spec.md); decisions: [dialogue-castle-decisions.md](dialogue-castle-decisions.md). All numbers below are hypotheses until a playtest.

## Files

Pure core (no UnityEngine/Netcode logic, unit-tested), `Assets/Game/Scripts/Castle/`:
`CastleTypes`, `CastleRules` (immutable prices/rewards), `WalletLedger`, `RewardLedger`, `TutorialProgress`, `CastleShop`, `TeamCheckpoint`, `CastleSessionState` (aggregate: rewards, purchases, checkpoint, idempotent failure), `VoluntaryReturnVote`, `CorridorAllocator`, `CastleText` (Russian strings).

Tunable data: `CastleTuning` (ScriptableObject, one table for step rewards, offers, prices, pull time). Asset: `Assets/Game/Data/Castle/CastleTuning.asset`, created by the hub builder on first run.

Network and scene layer, same folder:
- `CastleSessionRuntime` — on the NetworkManager object (like `EquipmentSessionStore`); holds the economy state across scene loads, runs rollback, the return vote (named messages), debug trigger. Created by `PortalSessionFlow.Bind` on every peer.
- `CastleTutorialController` — session-level `NetworkBehaviour` scene object (hub). Replicates balances/steps/first-pick (`NetworkList<CastleEntry>`), orb occupancy, gate state; RPCs for orb enter/exit, purchase, throw hit; assigns corridors; meeting-hall and dialogue-stage events.
- `CastleHooks` — static entry points. `CastleHud` — IMGUI toasts, balance, vote prompt.
- Triggers: `TutorialStepTrigger` (base), `TutorialReachZone`, `TutorialEquipCheck`, `TutorialSecretPickup`, `TutorialThrowTarget`, `TutorialVolume`, `TutorialGate`, `TutorialExitPortal`.
- Orb: `NecromancerOrb` (interaction + pull-in visuals for all peers), `OrbShopMenu` (uGUI built in code).

Editor: `Assets/Game/Editor/Castle/CastleTutorialBuilder.cs`. Tests: `Assets/Game/Editor/Tests/CastleCoreTests.cs`, `CastleTuningTests.cs`.

Touched outside the folder (small hooks): `Scripts/Net/PortalSessionFlow.cs` (departure gate check and checkpoint capture in `Depart`, `ReturnToHub()`, `Departing=false` when the hub loads, runtime creation in `Bind`), `Scripts/Net/LobbyState.cs` (`ReopenForRetry()`).

## Adding the tutorial to the hub

1. Open `Assets/Game/Scenes/Game/PortalFloor.unity`.
2. Menu `Dark Fantasy > Castle > Add Tutorial To Hub`. It refuses to run in another scene or twice, supports Undo, and does **not** save the scene.
3. Review the greybox (built at world offset (0,0,140), far from the hall), then save the scene yourself.

The root `Castle Tutorial` holds a `NetworkObject` and the controller. Marker `GroupDialogueAnchor` is in the meeting hall for the dialogue system.

## Flow

Spawn in a personal corridor (1–4 players, lowest free corridor) → jump hurdle, crouch beam, reach zone (`MoveJumpCrouch`) → pick up and throw a stone at the target (`PickupThrow`) → low stealth lane (`StealthPass`) → optional secret on a ledge (`Secret`) → meeting hall (event `GroupDialogueStageReached` when all connected players are inside) → orb: press F, the body shrinks into the orb and is hidden for everyone, a personal menu opens, input is locked through a `PlayerActionLocks` lease → buy a starter item → equip check zone (`InspectEquip`, paid only after the first purchase) → gate opens when **every** connected player actually owns a purchased item → exit lane teleports to the hub's usual portal area.

Sortie: `PortalSessionFlow.Depart()` is refused while the tutorial is present and someone has no item; once the expedition load starts, `CastleHooks.Departed` captures the checkpoint.

## Public API for other systems

- Departure (called by `PortalSessionFlow`): `CastleHooks.DepartureAllowed(NetworkManager)`, `CastleHooks.Departed(NetworkManager)`.
- Failure, server only: `CastleHooks.ReportTeamDown()` or `CastleSessionRuntime.ServerReportTeamDown()`. Debug trigger: F9 on the host in the editor or a development build. Success: `CastleHooks.ReportSortieSucceeded()`.
- Voluntary return: any peer presses F10 (yes, opens or confirms the vote) or F11 (no). Unanimity of connected players required; one no rejects, missing votes keep the sortie going.
- Group dialogue stage: `CastleTutorialController.Instance.ServerCompleteGroupDialogueStage()` (server); C# event `GroupDialogueStageReached` and a serialized UnityEvent on the controller; flag `requireGroupDialogue` (default off) makes the gate also wait for it.
- Economy: `CastleTutorialController.ServerReportStep(clientId, TutorialStep)`, views `Balance`, `HasFirstPick`, `StepDone`, `GateReason()`.

## Rollback rules as implemented

Checkpoint per departure = per player balance, `EquipmentSnapshot` (owned, equipped, class), first-pick flag; replaced at each departure with a new attempt id. Failure is idempotent by attempt id (stale or repeated signal does nothing, re-entrancy safe). Restoring every player's snapshot returns a transferred item to its original owner and removes the receiver's copy. Tutorial completion and first-pick stay. Rewards earned during a sortie are scoped to that attempt and vanish; tutorial-phase rewards are one-time forever. After the rollback the runtime loads the hub again (`ReturnToHub`) and reopens departure in `LobbyState`. Consumables: no consumable system exists; extension point is documented in `CastleSessionState`.

## Tunable values (hypotheses)

Step rewards: MoveJumpCrouch 20, PickupThrow 20, StealthPass 20, InspectEquip 20 (after shop), Secret 80. Offers: items 1–6 at 50 (starter price), Charisma (id 7) at 90. Main path before the shop pays 60 (>= 50), whole main path 80 (< 90), so Charisma needs the secret; with the secret a player can still afford a starter item plus Charisma (160 - 50 >= 90). Orb pull time 0.6 s. All in `CastleTuning`; a test checks these invariants against the defaults.

## Not verified / known gaps

- Nothing was compiled or run; no EditMode test or play test executed. Netcode RPC and `NetworkList` usage follows existing repo patterns but is unproven.
- Network behaviour untested: purchases, orb occupancy replication, late join, disconnect inside the orb, rollback with real `NetworkEquipment`, scene reload after rollback, named-message vote.
- Charisma item 7 depends on the other agent's catalog entry; until then buying it refunds (`GrantFailed`).
- Throw-hit is the one client-reported step (stones are local props); the server only checks distance to the target. "Inspect" is not detected separately; `InspectEquip` is paid for having an item equipped near the equip zone.
- Stealth pass is a reach zone behind a low lane (geometry forces crouching); no detection check.
- Pull-in animation scales the `SkeletonBody.Model` transform and shifts its local position, then disables renderers; the procedural rig may fight this. Font coverage of Cyrillic in the uGUI font is assumed.
- Corridor placement relies on `CastleTutorialController` running after `HubPortal` (execution order 100) plus a short re-teleport grace window.
- A sortie that ends in a round win does not yet return to the hub or call `ReportSortieSucceeded`; when loot is committed is an open spec question (9.4). Player disconnect is not a failure here.
- Late joiners during the tutorial get a free corridor; a newcomer after the team has left is not required to pick an item (spec 9.5 unresolved).
- Greybox geometry, lights and the exit teleport target were never looked at in the editor.
