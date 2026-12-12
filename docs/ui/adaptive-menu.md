# Адаптивное меню-терминал

## Запуск
Открой рабочую копию ветки `codex/adaptive-pc-menu` в Unity, затем `Assets/Game/Scenes/Game/Lobby.unity` и Play. Меню создаётся рядом с LobbyState. Для отдельного просмотра доступен **Dark Fantasy > UI > Open Menu Preview**. Сетевой сценарий проверяется через Lobby.

## Утверждённый вид
[Исходный референс](../../design/concepts/fonts-terminal-menu.png), левый вариант. [Текущий дизайн](../../design/26-terminal-menu.wip.md). Departure Mono 1.500 из [официального релиза](https://github.com/rektdeckard/departure-mono/releases/tag/v1.500), SIL OFL находится рядом с шрифтом в Assets/Game/Art/Fonts/. Импорт HintedRaster, point-фильтрация атласа и pixel-perfect Canvas сохраняют пиксельный характер шрифта.

Тёплый почти чёрный фон, костяной текст, охристое выделение строки, зелёные статусы игроков/сети/голоса. Главное меню, подключение, лобби, настройки, управление и выход переведены на RU/EN. Язык выбирается на каждой странице и сохраняется между запусками; поля подключения и имя при смене языка не теряются. Команды в строках boot/session — оформление; командного интерпретатора нет.

## Вёрстка и поведение
CanvasScaler: Scale With Screen Size, 1600x900, Expand. Дизайн-фрейм 1460x820 центрируется в safe area и равномерно уменьшается при необходимости. Размеры шрифта 22/33; текст и кнопки не растягиваются независимо по осям.

- AdaptiveMainMenu.cs: страницы, RU/EN, состояния сеанса, сохранение предпочтений.
- MenuUi.cs: настоящая гарнитура, примитивы uGUI, Input System EventSystem.
- TerminalMenuButton.cs: одинаковое выделение при наведении и выборе клавиатурой.
- ResponsiveMenuLayout.cs: safe-area anchors и равномерный fit.

Управление персонажем и предметами блокируется, пока полноэкранное меню открыто. Прежние enabled-состояния восстанавливаются при закрытии. Сетевые действия используют LobbyState/RelayLauncher. Старый IMGUI остаётся для прямого входа в тестовые сцены; HUD игры не переделан.

## Проверки
Capture Responsive Menu Review создаёт 72 реальных рендера: RU/EN, шесть страниц, шесть размеров (1280x720, 1920x1080, 1280x1024, 1920x1200, 2560x1080, 1080x1920). Проверяются границы элементов, переполнение текста и кириллические/латинские глифы реального шрифта. Результат: output/menu-review/validation.txt.

AdaptiveMenuSmoke.Run проверяет запуск, переключение/сохранение RU/EN, сохранение имени «Ёжик» и кода комнаты, страницы настроек/управления/выхода, Direct host, блокировку ввода и курсор, готовность, выбор сцены, переход в Maze и отключение. Голос в этом тесте отключён, Relay/удалённые клиенты не проверяются. Результат: output/menu-review/integration.txt.

Проверки выполняются на установленной Unity 6000.5.10f1. Версия проекта и изменения пакетов, автоматически внесённые редактором, не входят в изменение меню. В проекте остаются исходные предупреждения о риге/двух AudioListener и исключение редакторного QuickSearch; это не утверждение о чистой консоли всего проекта.

Полный EditMode прогон: 195 тестов, 191 прошёл, 2 пропущены, 2 исходных отказа сравнения Color в AsciiRuntimeControllerTests (те же, что перечислены в AGENTS.md). Новых отказов нет. XML: output/menu-review/terminal-editmode.xml.

Скриншоты: [RU 1920x1080](screenshots/main-ru-1920x1080.png), [EN 2560x1080](screenshots/main-en-2560x1080.png), [подключение RU 1280x720](screenshots/play-ru-1280x720.png).

## История
Первый иллюстрированный вариант от 2026-11-01 заменён по восстановленным GD. Его фон сохранён в docs/ui/archive/; он не включается в активные игровые Resources. Промпт остаётся в menu-art-prompt.md как история происхождения архивного изображения.

## Печать перебором
Параллельная версия по уточнению пользователя: каждый тик появляется новая буква, предыдущие ещё перебирают символы. Возраст буквы 0–4 — неверные варианты, возраст 5 — правильный символ. Общий тик выбирается по самой длинной надписи так, чтобы весь экран завершался за 2.5 секунды. Прогресс считается по unscaledTime, поэтому просадка FPS не удлиняет эффект.

Адаптация, RU/EN, логические данные и поля не меняются. При фокусе поле завершает эффект, введённый текст не искажается после ухода фокуса.

Последняя проверка: 11 тестов эффекта прошли; полный прогон 206 тестов: 202 pass, 2 исходных Color-epsilon fail, 2 skipped. 72 проверки отображения и локальный smoke прошли; smoke дополнительно проверяет завершение всех активных надписей через 2.65 секунды. XML: output/menu-review/parallel-reveal-tests.xml и reveal-editmode.xml.

Актуальный предпросмотр: output/menu-review/terminal-reveal-fast.mp4 (3 секунды: 2.5 секунды анимации и финальный кадр). Прежний terminal-reveal.mp4 — архив медленного последовательного варианта.

## Текущий портрет — приглушённый анимированный вариант

Пользователь выбрал прежний docs/ui/zombie-portrait-motion.mp4 и попросил только уменьшить яркость. Восстановлена реализация из cd7ad59: реальная визуальная копия локального игрока, движение головы, 72×52 ячейки, 12 Гц, fit по границам головы с запасом. Прозрачность символов снижена до 45% (portraitOpacity в Inspector). Подписи и основное меню сохраняют прежнюю яркость. До подключения отображается ожидание тела.

ZombiePortrait, PortraitBodySnapshot и PortraitCapture.shader снова являются активной реализацией. Копия не содержит игровых/сетевых компонентов и не изменяет скрытую голову оригинала. При закрытии меню ресурсы освобождаются.

Выбранный исходный ролик сохранён как zombie-portrait-motion.mp4; новый приглушённый — zombie-portrait-dim.mp4. Эксперименты с рисованной миниатюрой, PvZ-переносом и таверной остаются в истории и docs/ui/studies, в меню не используются.

Проверка приглушённого варианта: 72 кадра RU/EN и локальный smoke Direct host → Maze → disconnect прошли. Три теста преобразования яркости прошли; XML output/menu-review/portrait-dim-tests.xml.

## Приватность и чистый игровой кадр

Режим стримера включается в заголовке до создания комнаты и в настройках, сохраняется между запусками. Поле ввода и вывод кода маскируются; копирование использует исходный Relay-код и не раскрывает его в подписи. Старый LobbyHud также маскирует код. Успешные статусы Relay не содержат код; неизвестные ошибки, включая записанные до включения режима, становятся нейтральными.

Дебаг-панели LobbyHud/RoundHud скрыты по умолчанию, у локального сетевого игрока скрыта телеметрия движения. Инструменты F1/F3 остаются; отдельная лабораторная сцена не лишается своих настроек. Обычная контекстная рука ItemHands сохранена. Полный новый HUD/ESC/портал ещё не внедрены.

Набор мультяшных 2D HOST/JOIN с глифами был показан и отвергнут пользователем: изображения и компонент их движения удалены из активного кода/Resources. Прежняя компоновка и выбранный приглушённый портрет восстановлены. Новое направление проверяется одной отдельной low-poly пробой по двум референсам пользователя: docs/ui/studies/lowpoly-host-2026-11-02. Она не подключена к меню.

Проверка текущего прохода: 72 реальных RU/EN рендера и Direct host → Maze → disconnect прошли. Smoke проверяет маскированный InputField при сохранённом исходном коде и скрытую телеметрию локального сетевого игрока. EditMode: 219 total, 215 passed, 2 прежних Color-epsilon fail, 2 skipped; все 10 privacy cases прошли. XML: output/menu-review/streamer-final-editmode.xml. Первый прогон редактора упал в native Burst compiler; повторные тесты и smoke запускались с --burst-disable-compilation без изменения настройки проекта. Relay allocation/удалённые клиенты в smoke не запускались.

## Подключённый low-poly HOST/JOIN v1

После утверждения прозрачных PNG в Play подключены две рабочие иллюстрированные кнопки HOST/JOIN. HOST — лысый зомби с короной на сиденье; JOIN — три лысых зомби без корон. Это одобренные low-poly изображения, а не отвергнутые мультяшные наклейки. MenuCharacterArt даёт небольшое покачивание, наклон, рост и подсветку при мыши/клавиатурном фокусе; когда подключение заблокировано, изображение тускнеет. Двигается целый PNG, а не отдельные конечности или лицо. В Room показывается изображение роли хозяина/клиента, в Main сохранён прежний приглушённый 3D→ASCII-портрет.

Name/code поля, RU/EN, отмена подключения, Relay/Direct и streamer mode сохранены. Реальные кнопки вызывают прежние сетевые действия. Подготовлена 4-секундная запись активной картинки HOST, затем JOIN: host-join-v1.mp4. Снимки: screenshots/host-join-v1.png и room-host-v1.png. Runtime smoke и 72 варианта RU/EN прошли. Сетевая готовность у портала/общий ESC ещё не реализованы.

Импорт иллюстраций через TextureImporter: исходные NPOT-пропорции, альфа-края, Clamp, без mipmaps/сжатия. PNG не изменены. Последний EditMode: 219 total / 215 pass / 2 прежних Color-epsilon fail / 2 skipped; XML output/menu-review/lowpoly-menu-editmode.xml.

## Акцент на выбранном варианте
Невыбранная иллюстрация теперь нейтрально-серая (UI-шейдер MenuArtFocus, saturation 0), размер 0.55 относительно исходной рамки. Выбранная — цветная, масштаб 1.035; переход плавный. Подпись невыбранного варианта тоже серая. Наведение переключает единый фокус, поэтому две картинки не остаются активными одновременно. При редактировании имени/кода сохраняется последний выбор. Изображение роли в комнате не уменьшается.

Сетка и области нажатия прежние. 72 адаптивных рендера и runtime smoke прошли. Новые 4 теста состояний прошли; весь EditMode: 223 total, 219 passed, 2 прежних Color-epsilon fail, 2 skipped (menu-focus-editmode.xml). Визуально и по RGB проверена настоящая десатурация. Видео: host-join-focus.mp4; снимок: screenshots/host-join-focus.png.

### Uniform pixel grid
HOST/JOIN now sample the approved original transparent PNGs on a fixed 160-row square grid in MenuArtFocus.shader. Alpha is thresholded per cell for stepped silhouettes. This replaces the generated pseudo-pixel treatment without altering original assets. Focus size, saturation and movement remain active. Runtime smoke and 72 size/language captures passed; preview: host-join-pixel-grid.mp4.

### Physical portal session (2026-11-02)
The approved path is now HOST/JOIN → NGO-synchronised PortalFloor → entire connected party inside the portal for three continuous seconds → Maze test round. Source: design/15 and the newer vertical hub in design/24. The previous HubScene blockout is not used. Existing PortalFloor geometry and tuned player prefab are preserved. The spawn is on the west side of quest gates until NPC quest flow exists.

HubPortal uses the server's connected IDs and spawned/synchronised player bodies, not menu readiness flags. Missing/loading players and exits cancel the timer; a roster change restarts it. Four world lights and portal glow show readiness without a text HUD. Direct and Relay cap at four; new joins are rejected after departure commits. A failed scene-load request leaves the hub usable. Maze's existing test roles and round begin after scene load completion. Maze is still a prototype destination, not campaign content.

Escape opens the adaptive RU/EN session page: resume, settings, copy code, leave. Ready/Start/destination controls are removed. Streamer masking remains. The session page closes on scene transition. Disconnect returns host/client to a fresh Lobby manager and clears stale codes; rehosting works. F1/F3 remain hidden-by-default developer panels.

Verification: 230 EditMode tests, 226 passed, 2 known Color epsilon failures, 2 skipped. Seven new PortalGathering tests passed. All 72 language/size captures passed. Runtime smoke exercised entry, settings/resume, input blocking, no legacy start bypass, portal cancellation, running Maze, shutdown and rehost. Two standalone macOS processes verified late join into hub, both bodies, missing-player blocking, remote-owner exit/reset, replicated countdown, both peers entering running Maze and recovery after host disconnect. Direct local transport used; Relay and Vivox were not exercised. Reproduction: PortalProofBuild.Build creates a development app; run two copies with `-portal-proof host <absolute-result.txt>` and `-portal-proof client <absolute-result.txt>` (port 17877). Shader rendering proof uses Metal; headless null graphics is unsuitable for portrait rendering.

Installer: Dark Fantasy/Install Portal Session; idempotent and invoked by PortalFloorBuilder. It removes the opaque glow collider, disables overview camera/listener, adds two low approach steps and the networked portal component, and registers the build scene. It does not rebuild the level or player. Remaining: actual quest/NPC gates, expedition return loop, final graphical HUD, richer settings.

Walking acceptance: runtime smoke now drives the real PlayerZombieMover from the hub spawn across the corridor and up both portal steps without teleport or jump. The approach rises 0.14m, 0.27m, 0.40m, below the tuned controller step limit (0.18169m per rise). Batch walking uses a deterministic 60Hz simulation timestep to avoid sub-millimetre Move calls falling below CharacterController.minMoveDistance in an uncapped editor.

## Список онлайн-комнат — 12 декабря

HOST открывает страницу «Новая комната»: название и видимость («в списке» или «только по коду»), затем выбор класса. JOIN открывает «Комнаты»: общий список из префабов `Sessions/SessionList` и `Sessions/SessionRow`, кнопка «Обновить» и вход по коду. Список обновляется сам раз в 10 секунд, пока страница открыта, и показывает только комнаты хаба той же сборки. Переключатель «НАПРЯМУЮ (DEV)» виден только в редакторе, development-сборках и с флагом `-direct-connect`. Устройство и файлы: [онлайн-комнаты](../team/multiplayer-sessions.md).

Проверка 12 декабря: development-сборка хаба создала комнату, редактор увидел её в списке (название, хост, 1/4, «Хаб»), вошёл через Relay и попал в `PortalFloor` вторым игроком. Хост видел «players 2/4». После выхода хоста клиент вернулся в Lobby, комната исчезла из сервиса. Оба участника работали на одном компьютере; проверка между разными сетями ещё нужна.
