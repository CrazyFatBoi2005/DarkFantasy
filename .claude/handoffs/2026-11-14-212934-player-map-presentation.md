# Handoff: карта скелета B/A — реализация и проверка

## Session Metadata
- Created: 2026-11-14 21:29:34 (Asia/Qyzylorda)
- Project: C:/Users/zakor/.codex/worktrees/player-map/Dark fantasy
- Branch: codex/player-map; база ec69eb03
- Session duration: длительная сессия с восстановлением кэша новой Unity-копии.

## Handoff Chain
- Continues from: [2026-11-10-223111-player-map-runtime.md](./2026-11-10-223111-player-map-runtime.md).
- Supersedes: только старые следующие шаги по художественной передаче; исторические результаты macOS не заменяют текущие проверки.

## Current State Summary
Пользователь поручил задачу player-map-polish из актуального main, сначала обсуждение, затем реализацию в codex/player-map. Пользователь подтвердил физическую карту и чтение, начальные направления B для экрана и A для складного листа, появление интерактивного экрана после раскрытия за ~0,65 с и немедленное возвращение управления при закрытии/уроне. Код первого прохода написан, спецификация проверена отдельным рецензентом. Художественная приёмка и выбор пинга ещё не проведены. Проверка Unity продолжается; ниже фактический статус на момент записи, его нужно обновить после завершения pipeline.

## Codebase Understanding
## Architecture Overview
PlayerMapView владеет логическим открытием, курсором, остановкой движения и скрытием Renderer предмета. MapReadingMotion отдельно рассчитывает обратимые переходы. MapReadingPresentation создаёт четырёхпанельный лист через Unity API, накладывает два хвата и наклон черепа на реальный humanoid Watcher; не вращает игровую камеру. MapPaperSurface разделяет 512-пиксельную маску по этажу между читателями. MapScreenArt и NightPlan дают оформление B. MapSession передаёт состояние чтения и режим прерывания одной NetworkList-записью MapReadingState, включая поздних клиентов; на игрока не добавляется NetworkBehaviour после spawn.

## Critical Files
| File | Purpose | Relevance |
| --- | --- | --- |
| Assets/Game/Scripts/Map/PlayerMapView.cs | Логика экрана и предмета | IsOpen действует сразу, IsScreenReady после анимации |
| Assets/Game/Scripts/Map/MapReadingPresentation.cs | Реквизит, IK, сгибы, череп | Точную посадку ещё нужно увидеть в кадре |
| Assets/Game/Scripts/Map/MapReadingMotion.cs | Независимая модель переходов | Семь чистых проверок пройдены |
| Assets/Game/Scripts/Map/MapReadingState.cs | Атомарное сетевое состояние | Предотвращает гонку отдельного cancel RPC со старым открытием |
| Assets/Game/Editor/Map/MapPresentationValidation.cs | Копия сцены, rollback, Windows-сборка | Никакого ручного YAML |
| Assets/Game/Scripts/Map/MapPresentationProbe.cs | Явный dev-only графический/сетевой сценарий | Без аргумента probe ничего не запускается |
| output/player-map/polish/run-validation.ps1 | Последовательная проверка | В finally восстанавливает package manifest и lock |
| docs/superpowers/specs/2026-11-14-player-map-presentation-design.md | Согласованный объём и раскадровка | Приоритет над историческими предложениями |

## Key Patterns Discovered
Поза снимается в Update только если кость всё ещё содержит записанную нами ротацию, и накладывается в LateUpdate после старых процедурных слоёв. Складывание уступает новому жесту пинга, броску, удерживаемому предмету и падению. Пинги и цвета автора из исходной ветки сохраняются. F10 при открытой карте показывает позу со стороны без полного экрана.

## Work Completed
## Tasks Finished
- [x] Прочитаны main AGENTS, карточка, бриф, ТЗ, runtime и релевантный handoff; ветки обновлены с origin.
- [x] Создано и прикреплено отдельное управляемое worktree, локальная ветка отслеживает origin/codex/player-map.
- [x] Реализованы первый проход B/A, обратимые фазы и немедленная отмена, сетевой показ чтения и инструменты проверки.
- [x] Проверены кириллические glyph в существующем DepartureMono.
- [x] C# runtime и целевые редакторские инструменты компилировались штатным Roslyn с кэшированными Unity-ссылками; последние правки сетевой записи/этажей и хвата снова прошли supplemental Roslyn (runtime и map editor PASS).
- [x] Семь чистых NUnit-проверок MapReadingMotion выполнены под .NET 8 с настоящим managed Mathf: 7 passed / 0 failed; это НЕ Unity Test Runner.

## Files Modified
Изменения ограничены картой: PlayerMapView, MapSession, MapPingGesture, MapLabControls; новые MapReadingMotion, MapReadingState, MapReadingPresentation, MapPaperSurface, MapScreenArt, dev-only MapPresentationProbe и два шейдера Resources/Map. Добавлены MapPresentationValidation и MapReadingMotionTests; расширены PlayerMapTests и интеграционный тест (раннее закрытие, урон, новый жест при складывании, Renderer предмета, свет, чужая блокировка). Документы: спецификация, план, decisions/index и копия карточки со статусом doing. Unity генерирует .meta, вручную они не писались.

## Decisions Made
| Decision | Options Considered | Rationale |
| --- | --- | --- |
| B экран, A лист | A/B/C из брифа | Подтверждено пользователем как начальная примерка |
| Экран после ~0,65 с | Сразу по M или после раскрытия | Пользователь явно выбрал после раскрытия |
| Пинги пока не выбраны | A Ring, B Focus, C Stamp | Требуется сравнение в игре |
| Логика и визуальный хвост разделены | Ожидать складывания или вернуть управление сразу | Принятые правила требуют немедленного возврата |

## Pending Work
## Immediate Next Steps
1. Проверить текущий результат фонового validation pipeline (unified exec session 76776) и output/player-map/polish/pipeline.txt. Не открывать второй Unity на этой копии во время прогона.
2. Дождаться/исправить Prepare → EditMode → Windows build → offline recording → reading host/client/late → исходный world-ping network regression. Не считать этап успешным без соответствующего отчёта.
3. Осмотреть PNG из offline-frames и remote-reading, проверить реальное положение кистей и листа в двух ракурсах. При необходимости настроить offset/размер/IK, затем повторить затронутые проверки. Собрать короткую запись и показать пользователю A/B/C.
4. Обновить runtime/task/handoff фактическими результатами и прогнать validator. Пинг выбирает пользователь после просмотра.

## Blockers/Open Questions
- [ ] Нужна реальная художественная оценка посадки листа и жеста; численные размеры пока гипотезы.
- [ ] Полноценный Unity Test Runner, шейдеры, Windows-сборка и сетевые прогоны на момент записи не подтверждены.
- [ ] Не выбран финальный пинг.

## Deferred Items
Основные игровые сцены не интегрируются. Общий источник цвета черепа отсутствует в этой изолированной карте и остаётся интеграционной задачей; совпадающие исходные значения сохранены. Раздельный скелет, тяжёлый груз и полный игровой save owner сохраняют ограничения исходного runtime документа.

## Context for Resuming Agent
## Important Context
Основная копия C:/Users/zakor/Documents/ChatGPT/Dark fantasy имеет множество чужих незавершённых изменений и отдельный Unity. Не переключать её ветку, не останавливать её редакторы, не переносить оттуда игровые изменения. Herdr не установлен: использован штатный create_worktree Codex. Первое создание упало из-за 43 недостающих Git-объектов; они загружены, повторное создание завершилось и прикрепило worktree. Весь код в codex/player-map, коммита и push нет.

Подключение пакетов новой Unity-копии занимало минуты без частых строк в журнале. Попытка -noUpm дала ошибки неподключённых UHPA/NUnit; исходники UHPA ЕСТЬ в Git и этой копии, неверно считать их отсутствующими. Для проверки временно заменены 24 registry/git зависимости на локальные ссылки на установленные пакеты тех же версий в Library/PackageCache основной копии. Содержимое общих пакетов не редактируется. Точные исходные Packages/manifest.json и Packages/packages-lock.json сохранены в output/player-map/polish/dependency-backup с суффиксом .original. Pipeline обязан вернуть их в finally; после завершения проверить побайтовое равенство и Git diff. Эти временные пути нельзя публиковать.

## Assumptions Made
Позиция листа, IK и длительности кроме согласованных ~0,65 с нуждаются в визуальном просмотре. Новый state должен пройти NGO IL-postprocessing и два/три клиента; успешный Roslyn этого не доказывает.

## Potential Gotchas
- Позднее создание ItemHands/ItemThrowMotion учитывается повторным поиском при активной анимации.
- Не возвращать отмену чтения отдельным RPC: он может прийти до старого NetworkList-состояния и снова поднять карту на кадр.
- На закрытии предмет возвращается сразу; складывание не должно продолжать управлять занятыми руками.
- Runtime probes создаются только при --map-reading-probe; обычная игра не меняет разрешение или камеры через этот код.
- Исходный MapNetworkProbe проверяет мировые пинги отдельно; MapPresentationProbe проверяет новую позу.

## Environment State
## Tools/Services Used
Unity 6000.5.10f1. Unity MCP не доступен среди инструментов и localhost endpoint не отвечает. Оба доступных способа Computer Use завершались timeout; пользователь подтвердил отсутствие модального окна. Прямое выполнение Unity API через batch executeMethod подготовлено как fallback. Скилл writing-plans не найден, практический план сохранён вручную. game-design-theory, brainstorming, session-handoff, unity-editor-ops и unity-scripting прочитаны.

## Active Processes
На момент записи Prepare выполнял только принадлежащий этой задаче Unity PID 17604; его Package Manager успешно ответил на resolve 2026-11-14 21:30:22. Проверку продолжает script session 76776. PID и состояние нужно перепроверить, прежде чем завершать любой процесс. Основные чужие Unity не трогать.

## Environment Variables
PYTHONUTF8 используется для локальных Python-скриптов. Значения секретов не сохранялись.

## Validation
- Spec review: Approved.
- Supplemental Roslyn: runtime и map editor PASS после последних правок; это проверка компиляции с кэшированными ссылками, не тестовый прогон Unity.
- Pure motion NUnit assertions: 7/7 PASS (вне Unity Test Runner), output/player-map/polish/compiler/pure-tests.txt.
- git diff --check по отслеживаемым изменённым исходникам: PASS до последней правки.
- Финальная графическая/сетевая проверка пока pending; старые macOS PASS не переиспользовать как новый результат.

## Related Resources
- docs/team/tasks/nxvermind/player-map-polish.md
- docs/game-design/player-map-designer-brief.md
- docs/game-design/player-map-spec.md
- docs/game-design/player-map-runtime.md
- docs/superpowers/specs/2026-11-14-player-map-presentation-design.md
- docs/superpowers/plans/2026-11-14-player-map-presentation.md
- output/player-map/polish/compiler/scope.txt

## Уточнение подготовки Unity

Полная компиляция скриптов и NGO IL-postprocessing прошли в Unity без error CS. `-DisableDirectoryMonitor` устранил повторяющийся Directory monitor buffer overflow (официальный процессный флаг, общие настройки редактора не менялись). Затем действительно начался импорт ассетов. Два ранних лимита по 15 минут завершили редактор во время продолжающегося первого импорта; кэш частично заполнен. Текущий validation script ждёт первую подготовку до 90 минут, последующие этапы ограничены отдельно. Свежий запуск — prepare-warm.log, pipeline session 76776; проверить фактический PID по выводу этой сессии.

MapReadingState теперь также передаёт выбранный этаж. Правый хват следует за top-right панелью, а не за ещё не раскрытым углом. Новая проверка в PlayerMapTests покрывает снятие immediate-флага при повторном открытии и отличие выбранной страницы. Графический сетевой probe проверяет переключение страницы на неизвестный этаж у наблюдателя и позднего клиента.

## Последний проход посадки и порядка действий

В MapReadingPresentation введена подстройка общего листа под измеренный reach обоих запястий и временное кадрирование камеры по голове без изменения вращения. SkinnedMeshRenderer.updateWhenOffscreen включается только на время анимации и восстанавливается; камера при уроне возвращается немедленно. PlayerMapIntegrationTests проверяет фактическую ошибку хвата <3 см и неизменность вращения/возврат позиции камеры. Это ещё требует реального Unity Test Runner и визуального просмотра.

MapReadingState содержит uint revision. Remote presentation запоминает уже применённый снимок, чтобы новая world-ping анимация не была перезаписана старым open-состоянием до прихода close delta. Новое открытие отменяет старый жест; новый жест прерывает закрывающуюся карту. Последние runtime и map-editor Roslyn проверки снова PASS (compiler logs).

## Проверка после первого импорта — 23:01

Prepare завершился успешно в prepare-graphics.log: Initial Refresh End, сцена PlayerMapPresentationLab создана Unity с новым GUID e6248bd8167ac0945994222fe24aa697, исходная сцена GUID 507837c02bb314c37a5cf36d2547e066. Актуальная полная компиляция и NGO ILPP успешны.

Первый Unity Test Runner: 25 тестов, 24 passed, 1 failed — PlayerMapIntegrationTests строка 74, ожидание IsScreenReady после фиксированных 0,8 с. Другие проверки прошли; grip/camera assertions после этой строки ещё не выполнены. Исходный отчёт сохранён как editmode-first.xml. Ожидание заменено на цикл кадров до готовности с лимитом 3 с и диагностикой open/requested/progress/active/sheet; реальная причина пока не подтверждена.

Текущий pipeline session 26571 выполняет повторный EditMode, затем build/record/network. Старая session 9155 завершилась ошибкой теста и восстановила manifest/lock. Для нового запуска снова включены временные локальные ссылки, finally должен вернуть точные оригиналы. script теперь использует force-d3d11 + job-worker-count 2; headless Prepare ранее перестал писать журнал после импорта, остановлен только собственный PID17604, новый графический запуск завершился с кодом0. Другие редакторы не остановлены.

PlayerMapSetup.Build в интеграционном тесте регенерировал исходную сцену и MapPlayer.prefab с перестановкой fileID; это тестовые производные изменения, их нужно вернуть к исходной ветке после проверки, сохранив новую копию сцены. ProjectSettings.asset также лишился SENTIS_ANALYTICS_ENABLED через пакетный init; этот непрофильный diff нужно вернуть. Не публиковать временные Packages пути.

Офлайн-съёмка теперь содержит одиночный и серийный сигнал каждого A/B/C, плюс короткие последовательности ping-single-motion-N/ping-series-motion-N. make-preview.py подготовлен для GIF этих реальных кадров. Запись и сетевые проверки всё ещё НЕ выполнены.

## Актуальный checkpoint — 23:25 (заменяет предыдущие Active Processes)

Активная pipeline session 4070 дошла до START build. Используется -ContinueAfterTestFailure: исходный неуспешный тестовый результат сохраняется и не превращается в PASS; графические прогоны продолжаются отдельно. Текущий XML: 25/24/1, ошибка подготовки NGO DisplayDialog Add Scene to Scenes in Build при входе в Play сохранённой копии. Исправление уже записано в MapPresentationValidation.Prepare: новая сцена включается в EditorBuildSettings через API, прочие сцены сохраняются. Новая сборка должна подхватить эту редакторскую правку. После build/probes ещё нужен повтор EditMode без повторного build, чтобы проверить исправление.

Предыдущий retry session54846 закончился ещё раньше: LocalPlayer null после Play в перегенерированной исходной сцене. Тест теперь использует сохранённую PlayerMapPresentationLab, проверяет ссылку до Play и имеет UnityTearDown с ExitPlayMode даже после failure. Перегенерированные MapPlayer.prefab/PlayerMapLab.unity и посторонний ProjectSettings diff возвращены из HEAD до этого прогона; AI пакет может снова убрать SENTIS_ANALYTICS_ENABLED, проверить финальный diff.

Редакторский Unity AI Assistant создавал посторонний WebSocket Error во втором прогоне. В пакете есть специально предусмотренный для тестовых bootstrap публичный SuppressAutoStart; он вызывается через reflection только в batch редакторе с --map-validation. Строгий LogAssert остаётся включён, ошибки игры не игнорируются. Обычные редакторы и их настройки не затрагиваются.

MaximumGripError теперь измеряется в конце реально наложенного LateUpdate, а не вычисляется в произвольной фазе после Update-сброса костей. Графические отчёты выводят screen/grip/ready отдельно. Runtime-файлы после этих правок не менять до окончания Play/probes. Последние две правки сделаны ДО игрового режима, пока Unity компилировал.

Manifest/lock вновь временные локальные; активный pipeline4070 обязан восстановить их в finally. Scene GUID e6248bd8167ac0945994222fe24aa697. Исходная сцена и prefab не должны остаться изменёнными от тестовой регенерации. BuildSettings с добавленной лабораторией — ожидаемая правка для NGO. Видео/PNG пока всё ещё НЕ получены.

## Активная сборка — 23:48 (последний checkpoint)

Pipeline4070 был остановлен ТОЛЬКО как PowerShell-монитор (PID24408) до его 15-минутного лимита, поскольку живой Unity продолжал компиляцию при ~1ГБ свободной памяти и других работающих редакторах. Текущий монитор session78324 запущен с -BuildId11536, ждёт тот же Unity PID11536 до90мин. Подтверждено, что Unity пережил замену монитора; кэш/редактор не перезапускались. Старый monitor наконец не выполнялся, но новый monitor сохраняет finally для manifest/lock — восстановить и проверить их обязательно.

build.log дошёл до реального BuildPipeline, Prepare включил PresentationLab в EditorBuildSettings. Editor C# и TypeDb-All build успешны; теперь компилируется граф 1900b0aPDev.dag (Windows Development runtime). MapPresentation.exe ещё отсутствует, ни запись, ни сети не выполнялись. Было сообщение URP SaveAssetIfDirty о невозможности заменить PC_RPAsset.asset; файл не readonly и не symlink. Итоговый BuildReport пока неизвестен, не объявлять build успешным по отсутствию errorCS.

make-preview.py теперь сохраняет фактические интервалы между кадрами, без сжатия пауз до180мс. После сборки осмотреть настоящие PNG до показа/выбора, кодировать GIF и сделать повтор EditMode с уже зарегистрированной сценой. Состояние проверки 24/25 пока сохраняется как failure подготовки NGO, а не PASS.

## Следующее подтверждённое исправление камеры (до финального результата)

Проверка исходников показала взаимодействие с FirstPersonController: его UpdateCameraStepSmoothing в Update меняет только cameraPivot.localPosition.y (строки291–293), сохраняя z. MapReadingPresentation.Update(order350) позже вызывает RestoreCamera, который пока сравнивает весь Vector3 с cameraWritten. Если FPC изменил y после логического обычного закрытия, сравнение целиком ложно, z-смещение чтения остаётся. Это нужно исправить после текущего build/probes: возвращать каждую неизменённую записанную ось отдельно, сохраняя оси, которыми уже управляет другой компонент. Добавить регрессионную проверку внешнего изменения высоты; повторить соответствующие Unity tests и конечный build/probes. Не редактировать Runtime пока текущий BuildPlayer активен.

Текущий build в00:07 15 ноября создал MapPresentation.exe, но итоговый Report ещё pending, упаковка WinPlayerBuildProgram/Bee Player. Сети/запись ещё не запускались. Активный monitor78324, Unity11536. Все ранее указанные обязательства по manifest/lock и cleanup сохраняются.
