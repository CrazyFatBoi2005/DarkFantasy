> Архив. Ссылки на `docs/validation/uhpa/`, `output/uhpa/stage-*` и PDF-книгу удалены 6 ноября 2026; краткий итог — [история этапов 1–5](../../uhpa/notes/history-stages-1-5.md), текущий план — [роадмап](../../uhpa/ROADMAP.md).

# UHPA этап 2 анатомия и настройка ИИ

**Цель:** подключить три разных скелета через сохраняемые профили, безопасные пробы и работу Codex через MCP.

**Архитектура:** профиль описывает устройство тела; привязка разрешает ссылки на конкретный экземпляр; редакторские средства анализируют модель и проверяют кандидата. ИИ предлагает настройки, а движок вычисляет геометрию и проверяет результат.

**Среда:** Unity 6000.5.10f1, C#, Unity Test Framework и существующий MCP. **Спецификация:** [UHPA](../specs/2026-11-05-uhpa-design.md). **Общие ограничения:** [этапы 1–3](2026-11-05-uhpa-stages-1-3.md). Зависимость: [этап 1](2026-11-05-uhpa-stage-1-lab.md).

## Задача 2.1 Профиль тела и привязка

**Создать:**

- `Packages/com.uhpa.animation/Runtime/Anatomy/BoneRole.cs` — семантические роли, а не имена костей конкретной модели.
- `Runtime/Anatomy/RigDefinition.cs` — ScriptableObject со схемой профиля, относительными путями костей, опорной позой, локальными осями и пределами суставов.
- `Runtime/Anatomy/RigBinding.cs` — найденные Transform экземпляра и измеренные размеры, без изменения общего профиля.
- `Runtime/Anatomy/RigBinder.cs` — проверка и создание привязки.
- `Runtime/Anatomy/RigValidationReport.cs` — структурированные причины ошибок и предупреждений.
- `Tests/EditMode/RigBindingTests.cs`.

Пути без префикса в этом плане находятся под `Packages/com.uhpa.animation/`.

**Контракт:** `RigBinder.TryBind(Transform root, RigDefinition definition, out RigBinding binding, out RigValidationReport report) -> bool`. Обязательные поля ролей и допустимые необязательные кости описываются в `RigDefinition`. `RigBinding` хранит разрешённые ссылки и размеры конкретного экземпляра, а не общий игровой статус повреждений.

- [ ] Задать обычные цепочки таз–бедро–колено–стопа и плечо–локоть–кисть, голову и опоры туловища. Пальцы, носки, дополнительные кости позвоночника и скручивания описать отдельно от основных суставов.
- [ ] Добавить `MissingRequiredRoleExplainsFailure`, `DuplicateRoleIsRejected`, `DifferentInstanceDoesNotRewriteDefinition`, `RenamedBoneInvalidatesPathBinding`, `IntermediateTwistBoneDoesNotBecomeExtraKnee`.
- [ ] Реализовать привязку через относительные пути и калибровочные оси. Не требовать совпадения названий с Mixamo и не вызывать Humanoid API без проверки типа Avatar.
- [ ] Подключить две копии одного тела и затем разные тела. Изменение состояния одной копии не меняет профиль и другую копию. Для повреждения доступность конечности пока не включается в анатомический профиль.

**Готово:** модель можно связать без изменения исходной иерархии; ошибки содержат роль, путь и объяснение. Скелет Generic с явно назначенными ролями не отвергается только из-за отсутствия Humanoid Avatar.

## Задача 2.2 Анализ модели

**Создать:** `Editor/Analysis/RigAnalyzer.cs`, `RigAnalysisReport.cs`, `RigFingerprint.cs`, `Tests/EditMode/RigAnalysisTests.cs`.

**Контракт:** `RigAnalyzer.Analyze(GameObject sourceModel) -> RigAnalysisReport`. Отчёт содержит дерево костей, кандидатов ролей и основание выбора, сведения Avatar, геометрию привязки, масштабы и места неоднозначности. `RigFingerprint` идентифицирует зависимость профиля от скелета, опорной позы и исходных зависимостей, не хранит игровые состояния.

- [ ] Использовать доступную разметку Avatar как подсказку и данные skinned mesh/bind poses как источник геометрии. Первый кадр анимационного клипа не принимать автоматически за нейтральную позу.
- [ ] Добавить `FirstAnimatedFrameIsNotAssumedBindPose`, `UniformScaleChangesDimensionsNotRoles`, `NegativeOrAmbiguousScaleIsReported`, `GenericRigProducesEvidenceWithoutAvatar`.
- [ ] Отмечать неоднозначность, разные оси и неподдерживаемые суставные цепочки. Не исправлять `.fbx`, `.meta`, веса и исходный префаб.
- [ ] Сохранить отчёты трёх моделей и показать человеку отличия измерений. Проверить хеши исходников через средства этапа 1.

**Готово:** Codex получает структурированные данные для решения, а неподдерживаемая модель даёт понятный результат вместо произвольных чисел. Пропорции вычислены в согласованных единицах, учтён масштаб экземпляра.

## Задача 2.3 Безопасная проверка суставов

**Создать:** `Runtime/Solvers/TwoSegmentSolver.cs`, `JointFrame.cs`, `Editor/Calibration/RigProbeRunner.cs`, `RigProbeReport.cs`, `Editor/Visualization/RigDebugView.cs`, `Runtime/Diagnostics/RigQualityLimits.cs`, `Tests/EditMode/TwoSegmentSolverTests.cs`, `Tests/PlayMode/RigProbeTests.cs`.

**Контракт:** `TwoSegmentSolver.Solve(in LimbGeometry limb, in LimbTarget target) -> LimbSolution`. `LimbGeometry` содержит длины сегментов, суставную систему координат и ограничения; `LimbTarget` — положение/ориентацию конца и подсказку сгиба; `LimbSolution` — повороты, остаточную ошибку и признак недостижимой цели. Типы определяются в этой задаче. `RigProbeRunner.Run(RigBinding binding, RigProbeSettings settings) -> RigProbeReport` работает на тестовом экземпляре; полигон этапа 1 вызывает его и записывает результаты.

`RigProbeRunner` внутри пакета выполняет только короткий ограниченный набор статических проб и не зависит от классов `Assets/UHPAPlayground`. Он не ожидает кадры в блокирующем цикле. Полигон вызывает его и добавляет кадровые записи своим раннером; длительный кадровый сценарий возвращает идентификатор задания и опрашивается, как тесты MCP.

- [ ] Добавить численные проверки `ReachableTargetPreservesSegmentLengths`, `UnreachableTargetIsClamped`, `ZeroLengthIsRejected`, `MirroredSideKeepsConfiguredBend`, `RotatedLocalAxesPreserveWorldTarget`. Для синтетического единичного тела использовать относительный численный допуск `1e-4`; это точность решателя в тесте, не порог художественного качества.
- [ ] Выполнить небольшие ограниченные сгибы, проверку предельной досягаемости, постановку стопы и ладони. Каждая проба восстанавливает предыдущую позу при отмене и не запускает ragdoll одновременно.
- [ ] Показать роли, оси, направления сгиба и контактные поверхности. Неуверенные параметры проходят безопасную пробу; неудача останавливает расширение амплитуды и формирует конкретный вопрос человеку.
- [ ] Ввести `RigQualityLimits` как версионируемый набор порогов ошибок: длина сегмента, ошибка контакта, проникновение, скачок позы и дрейф камеры. Числа подобрать по калибровочным измерениям, зафиксировать до приёмочного прогона и предъявить пользователю; изменения после неудачи получают отдельное объяснение.

**Готово:** все три тела проходят ограниченные пробы с сохранением сегментов и исходников; направления сгиба подтверждены наблюдением и измерениями. Один красивый кадр не заменяет пробы.

## Задача 2.4 Версионирование и откат профиля

**Создать:** `Editor/Profiles/RigProfileStore.cs`, `RigProfileTransaction.cs`, `RigProfileReview.cs`, `Tests/EditMode/ProfileTransactionTests.cs`.

**Контракт:** `RigProfileStore.BeginCandidate(RigDefinition acceptedProfile) -> RigProfileTransaction`; `Validate(RigProbeReport report) -> RigValidationReport`; `Accept(string reviewNote) -> RigDefinition`; `Discard()`. Кандидат отделён от подтверждённого профиля; `Accept` разрешается только при соответствующих текущей модели проверках и подтверждении человеком. Профиль хранит версию схемы, fingerprint, источник параметров и закреплённые ручные правки.

- [ ] Проверить `InvalidCandidateDoesNotOverwriteAccepted`, `DiscardRestoresLastAccepted`, `FingerprintMismatchRequiresRevalidation`, `PinnedManualValueSurvivesAIRevision`.
- [ ] Создавать и сохранять assets только через Unity API, вне исходных папок моделей. Предлагаемое место профилей полигона: `Assets/UHPAPlayground/Data/Profiles/`.
- [ ] Проверить остановку Play, перезагрузку скриптов и прерванную пробу. Незавершённая операция не становится подтверждённой настройкой; сведения о кандидате позволяют повторить проверку.
- [ ] Выполнить сравнение двух кандидатов и откат на каждом тестовом теле. Сохранить отчёт о том, какие поля изменены и почему.

**Готово:** ИИ и ручная донастройка не уничтожают проверенный результат, устаревший профиль не применяется незаметно.

## Задача 2.5 Цикл настройки через Codex и MCP

**Создать:** `Editor/Tools/UHPAAuthoring.cs`, `AuthoringRequest.cs`, `AuthoringResult.cs`, `Tests/EditMode/AuthoringWorkflowTests.cs`, `docs/uhpa/ai-authoring.md`.

**Фасад для редактора:**

- `UHPAAuthoring.Analyze(string sourceAssetPath) -> RigAnalysisReport`.
- `UHPAAuthoring.ApplyCandidate(string sourceAssetPath, string candidateProfilePath) -> AuthoringResult`.
- `UHPAAuthoring.RunProbes(string sourceAssetPath, string candidateProfilePath, RigProbeSettings settings) -> RigProbeReport`.
- `UHPAAuthoring.Compare(string acceptedProfilePath, string candidateProfilePath) -> RigProfileReview`.
- `UHPAAuthoring.Accept(string candidateProfilePath, string reviewNote) -> AuthoringResult`.

Codex вызывает эти публичные редакторские методы через существующий MCP `execute_code`. Переносимый пакет не ссылается на типы Coplay/MCP. Регистрацию дополнительных специальных MCP-команд можно добавить позднее, если обычного фасада недостаточно.

Фасад работает с переданными путями и типами самого пакета; он не читает каталог или классы полигона напрямую. Идентификатор fixture переводится в пути вызывающим средством полигона. Это сохраняет независимую компиляцию пакета.

- [ ] Определить структуру результата: идентификатор операции, состояние, проверенные входы, диагностика, пути отчётов и следующая допустимая операция. Не возвращать только строку «готово» при непроверенном результате.
- [ ] Проверить `CandidateFailureStopsWithinAttemptBudget`, `CannotAcceptWithoutCurrentProbeReport`, `RequestCannotTargetSourceModelForWriting`. Бюджет попыток передаётся в запросе; тест с бюджетом 3 обязан остановиться не позже третьей пробы.
- [ ] Провести цикл анализа → предложения → безопасной пробы → корректировки → показа. Операции изменения не выполняются из режима готовой игры. Ввод «шаг шире» здесь проверяет изменение профиля и отчёт; полноценное качество походки появится на этапе 4.
- [ ] Прогнать цикл на трёх моделях с основной работой ИИ и возможностью ручной поправки. Зафиксировать принятые профили и результаты в `docs/validation/uhpa/stage-2.md`.

**Готово:** другой разработчик может повторить подключение через Codex и MCP; модели сохранены, профили проверены и есть возможность отката. Наличие средств настройки ещё не объявляется законченной походкой UHPA.

## Проверка завершения этапа

- [ ] Три подтверждённых профиля для независимых скелетов.
- [ ] Одинаковый алгоритм, без веток по имени конкретной модели.
- [ ] Проверенные оси, контакты, суставы и численные пределы.
- [ ] Устаревшие и неудачные кандидаты не применяются молча.
- [ ] Человек увидел результаты и подтвердил профили.
- [ ] Зафиксированы исходные числовые допуски для этапа 3.
