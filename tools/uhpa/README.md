# UHPA portable helpers

Run commands from the repository root. No parent-directory helper or old workstation path is required.

## Build the readable book

Python dependencies: `reportlab`, `Pillow`, `PyMuPDF`. Install a Cyrillic-capable Arial, DejaVu Sans or Liberation font family, or point `UHPA_FONT_DIR` to installed font files. Fonts are discovered on Windows, macOS and Linux; PDFs already include their fonts and need no rebuild for reading.

```sh
python tools/uhpa/publish_uhpa_book.py
python tools/uhpa/check_uhpa_book.py
```

The source is `docs/uhpa/UHPA-design-and-status.md`. Reader artifacts go to `docs/uhpa/books`; regenerable page previews go to `output/uhpa-document-qa`.

The original onboarding publisher is `docs/onboarding/publish_books.py`. It shares the portable font discovery helper and remains the rendering implementation reused by the UHPA publisher.

## Optional Unity MCP HTTP client

Prefer the Unity MCP connector available in the new session. For a local HTTP MCP server, `unity_tool.py` uses `unity_mcp_client.py` from this same directory. `UHPA_MCP_URL` overrides the server URL; the default is localhost on port8080. This does not install or start the Unity server.

The helper provides `call`, `code`, `deploy` and `tests` commands. Deployment staging is repository-relative under `output/uhpa/sources`; it is created for new edits and is not required to open an existing scene. Source modifications must still follow the Unity editor workflow in the project instructions. Archived execution receipts describe the previous verified environment; they are evidence, not configuration to copy to a new device.
