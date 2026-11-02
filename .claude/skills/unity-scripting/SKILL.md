---
name: unity-scripting
description: Write or change C# in this project — gameplay MonoBehaviours, editor tools, tests. Use when adding a mechanic, tuning feel, or refactoring anything under Assets/Game or Assets/AsciiRenderer.
---

# Scripting conventions

Reference implementation: `Assets/Game/Scripts/FirstPersonController.cs`. Match it, do not invent a second style.

## Rules that carry weight here

**Tunables are `[SerializeField] private` with `[Header]` groups and `[Tooltip]` on anything non-obvious.** No public fields, no magic numbers inline. A designer must be able to feel-tune from the Inspector without opening the file.

**Rules that can be stated as a pure function become a `public static` one**, and get an EditMode test. Example:

```csharp
public static float ResolveTargetSpeed(bool grounded, bool sprinting, float walk, float sprint, float airCap)
public static float ResolveAirSpeedCap(float walkSpeed, float currentSpeed)
```

`MovementSpeedTests` tests those two directly — no scene, no input device, no play mode. That is the only test shape worth writing here. If a new mechanic has a rule ("sprint cannot be gained mid-air"), extract it as a static and test it in the same change.

**Comments explain *why*, never *what*.** The existing ones read like `// Sprint is decided on the ground only. Leaving the floor latches the cap…` or `// Splitting the gravity step around the move keeps the arc frame-rate independent`. A comment restating the code is noise; a comment holding the reason a subtle line exists is why the next edit does not break it.

**Frame-rate independence is non-negotiable in movement/camera code.** Half-gravity before and after `controller.Move`, `Mathf.Exp(-dt/tau)` decay rather than `*= 0.9f`, `Vector2.SmoothDamp` with an explicit deltaTime.

**Input reads devices directly** (`Keyboard.current`, `Mouse.current`) — deliberately no `.inputactions` asset, one less file to keep in sync. Do not reintroduce one without saying so.

**Debug surface:** `showDebugOverlay` + `OnGUI`, toggled with F3. Add new telemetry there rather than to `Debug.Log` spam.

## Namespaces & assemblies

| Where | Namespace | Assembly |
|---|---|---|
| `Assets/Game/Scripts` | `DarkFantasy` | `Assembly-CSharp` |
| `Assets/Game/Editor` | `DarkFantasy.EditorTools` | `Assembly-CSharp-Editor` |
| `Assets/Game/Editor/Tests` | `DarkFantasy.EditorTests` | `Assembly-CSharp-Editor` (discovered by the test runner as-is — no asmdef needed) |
| `Assets/AsciiRenderer/*` | `AsciiRenderer[.Editor|.Tests]` | own asmdefs; Tests are `UNITY_INCLUDE_TESTS`-constrained and `autoReferenced: false` |

`Assets/AsciiRenderer/` is a vendored self-contained package. Prefer project-side changes in `Assets/Game/` over editing it — every edit there is a merge conflict with upstream and can break its 40+ tests.

## Editor tools

Anything that builds scene content or touches `.asset` files goes in `Assets/Game/Editor` as a `[MenuItem("Dark Fantasy/…")]` static, must be **idempotent**, must write through `SerializedObject` / `AssetDatabase` (never raw YAML), and must end with a `[DarkFantasy] …` summary `Debug.Log` reporting counts. See the `darkfantasy-setup` skill.

## Loop

Edit → `refresh_unity` → `read_console` → `run_tests` (EditMode). Baseline: 53 tests, 51 pass, 2 known `AsciiRuntimeControllerTests.Apply_*` failures. Details in the `unity-editor-ops` skill.
