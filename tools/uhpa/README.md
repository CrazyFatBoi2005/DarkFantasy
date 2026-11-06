# UHPA portable helpers

Run commands from the repository root. No parent-directory helper or old workstation path is required.

Актуальный порядок работ: [роадмап](../../docs/uhpa/ROADMAP.md) и [план фазы A](../../docs/uhpa/plans/phase-a-foundation.md). История этапов — в [краткой заметке](../../docs/uhpa/notes/history-stages-1-5.md).

## Optional Unity MCP HTTP client

Prefer the Unity MCP connector available in the new session. For a local HTTP MCP server, `unity_tool.py` uses `unity_mcp_client.py` from this same directory. `UHPA_MCP_URL` overrides the server URL; the default is localhost on port8080. This does not install or start the Unity server.

The helper provides `call`, `code`, `deploy` and `tests` commands. Deployment staging is repository-relative under `output/uhpa/sources`; it is created for new edits and is not required to open an existing scene. Source modifications must still follow the Unity editor workflow in the project instructions.
