# Integrate Visible ASCII Renderer Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Install the validated 64-column B1 ASCII renderer into `C:\unity\darkFantasy\DarkFantasy` and activate it in the existing PC URP renderer and first enabled scene.

**Architecture:** Copy the self-contained `Assets/AsciiRenderer` package with its stable Unity meta files. Add an idempotent Editor installer that appends one `FullScreenPassRendererFeature` to `PC_Renderer.asset`, preserves the existing SSAO feature, creates one scene controller, and wires the validated material and atlas without editing URP YAML by hand.

**Tech Stack:** Unity 6000.x, URP 17.5, C#, ShaderLab/HLSL, Unity Editor automation, Unity Test Framework.

---

### Task 1: Import the validated renderer package

**Files:**
- Create: `Assets/AsciiRenderer/**`
- Create: `Assets/AsciiRenderer.meta`

- [ ] Copy the exact validated package and metas:

```powershell
Copy-Item -LiteralPath 'C:\Users\1nternetDirector\Documents\Codex\2026-07-22\https-studioaaa-com-product-dither-boy-2\outputs\UnityAsciiRendererProject\Assets\AsciiRenderer' -Destination 'C:\unity\darkFantasy\DarkFantasy\Assets\AsciiRenderer' -Recurse
Copy-Item -LiteralPath 'C:\Users\1nternetDirector\Documents\Codex\2026-07-22\https-studioaaa-com-product-dither-boy-2\outputs\UnityAsciiRendererProject\Assets\AsciiRenderer.meta' -Destination 'C:\unity\darkFantasy\DarkFantasy\Assets\AsciiRenderer.meta'
```

- [ ] Verify source and destination SHA-256 manifests are identical before project-specific additions.

### Task 2: Add an idempotent project installer

**Files:**
- Modify: `Assets/AsciiRenderer/Editor/AsciiRenderer.Editor.asmdef`
- Create: `Assets/AsciiRenderer/Editor/AsciiDarkFantasyInstaller.cs`

- [ ] Add `Unity.RenderPipelines.Universal.Runtime` to the Editor assembly references.

- [ ] Implement `AsciiDarkFantasyInstaller.Install()` with these exact invariants:

```csharp
var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(
    "Assets/SourceFiles/Settings/PC_Renderer.asset");
var feature = renderer.rendererFeatures
    .OfType<FullScreenPassRendererFeature>()
    .FirstOrDefault(value => value != null && value.name == "ASCII Renderer B1");
if (feature == null)
{
    feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
    feature.name = "ASCII Renderer B1";
    AssetDatabase.AddObjectToAsset(feature, renderer);
    renderer.rendererFeatures.Add(feature);
}
feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
feature.fetchColorBuffer = true;
feature.requirements = ScriptableRenderPassInput.None;
feature.passIndex = 0;
feature.bindDepthStencilAttachment = false;
feature.passMaterial = AssetDatabase.LoadAssetAtPath<Material>(
    "Assets/AsciiRenderer/Materials/AsciiB1.mat");
```

The installer opens the first enabled `EditorBuildSettings` scene, reuses or creates a root GameObject named `ASCII Renderer B1`, adds `AsciiRuntimeController`, assigns the feature/material/atlas through `SerializedObject`, applies the controller, marks the renderer and scene dirty, and saves both. A second invocation must reuse both objects and leave exactly one ASCII feature and one controller.

### Task 3: Import, install, and verify

**Files:**
- Modify: `Assets/SourceFiles/Settings/PC_Renderer.asset`
- Modify: `Assets/Scenes/GetStarted_Scene.unity`

- [ ] Run Unity import using installed Editor `6000.5.4f1` and scan the log for `error CS`, `Shader error`, and unhandled exceptions.

- [ ] Execute `AsciiRenderer.Editor.AsciiDarkFantasyInstaller.Install` twice in batch mode. Expected: the second pass reports one existing feature and one existing controller, with no duplicate subassets.

- [ ] Run the copied EditMode suite. Expected: 49/49 tests pass.

- [ ] Verify `PC_Renderer.asset` still contains `ScreenSpaceAmbientOcclusion` plus exactly one `ASCII Renderer B1`, and the scene contains exactly one enabled `AsciiRuntimeController` wired to the project material and atlas.

### Task 4: Final safety checks

- [ ] Compare the current Git status with the initial all-untracked baseline; only the renderer package, installer, one renderer asset, one scene, and this plan are intentional additions/changes.
- [ ] Do not commit because the repository has no initial commit and all existing project content is untracked.
- [ ] Report the exact Unity project path, activation state, test count, and any remaining manual step.

## Self-review

- The plan preserves existing SSAO and does not replace PC/Mobile URP assets.
- Installation is idempotent and uses Unity APIs rather than fragile YAML edits.
- Runtime and offline renderer functionality, stable meta GUIDs, tests, and existing project changes are preserved.
