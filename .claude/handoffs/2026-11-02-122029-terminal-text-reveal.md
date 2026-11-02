# Handoff: Terminal glyph-search typing

## Session Metadata
- Date: 2026-11-02 Asia/Almaty
- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-adaptive-pc-menu
- Branch: codex/adaptive-pc-menu
- Continues from: [terminal menu](2026-11-02-115405-terminal-menu-ru-en.md)

## Current State Summary
User requested menu text typing by random-glyph replacement, with five incorrect symbols then the correct one. Implemented, tested and visually captured. The user previously requested a final visual preview, so deliver the generated MP4.

## Important Context
TerminalText changes rendered glyphs only, preserving the real Text.text and layout. Every label gets a parallel reveal; whitespace is preserved. Exactly five distinct wrong candidates precede each correct glyph. Replays cover page, reopen and language changes. Input values finish reveal on focus, stay real after blur, and are never written by the effect. Dynamic statuses do not constantly restart.

## Architecture Overview
`Assets/Game/Scripts/UI/TerminalText.cs` subclasses native Text and temporarily changes m_Text inside OnPopulateMesh with try/finally. Local deterministic glyph selection avoids Unity.Random. Time.unscaledTime and at most one step per frame preserve visible attempts during hitches. MenuUi creates TerminalText; AdaptiveMainMenu explicitly replays active labels. Editor-only ReviewStep permits deterministic frame captures without changing runtime source text.

## Work Completed
- [x] Added reveal component and replay hooks.
- [x] Added eight tests for exact attempts, advancement, Cyrillic, whitespace, gameplay RNG isolation and source retention.
- [x] Full EditMode: 203 total, 199 passed, 2 known existing ASCII Color-epsilon failures, 2 skipped.
- [x] Bilingual 72-render validation and local network/menu smoke passed.
- [x] Captured 660 Unity frames, encoded 11-second 60fps silent MP4.
- [x] Read-only code/spec review approved.

## Immediate Next Steps
1. Show `output/menu-review/terminal-reveal.mp4` to the user.
2. Tune glyphInterval only if the user wants a different speed; preserve five wrong attempts.
3. Preserve independent main-checkout and gameplay branches when integrating later.

## Decisions Made
No required wait before clicking buttons. No command interpreter, lying state, game RNG or input data corruption. On slow frames typing slows down rather than skipping attempts.

## Pending Work
The preview is a short silent effect demonstration, not the earlier course-required English voiced video. That course PDF/video task remains separate. Remote Relay/voice are still unverified; local smoke disables voice. Gameplay HUD remains unchanged.

## Environment State
Validation uses installed Unity 6000.5.10f1 in this isolated Herdr worktree; Unity MCP has no connected instance. Engine/package auto-upgrades must be restored before committing feature changes. User main checkout contains unrelated scene/settings changes; do not alter it. Known rig/listener and QuickSearch editor warnings remain outside this feature.

## Related Resources
- `docs/superpowers/specs/2026-11-02-terminal-text-reveal.md`
- `Assets/Game/Editor/Tests/TerminalTextTests.cs`
- `output/menu-review/reveal-editmode.xml`
- `output/menu-review/integration.txt`
- `output/menu-review/terminal-reveal.mp4`
