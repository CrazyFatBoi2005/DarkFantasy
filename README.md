# DarkFantasy

Кооперативная low-poly dark-fantasy игра на Unity. Визуальный канон персонажа — скелет; игровой рендер — Readable с палитрой C / Ashen Night. Unity-проект находится в корне репозитория: `Assets/`, `Packages/`, `ProjectSettings/`.

## Final exam release (OR1, CSS4008)

- **Engine:** Unity 6000.5.10f1 (see `ProjectSettings/ProjectVersion.txt`), Universal Render Pipeline 17.5, Netcode for GameObjects 2.13, Unity Multiplayer Services 2.3, Vivox 16.11.
- **Platform:** Windows 64-bit, published on Itch.io (the teacher allowed a PC build instead of Android).
- **How to open:** clone the repository, run `git lfs pull`, open the root folder in Unity 6000.5.10f1.
- **Release files:** [Itch.io page draft](docs/release/itch-page.md), [privacy policy](docs/release/privacy-policy.md), [submission checklist](docs/release/submission-checklist.md), [DECISIONS.md](DECISIONS.md).

### Team YowGames and owned parts

| Member | GitHub | Owned system |
|---|---|---|
| Плаксин Ставр — captain, Lead Developer, PM, game designer, art director | `CrazyFatBoi2005` and `1nternetDirector` (two own accounts; commits as `Plaxin Stavr` and `1nternetDirector`) | Player controls, core mechanics and base entities; item grips (Grip Workshop); location blockouts and dressing: asset selection, object placement, fences and trails ([WaypointPath / FenceRoute / FenceBank](docs/team/level-authoring-tools/routes-and-fences.md)), animal animations on Frank's farm; performance; VFX; concept art; task planning and review of teammates' PRs |
| Абдулжанов Закир | `Whatever28` | UI and menus: window system (WindowRouter, UiWindowStack, GameplayInputGate), equipment window, shared UI prefab library, gameplay HUD, settings ([#12](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/12), [#56](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/56), [#105](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/105), [#116](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/116), [#117](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/117)); sound: FMOD project, AudioMixer and volume settings ([#11](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/11), [#123](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/123), [#140](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/140)); concept art; 3D models of the raven and Frank ([#13](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/13), [#64](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/64), [#14](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/14)); castle hub ([#124](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/124), open) |
| Останин Артём | `Dssolved` (commits as `Artyom`) | Frank's farm environment and props: yard, fences, portal and lift levers ([#148](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/148)), mine descent, lower lift and rest room ([#149](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/149)), Straight Dock ([#150](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/150)), Frank's house props ([#151](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/151)), yard and dispatch dressing ([#152](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/152)); online room list with Unity Multiplayer Services and Relay ([#154](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/154)) |

Both `CrazyFatBoi2005` and `1nternetDirector` belong to the captain (on `main`: 383 commits as `1nternetDirector`, 94 as `Plaxin Stavr`; 128 merged pull requests from `CrazyFatBoi2005`). A teammate sometimes pushed from the captain's machine; such overlaps belong to that teammate. Each member's own PRs are listed in their row and in DECISIONS.md.

Outside helper (not a team member): Миша (`nikitinMaclay`, commits as `Mike`) helped with the castle tutorial.

### Asset licences

| Asset | Source | Licence |
|---|---|---|
| Castle, Fantasy Town, Modular Buildings, Nature, Retro Fantasy, Survival, Food, Modular Cave, Modular Dungeon kits; Prototype and Retro Fantasy textures | [Kenney](https://kenney.nl) | CC0 1.0 — licence files in `Assets/AssetReview/*/License.txt` |
| Fantasy Props MegaKit, Stylized Nature MegaKit | [Quaternius](https://quaternius.com) | CC0 1.0 — `Assets/AssetReview/q_*/License_Standard.txt` |
| Interface Sounds | [Kenney](https://kenney.nl/assets/interface-sounds) | CC0 1.0 |
| Raven "Poof" sound | SoundEffects (YouTube), author permits use in projects | See `Audio/Sources/CREDITS.md` |
| PT Serif and the UI pixel font | Font authors | SIL Open Font License 1.1 — `Assets/Game/Art/Fonts/` |
| Models generated with Meshy | [Meshy](https://www.meshy.ai) | Meshy terms of service for the team's account |
| Other audio | See [Audio/Sources/CREDITS.md](Audio/Sources/CREDITS.md) | Per file; unknown origins are marked there |

## Документация

| Раздел | Содержание |
|---|---|
| [Геймдизайн](docs/game-design/README.md) | Концепция, мир, сюжет, механики, визуальный стиль, звук и интерфейс |
| [Задачи](design/tasks/) | 27 задач по системам игры; [HTML-доска](design/tasks/index.html) для открытия в браузере |
| [Концепты и референсы](design/concepts/) | Иллюстрации, мастер-референсы, макеты шрифтов и история визуальных исследований |
| [Ревью ассетов](assets-review/README.md) | Разбор наборов моделей и история отбора |
| [Инвентарь хаба](assets-review/hub-inventory.md) | Подбор объектов для хаба |
| [План PortalFloor](assets-review/portalfloor-buildplan.md) | План сборки портального этажа |
| [Технические планы](docs/superpowers/plans/) | История технических исследований и процедурное передвижение |
| [Передача работы над стойкой руки](HANDOFF-pose-shift.md) | API `SetPoseShift` и договорённости по предметам в руках |
| [Инструкции для агентов](AGENTS.md) | Работа с Unity-проектом и проверки |
| [Проектные навыки](.agents/skills/) | Сохранённые рабочие инструкции по дизайну, рендеру и Unity |

Дизайн-документы, задачи, концепты и рабочие инструкции перенесены в Git из внешних папок проекта 2026-11-01. Их даты, решения и статусы сохранены; загрузка в репозиторий не означает завершения описанных задач. Дальнейшие изменения документации следует сохранять в этих отслеживаемых папках.

Иллюстрации и модель в `design/concepts/` хранятся через Git LFS. После клонирования выполните `git lfs pull`, если вместо изображений получены файлы-указатели.

В `assets-review/` сохранены документы. Исходные архивы паков, локальная галерея ревью и её вспомогательные скрипты остаются во внешней рабочей папке, указанной в её README. Отобранные игровые ассеты находятся в `Assets/AssetReview/`.

## Командный старт

Инструкции по Git LFS, Unity, скиллам, MCP и копиям тестовых сцен: [docs/team/README.md](docs/team/README.md).
