# Handoff: Fast parallel terminal reveal

## Current State Summary
User found the sequential typing far too slow. Replaced it with one new glyph per tick while previous glyphs solve concurrently. Entire menu settles in 2.5 seconds, with a new 3-second MP4 preview.

## Important Context
Worktree: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-adaptive-pc-menu, branch codex/adaptive-pc-menu. Continues from [previous reveal handoff](2026-11-02-122029-terminal-text-reveal.md). The new timing requirement supersedes the previous one-attempt-per-frame cap and sequential character rule. Preserve RU/EN, source text, input values and gameplay RNG.

## Work Completed
TerminalText.Frame now uses glyph age = step - index; ages 0–4 are wrong, age 5 is correct. AdaptiveMainMenu.ReplayText computes the longest active label and shares a 2.5-second unscaled-time schedule. LateUpdate finishes by the deadline even if frames are dropped. Focused input finishes immediately.

Validation: 11 focused tests passed; full suite 206 total, 202 passed, 2 known ASCII Color-epsilon failures, 2 skipped. 72 bilingual/aspect renders passed. Runtime smoke asserts every active label is finished after 2.65 seconds, then exercises existing local lobby flow. Read-only review approved. Final 180-frame preview covers 2.5 seconds reveal plus 0.5-second hold.

## Immediate Next Steps
1. Show output/menu-review/terminal-reveal-fast.mp4 to the user.
2. Keep 2–3 second budget when tuning; never restore sequential blocking.
3. Preserve separate gameplay branches and user's original Unity scene changes during integration.

## Pending Work
Earlier coursework PDF/voiced video is still separate. No remote Relay/voice verification. The old terminal-reveal.mp4 remains only as an archived slow preview.

## Environment State
Unity 6000.5.10f1 batch validation in this isolated Herdr worktree. Restore automatic engine/package metadata before committing. Original main checkout is not modified. Known editor QuickSearch/rig/listener warnings remain outside this change.

## Related Resources
- `Assets/Game/Scripts/UI/TerminalText.cs`
- `Assets/Game/Editor/Tests/TerminalTextTests.cs`
- `docs/superpowers/specs/2026-11-02-terminal-text-reveal.md`
- `output/menu-review/parallel-reveal-tests.xml`
- `output/menu-review/reveal-editmode.xml`
- `output/menu-review/terminal-reveal-fast.mp4`
