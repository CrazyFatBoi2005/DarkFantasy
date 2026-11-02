# Terminal Menu Implementation Plan

**Goal:** Replace illustrated menu with the approved Departure Mono terminal reference, keeping adaptation and RU/EN.
**Architecture:** Existing persistent menu and network services remain; MenuUi supplies mono text and terminal selection. Language stays local to the menu and rebuilds only the page while preserving connection data.
**Tech Stack:** Unity 6, uGUI, Input System, Departure Mono 1.500.

- [x] Merge canonical GD archive into the menu branch; acquire official font and SIL OFL.
- [x] Replace background/card styling with the terminal surface and highlighted text rows.
- [x] Translate all menu pages and connection states; add persistent RU/EN toggle and preserve form data.
- [x] Extend render validation to both languages, native glyph and text bounds checks.
- [x] Exercise runtime language persistence, form retention and existing local lobby flow.
- [x] Run EditMode tests, inspect final renders, review changes and update design/continuity documents.
