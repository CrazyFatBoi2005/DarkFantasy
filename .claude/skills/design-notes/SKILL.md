---
name: design-notes
description: Read or edit the game-design notebook in design/ — pitch, core loop, concepts, palette, render artifacts. Use when a task asks about the game's design intent, or when a design decision must be recorded, closed, or marked implemented.
---

# Design notes

`design/` is the designer's notebook (Russian). **Code never goes there**; the Unity project is `DarkFantasy/`. Index and house rules: `design/README.md` — read it before editing.

| File | Topic |
|---|---|
| `00-pitch.md` | Concept A — devils. Pitch, pillars, references |
| `01-core-loop.md` | Concept A — core gameplay options, possession |
| `02-concept-zombies.md` | Concept B — zombies in a tavern |
| `03-render-art-direction.md` | ASCII render: assessment, 7 direction problems, work order |
| `04-palette.wip.md` | Palette: world desaturated, magic is the only colour. Hex values |
| `05-render-artifacts.wip.md` | 14 render artifacts: symptom → cause → fix |

## Rules to follow when writing

- Status is encoded in the **filename**: no suffix = not started, `.wip` = in progress, `.done` = implemented and accepted (or moved to `complete/`). Rename → fix cross-file markdown links in the same pass.
- One file = one topic. Decisions are written as **решено / открыто**, with a date.
- Open questions go in a list at the end. Closing one = fold it into the body and strike it from the list.
- Nothing undecided is written as fact. Hypotheses get a `?`.
- Write in Russian, matching the existing files.

## Standing state

- **Concept is open**: A (devils) vs B (zombies). Do not assume one, do not blend them.
- Session frame is decided: 2–4 players, lobby, shift entry, escalation — shared by both concepts.
- Visual style is decided: ASCII stylisation.
- Meta/progression: untouched.

## Design ↔ code

`04` and `05` are the only files with values that reach code — they land in `DarkFantasySetup.ApplyDesignPalette` and `AsciiAtlasBuilder` (see the `darkfantasy-setup` skill). Changing a hex or an artifact fix there means editing that editor tool and re-running `Dark Fantasy/Apply Design 04+05`, then flipping the file to `.done` only once it is actually visible in the editor.
