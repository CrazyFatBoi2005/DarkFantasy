# Collectible teeth prototype

2026-11-03. User authorized separate ordinary tooth prefabs, invisible mouth slots and collection/insertion. No class abilities or reward/economy benefits are added.

## Player behavior

With an empty hand, aim at Item_Tooth and release E as for an ordinary pickup. The shared ItemHands query/cursor selects it only while a mouth has space. It installs directly instead of remaining held. Existing placement/charging/throwing and occupied-hand input are unchanged. Full mouth leaves the tooth active in the world. No visible gum pits or slot indicators are created.

One ordinary closed 20-triangle ivory mesh and shared matte material supply both Tooth_Installed (no colliders/physics/network object) and Item_Tooth (world collider, kinematic non-gravity rigidbody, HeldItem, NetworkObject, ToothPickup). No independent physics on installed teeth.

## Model integration API

Call `DarkFantasy.EditorTools.ToothSetup.BuildAssets()` once to create/update assets. After assigning final humanoid visual, call `ToothSetup.ConfigurePlayer(host)` on each player host before network spawn, then save its prefab/scene.

This adds ToothMouthLayout and ToothMouth. Slots follow the actual Head (and optional Jaw) bone. Initial prototype is 4 slots per row (8 total), configurable in ToothMouthLayout; this is NOT an accepted final tooth count. Layout coordinates are normalized by measured head size in character right/up/forward axes. Default mouthOffset `(0,.14,.42)` fits the inspected Gloom head approximately: ~.10m above and ~.30m forward of the head bone. Row width .28, row gap .065 and tooth scale .065 are fitting hypotheses.

To tune on final mesh, change layout then call `ToothSetup.ConfigurePlayer(host, true)` to rebuild slots. Without true, existing transforms are retained for artist tuning. Slots are stable names Upper_00... and Lower_00..., sorted by name. Upper teeth point down, lower up. Local transforms counter-scale the imported skeleton so physical size follows measured head; later owner skull hiding also hides the child teeth naturally. Slot roots and teeth remain with head on future detachment.

A NetworkObject must exist on the player before network spawn. Unity's default network-prefab list includes Item_Tooth. Dynamically created world teeth must be spawned by the server; unspawned local pickups cannot be collected in an active network session. Existing scene teeth can be authored as scene NetworkObjects. The prototype does not populate a game level or create an infinite reward spawner.

## State and authority

Offline: collection validates distance (default 3m) and unobstructed ray; accepted pickup becomes inactive. Network: owner sends a NetworkObjectReference to ToothMouth on their own object. Server validates sender ownership, actual spawned ToothPickup component, active/unconsumed/not-held status, range, obstruction and mouth capacity. Server chooses uniformly among free positions and publishes an occupancy bitmask; clients never reroll. Network pickup is stationary and despawned only after accepted grant. Each server spawn gets a GUID reward token rather than a recyclable NetworkObjectId; authored rewardId can identify persistent placed rewards. Tokens need not be replicated because only the server validates grants. Full/duplicate/invalid requests do not consume it.

`ToothMouth.TryGrant(stableRewardId, out slotId)` is the authority-only reward API for later NPC/quest rewards. Stable ID is deduplicated. `CaptureState()` and `RestoreState(snapshot)` preserve named occupied slots and reward IDs, with no reroll. Capture/restore are server-only during a network session. Persistence storage and reconnect identity remain outside this prototype; caller must retain the snapshot. No state is cleared by enable/disable, get-up or head visibility changes.

## Boundaries

Only 64 slots maximum (network bitmask); final count below this is configurable. No extraction, currency, tooth damage/loss, rewards, inventory overflow or Tooth Mafia allegiance rules are invented. Full mouth simply refuses a world pickup. Model has to be toothless independently; this system does not erase baked-in source teeth or modify textures.

## Validation

Focused EditMode coverage exercises empty start, free-slot mapping, duplicate rewards, full-mouth preservation, 64th bit, snapshot stable IDs/history, offline pickup/consumption, range/wall rejection, and inherited head-scale hiding. No claim of two-client networking or visual acceptance from compile/unit checks.

Focused Unity 6000.5.10f1 import/NGO code processing and asset authoring succeeded. Initial 10 logic/offline tests passed; an additional asset geometry regression checks shared mesh/material, exactly 20 triangles, outward winding and absence of installed physics. Report path: output/collectible-teeth/results.xml. Full two-client network behavior remains a manual integration check, not claimed tested here.

Final focused result: **20 passed, 0 failed** (12 tooth tests plus 8 existing ItemHands target/cursor tests), Unity 6000.5.10f1 EditMode. Actual asset build and NGO code postprocessing also passed. No two-client or manual visual acceptance run.

## Tooth Mafia sources — proposals for user review

These are design options, not implemented quests or accepted economy rules.

1. **Fairy collection contracts (recommended starting point).** The Mafia posts an expedition order to retrieve a particular debtor's missing tooth/cache. Players follow environmental clues and bring proof or recovered property back; the fairy dentist awards/installs one ordinary tooth. This supports exploration and a readable completion reward, while sources can vary per mission. Avoid making every container drop teeth; use finite authored contract rewards and stable grant IDs. Difficulty comes from obtaining the contract objective, not dental menus.
2. **Extraction jobs.** A fairy provides a simple tool and points to a dangerous creature or cursed remains. The team exposes a weak moment, extracts one available tooth and escapes. This offers physical comedy and risk, but requires target interaction/creature rules and protection against repeatedly farming the same target. Do not assume ordinary zombies begin with extractable teeth; user base starts empty. Each source needs an explicitly limited yield.
3. **Dentist barter.** The Mafia has a stock of ordinary teeth; expedition finds and special favors purchase installation. This is easiest to explain and allows optional exploration rewards, but can turn into routine shopping unless requests meaningfully vary. Any tooth price, stock replenishment or alternative currency remains a proposal requiring separate balancing.

For the current linear adventure, begin with contracts: poster gives a clear shared objective, acquisition leaves room for class/tool solutions, fairy installation gives a visible changed smile. The runtime's world pickup auto-insertion is a technical prototype; choosing return-to-dentist installation would require a separate carried-reward inventory step, so do not present it as already implemented.
