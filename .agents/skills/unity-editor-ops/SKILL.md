---
name: unity-editor-ops
description: Inspect and change the DarkFantasy Unity project through Unity MCP or Editor APIs. Use for scene, prefab, component, script, shader and project settings work, and for compile, test or visual verification.
---

# Unity editor ops

Read the Editor version from `ProjectSettings/ProjectVersion.txt`. Verify the running project's absolute path before using any Editor tool. Reserve affected files with the [session registry](../../../docs/team/README.md#реестр-занятых-файлов) before editing. Only the scene owner edits or saves it. Use Unity APIs for writing scenes and prefabs.

## Live Editor through Unity MCP

DarkFantasy pins Coplay MCP for Unity in `Packages/manifest.json`. Use the tools exposed by the current `UnityMCP` server. From the MCP resource list, find `mcpforunity://instances` and the project and editor state resources. Select the exact instance with `set_active_instance(instance="Name@hash")` if routing points to an old checkout or several instances are connected. Rediscover the instance after moving the checkout or when a stored ID stops resolving. Where resources are unavailable in the client, a read-only `execute_code` call returning `UnityEngine.Application.dataPath` can verify the selected project. Keep safety checks enabled.

| Task | Tool and action |
|---|---|
| Check existing Console errors | `read_console(action="get", types=["error"])` before changing anything |
| Inspect active scene and hierarchy | `manage_scene(action="get_active")` or `get_hierarchy` with a small `page_size` and `next_cursor` |
| Find a scene object | `find_gameobjects` by name, path or component. Use its instance ID and the GameObject component resources listed by the server to read serialized values |
| Inspect asset path and GUID | `manage_asset(action="get_info", path="Assets/…")` |
| Inspect a prefab | `manage_prefabs` with `get_info` or `get_hierarchy` |
| Change scene objects or components | `manage_gameobject` for objects, `manage_components` with `add`, `remove` or `set_property` |
| Change and save a prefab or scene | `manage_prefabs` with `modify_contents` or the prefab-stage actions. `manage_scene` with `load` or `save` |
| Change a material or shader | `manage_material` or `manage_shader` |
| Edit an existing C# file through MCP | Get its SHA with `get_sha(uri="Assets/…")`, then use it as `precondition_sha256` in `apply_text_edits`. Re-read and obtain a new SHA if the file changed |
| Create a C# file or run an Editor menu item | `create_script` or `execute_menu_item(menu_path="…")` after confirming the menu path |
| Capture a view | `manage_camera(action="screenshot", capture_source="scene_view", output_folder="output/…")`. Use `game_view` for runtime evidence and omit `camera` when the HUD must be captured |

For settings that need Editor APIs, use an existing project Editor command where possible. If `execute_code` is exposed, use a scoped C# snippet with safety checks enabled and reserve every file it can write. Review the resulting diff.

## Verification

1. After script or asset edits, refresh only when necessary. Use `unity status` to verify the project path and `unity recompile "$PWD"` for script compilation. If Pipeline is unavailable, verify the MCP instance and fall back to `refresh_unity(scope="scripts", mode="if_dirty", compile="request", wait_for_ready=true)`. Wait for compilation and reload, then read the diagnostics and distinguish fresh errors from the Console baseline. On a timeout, check the editor state, modal dialogs and the Unity Editor log before retrying.
2. For an affected test, call `run_tests(mode="EditMode", test_names=["Fully.Qualified.TestName"])`. Poll `get_test_job(job_id=..., wait_timeout=30)` until it finishes and report the returned counts. Use Play Mode only for behavior or rendering that needs it.
3. For visible changes, capture comparable views and verify that the images were written. Prefer Scene View or an Edit Mode camera where it shows the result. Follow the evidence rules in `AGENTS.md`.

Fast Enter Play Mode disables domain reload in this project. Static state can survive between Play Mode runs.

## Unity CLI and batch mode

- `unity --version` reports the CLI version. `unity editors` lists Editor installations and releases. `unity pipeline editors` reports running editors and whether their Pipeline bridge is installed and reachable. Use the reported project path to identify the correct process.
- DarkFantasy pins `com.unity.pipeline` alongside Coplay MCP for Unity. Check readiness with `unity status`. Run a read-only check with `unity command --project-path "$PWD" scene list_open`. Request live recompilation with `unity recompile "$PWD"` and wait for the result. A clean checkout may report `up_to_date`.
- `unity test "$PWD" --mode EditMode --filter 'Fully.Qualified.TestName' --output /tmp/darkfantasy-tests.xml` is the CLI batch route. For an existing headless script, use `unity run` or the installed Editor binary with `-batchmode -projectPath` and the appropriate flags. Before starting a batch Editor, confirm this checkout is closed and one of the two machine-wide Editor slots is free. Keep any open shared Editor running and use its MCP session for testing instead. See the [official Unity CLI reference](https://docs.unity.com/en-us/unity-cli/reference/editor-project-commands).

## Last live check

On `main` with Editor `6000.5.10f1`, Coplay MCP `10.1.0` and Unity CLI `1.0.0`, verified instance selection, project path, Console reads, active scene and hierarchy, GameObject search, prefab and asset info, script SHA, Scene View PNG and one passing filtered Edit Mode test. `unity editors` and `unity pipeline editors` worked. With Unity Pipeline `1.0.1`, also verified `unity status`, `unity command … scene list_open`, `gameobject find`, and `unity recompile` on the same running editor. MCP scene and object queries still worked after compilation. Batch test flags were checked against local CLI help. The batch test itself requires a free checkout, and Editor write actions are listed from the exposed MCP schemas.
