---
name: unity-editor-ops
description: Change the live Unity project safely — scene/prefab/component edits, script edits, shader edits — and verify them. Use whenever a task touches Assets/, ProjectSettings/, or asks "does it compile / do tests pass / what's in the scene".
---

# Unity editor ops

The editor must be open on `C:\unity\darkFantasy\DarkFantasy`. Everything goes through the `unityMCP` server; nothing is applied by writing YAML by hand.

## Read before you write

- Scene contents: `find_gameobjects` (not grep over `.unity` — YAML has no readable hierarchy)
- Component values: `manage_components` action=get
- Asset exists / GUID: `manage_asset`
- Current errors: `read_console` with `types: ["error"]` **first** — a red console from someone else's edit will otherwise look like your fault

## Write

| Want | Tool |
|---|---|
| GameObject create/modify/delete | `manage_gameobject` |
| Component add/remove/set fields | `manage_components` |
| Prefab stage open/save/close | `manage_prefabs` |
| Scene open/save/create | `manage_scene` |
| Material props | `manage_material` |
| Existing C# file | `script_apply_edits` / `apply_text_edits` (`get_sha` first for a safe concurrent edit) |
| New C# file | `create_script` |
| Run an existing menu item | `execute_menu_item` |

Project-settings-level changes the above cannot reach: `Unity_RunCommand` (unity-darkfantasy server) with an `IRunCommand` C# snippet. It cannot use `System.Reflection` and cannot reference `MCPForUnity.*`.

## Verify — mandatory, in this order

```
refresh_unity            → recompile
read_console             → zero `error CS`, zero `Shader error`, zero exceptions
run_tests mode=EditMode  → then get_test_job(job_id, wait_timeout: 60)
```

Expected: **53 tests, 51 pass, 2 fail** — both `AsciiRuntimeControllerTests.Apply_*` comparing `Color` exactly (float epsilon). A third, `Apply_AssetBackedTemplateRemainsUnchanged`, fails only when `AsciiB1.mat` has been rewritten by `Apply Design 04+05` — also not yours. Any other failure, or a different total, is yours — fix it before reporting done.

For visual changes take a screenshot too: `Unity_Camera_Capture` (game view) or `Unity_SceneView_Capture2DScene`.

## Traps

- Fast play mode is on (domain reload disabled). Statics survive between play sessions — if a script relies on a fresh static, reset it in `[RuntimeInitializeOnLoadMethod]`.
- Batch mode (`Unity.exe -batchmode -projectPath …`) and the open editor fight over the project lock. Close the editor first, or don't use batch.
- A recompile invalidates `get_sha` values — re-read before a second edit.
- If MCP calls time out, the editor is probably mid-compile or showing a modal dialog. Check `Logs/Editor.log` for `MCP-FOR-UNITY:` lines before assuming the server is down.
