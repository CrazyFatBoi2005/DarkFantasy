# Фаза A, задача 8: стенд нагрузки на 54 тела

## Запуск

Unity 6000.5.10f1. Закрыть редактор **этого worktree**, чтобы не конфликтовать за lock проекта. Из корня worktree:

```bash
/Applications/Unity/Hub/Editor/6000.5.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode \
  -projectPath "/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-perf-bench" \
  -executeMethod UHPA.Playground.Editor.PerformanceBench.RunFromCommandLine \
  -logFile "/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-perf-bench/output/uhpa/perf-bench-editor.log"
```

Не добавлять `-quit`: измеритель сам завершает процесс после трёх Play-сессий (код 0 при успехе, 1 при ошибке/таймауте). Не добавлять `-nographics`: это меняет rendering/animation environment и может исключить оценку Animator/встроенные маркеры; точное поведение данной версии без graphics требует отдельной проверки. Runner отвергает оба флага, отсутствие оценки любого тела считается ошибкой. На машине должен быть доступен графический сеанс. Таймаут — 300 секунд на Play-сессию, включая переход.

Интерактивно: **UHPA → Playground → Open Performance Bench**, затем Play. Builder идемпотентен: при первом вызове создаёт и сохраняет `Assets/UHPAPlayground/Scenes/PerformanceBench.unity` через Unity API, при повторном открывает её. Сцена содержит конфигурацию и окружение; 54 тела создаются в Play. YAML не генерируется вручную. Сцена уже создана предыдущим запуском пользователя. Новые поля конфигурации получают значение Comparison по умолчанию; пересоздавать сцену не требуется.

У `PerformanceBenchDirector` есть сериализованный enum `pipeline` (New/Legacy). Аргумент `-uhpaPipeline Legacy` выбирает старый драйвер при вызове `-executeMethod UHPA.Playground.Editor.PerformanceBench.Open`; `New` — новый. Измерительный `RunFromCommandLine` всегда выполняет **New/Comparison → Legacy/Comparison → New/Target**, независимо от этого аргумента. Сериализованный enum `speedMode` выбирает Comparison или Target при ручном запуске; Target допускается только для New.

Нужны существующие три lab fixtures в `DamageRiskMatrix.asset`. Builder не перепекает и не меняет исходные модели, профили или материалы. Используются HealthyGait-phase-A и HealthyGait-candidate; при отсутствии профилей — существующие настройки Default/Neutral.

## Нагрузка

18 GloomSprout, 18 zombie-rigged, 18 IndependentMannequin; 27 тел на ровной площадке, 27 на площадке с поворотом +5° вокруг X. Непересекающиеся круговые дорожки. В Comparison **оба конвейера** используют скорости старой LabHealthyDemo: ходьба `0.6 * legReach` м/с, бег `1.4 * legReach` м/с. В Target только новый конвейер использует `sqrt(Fr * gravity * legReach)`, Fr=0.2 для ходьбы и 0.8 для бега. Покой имеет нулевую скорость в обоих режимах. Дискретное округление 60/30/10% даёт **32 ходьбы, 16 бега, 6 покоя**. Детерминированная перестановка распределяет режимы по моделям и площадкам. У каждого тела собственный LabCharacterMotor, коллизии между телами отключены; обычные запросы мотора одинаковы для обоих путей.

Новый путь: общий `UHPASurfaceQueryBatch` с двумя запросами стоп на тело, один Schedule/Complete на кадр → UHPAGaitMotionSource → UHPACharacter → автоматическая оценка GameTime PlayableGraph в Animator. На статических плоскостях запрос текущего контакта стопы задаёт плоскость будущего приземления. Старый путь: HumanoidLocomotionDriver с LabPhysicsSupportQuery и SurfaceContactPolicy для склона. CPU-скиннинг/поиск поверхности старого драйвера входит в его стоимость.

Каждый из трёх проходов имеет 120 полных кадров прогрева и 600 кадров измерения. Время симуляции фиксировано `Time.captureDeltaTime=1/60`, два Comparison-прохода посещают те же точки при том же времени симуляции; Target проходит те же круги быстрее. Это не ограничение реального FPS: vSync выключен, targetFrameRate=-1; эти значения восстанавливаются после измерения. Траектории следуют времени симуляции; стоимость CPU измеряется независимо от него.

## Метрики и результаты

Каталог `output/uhpa/perf/<UTC timestamp>-<suffix>/`: `New-comparison.json`, `Legacy-comparison.json`, `New-target.json`, объединённый `comparison.json`, русский `report.md`. JSON включает среднее, nearest-rank p95 и максимум по каждому маркеру, флаг доступности, единицы, сведения SystemInfo (CPU, логические процессоры, ОС), Unity version, признаки Editor/Development, список обнаруженных animation-маркеров. Markdown содержит три таблицы: `new@legacy-speeds`, `legacy@legacy-speeds`, `new@froude-speeds`. Отношения new/legacy вычисляются только для общих доступных метрик **двух Comparison-проходов**. Сырой профиль/покадровый trace не сохраняется.

- `UHPA.Bench.Step`: весь main-thread шаг стенда — моторы, SyncTransforms, batch scheduling/Complete, разбор и подготовка поз; animation job сюда не входит.
- `UHPA.Character.Update`: подготовка входа и передача в graph; включает `UHPA.Gait.Step` вокруг GaitCycle.Step. Не складывать вложенные времена.
- `UHPA.SurfaceQuery.Schedule/Parse`: существующие маркеры пакетных запросов. Ожидание Complete входит в Bench.Step.
- `UHPA.Legacy.Step`: вызов старого драйвера на каждом теле; значения суммируются за кадр, как и остальные маркеры.
- `Main Thread`: полный CPU-кадр главного потока Editor, включая прочие подсистемы и ожидания. Это не GPU time и не чистая стоимость UHPA.
- `GC.Alloc`: байты на кадр **главного потока** всего Editor, не только UHPA. Полностью пустой валидный GC recorder означает 0 байт; незарегистрированный обязательный маркер — ошибка.
- Встроенные animation-маркеры ищутся после прогрева через ProfilerRecorderHandle.GetAvailable: `Animator.Update`, `Animation.Update`, `ProcessAnimationJobs`, `AnimationScriptPlayable.ProcessAnimation`. Отсутствующие/молчащие показываются N/A. Дополнительно автоматически записываются обнаруженные имена, содержащие AnimationJob или ProcessAnimation. Полный список найденных animation-имён сохраняется в JSON; framesWithSamples показывает число кадров с сэмплами соответствующего recorder.

Для каждого animation-маркера создаются независимые ProfilerRecorder: main с CollectOnlyOnCurrentThread, all без фильтра. `non-main estimate = max(0, all − main)` по каждому завершённому кадру. Это **оценка суммарного CPU-времени вне главного потока**, включая другие потоки, не wall time и не изолированная стоимость UHPA job. Нельзя складывать вложенные animation-маркеры. Доступность нужного worker-маркера и точность вычитания на данной версии/платформе ещё не подтверждены запуском; N/A не подменяется нулевой стоимостью. Для точной атрибуции job нужен CPU Timeline / Profile Analyzer в Development Player.

Recorder читает завершённый предыдущий кадр в раннем Update. SumAllSamplesInFrame суммирует все тела, capacity=1; Reset **останавливает** recorder, поэтому после очистки каждый recorder явно перезапускается. Это исключает повтор старого LastValue при отсутствии сэмплов. Ошибки/исключения из Unity logging останавливают runner только при наличии `UHPA.` или имени `PerformanceBench` в стеке. Внешние исключения Editor (например, SearchDatabase при startup) не останавливают прогон: их число записывается в JSON как `ignoredEditorExceptions`, в каждой таблице Markdown как `ignored editor exception`. Исключения внутри самого измерителя, неоценённые тела и отсутствующие обязательные timing-сэмплы по-прежнему завершают runner с кодом 1.

Возвращённый `LocomotionResult.Failed` старого драйвера **не прерывает** проход: попытки продолжаются каждый кадр. `legacyFailures` в JSON содержит индекс/имя тела, число неуспешных шагов, число попыток и последнюю причину. Markdown выводит итог и таблицу по телам. Счётчики включают прогрев и измерение. При ошибках сравнение помечается ограниченным: ранний выход старого драйвера может занижать стоимость. `StepsEvaluated` старого пути означает число попыток, включая отклонённые; это не число успешно выданных поз.

## Проверки и ограничения

Smoke tests создают **несохранённую временную сцену** с 9 телами, по 120 реальных кадров для New и Legacy на Comparison-скоростях. Проверяют исключения, конечные позиции, счётчик оценки каждого Animator и выполнение старого драйвера. Сцена выгружается в teardown; сохранённый стенд не меняется. Есть проверки nearest-rank p95, фильтрации стеков исключений и формул Comparison/Target-скоростей.

```bash
/Applications/Unity/Hub/Editor/6000.5.10f1/Unity.app/Contents/MacOS/Unity \
  -batchmode \
  -projectPath "/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-perf-bench" \
  -runTests -testPlatform PlayMode \
  -assemblyNames UHPA.Playground.Performance.Tests.PlayMode \
  -testResults "/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-perf-bench/output/uhpa/perf-smoke.xml" \
  -logFile "/Users/mike/.herdr/worktrees/Dark Fantasy/feature-uhpa-perf-bench/output/uhpa/perf-smoke.log"
```

Editor-числа ориентировочные: EditorLoop, GC, разрешение Game View, рендер, фоновые задачи, Burst JIT и instrumentation влияют на результат. 120 кадров не гарантируют завершения Burst compilation на любой машине; перед итоговыми замерами проверить Burst и повторить запуск. Бюджет **≤ 2 мс main thread на 54 тела — гипотеза**, Bench.Step показывает только часть этого бюджета, так как исключает последующую работу Animator на главном потоке; для полного бюджета нужна атрибуция в Timeline. Полная длительность Editor frame также не является стоимостью UHPA. Решение о бюджете требует Development Player на целевой машине с теми же настройками и CPU Timeline для job. Runner здесь запускает Editor Play Mode, он не строит Player и не выдаёт Editor-замер за Development-сборку.

Предыдущая проверка пользователя: smoke 2/3 и runner exit 1 (отказ Legacy на Froude-беге и внешнее исключение Unity Search). После данных исправлений Unity и тесты в редакторе не запускались по условию задачи. Выполнена отдельная статическая C#-компиляция новых сборок компилятором установленной Unity; она не доказывает runtime-корректность Animator, PhysX, переходов Play Mode или доступность ProfilerRecorder-маркеров. Числового отчёта пока нет.

## Первый замер (7 ноября 2026, редактор, Apple M5, 54 тела, скорости старой лаборатории)

| Маркер | Новый конвейер, среднее / p95, мс | Старый драйвер, среднее / p95, мс |
|---|---|---|
| Всё UHPA на главном потоке | 6,67 / 7,41 | 5,06 / 5,66 |
| `UHPA.Gait.Step` (цикл шага, управляемый C#) | 5,66 / 6,32 | — |
| `UHPA.SurfaceQuery.Schedule + Parse` | 0,20 | — |
| `AnimationScriptPlayable.ProcessAnimation` (Burst, рабочие потоки, оценка) | ~1,37 суммарно | — |

Вывод: Burst-расчёт позы дешёвый; узкое место — `GaitCycle` на главном потоке без Burst. Следующий шаг — запускать цикл шага для всех тел одним Burst `IJobParallelFor` (код уже Burst-совместим). Проход на скоростях по Фруду не уложился в лимит 300 с (поднят до 900 с). `Main Thread` (FrameTimingManager) в batch-режиме даёт 0 — общее время кадра в редакторе этим способом не снимается.
