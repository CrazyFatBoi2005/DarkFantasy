> Архив. Ссылки на `docs/validation/uhpa/`, `output/uhpa/stage-*` и PDF-книгу удалены 6 ноября 2026; краткий итог — [история этапов 1–5](../../uhpa/notes/history-stages-1-5.md), текущий план — [роадмап](../../uhpa/ROADMAP.md).

# UHPA этап 1 полигон и воспроизводимые испытания

**Цель:** получить независимую проверяемую среду для трёх скелетов до разработки походки.

**Архитектура:** пакет UHPA не зависит от игровых сборок. Полигон хранит тестовые тела и сценарии отдельно; существующая сцена получает дополнительные зоны через редакторский инструмент.

**Среда:** Unity 6000.5.10f1, C#, Unity Test Framework; ProBuilder для подготовки геометрии. **Спецификация:** [UHPA](../specs/2026-11-05-uhpa-design.md). **Общие ограничения и порядок исполнения:** [план этапов 1–3](2026-11-05-uhpa-stages-1-3.md).

Все пути в разделе «Создать» — будущие файлы. В этом документе код не реализован.

## Задача 1.1 Границы пакета и проверки

**Результат:** пустой работоспособный Unity-пакет с правильными зависимостями и местом для независимых тестов. Это инфраструктура для последующих задач, не готовая UHPA.

**Создать:**

- `Packages/com.uhpa.animation/package.json` — имя, версия схемы пакета и поддержанная версия Unity.
- `Packages/com.uhpa.animation/Runtime/UHPA.Runtime.asmdef` — независимая сборка исполнения.
- `Packages/com.uhpa.animation/Runtime/UHPAVersion.cs` — идентификатор текущей версии схемы; обеспечивает реальную сборку Runtime уже на первом шаге.
- `Packages/com.uhpa.animation/Editor/UHPA.Editor.asmdef` — средства подготовки только для редактора.
- `Packages/com.uhpa.animation/Tests/EditMode/UHPA.Tests.EditMode.asmdef`.
- `Packages/com.uhpa.animation/Tests/PlayMode/UHPA.Tests.PlayMode.asmdef`.
- `Packages/com.uhpa.animation/Tests/EditMode/PackageBoundaryTests.cs`.
- `Assets/UHPAPlayground/Runtime/UHPA.Playground.asmdef` и `Assets/UHPAPlayground/Editor/UHPA.Playground.Editor.asmdef` — тестовая среда, не часть переносимого ядра.

**Границы:** `UHPA.Runtime` использует Unity Engine и стандартную библиотеку. Он не ссылается на `Assembly-CSharp`, DarkFantasy, Netcode, Vivox, ProBuilder или MCP. `UHPA.Editor` может использовать UnityEditor и `UHPA.Runtime`. Тестовые сборки подключают соответствующие Unity Test Framework ссылки. Точные GUID сборок берутся из проекта, не копируются из старых примеров.

- [ ] Создать пакет и сборки, включая настройку обнаружения тестов встроенного локального пакета. Если требуется `testables` в `Packages/manifest.json`, добавить только имя UHPA, сохранив остальные записи.
- [ ] Добавить `RuntimeAssemblyHasNoGameReferences` и `RuntimeDoesNotReferenceEditorAssembly`: проверить фактические ссылки скомпилированной сборки, а не только имена папок.
- [ ] Запустить тесты через MCP: `run_tests(mode="EditMode", assembly_names=["UHPA.Tests.EditMode"])`; получить результат через `get_test_job`. Ноль обнаруженных тестов считается неудачей настройки, а не успехом.
- [ ] Проверить импорт пакета в минимальном временном Unity-проекте без DarkFantasy. Достаточно компиляции; временный проект не заменяет основной и не открывается одновременно по тому же пути.

**Готово:** пакет компилируется независимо, тесты обнаружены, запрет игровых и редакторских зависимостей подтверждён. Манифест не получает посторонних обновлений версий.

## Задача 1.2 Каталог тел и защита исходников

**Результат:** у каждого тестового тела есть идентификатор, источник, состояние импорта и снимок сохранности.

**Создать:**

- `Assets/UHPAPlayground/Editor/Fixtures/RigFixtureCatalog.cs` — записи о моделях.
- `Assets/UHPAPlayground/Editor/Fixtures/SourceAssetSnapshot.cs` — фиксация и сравнение исходных зависимостей.
- `Assets/UHPAPlayground/Tests/EditMode/FixtureCatalogTests.cs` и отдельную тестовую сборку `UHPA.Playground.Tests.EditMode`.
- `Assets/UHPAPlayground/Data/RigFixtures.asset` — каталог, создаваемый через Unity API.
- `docs/validation/uhpa/fixture-catalog.md` — понятный перечень моделей и ограничений.

**Исходные кандидаты:**

1. `Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab` и его реальные зависимости.
2. `Assets/Game/Art/Models/zombie-rigged.fbx`.
3. Независимый гуманоид с другим устройством или осями скелета. Конкретный файл ещё не выбран.

**Интерфейсы:** `RigFixtureCatalog.Capture(string prefabOrModelPath) -> RigFixtureRecord`; `SourceAssetSnapshot.Capture(string assetPath) -> SourceAssetSnapshot`; `SourceAssetSnapshot.Compare(SourceAssetSnapshot later) -> SourceAssetChange[]`. Запись содержит GUID, путь, хеш исходного файла и `.meta`, список зависимостей, число костей, доступный Avatar и комментарии о поддержке. Хеш общего импорта используется для совместимости, но не заменяет отдельную проверку неизменности файлов.

- [ ] Через Unity API проверить наличие скелета и деформируемой модели у двух имеющихся кандидатов. Записать реальные данные, не выводить пригодность по названию файла.
- [ ] До привлечения новой модели проверить уже имеющиеся ассеты проекта. Для внешнего образца записать источник, условия использования и существенное отличие от первых двух. Покупку или расход на генерацию согласовать отдельно, если они потребуются.
- [ ] Добавить проверки `FixtureRequiresSkinnedRig`, `RenamedCopyDoesNotCountAsIndependentSkeleton`, `SnapshotDetectsSourceAndImporterChanges`. Разные GUID и имена файлов сами по себе не доказывают независимость: каталог хранит происхождение модели и сравнимое описание иерархии, осей и пропорций; окончательный выбор набора подтверждается по этим сведениям.
- [ ] Сохранить исходные снимки и каталог. Тестовые экземпляры создаются копированием в полигон, а исходный префаб не получает компонентов UHPA на этом этапе.

**Готово:** выбраны и проверены три независимых тела; контроль обнаруживает изменение исходной геометрии, скелета или настроек импорта. До выбора третьего разрешена подготовительная работа на двух, но задача и этап не закрываются.

## Задача 1.3 Полигон и опоры

**Результат:** существующая площадка становится воспроизводимым набором тестовых зон.

**Создать:**

- `Assets/UHPAPlayground/Editor/Stage/UHPAPlaygroundSetup.cs` — построение принадлежащих полигону объектов через Unity/ProBuilder API.
- `Assets/UHPAPlayground/Runtime/Stage/LabPlatformMotion.cs` — заданное поступательное движение и вращение опоры по явному времени сценария.
- `Assets/UHPAPlayground/Runtime/Stage/LabSurfaceIdentity.cs` — устойчивый идентификатор опоры для записи контактов.
- `Assets/UHPAPlayground/Tests/EditMode/PlaygroundSetupTests.cs`.

**Изменить:** `Assets/Game/Editor/UniversalProcedureAnimationTestSetup.cs` — добавить явный вызов нового средства подготовки, сохранив старую команду и базовую площадку. Изменить только `Assets/Game/Scenes/Tests/UniversalProcedureAnimationTest.unity` и принадлежащие ей тестовые материалы/объекты.

**Интерфейсы:** `UHPAPlaygroundSetup.Prepare(Scene scene, LabLayoutSettings settings) -> LabBuildReport`; `LabPlatformMotion.EvaluatePose(double scenarioSeconds) -> Pose`. `LabLayoutSettings` задаёт размеры, углы и маршруты; `LabBuildReport` перечисляет созданные/обновлённые объекты и предупреждения. Пределы проходимости персонажа здесь не утверждаются.

- [ ] Добавить отдельные группы для ровного маршрута, ступеней, склона, низкого препятствия и платформы. Идентифицировать свои объекты через компонент или сохранённые ссылки, не удалять объекты пользователя по совпадению имени.
- [ ] На поверхностях передвижения использовать простые коллайдеры. Числа размеров тестовых зон хранить в настройках; после калибровки тела добавить варианты относительно его размеров.
- [ ] Проверить `PrepareTwiceDoesNotDuplicateOwnedObjects`, `PreparePreservesUnownedObjects`, `SurfaceTopMatchesCollider`, `PlatformPoseIsRepeatable`. Проверка движения использует одинаковое время сценария, а не реальное ожидание пользователя.
- [ ] Сохранить сцену, проверить общий вид камерой и повторное открытие. Перед сохранением чужой изменённой сцены сохранить отдельную копию либо оставить её загруженной без изменения.

**Готово:** повторное построение сохраняет пользовательское содержимое, опоры имеют известные идентификаторы и коллайдеры, движение платформы воспроизводимо. Первоначальная сетка и точка старта остаются понятными в редакторе.

## Задача 1.4 Сценарии и исходные измерения

**Результат:** один сценарий можно повторить на разных телах и получить сравнимый отчёт.

**Создать:**

- `Assets/UHPAPlayground/Runtime/Scenarios/LabScenarioDefinition.cs` — временная последовательность команд и событий.
- `Assets/UHPAPlayground/Runtime/Scenarios/LabScenarioRunner.cs` — запуск, остановка и очистка.
- `Assets/UHPAPlayground/Runtime/Scenarios/LabCharacterMotor.cs` — простой автономный контроллер для тестов; не полноценная замена игровому контроллеру.
- `Assets/UHPAPlayground/Runtime/Telemetry/LabSample.cs` и `LabRecorder.cs` — измерения без выделений памяти на каждом шаге.
- `Assets/UHPAPlayground/Editor/Reports/LabReportWriter.cs` — сохранение отчёта после прогона.
- `Assets/UHPAPlayground/Tests/PlayMode/ScenarioLifecycleTests.cs` и сборку `UHPA.Playground.Tests.PlayMode`.

**Интерфейсы:** `LabScenarioRunner.Start(LabScenarioDefinition scenario, GameObject actor) -> LabRunId`; `Stop(LabRunId id)`; `LabCharacterMotor.Step(in LabMotionCommand command, float dt) -> LabMotionSample`. Команда задаёт желаемую скорость и поворот; результат содержит фактическое движение после столкновений, ускорение, опору и её идентификатор. Структуры определяются здесь и используются последующими задачами без переименования.

- [ ] Подготовить сценарии покоя, прямого движения и остановки, поворота, контакта с движущейся опорой. Для этапа 1 достаточно движения контроллера и маркеров; готовой походки ещё нет.
- [ ] Писать время шага, фактическое положение, владельца корня, состояние опор, движения камеры и выделения памяти. Отчёт содержит версии сцены, модели и настроек, а не только среднее число FPS.
- [ ] Проверить `StopRestoresBorrowedState`, `InterruptedRunRemovesSubscriptions`, `TwoActorsIgnoreSharedKeyboard`, `ScenarioCommandsRepeatAtFixedStep` и отсутствие скрытого времени из редактора в сценарном расчёте.
- [ ] Сохранить базовые результаты в `output/uhpa/runs/<run-id>/` и краткий отчёт в `docs/validation/uhpa/stage-1.md`. Сравнить исходные снимки моделей до/после и проверить открытие сцены без запущенного сценария.

**Готово:** прерванный прогон не оставляет персонажа на автопилоте, не блокирует ввод пользователя, не меняет исходную модель и сохраняет сопоставимые данные. Детерминизм команд не объявляется побитовым детерминизмом физики Unity.

## Проверка завершения этапа

- [ ] Три независимых скелета внесены в каталог и имеют источники.
- [ ] Пакет не зависит от DarkFantasy, проверено обнаружение тестов.
- [ ] Полигон и сценарии повторяются без дубликатов и чужих изменений.
- [ ] Есть исходные записи, результаты жизненного цикла и проверка сохранности.
- [ ] Пользователю показан полигон и перечень тел; отмечены ограничения до калибровки.
