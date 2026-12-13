# OR1 submission checklist — deadline 13 Dec 2026, 23:59

The teacher allowed a Windows build on Itch.io instead of a signed Android build and a store page. Everything below follows the course brief with that change.

## Captain uploads once: `TeamName_OR1_Final.zip`

| Item | Where it comes from | Status |
|---|---|---|
| Windows build (zipped folder with `DarkFantasy.exe`, `*_Data`, `UnityPlayer.dll`) | Unity → Build Profiles → Windows, Release | ☐ |
| Itch.io page link + PDF print of the page | [itch-page.md](itch-page.md) | ☐ |
| Privacy policy link | [privacy-policy.md](privacy-policy.md) published on GitHub or the Itch.io page | ☐ |
| README.md | repository root | ☐ owners filled in |
| DECISIONS.md | repository root | ☐ every member has lines |
| Slides PDF, 8–10 slides | see outline below | ☐ |
| Git link (in the Canvas comment) | https://github.com/CrazyFatBoi2005/DarkFantasy | ☐ |

Canvas comment: team name, captain name, Git link, Itch.io link.

## Every member uploads their own files

- Proof of their part: a clip, a diagram or screenshots.
- A 2–3 minute MP4 video in English, own voice: first the game running on PC, then their system.

## Core requirements to check before upload

- ☐ The build starts on a clean Windows PC: menu → 3 levels → win or lose screen.
- ☐ 30+ FPS on the target PC (Stats or Profiler screenshot).
- ☐ No test scenes in the shipped scene list.
- ☐ No secrets in the repository (API keys, private MCP configs).
- ☐ Each member's part is in their own commits, merged through pull requests.

## Slide outline (8–10 slides)

1. Title, team, Itch.io link.
2. Concept: genre, core loop, who it is for.
3. Game flow: menu → three levels → win / lose.
4. Architecture: main scripts and what calls what.
5–9. One slide per member: their system, problem → solution → result, a screenshot.
10. What AI got wrong and what we learned; links.
