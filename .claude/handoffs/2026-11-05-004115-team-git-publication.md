# Handoff: team Git publication

## Current State Summary
User authorized adding skills/instructions and committing/pushing the current project without keys. Prepared a snapshot in Herdr branch codex/team-ready-2026-11-05 from procedural-locomotion. Target remote branch is origin/procedural-locomotion. Main working checkout is concurrently edited by other tasks; it was not reset or cleaned.

## Important Context
Snapshot includes current saved Unity files, untracked assets and test labs, documentation and nonignored output source/review materials. Personal .codex config, private transfer files, generated deployment archives and a nested deployment checkout were excluded. Private Meshy guide remains outside repository. Later concurrent edits in the original checkout are not automatically part of this snapshot. No design decisions changed in this publication task.

## Work Completed
Bundled 15 skills in .agents/skills. Converted AGENTS skill paths to relative paths. Legacy .claude/skills now delegate to canonical skill files. Added docs/team onboarding, sanitized MCP template, Git LFS directions and separate test scene workflow. Updated Unity editor skill to remove hard-coded machine path and obsolete expected test counts. Added ignores for personal credentials/config and LFS patterns for GLB/GLTF models.

## Decisions Made
Publish to the existing shared development branch procedural-locomotion, preserving main. Prepare changes in Herdr to avoid modifying the live checkout used by other tasks. Preserve scene GUIDs and require Unity Duplicate for collaborators' test scene copies. Credentials are delivered privately and are not part of Git.

## Critical Files
- docs/team/README.md — collaborator setup and workflow.
- docs/team/mcp.example.json — secret-free connection template.
- AGENTS.md — portable project rules and skill locations.
- .agents/skills — canonical 15-skill set.
- .gitignore — local configuration and credential exclusions.
- .gitattributes — Git LFS coverage.

## Validation
Known local credential values and common key/private-key signatures were checked before staging. 669 outgoing-history blobs were checked with no findings. Credential-assignment scan found no candidates. Assets meta audit found no missing .meta and no duplicate GUIDs. Live editor read showed GlideBlackBox diagnostics, not a clean gameplay certification. Isolated EditMode run with graphics completed: 466 total, 460 passed, 4 failed, 2 skipped. No C# compile errors. See docs/team/validation.md for failures; this is not a fully passing build. Whitespace check reports existing/generated formatting in imported source and Unity assets; no broad formatting rewrite was performed.

## Pending Work
Commit and push the prepared snapshot; verify remote SHA. Test limitations are documented. Team members must select procedural-locomotion and run git lfs pull. Post-snapshot concurrent edits remain in the original checkout for a later integration.

## Immediate Next Steps
1. Read docs/team/validation.md for final validation and publication limitations.
2. Fetch origin/procedural-locomotion and retrieve LFS assets.
3. Follow docs/team/README.md; duplicate test scenes through Unity and coordinate shared asset changes.

## Potential Gotchas
The original working checkout remains dirty and based on its previous local commit; do not blindly reset or pull over concurrent edits. Prepared skills still contain historical examples; current version and runtime state are authoritative. Headless rendering tests can differ from interactive Unity. Never interpret prior handoff test counts as new validation.
