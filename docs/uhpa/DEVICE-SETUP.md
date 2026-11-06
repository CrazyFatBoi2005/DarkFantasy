# UHPA на другом устройстве

Все пути отсчитываются от корня клонированного репозитория — папки, где рядом находятся `Assets`, `Packages`, `ProjectSettings` и `docs`. Обозначение `.` означает эту папку, а не определённый диск или имя пользователя.

## Скачать рабочую ветку

Нужны доступ к репозиторию GitHub и установленный Git LFS: модели, изображения и видео хранятся через LFS.

```sh
git lfs install
git clone --branch feature/uhpa-stages-1-3 --single-branch https://github.com/CrazyFatBoi2005/DarkFantasy.git DarkFantasy
cd DarkFantasy
git lfs pull
git status --short
```

Если репозиторий уже скачан и локальных изменений нет:

```sh
git fetch origin
git switch --track origin/feature/uhpa-stages-1-3
git lfs pull
```

Если локальная ветка уже существует, используй `git switch feature/uhpa-stages-1-3`, затем `git pull --ff-only` и `git lfs pull`. При незакоммиченных изменениях сначала сохрани свою работу. Команды не требуют `reset --hard` или `clean`.

## Открыть документы

- [Актуальный роадмап](ROADMAP.md) и [план фазы A](plans/phase-a-foundation.md).
- [История этапов 1–5](notes/history-stages-1-5.md).
- [Исходник документа](UHPA-design-and-status.md).
- [Сухой контекст для новой сессии](SESSION-START.md).
- [Передача контекста](../../.claude/handoffs/2026-11-06-103036-uhpa-complete-current-goal-transfer.md).

Видео и отчёты, на которые ссылаются руководства, включены в ветку. Временные последовательности PNG и промежуточные Unity-проекты не нужны.

## Открыть Unity

В Unity Hub добавь существующий проект, выбрав корень репозитория `.`. Версия редактора указана в `ProjectSettings/ProjectVersion.txt`: **6000.5.10f1**. Папка установки редактора зависит от устройства.

После импорта открой меню **UHPA → Playground → Open Joint Air Clearance Lab**, затем **Play → Game**. Подробный сценарий: [проверка пути стопы](joint-air-clearance.md). Исходная сцена повреждений также включена: `Assets/Game/Scenes/Tests/UniversalProcedureAnimationTest.unity`.

MCP на новом устройстве подключается отдельно к его собственному редактору Unity. Старый адрес сессии и идентификатор экземпляра не переносятся как действующая конфигурация. Предпочтителен доступный коннектор Unity MCP; резервный HTTP-клиент находится в `tools/uhpa`, адрес сервера задаётся переменной `UHPA_MCP_URL`.

Текущий порядок работ задан роадмапом; модуль сертификации стопы заморожен. Результаты 204 EditMode и 47 целевых физических тестов описывают проверенный срез, а не утверждают, что тесты уже выполнены на новом устройстве.
