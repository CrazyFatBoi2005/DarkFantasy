# DarkFantasy — agent guide

Single source of truth for any agent (Claude Code, Codex, other). `CLAUDE.md` just imports this file.

## Layout

```
<repo-root>/             the Unity project AND the git repo root
  AGENTS.md              ← this file
  CLAUDE.md              imports AGENTS.md
  .claude/skills/         project workflow instructions
  design/                game-design notes (Russian). See design/README.md for its own rules.
  assets-review/         asset-review notes and hub plans
  docs/                  technical implementation plans
  Assets/                Unity assets and scripts
  Packages/              Unity package configuration
  ProjectSettings/       Unity project configuration
```

Unity **6000.5.4f1**, URP 17.5, Cinemachine 3.1.6, new Input System, Netcode for GameObjects 2.13.
Active scene (only enabled build scene): `Assets/Game/Scenes/DarkFantasy_Test.unity`.

| Path | What |
|---|---|
| `Assets/Game/Scripts/FirstPersonController.cs` | player movement; speed logic is static + unit-tested |
| `Assets/Game/Editor/DarkFantasySetup.cs` | `Dark Fantasy/*` menu items — scene build, ASCII install, palette, cleanup |
| `Assets/Game/Editor/AsciiAtlasBuilder.cs` | `Dark Fantasy/Rebuild ASCII Atlas` |
| `Assets/Game/Editor/Tests/MovementSpeedTests.cs` | EditMode tests, run from `Assembly-CSharp-Editor` (no asmdef needed — they are discovered) |
| `Assets/Game/Scripts/Items/` | held items: `HeldItem` (grip + hand count), `ItemHands` (take/place/throw), `HeldItemMath` (grip snap, unit-tested) |
| `Assets/Game/Editor/TorchItemSetup.cs` | `Dark Fantasy/Build Torch Item` — torch prefab + Player wiring |
| `Assets/AsciiRenderer/` | self-contained ASCII fullscreen-pass package: Runtime + Editor + EditMode tests, own asmdefs |
| `Assets/SourceFiles/Settings/PC_Renderer.asset` | URP renderer; holds `ASCII Renderer B1` + `ScreenSpaceAmbientOcclusion` |
| `Assets/Game/Scripts/Net/` | lobby (named messages, no NetworkObject), `NetPlayer` owner gating + roles, `MazeGame` round rules, `Maze` generator (unit-tested) |
| `Assets/Game/Scripts/Voice/` | Vivox service, zombie DSP chain, `VoiceRuntime` (connects on session start), `VoiceSettingsHud` (F2) |
| `Assets/Game/Editor/MiniGameSetup.cs` | `Dark Fantasy/Minigames/*` — net player prefab, Lobby/Maze/Playground scenes, build settings |
| `Assets/Game/Rendering/PlanarMirror.cs` | the Playground mirror: reflection camera → RT → screen-space blit |

## Co-op playtest build

`Dark Fantasy/Minigames/Build All` writes everything, in this order: `NetPlayer.prefab`, `Maze.unity`,
`Playground.unity`, `Lobby.unity`, build settings (Lobby is scene 0).

- **`NetPlayer.prefab` is a SNAPSHOT of the Player in `DarkFantasy_Test.unity`**, not a fresh
  `Possess Player Zombie`. That scene Player carries hand-tuned springs and a hand-placed item
  socket; rebuilding from the possess tool would hand the playtest a different character. Re-run
  `Build Net Player Prefab` after tuning the scene Player, never instead of it.
- Roles: server picks one monster at random per round. The monster is scaled 1.55× and its lights
  (held torch + a lantern `NetPlayer` adds) go red. Survivors keep the warm torch.
- In-game keys: **F1** lobby, **F2** voice devices/volume, **F3** round status + the host's
  Start button.
- Voice connects when the network session starts, not on Play — solo Play in the testbed must stay
  fast and quiet. Needs UGS linked (Project Settings ▸ Services), same as Relay.
- The mirror shows the OWNER headless: `HeadSelfHide` shrinks the local skull and the reflection
  renders from the local camera's scene. That is the documented cost of the first-person trick, not
  a mirror bug. Other players look complete in it.

`Assets/SourceFiles/` is the leftover Unity Learn tutorial folder — only `Settings/`, `Fonts/`, `Textures/` still matter; the rest was removed by `Dark Fantasy/Clean Tutorial Content`.

## Editing the project

Unity Editor must be running with this project open — both MCP servers talk to the live editor.

- **`unityMCP`** (MCP for Unity, `com.coplaydev.unity-mcp` v10.1.0) — the main one: `manage_gameobject`, `manage_scene`, `manage_prefabs`, `manage_asset`, `manage_components`, `manage_shader`, `read_console`, `execute_menu_item`, `run_tests`/`get_test_job`, script editing. Prefer it for anything structural.
  stdio transport: Unity listens on TCP 6400, server (`uvx --from mcpforunityserver==10.1.0 mcp-for-unity`) dials in. Auto-starts on domain reload (`MCPForUnity.UseHttpTransport=false`, `MCPForUnity.AutoStartOnLoad=true` in EditorPrefs).
- **`unity-darkfantasy`** (Unity's own relay, `com.unity.ai.assistant`) — 7 tools. `Unity_RunCommand` compiles and runs arbitrary editor C# (`IRunCommand`); good for project settings and one-offs. Its sandbox rejects `System.Reflection` and cannot reference `MCPForUnity.*` assemblies. `Unity_Camera_Capture` / `Unity_SceneView_Capture2DScene` for screenshots.

Editor log: `Logs/Editor.log`, MCP lines prefixed `MCP-FOR-UNITY:` (`MCPForUnity.DebugLogs=true`).

### Verify loop — do not skip

After any script or asset change:

1. `refresh_unity` (or let the editor recompile)
2. `read_console` — check for `error CS`, `Shader error`, exceptions
3. `run_tests` mode=EditMode → poll `get_test_job` with `wait_timeout: 60`

A change is not done until the console is clean and the test count matches the baseline below.

### Test baseline (2026-08-01)

173 EditMode tests, **169 pass / 2 fail / 2 skipped**. Both failures are pre-existing, in `AsciiRenderer.Tests.AsciiRuntimeControllerTests`:

- `Apply_FreshDefaultsMatchApprovedB1WithoutManualSettingsEdits` — `Color` compared exactly, fails on float epsilon (the printed Expected and But-was are identical)
- `Apply_ValidDependenciesAppliesEverySettingAndUsesUrpSourceVariant` — same epsilon problem

A third one, `Apply_AssetBackedTemplateRemainsUnchanged`, flips: it fails whenever `AsciiB1.mat` carries a property set the test snapshot does not know (`_DepthFadeDistance` present, `_EffectEnabled` gone) — i.e. after `Apply Design 04+05` has touched the material asset. Not a regression either.

Do not treat those as caused by your change. Anything beyond them is yours.

## Batch mode

Heavy work without occupying the editor (import, installers, CI):

```
"C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe" -batchmode -quit -projectPath C:\unity\darkFantasy\DarkFantasy -executeMethod <Namespace.Class.Method> -logFile -
```

Batch and the live editor cannot hold the project lock at the same time — close one first.

## Gotchas

- **Fast play mode is on** (`m_EnterPlayModeOptions: 1`, domain reload disabled) — statics and event handlers are *not* reset between play sessions. Reset state in `[RuntimeInitializeOnLoadMethod]` if a script depends on fresh statics.
- **Never trigger a script compile while the editor is in play mode** (no `refresh_unity` with pending script changes, no asset imports that compile). An in-play domain reload half-kills MonoBehaviours: Unity stops calling their `Update`/`LateUpdate`, interface-typed and delegate fields come back null, and the character glides frozen in its last pose — four play tests died this way. Two guards exist and BOTH matter: the machine pref `ScriptCompilationDuringPlay=1` queues ordinary compiles, and `PlayModeReloadLock` (editor script, `LockReloadAssemblies` while playing) blocks what the pref cannot — the **forced synchronous recompiles** the MCP bridge's refresh issues, from any agent session sharing the editor. Queued reloads land the moment play exits. If the freeze appears anyway, exit play mode — do not debug the "broken" rig, it is not broken.
- **Never export `zombie-rigged.fbx` from Blender with `bake_anim=True`.** With `bake_anim_use_all_actions` the exporter leaves the skeleton nodes in the last baked frame instead of the rest pose, and Unity takes that as the bind pose — the humanoid avatar comes out folded, legs crossed. Export the model with `bake_anim=False`; animations go to a separate FBX. Verified 2026-07-27: with baking, `LeftFoot` imports at `-0.236` instead of `-0.183`; without it, the bind matches Blender's rest pose to three decimals.
- **Do not sample animations on the scene instance of a rig** (`AnimationMode.SampleAnimationClip` on a scene GameObject). The sampled pose is written as prefab property overrides and survives a scene save — the character then sits in a stale pose forever, while a fresh prefab instance looks fine, so the bug hides from any asset-side check. Sample on a temporary instance parked away from the level instead.
- **A planar mirror whose plane normal points the wrong way renders BLANK, not backwards.** The oblique near plane then has the whole room on its far side and clips every object away, leaving a flat wash of background colour that reads as a broken shader. A Unity Quad's face normal is its local **+Z**, i.e. `transform.forward` — so `PlanarMirror.Normal` is `transform.forward` and the quad is rotated to FACE the room. Verified 2026-08-01 by flipping it and watching the reflection collapse to one colour.
- **The reflection RenderTexture is linear, not sRGB.** Dumping it with `ReadPixels` + `EncodeToPNG` writes linear values into a gamma file, so a perfectly good reflection comes out looking black. Raise it to ~1/2.2 before judging a dump, or judge it on screen instead.
- Everything in `Dark Fantasy/*` is **idempotent** — re-running after a failure is safe and expected. Keep it that way when adding steps.
- Tutorial content (`Assets/Prefabs`, `Assets/Scenes/GetStarted_Scene.unity`, `Assets/SourceFiles/Scripts`, …) was intentionally removed by `Clean Tutorial Content` — do not "restore" it.
- `.gitattributes` ships Unity's LFS patterns. Stage new binaries through Git LFS; use `git add --renormalize <paths>` when converting already tracked files to LFS pointers.
- Never hand-edit URP `.asset` YAML — go through `SerializedObject` in an editor script (see `DarkFantasySetup.InstallAsciiFeature`).
- **The ASCII renderer goes into a scene only as `Assets/Game/Prefabs/AsciiRendererB1.prefab`.** Never `AddComponent<AsciiRuntimeController>` by hand and never type settings into it: a fresh component carries field *defaults*, and those are a different render, not a milder one — 64 columns against 640, a 10-tile alphabet against the measured 19, no edge strokes, no depth fade, no `?` pass, and the package's old sample atlas instead of the built one. It has happened: a scene was found rendering at defaults while the committed scene still had the approved numbers. The approved values live in one table, `AsciiRendererPrefab.ApplyApprovedSettings`, the prefab is generated from it by `Dark Fantasy/Rebuild ASCII Renderer Prefab`, and `AsciiRendererPrefabTests` fails if the two drift apart. `Install ASCII Feature` and `Apply Design 04+05` both go through the prefab.

## Design docs

`design/` is the designer's notebook, code never goes there. Status lives in the filename: no suffix = not started, `.wip` = in progress, `.done` = shipped. Concept A (devils) vs B (zombies) is still **open** — do not assume one.

## Portal session flow (2026-11-02)

Lobby HOST/JOIN now automatically enters `PortalFloor`. Physical readiness is server-owned by
`HubPortal` / `PortalGathering`: all connected and scene-synchronised bodies in the volume for 3s.
`PortalSessionFlow` handles load completion, rejects joins once departure commits, starts the Maze
test round, and returns disconnected peers to a fresh Lobby. Escape opens the adaptive session page.
The old Ready/Start/scene-choice menu no longer controls this path. Maze remains a testbed, not campaign content.
Use `Dark Fantasy/Install Portal Session` to attach gameplay to the existing PortalFloor without rebuilding it.
`PortalFloorBuilder` invokes the same installer. Build settings include PortalFloor after Lobby.
230 EditMode tests: 226 pass, the same 2 known Color epsilon failures, 2 skipped.
`AdaptiveMenuSmoke.Run` verifies full solo entry/portal/cancel/Maze/shutdown/rehost.
`PortalProofBuild.Build` + the explicit development-only `-portal-proof host|client <result-path>` probe
verify two local processes (Direct port 17877), no voice/Relay. Results under output/menu-review/portal-*.
