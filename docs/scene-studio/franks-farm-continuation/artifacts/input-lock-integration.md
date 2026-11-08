# Dialogue input lock integration — 2026-11-08

Implemented in farm worktree, scoped to input guards; root owns Unity and validation. No scene, prefab, builder, PortalArrival, Wayfinding or Dialogue edits. No editor requests/tests/Play executed by this agent.

## Contract

Initially copied canonical main `Assets/Game/Scripts/EventFocus/PlayerActionLocks.cs`, its `.meta`, and missing folder `.meta` byte-for-byte. Subsequent actual tests exposed inactive-hierarchy lookup bypass; farm now makes one explicit adaptation: `GetComponentInParent<PlayerActionLocks>(true)` preserves leases for public APIs even while actor is inactive. Namespace `DarkFantasy.EventFocus`. `Acquire()` returns an independent `IDisposable`; releasing one lease cannot clear another. `Blocks(Component)` finds gate on self/parents. Dialogue agent owns adding/reusing gate on player root and releasing only its own lease; it agreed to DefaultExecutionOrder(-200) before same-frame F inputs. No EventFocusPlayer/Source/Sequence or network module imported.

Applied main event-focus guide and unity-scripting skill. Local adaptations preserve Escape/system cursor handling and existing gravity/braking. HeadYawLook has no input polling and follows mover outputs, so remains untouched.

## Changed paths and behaviour

- `Assets/Game/Scripts/Locomotion/PlayerZombieMover.cs`: locked normal/autopilot input produces zero intent, cancels AutoJump and pending mouse smoothing, but continues existing horizontal braking, gravity and CharacterController integration. Recovery mouse paths reject lock. Escape cursor control remains outside gameplay gate.
- `Assets/Game/Scripts/Items/ItemHands.cs`: gate before TickReach/input; canonical `CancelForEventFocus()` cancels pending charge/reach/animated throw and hides placement preview without dropping held item. Public take/place/throw and heavy-placement adjustment reject lock. Cursor/aim eligibility hides interaction previews. Already released item physics untouched.
- `Assets/Game/Scripts/FranksConveyor/ConveyorPlayerInteraction.cs`: clears focus, previous and partial hold while blocked, does not process F; hides interaction HUD while blocked. Both file and whole FranksConveyor folder were already untracked in this checkout, so ordinary git diff stat does not show these changes.
- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.cs`: guards station arrows, microphone-toggle M and simulated-noise V via player gate. Level update, chase, world simulation and existing microphone sampling continue. Does not blanket early-return or rewrite lore.
- `Assets/Game/Scripts/Locomotion/ZombieRagdoll.cs`: canonical gate after timed automatic recovery and recovery-look tick, before manual K/R input. Existing fall/recovery physics not disabled.
- `Assets/Game/Scripts/Stealth/StealthTarget.cs`: canonical gate on locally polled Ctrl intent only. Does not suspend stealth runtime update.

FirstPersonController was investigated, not changed: FranksConveyorBuilder.Player uses FranksFarm_WatcherPlayer prefab and PlayerZombieMover; FranksFarmUpgrade.Validate explicitly rejects enabled legacy FirstPersonController. Root should verify actual live component set before runtime signoff; source cannot prove scene instance edits. No scene/prefab YAML inspected.

## Tests / validation

Added `Assets/Game/Editor/Tests/PlayerActionLocksTests.cs` and new meta: seven plain NUnit EditMode tests, no scene load/Play entry:
1. Multiple owners and idempotent lease disposal.
2. Parent/child gate lookup, unrelated player unaffected.
3. Lease disposal after player destruction.
4. Hands cancel pending charge/release, retain held item, reject take/place/throw.
5. Farm interaction clears partial hold without keyboard dependency.
6. Recovery look ignores injected mouse delta under lock.
7. Inactive player/child lookup retains acquired parent lease.

`git diff --check` on changed tracked source passes. New source inspection completed; canonical lease semantics preserved; inactive lookup adaptation documented. **Compilation/tests not run by this agent**; root must run `DarkFantasy.EditorTests.PlayerActionLocksTests` with actual Unity once dialogue/other source compilation settles. Existing movement/recovery/carry regression suites can be targeted as appropriate, noting some RecoveryLookTests enter Play and are outside this agent's authorization.

## Limits

Gate is generic and independent, but farm changes are scoped input integration, not full main EventFocus transplant. Other gameplay components outside assigned files (e.g. equipment/check/inspection systems if present on actor) require their own audit before claiming universal action suppression. No network session validated. No new dialogue camera focus behaviour added. No permissions or component enabled state changed. Existing old wife letter remains unchanged as instructed.

## Actual root-run failure and correction

Root ran 11 combined dialogue/lock EditMode checks at 12:40:53Z: 9 passed, 2 failed. Both failures used inactive test actor; default `GetComponentInParent` lookup skipped the acquired gate, so Place succeeded and recovery look rotated. Assembly timestamp was newer than guards, ruling out the suggested stale-source explanation. Fixed production lookup to include inactive hierarchy; unchanged test assertions retained. Added explicit inactive parent lookup regression. Root rerun pending; do not claim PASS yet.
