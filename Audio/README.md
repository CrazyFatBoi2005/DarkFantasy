# Звуки DarkFantasy

Рабочая ветка: `codex/sound-design`. Здесь хранятся исходники, FMOD Studio-проект и готовые банки для команды.

## Статус настройки — 2026-11-09

FMOD Studio 2.03.15 установлен на рабочем компьютере. Настоящий Studio-проект и три Desktop-банка созданы; сборка после переноса в эту копию прошла. В SFX есть только диагностическое `event:/Setup/SmokeTest` на существующем звуке камня. Это не художественный выбор новых звуков.

Подключение FMOD for Unity и проверка Play Mode ожидают официального пакета 2.03.15. Пакет Studio сам по себе не устанавливает Unity Integration. До завершения этого шага инструкция подключения ниже описывает целевую конфигурацию.

## Структура

- `FMOD/DarkFantasyAudio/` — настоящий проект FMOD Studio: `.fspro`, `Assets`, `Metadata`. Проект находится вне Unity `Assets/`.
- `Build/Desktop/` — единственная каноническая папка собранных банков Desktop. Банки передаются через Git LFS, чтобы участникам не требовался Studio для запуска игры.
- [Перечень аудиоассетов](Sources/CREDITS.md) — источники, авторы и лицензии. Здесь же карточка [Kenney Interface Sounds](Sources/CREDITS.md#kenney-interface-sounds), используемого игровым UI.
- `Tools/build-banks.ps1` — сборка всех Desktop-банков и проверка обязательных результатов.
- `../audio-workbench/` — локальное прослушивание кандидатов. Оценка в плеере не добавляет запись в готовые события автоматически.

## Версии

Базовая совместимая пара: **FMOD Studio 2.03.15 + FMOD for Unity 2.03.15**. Версия Unity определяется `../ProjectSettings/ProjectVersion.txt`. Не сохраняйте Studio-проект новой основной версией без согласованной миграции.

## Добавить звук

1. Обновить свою отдельную рабочую копию `codex/sound-design` и выполнить `git lfs pull`.
2. Открыть `FMOD/DarkFantasyAudio/DarkFantasyAudio.fspro` в Studio.
3. Импортировать подготовленную запись через Assets Browser. Исходник должен оказаться в `FMOD/DarkFantasyAudio/Assets/`, а не ссылаться на личные Downloads.
4. Записать происхождение и обработку в `Sources/CREDITS.md`. Невыбранные кандидаты сохранять отдельно от игровых событий.
5. Создать/изменить событие и назначить его банку `SFX`. Установить пространственный или локальный режим по назначению. Петлю и её остановку проверить отдельно.
6. Сохранить проект, собрать Desktop-банки командой File → Build или `./Audio/Tools/build-banks.ps1` из корня репозитория.
7. В Unity обновить банки и прослушать событие в Event Browser, затем в тестовой сцене. Проверить общий уровень, расстояние, повторы, паузу и завершение петли.
8. Просмотреть `git status`, добавить только свою поставку: исходник, FMOD Metadata, `.fspro`, изменившиеся банки, кредиты и нужные Unity-файлы с `.meta`. Коммитить и пушить небольшой законченный набор, затем открыть PR в main.

## Настройки FMOD

- Studio: Built banks output directory — `../../Build` относительно папки Studio-проекта; платформа `Desktop` создаёт `Audio/Build/Desktop/`.
- Unity: Source Type — Single Platform Build; Build Path — `Audio/Build/Desktop` относительно корня Unity. Import Type — Streaming Assets.
- Передавать `Master.bank`, `Master.strings.bank` и `SFX.bank` вместе. Strings нужен для обращения к событиям по строковым путям.
- Скопированные интеграцией банки в `Assets/StreamingAssets/` — генерируемый результат. Исходные банки версионируются в `Audio/Build/Desktop/`.
- Существующие Unity AudioSource продолжают обслуживать свои события; включать новый FMOD-звук конкретного действия следует вместе с отключением его прежнего дублирующего запуска.

## Что хранится в Git

WAV/OGG/MP3/FLAC и банки — через LFS. `.fspro` и FMOD Metadata XML — обычный текст. Unity `.meta` идут вместе со своими ассетами. Кэши FMOD `.cache`, `.user`, `.unsaved`, кэш Unity-плагина, логи и установщики не входят в поставку.

Одна `.fspro` без Assets/Metadata не восстанавливает Studio-проект. Перед переносом на другой компьютер убедитесь, что нужный коммит и его LFS-объекты отправлены на origin.

## Источники

- https://www.fmod.com/docs/2.03/unity/user-guide.html#using-source-control
- https://www.fmod.com/docs/2.03/studio/using-source-control.html
- https://www.fmod.com/docs/2.03/studio/advanced-topics.html#fmod-studio-command-line-tool
