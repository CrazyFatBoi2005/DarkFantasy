# DarkFantasy — game design and continuity

Skill paths below are relative to the repository root.

## Mandatory skill routing

- For every game-design question, discussion, proposal, review, or task, read and apply `game-design-theory` before answering. This includes concept, core loop, combat, enemies, encounters, levels, progression, rewards, economy, difficulty, balance, player motivation, narrative gameplay, and game UX. Apply it to questions even when no code changes are requested.
- Skill location: `.agents/skills/game-design-theory/SKILL.md`. Reuse its contents within a chat after the first read. If unavailable, locate the installed skill; report if missing rather than claiming it was applied.
- Use the relevant parts of the skill: intended player experience → mechanics → resulting player behavior; meaningful choices and trade-offs; feedback and rewards; difficulty and progression. Scale the explanation to the question; do not force every framework into every answer.
- Base recommendations on established project decisions. Clearly distinguish accepted decisions, proposals, assumptions, and unresolved questions. Treat numerical balance values as hypotheses until validated by playtests.
- For new concepts or substantial mechanic changes, also use the installed `brainstorming` skill. Ask focused questions only when the answer materially affects the design; reuse answers already present in project context.
- Pure implementation, editor setup, or technical debugging only needs game-design review when it changes player-facing behavior or requires a design decision.

## Game-design reference notes — mandatory

- For every game-design question, discussion, proposal, review, or task, consult this repository’s [/notes](notes/README.md) before answering, alongside `game-design-theory` and the accepted project design. Start with [the index](notes/00_оглавление.md), read the relevant sections of [game-design notes](notes/01_геймдизайн.md) and other applicable topics, and check [superseded advice](notes/99_устаревшие_советы.md).
- Check the proposed design against the relevant ideas and explain how they apply to the current question. Include a link to the specific local note (and section when possible) in the response; if no relevant guidance exists, say so instead of inventing support.
- These notes contain useful reference ideas, not automatically accepted DarkFantasy decisions. Keep source context and limitations in mind, distinguish proposals from approved design, and verify original citations when needed.
- Imported from [Dis1re/xk_streamparser](https://github.com/Dis1re/xk_streamparser), revision `33e04eb08444d845d9678e1c0d64995b1ea3e6b2`. Only `notes/` is imported; relative references to upstream `streams/` or `app/` can be followed in that source repository.

## Automatic review after feature approval

- When the user approves an implemented feature, automatically read and apply `/Users/1nternetdirector/.codex/skills/feature-review-and-fix/SKILL.md` in the same turn, without requiring a separate review request or renewed approval for routine in-scope fixes. Briefly announce the review, then inspect architecture, correctness, performance, and test coverage; fix confirmed issues and run the relevant checks.
- Interpret approval in context: acceptance of the finished feature (for example, “одобряю”, “всё работает, принимаю”, or “готово, отлично”) triggers this workflow; approval of a concept, plan, or work in progress does not. Respect an explicit request to skip, defer, or perform review only.
- Preserve the approved behavior and scope. Ask only for material product decisions or changes beyond that scope. Report fixes, actual verification results, and any remaining limitations. Approval does not authorize commit, push, merge, or deployment. Do not repeat a completed review for the same unchanged feature solely because the user acknowledges the review report.
- If the skill is unavailable at the specified path, locate the installed `feature-review-and-fix` skill; if it cannot be found, report the blocker rather than claiming the review ran.

## Project context across chats

- Use `session-handoff` for saving and restoring context. Read `.agents/skills/session-handoff/SKILL.md` before doing so; resolve its scripts and references relative to that skill directory and run scripts with this project as the working directory.
- At the start of each new chat, check `.claude/handoffs/` for a relevant handoff. If one exists, follow the skill's RESUME workflow: check staleness, read the latest relevant document, follow necessary predecessor links, and verify its assumptions against the current task and workspace. The user's current request takes priority over old next steps.
- Before game-design work, read `docs/game-design/README.md` if it exists, then the relevant design documents it links. Do not invent prior project decisions when no design documents exist.
- Keep durable design knowledge in `docs/game-design/`: `README.md` as a short index, `GDD.md` for the current accepted design, and `decisions.md` for dated decisions with rationale. Create these when substantive design content first exists. Store open questions and proposals separately from accepted design.
- After significant design decisions, implementation milestones, or before a requested pause/context transfer, update the relevant design documents and create or update a handoff using the skill's CREATE workflow. This project instruction authorizes routine context maintenance without a separate confirmation. Do not create a new handoff for every trivial reply.
- Handoffs must capture the current goal, work completed, accepted decisions and rationale, unresolved questions, relevant files, validation performed, and concrete next steps. Validate them with the skill's validator and satisfy its quality requirements. Preserve unrelated existing changes and record relevant workspace differences accurately.
- Persist facts and decisions supported by the conversation or verified project state. Do not treat suggestions as approved design, claim unperformed tests, or store credentials. Keep documents concise and link to canonical material instead of duplicating it.

These project rules supplement inherited instructions, including CodeGraph and Herdr requirements.

## Team onboarding and shared files
- Start with docs/team/README.md. Canonical skills live in .agents/skills; legacy .claude/skills entries point there.
- Each person works in a separate checkout. Duplicate test scenes inside Unity so each copy gets a new GUID and .meta. Coordinate edits to shared prefabs, scripts, materials and project settings.
- Never commit API keys or private MCP client configuration. Use docs/team/mcp.example.json only as a secret-free template.
- Version and paths in historical examples are not authoritative: use ProjectSettings/ProjectVersion.txt and the current checkout root. Historical test counts are not acceptance criteria.

## Team task board

- When a teammate or the current user asks for their latest assigned tasks, recommend opening the local [team task board](docs/team/tasks/README.md) from an up-to-date `main` worktree. From the repository root, run `npm --prefix docs/team/board ci` on first use and `npm --prefix docs/team/board start`, then open http://127.0.0.1:4317. Check how far the checkout is behind `origin/main` before choosing a task. Keep the board checkout separate from ongoing work.
- To hand off work, use [the task template](docs/team/tasks/template.md): one Markdown per task under `docs/team/tasks/<assignee>/<task>.md`, with a published working branch, status, completion date or dash, summary, source context, expected outcome, and verification steps. Put task media under the assignee’s `media/` directory and update the Markdown when progress changes. Follow the [publishing instructions](docs/team/tasks/README.md) so colleagues receive the latest version from `main`.
- For a copied task prompt, read the task and relevant instructions from `main` before working in its stated branch. Discuss the approach and unresolved questions with the person who started the task.

## Herdr branch workflow
All branch creation goes through `herdr worktree create --branch codex/<task> --base <ref> --cwd <repo-root>`. Obtain the path with `herdr worktree list` and do all branch work there. For server_not_running start `herdr server` and retry. Only if Herdr is not installed, fall back to git worktrees and report it. Remove Herdr worktrees after merge and push when no work remains.

## CodeGraph
When .codegraph exists at the repository root, use CodeGraph before code searches. Otherwise do not index automatically.

## Approved render palette — PALETTE_C_REFERENCE

Before work on rendering, lighting, environment colours or visual references, read [docs/game-design/color-palette.md](docs/game-design/color-palette.md). The accepted palette is **C / Ashen Night (Пепельная ночь)**, approved 2026-11-07 after a matched Unity capture with Watcher. That document contains exact sRGB values, the palette image, the comparison and implementation paths.

The main checkout already uses C in `Assets/Game/Rendering/Readable/ReadableTone.shader`. Preserve its eight stops and `ramp=stops[0]`; older original/A/B palettes are historical alternatives. This is a tonal ramp, not a fixed eight-colour limit on textures. Preserve warm local light and existing exposure/strength settings. The four suggested local accent colours remain proposals, not approved additions. Palette grading only affects cameras where it is enabled; do not silently enable it globally or modify the separate ASCII renderer. Further colour changes require a concrete in-game comparison and user approval. See the canonical document for validation status and the resolved test-light isolation issue.

## Integration guide: event focus and dialogue steps

Search tag: `EVENT_FOCUS_INTEGRATION`.

When asked to add/connect event focus, forced camera attention, event sound, or dialogue steps ("подключить фокус события", "добавить механику фокуса", "шаги ивента", "диалог с фокусом"), read the existing integration guide before implementing another system. It covers `EventFocusSource`, `EventFocusPlayer`, `EventFocusSequence`, sound settings, completion signals, independent input locks and multiplayer boundaries. This is a routing note, not authorization to merge or integrate code.

Implemented in this checkout. Guide: [docs/game-design/event-focus.md](docs/game-design/event-focus.md). The source Herdr branch is `codex/event-focus`; use this local guide for integration.

## Scene cleanup and rollback

Before replacing or removing scene content, save a rollback copy outside `Assets`. Do not keep disabled copies in the scene as backups. After the user approves the result, remove that change's temporary rollback copies and confirmed obsolete scene objects; keep referenced objects and unrelated backups. Check active colliders separately from rendering, and preserve current user edits.
