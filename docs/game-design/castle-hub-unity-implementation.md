# Castle hub — Unity assembly

## Current main integration — 2026-11-29

Conflicts with `main` **69c7c0fca** are resolved and published in aeb1d5288. GitHub confirmed PR #124 is **Ready for review**, mergeable, and not merged. README and decisions retain both the team's additions and the hub entry. The conveyor scene starts from exact main, with the shared portal instance reapplied through native Unity APIs. Common Player, render settings, render shader and build settings are unchanged relative to main.

- **45/45 clean EditMode passed**, 0 failed/skipped: CastleHubAssembly8, PortalVfxPrefab5, PortalGathering7, ConveyorFieldReview4, ConveyorTreePack4, FranksConveyor17. [Current XML](references/castle-hub-unity/main-69c7c0fc/editmode-results.xml). The additional portal test checks the saved conveyor uses one shared effect with its spill lights inside it.
- Native comparison preserved **40360 non-portal object/component records** through save/reload. [Proof](references/castle-hub-unity/main-69c7c0fc/scene-preservation.txt). ExecuteAlways fire flicker was identified and saved main intensities restored through SerializedObject: 90/92 saved rows matched; the two replaced VFX light IDs are covered by exact VFX world/render/light snapshot equivalence. [Restore log](references/castle-hub-unity/main-69c7c0fc/authored-light-restore.txt).
- Fresh actual Play Mode on merged code: bound forward input moved the shared player **8.72m**, dust peaked at30/128, settled after stopping and did not emit on stone. Capsule.Move descended/returned up the ramp, existing storeroom door closed/reopened. [Proof](references/castle-hub-unity/main-69c7c0fc/play-proof.txt). Initial automation sampled before ground contact at startup; waiting for simulation frames corrected the fixture. No gameplay/controller code changed for this.
- [Fresh native control captures](references/castle-hub-unity/main-69c7c0fc/) include source conveyor before/after, hub/reverse/lower/heap, 224-row view and runtime dust observer. They were visually reviewed. The existing eight native private PR attachments remain available in the gallery. Repeat upload of control frames was blocked by extension permission; native window interaction detected user input and was stopped. No permissions changed or failed upload claimed successful.
- Temporary integration/play helpers are archived only under ignored output and removed from Assets before the clean45-test run. No Windows build, two-client test, live destination render, mail processing or GPU benchmark is claimed. No merge into main performed.

The original assembly evidence below records the earlier base and remains historical; current readiness uses the integration checks above.

2026-11-29. First walkable Unity environment assembled following the user's approved concepts v12/v13. Artistic acceptance remains open. No merge or replacement of unrelated scene work is authorized.

## Open and review

- Scene: `Assets/Game/Scenes/Game/CastleHub.unity`.
- Reusable connected environment: `Assets/Game/Art/CastleHub/CastleHubEnvironment.prefab`.
- Menus: **Dark Fantasy / Castle Hub / Open Hub**, **Build Approved Hub**, **Capture Review**. Rebuilding replaces the owned generated environment; save any manual changes first. Previous scene rollback is kept outside Assets in `output/castle-hub-unity/rollback`.
- Actual common Player prefab and common starting RingLantern are used; WASD movement and the existing conveyor interaction operate the storeroom door. Shared player/render settings and PortalFloor quest/tutorial scene were not changed.
- Worktree: `C:/Users/zakor/.codex/worktrees/castle-portal-vfx/Dark fantasy`, branch `codex/castle-portal-vfx`. [Draft PR #124](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/124).

## Native evidence and checks

Unity 6000.5.10f1, verified on source base e454644de plus this feature branch; moving-main integration is still pending. Production helpers compile and the final native build/capture exited 0. Temporary session/probe scripts were removed from Assets before the clean final check.

- **19/19 EditMode passed**, 0 failed/skipped: CastleHubAssemblyTests (8), PortalVfxPrefabTests (4), PortalGatheringTests (7). Persistent meshes/materials, shader compilation, one nested source portal and one dust pool checked. [Result XML](references/castle-hub-unity/editmode-results.xml).
- **Play Mode:** virtual W input moved the actual shared player 9.96 m; carpet dust emitted (peak 30, pool limit 128), settled after stopping and did not emit on bare stone. [Exact proof](references/castle-hub-unity/play-proof.txt).
- The actual CharacterController capsule traversed the descending collision ramp and returned, driven with capsule.Move for this check. This was not an input-driven staircase walk. Existing DoorInteract closed/reopened the storeroom correctly.
- Environment inventory: 42 MeshRenderers, 14 lights (including the two source portal spills), 135097 triangles, no rigidbodies. 130 decorative lanterns are combined visual geometry without individual lights/physics; these counts are not a GPU benchmark.
- Source carpet dimensions/transforms were preserved under a fit parent; a local material variant retains its original 64×64 texture/UV. Common source material was not edited. Sparse local light and scene fog are local; palette C and common 224-row player render remain unchanged.

![Hall, native 224-row render](references/castle-hub-unity/main-224.png)
![Reverse view toward physical entrance gates, raw diagnostic](references/castle-hub-unity/reverse-raw.png)
![Lower landing, native 224-row render](references/castle-hub-unity/lower-224.png)
![Lantern heap, raw diagnostic](references/castle-hub-unity/lantern-heap-raw.png)
![Runtime observer of actual walking/dust](references/castle-hub-unity/play-dust-observer.png)

Main/reverse/lower/heap images are native EditMode Camera.Render captures, not gameplay footage. Their review camera temporarily uses the same common carried lantern light. The runtime observer image shows actual Play Mode feet/dust at 796×448; it is not the player eye or final UI. Hidden Game view world captures were narrow 135×224, so they are not presented as landscape UI verification. No concept art is substituted for Unity evidence.

## Practical limits

- This is an isolated walkable scene and reusable environment, not yet the boot/PortalFloor replacement; build settings and current tutorial/quest flow are unchanged.
- FarmDestination.png is a stored actual game capture copied from `docs/testing/frank-house-prefab/conveyor-exterior-after.png`, softly layered in front of the unchanged source VFX. It is a static snapshot, not a second live world/camera. Destination updates and activation by quest state remain pending.
- Whole-party travel, quest completion/return gating, remote-client dust, letter handling, opening the main gates and replacement gallery access are not implemented or validated here. The iron mail receiver is visual; the existing storeroom door is interactive.
- No Windows player build, two-client session or GPU measurement. Existing project licensing/deprecation messages remain; globally clean logs are not claimed.
- **Native GitHub attachments delivered:** [eight captioned screenshots](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/124#issuecomment-7245201659), plus the hall image and gallery link in the PR description. Uploaded through the ordinary Windows file picker after the extension chooser route was blocked; no extension permissions changed. After publication/reload, all eight images decoded at expected dimensions through private-user-images delivery in signed-in Chrome. No signed URLs retained. PR stays draft for main integration; GitHub currently reports FranksConveyor/README/decisions conflicts. No merge performed.

## Accepted scope

- Tall Gothic hall in current skeleton-based project art direction; one rear-central conveyor VFX portal with a faint farm destination, bridge window left, dark physical gates opposite.
- One central worn carpet with bounded footstep dust. No wall rugs, sheep plaque, side runners or upward stair left of portal. Upper gallery remains architectural; replacement access is unresolved.
- Right-hand descent to adjacent lower storeroom/necromancer rooms. Huge chaotic decorative lantern mound; heavy square/boxy iron door with a letter-only receiver.
- Reuse shared Player, lantern materials/meshes, DoorInteract/ConveyorInteraction and QuestPortalVFX. Preserve existing PortalFloor tutorial/quest systems and FranksConveyor scene.

## Implementation sequence

1. Native Unity asset inspection and baseline compilation; verify actual dimensions/material references and available editor slot.
2. Rebuildable editor-authoring tool, ProBuilder-authored architecture, stable mesh/material assets and one environment prefab. Create CastleHub scene with shared player for a walkable in-engine review.
3. Reuse existing door interaction for the storeroom. Mail receiver remains visual until actual mail rules/items are specified. Bound rug dust to grounded movement on its surface, one shared particle pool; no per-particle network/physics objects. Combine decorative lantern geometry without per-lantern lights/rigidbodies.
4. Native captures from entrance, portal reverse, and lower landing; tune against v12/v13. Verify walking, stair clearance/collision, doors, carpet dust and asset references. Run focused tests and distinguish actual Play proof from EditMode captures.
5. Save exact evidence/current limitations, publish in PR #124, retain branch/worktree while unmerged. Current branch predates moving main; reconcile integration conflicts safely before claiming main compatibility.

Initial dimensions are implementation hypotheses, not balance decisions. No new quest structure, tutorial redesign, mail progression or independent per-player scene travel is introduced by the environment authoring. Party transition requirements remain recorded; do not claim they are tested merely by completing the room.

## Current environment

Existing prepared task worktree codex/castle-portal-vfx is reused to preserve its verified shared VFX and local Unity cache. Herdr unavailable. No Unity MCP tool is exposed in this session; native Editor APIs drive authoring. Scene/prefab/material serialization is performed by Unity, never handcrafted YAML. Baseline asset inspection verified shared sources; the legacy ASCII sections of blockout-3d are superseded by current render/style instructions.
