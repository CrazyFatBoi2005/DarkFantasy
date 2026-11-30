# DarkFantasy — game design and continuity

Skill paths below are relative to the repository root.

The current player avatar is the [Watcher skeleton](docs/game-design/README.md#игровой-персонаж). Use the current prefab or a fresh Unity capture as the reference for art, animation and fitted accessories. Gloom Sprout and P54 are historical player prototypes.

## Mandatory skill routing

- **Texturing:** For texture or material work on an existing DarkFantasy mesh, use [`texturing`](.agents/skills/texturing/SKILL.md).
- **Meshy:** Before generating a mesh, retexturing an existing model, or rigging or animating through Meshy, follow the official Meshy skill and the [project workflow](docs/game-design/mesh-generation-defaults.md#required-meshy-workflow). If the task requires local or free texturing, use the local route in the same guide.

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

## Feature completion and pull requests

- Add every new animated creature to Creature Pens: one instance of its main prefab in its own labeled pen. Follow the [Creature Pens instructions](docs/testing/creature-pens/README.md).

- Run the relevant checks and commit only changes in scope. Make routine fixes in the shared `main` checkout. Reuse the existing PR and worktree when the task already has one. Open a separate PR when requested, when repository protection requires it, or when isolation or team review is needed for a risky or wide-ranging change. State the reason before creating a new branch.
- For Unity verification, prefer scene and prefab inspection and targeted Edit Mode tests when they cover the change. Use Play Mode when verification depends on behavior or rendering that only occurs at runtime. Limit the run to the affected scenarios.
- For PR evidence, prefer Unity Scene view screenshots or Edit Mode camera captures when they accurately show the change. Capture gameplay only when the relevant result needs Play Mode.
- In the PR, include a list of changes and report which checks passed, failed, or could not be run. Attach before-and-after screenshots for each visible change to existing behavior, using comparable views. For a new mechanic, attach a visualization of how it works (screenshots, a GIF, a short video, or a diagram); no before image is required. For changes with no visible effect, say so. If a required visual cannot be captured, state what is missing and why, and leave the PR as a draft until it is attached.
- Share the PR link with the user.
- The team reviews the PR. Run a separate agent review only if requested. Opening the PR does not authorize merging or deploying it.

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
- At the start of Unity feature work and before integration, follow [the shared prefab and scene rules](docs/team/shared-prefabs-and-scenes.md). Identify the shared source, confirm which existing prefab or settings to update with the user when that decision has not already been made, and verify coverage across all affected scenes.
- Start with docs/team/README.md. Canonical skills live in .agents/skills; legacy .claude/skills entries point there.
- Sessions on the same machine use one shared, current `main` checkout by default. Teammates working in other clones coordinate shared asset edits with each other. Duplicate test scenes inside Unity so each copy gets a new GUID and `.meta`.
- **Machine-wide Unity limit: at most two Unity Editor instances total.** Before launching Unity, count all running editor instances on this computer, across every user session, agent, project, checkout and workspace. Batch-mode editors count; a Game view inside an open editor and its child import workers do not. If two or more editors are already running, reuse a suitable editor or wait for a free slot. Never start another editor or close someone else's editor to make room.
- **Editor workflow:** verify the project path and branch before editing or saving. Regular team playtests use the expected integrated `main` commit. For pre-integration verification, reuse a suitable editor or use a free slot within the same two-editor limit.
- Never commit API keys or private MCP client configuration. Use docs/team/mcp.example.json only as a secret-free template.
- Version and paths in historical examples are not authoritative: use ProjectSettings/ProjectVersion.txt and the current checkout root. Historical test counts are not acceptance criteria.

## Unity CLI and Unity MCP

- **Unity CLI by default for status and compilation.** From the intended checkout, run `unity status` and match its reported project path to the checkout. Use `unity recompile "$PWD"` for live compilation and read the returned diagnostics. If CLI cannot reach the editor, check `unity pipeline editors`. If Pipeline is unavailable, verify the MCP instance, then use its editor state and `refresh_unity` as the fallback.
- **Unity MCP by default for scene and prefab work.** Use it to inspect hierarchy and serialized components, edit scenes and prefabs, read Console, capture views and run targeted tests in the open editor. For a specific Pipeline command, use `unity command --project-path "$PWD" …`. File reservations and the one-writer rule apply through both tools.
- For batch tests or builds, use Unity CLI when the target checkout is closed and a machine-wide editor slot is free. See [unity-editor-ops](.agents/skills/unity-editor-ops/SKILL.md) for command details.

## Shared main and session file locks

- The current version is **`main`**. Label it `main` in Codex, Herdr, handoffs and launch instructions. Name any dedicated worktree directory for the shared checkout `main`. If the existing path carries a legacy feature name, identify the version as `main`, give the path separately, and coordinate any move with active sessions and Unity.

- At task start, locate the existing `main` with `git worktree list`, verify the checkout path and branch, fetch `origin/main`, and inspect local changes and [file registry](docs/team/README.md#реестр-занятых-файлов). Keep local edits intact. If `main` is behind, coordinate a fast-forward with active sessions and the editor before updating working files.
- Before editing, claim the repo-relative paths of every file you will write with `python3 tools/session-locks.py claim --owner <session-id> <paths...>`. Include affected Unity scenes, prefabs, settings and new or moved `.meta` files. Claim grouped writes such as an editor command's outputs together. Use `list` to see current owners.
- A scene has one writer. The owner is the only session that edits or saves it, including through automated editor tools. Other sessions can prepare files they own and hand off scene integration to the owner. Release paths after the last save and when the edits have been handed off or committed.
- For scene integration, queue saved prefabs, feature files or fixes with `handoff --owner <sender> --scene <scene.unity> --where <instructions> <files...>` using the [session registry commands](docs/team/README.md#передача-правок-владельцу-сцены). Specify the scene object, what to connect or replace, and any required references or settings. Publish only when the receiving checkout can see the files.
- For direct Codex chat delivery, the receiving session uses `bind-chat` with its verified thread ID. When `handoff` returns a Codex destination and the user has explicitly authorized messaging that chat, the sender calls `send_message_to_thread` as part of the handoff. Include the record number, scene, paths and connection instructions. Use the [chat delivery instructions](docs/team/README.md#уведомления-в-чате-codex).
- The scene owner reads pending handoffs on `claim` and checks `inbox --owner <session-id>` before saving and before releasing the scene. Use `inbox --watch` for live terminal notifications. After connecting, saving and checking the result, run `done --owner <session-id> <number>` before releasing the scene. If the owner changes, the next holder receives any pending entries. The sender checks completion through `outbox`.
- Reserve `@git` around shared checkout updates and Git index or history operations such as staging, committing and integrating. Stage explicit paths, inspect the staged diff and coordinate updates with anyone editing affected paths. Keep unrelated local changes in place and release `@git` after the operation.
- Reuse an existing worktree for a task with an open PR. Create a Herdr worktree only for work that needs isolation. The registry is local to one Git clone and shared across its linked worktrees.

## Reuse Unity level authoring tools

Before creating or changing routes, traversal geometry, or environment dressing, check the scene for existing authoring components and read the matching guide. Reuse the existing component, preset, or editor tool when it covers the task. If a capability is missing, extend the shared tool where practical. When a separate builder is needed, name the existing tool you checked and the specific gap it cannot cover.

- **Trails, fences, and shared junctions** → [`WaypointPath`, `FenceRoute`, and `FenceBank`](docs/team/level-authoring-tools/routes-and-fences.md).
- **Passage width, headroom, slope, and cargo clearance** → [Route Clearance](docs/team/level-authoring-tools/route-clearance.md).
- **Stairs and ramps between different heights** → [`TraversalSpan`](docs/team/level-authoring-tools/stairs-and-ramps.md).
- **Scattering props while keeping routes and entrances clear** → [`EnvironmentBrush`](docs/team/level-authoring-tools/environment-brush.md).

If a tool is missing in your checkout, check its linked implementation PR. The [level authoring tools index](docs/team/level-authoring-tools/README.md) shows how to combine the tools in a scene.

## Team task board

- When a teammate or the current user asks for their latest assigned tasks, recommend opening the local [team task board](docs/team/tasks/README.md) from the shared `main` checkout. From the repository root, run `npm --prefix docs/team/board ci` on first use and `npm --prefix docs/team/board start`, then open http://127.0.0.1:4317. Check how far the checkout is behind `origin/main` before choosing a task.
- To hand off work, use [the task template](docs/team/tasks/template.md): one Markdown per task under `docs/team/tasks/<assignee>/<task>.md`, with `main` as the default working branch or the published task branch when needed, status, completion date or dash, summary, source context, expected outcome, and verification steps. Put task media under the assignee’s `media/` directory and update the Markdown when progress changes. Follow the [publishing instructions](docs/team/tasks/README.md) so colleagues receive the latest version from `main`.
- For a copied task prompt, read the task and relevant instructions from `main` before starting work in the stated checkout. Discuss the approach and unresolved questions with the person who started the task.

## Ассеты: сначала переиспользование, затем создание

- При дизайне и сборке локации сначала ищи подходящие **готовые префабы в проекте**: они уже содержат настройки материалов, масштаба, коллизий и поведения. Затем ищи модели, текстуры, звуки и реквизит в разделе **[Assets на командной платформе](http://127.0.0.1:4317/assets)** и используй подходящее оттуда. Только если оба источника не закрывают задачу, предлагай создание нового ассета или Concept → Meshy. Не заказывай заново предмет, который можно переиспользовать или адаптировать.
- Новые скачанные или подготовленные ассеты добавляй в **Assets**, чтобы их можно было найти и использовать в следующих задачах. У каждого предмета должны быть понятное имя, категория, действительный путь, превью и ссылка на исходный ассет-пак; для звуков и музыки используй аудиопредпросмотр. Папку набора помечай «Набор», отдельные модели показывай самостоятельными карточками.
- Локальная библиотека по умолчанию — `output/itch-assets/` **основного checkout**, реестр — `catalog.json` внутри неё. В Herdr worktrees используй ту же библиотеку; при заданном `BOARD_ASSETS_DIR` используй указанное расположение. Доска показывает карточки из реестра, поэтому одной распаковки файлов недостаточно. Формат записи и запуск: [инструкция Assets](docs/team/tasks/README.md#assets--локальный-каталог).
- Для каждого набора фиксируй отдельно разрешение на **коммерческое и некоммерческое использование**, обязательный кредит и ограничения на модификацию, передачу исходников и использование в ИИ. Сохраняй исходную лицензию рядом с файлами. Если разрешение не найдено, явно отметь неопределённость; бесплатное скачивание не означает CC0.
- Новые наборы сначала распаковывай вне Unity `Assets/`, отсматривай и регистрируй на платформе. В игру импортируй выбранные предметы, сохраняя исходники библиотеки. Не коммить всю скачанную библиотеку и не публикуй чужие исходники вопреки лицензии. При адаптации сохраняй принятый стиль, масштаб и правила текстур проекта; превью каталога не подтверждает готовность модели в Unity.

## Herdr branches when isolation is needed
Reuse the worktree for an existing PR. When a new branch is needed, branch creation goes through `herdr worktree create --branch codex/<task> --base <ref> --cwd <repo-root>`. Obtain the path with `herdr worktree list` and do all branch work there. For server_not_running start `herdr server` and retry. Only if Herdr is not installed, fall back to git worktrees and report it.

**Mandatory closeout for every Herdr branch:**

1. When closing a task or resuming it after PR review, fetch the remote and verify that the final branch work is integrated into the pushed target branch. A pushed feature branch or an open PR is not enough. For a squash or rebase merge, verify the merged PR and check for later local commits.
2. Check that the workspace is no longer in use and has no uncommitted work or local files that need to be kept, including ignored files. From outside that checkout, run `herdr worktree remove --workspace <id>` without `--force`, then delete the local branch with `git branch -d <branch>`. If Git refuses solely because the configured upstream is stale, verify the local tip is reachable from the fetched target and confirm there is no open PR or checked-out worktree for it. With the user’s approval to remove that branch, unset its upstream and retry `git branch -d` from the target checkout. For any other refusal, retain the branch and report why. Never delete the remote branch as part of local cleanup.
3. Verify with `herdr worktree list` and `git branch --list <branch>` that both the worktree and local branch are gone. If cleanup must wait for merge, or any check blocks deletion, record the branch and reason in the task handoff and retry at the next closeout.

**Local changes during cleanup.** Inspect staged, unstaged, untracked, and relevant ignored files before removing or replacing a checkout. If the user has already said what to do with those changes, follow that instruction. For changes whose destination is unclear, list them and ask the user whether to integrate them into a branch or PR, keep them in the active checkout, or discard them. A backup can protect an operation in progress. Close the cleanup only after carrying out the agreed action or explicitly identifying the changes still waiting for a decision.

## CodeGraph
When .codegraph exists at the repository root, use CodeGraph before code searches. Otherwise do not index automatically.

## World scale — metric

**1 Unity world unit = 1 metre.** The shared uncostumed player skeleton is the 1.70 m (1.70-unit) standing reference. Author scene geometry and imported assets in metres and verify actual world dimensions in Unity. Size doors, stairs, rooms and interaction clearances for the actors and carried objects that must fit, including larger actors such as Frank. Follow [the world scale guide](docs/game-design/world-scale.md).

## Approved render palette — PALETTE_C_REFERENCE

Before work on rendering, lighting, environment colours or visual references, read [docs/game-design/color-palette.md](docs/game-design/color-palette.md). The accepted palette is **C / Ashen Night (Пепельная ночь)**, approved 2026-11-07 after a matched Unity capture with Watcher. That document contains exact sRGB values, the palette image, the comparison and implementation paths.

Preserve the eight stops and `ramp=stops[0]` in `Assets/Game/Rendering/Readable/ReadableTone.shader`, along with warm local light and the existing exposure and strength. Keep grading scoped to the configured cameras. Further colour changes require a concrete in-game comparison and user approval.

## Integration guide: event focus and dialogue steps

Search tag: `EVENT_FOCUS_INTEGRATION`.

Before changing event focus, forced camera attention, event sound or dialogue steps, read the [integration guide](docs/game-design/event-focus.md). It covers `EventFocusSource`, `EventFocusPlayer`, `EventFocusSequence`, sound settings, completion signals, input locks and multiplayer boundaries.

## Authoring necromancer hints

Before creating or editing world hints, read the [hint authoring guide](docs/game-design/necromancer-hints-runtime.md#2-как-создать-новую-подсказку-по-шагам). Use the shared `HintWorldText` and `HintSignal` components through **GameObject → Dark Fantasy → Hints**. Configure the audience, show trigger and completion condition through `HintEncounter` and the trigger components. Keep copy and anchors editable per scene.

Write every control reference as `[key:Space]` (or, for example, `[key:Left Mouse]`). Use a separate token for each physical button. Resolve input names from the gameplay binding when the hint is generated by code. Place the hint by the action and check readability, visibility and task completion from the player's camera.

## Scene cleanup and rollback

Before replacing or removing scene content, save a rollback copy outside `Assets`. Do not keep disabled copies in the scene as backups. After the user approves the result, remove that change's temporary rollback copies and confirmed obsolete scene objects; keep referenced objects and unrelated backups. Check active colliders separately from rendering, and preserve current user edits.

## Обязательный стандарт игрового интерфейса

Собирай весь игровой UI, включая HUD, диалоги, колесо, меню и подсказки в мире, **только из общих Unity-префабов UI и их вариантов**. Для недостающего элемента сначала создай префаб, опиши его в каталоге, затем используй на экранах. Перед изменениями прочитай [стандарт UI и каталог префабов](docs/ui/prefab-standard.md).

**Перед любой UI-задачей обязательно прочитай [визуальный стандарт](docs/ui/visual-standard.md)** и указанные там утверждённые образцы. Это относится к шрифтам, цветам, рамкам, состояниям и масштабу, включая небольшие подсказки и диалоги. Контекст не ограничивается файлами изменяемого контроллера. Новая сессия не отменяет сохранённые решения проекта.

- Бери шрифты и цвета из уже утверждённых экранов и их общих источников. Не назначай новые гарнитуры, палитры или гладкий overlay ради удобства реализации. Фактическое наличие шрифта в коде, кандидат в старом документе и сгенерированный макет не означают одобрения пользователем.
- Сохраняй принятые терминальное меню, тканевую экипировку и отдельную пиксельную сетку игрового UI. Один набор префабов сам по себе не доказывает единства внешнего вида. Общие текст, клавиши, подложки, фокус и выбор должны визуально соответствовать образцам на всех потребителях.
- Стиль меняй в общих источниках; состояние и смысловые цвета участников/редкости не заменяй произвольными RGB в контроллерах. Резервный глиф не должен менять гарнитуру всей надписи.
- Перед интеграцией покажи сопоставимые кадры нескольких игровых экранов, включая RU/EN и малое разрешение, и сверь их с образцами. Компиляция, число префабов и тесты не заменяют визуальную проверку. После отклонения оформления пользователем держи PR черновиком до исправления и новой проверки; не выдавай прежние кадры за принятый стиль.
- В приватный PR загружай скриншоты и видео штатными вложениями GitHub. Ссылки на Git-файлы и наличие тегов `<img>` не подтверждают отображения. Проверяй выдачу самих вложений и видеоплеер; не публикуй медиа наружу и не сохраняй временные подписанные URL. Если браузерная проверка недоступна, явно укажи границу проверки.
