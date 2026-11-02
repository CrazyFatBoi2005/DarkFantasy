# Handoff: model-independent rigid wardrobe

## Current State Summary

User approved shared bare base direction and explicitly requested wardrobe code with subagents plus simple test trinkets before the final base arrives. Implemented rigid socket wardrobe, persistent item definitions/prefabs, isolated interactive demo and tests in Herdr branch codex/character-wardrobe. Runtime and demo workers plus independent reviewer participated.

## Important Context

No final base generated or changed. Current dressed Meshy character is a temporary stand only. Wardrobe sockets are arbitrary named transforms; generic mannequin has no Animator. Do not claim automatic fitting, skinned clothing, body masking, network replication, class selection, tooth acquisition or player inventory. Those are separate future work.

## Work Completed

WardrobeItem, WardrobeSocket and CharacterWardrobe support equip/replace/remove/clear/rebind, validating missing/duplicate points and retaining outfit on failure. Serialized records survive scene reload; definitions survive loss of old model. Initial loadout applies once and deliberate empty state persists. Seven generated props: pot hat, crown, two glove blocks, two boots and belt charm. Separate demo has six equipped slots on each of two bases, Russian controls and saved scene. No existing player prefab or gameplay scene changed.

## Decisions Made

Stable string slot IDs avoid dependency on bone names. Each model authors its sockets and rest scale; dynamic head shrink remains inherited. Rebind stages replacements before disposing old outfit. Rigid-only first slice permits base-independent work now. Reviewer found hot-reload dictionary cache and empty/default loadout lifecycle issues; both fixed.

## Critical Files

- Assets/Game/Scripts/Wardrobe/CharacterWardrobe.cs
- Assets/Game/Scripts/Wardrobe/WardrobeSocket.cs
- Assets/Game/Scripts/Wardrobe/WardrobeItem.cs
- Assets/Game/Scripts/WardrobeDemo/WardrobeDemoController.cs
- Assets/Game/Editor/WardrobeDemoSetup.cs
- Assets/Game/Editor/Tests/WardrobeTests.cs
- Assets/Game/Scenes/WardrobeDemo.unity
- Assets/Game/Art/WardrobeDemo/ — persistent generated assets.
- docs/characters/wardrobe.md — Russian setup guide and limitations.
- output/wardrobe-demo/test-results.xml — focused validation.

## Validation Performed

Unity 6000.5.10f1 batch demo builder reloaded saved scene and found two bases, twelve equipped instances and seven definitions without colliders. 12/12 tests passed including saved scene replacement and actual Play Mode controls: swap, transfer, clear, restore. Missing prefab/socket, duplicate sockets, failed rebind, destroyed previous model, intentional empty reload and head hiding covered. Rendered preview visually inspected for both stands and attached objects. No multiplayer test, because no network protocol added.

## Immediate Next Steps

1. Open Assets/Game/Scenes/WardrobeDemo.unity and press Play to use the fitting controls.
2. For final base add WardrobeSocket children and assign ModelRoot, then use Rebind; tune physical placement for the new proportions.
3. Implement deforming garment binding or network synchronization only within separately requested scope.

## Workspace Differences

Primary checkout has unrelated scene, package/settings, design and output changes from other chats. Preserve all. Branch-local Unity package/version upgrades restored and excluded. Independent APFS-cloned Library used for batch validation. Model/animation source assets remain untouched.

## Blockers And Open Questions

No blocker to this rigid wardrobe slice. Final base, clothing topology and network equipment authority remain outside this delivery. Do not use the demo's built-in Meshy clothes as evidence that base garments can be removed.
