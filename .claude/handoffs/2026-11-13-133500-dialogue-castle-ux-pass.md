# Handoff: диалоги, подсказки Некроманта, обучение в замке — после UX-прохода

## Current Goal
Задача CEO: (1) групповые диалоги, (2) обучение и подсказки. Ветка `feature/dialogue-castle`, worktree `/Users/mike/.herdr/worktrees/Dark Fantasy/feature-dialogue-castle`.

## Work Completed
- Три системы собраны: `Assets/Game/Scripts/Dialogue/Group`, `Assets/Game/Scripts/Hints`, `Assets/Game/Scripts/Castle`.
- Сцены: `Assets/Game/Scenes/Tests/GroupDialogueLab.unity`, `NecromancerHintsLab.unity`, `CastleTutorialLab.unity`; обучение встроено в хаб `Assets/Game/Scenes/Game/PortalFloor.unity` через `CastleHubInstall.Run()`.
- Независимый UX-обзор проведён, правки внесены (см. `docs/game-design/dialogue-castle-decisions.md`, раздел от 13 ноября).

## Important Context
- Сцены генерируются строителями (`CastleTutorialBuilder.BuildLab()`, `CastleHubInstall.Run()`, `GroupDialogueLabSetup.Build()`, `NecromancerHintsLabSetup.Build()`); `.unity` руками не править.
- Перед вызовом строителя из скрипта открыть пустую сцену, иначе редактор покажет модальное окно «Save modified scenes» и зависнет.
- При выходе из Play Mode редактор иногда зависает в `vx_uninitialize` (Vivox, `Assets/Game/Scripts/Voice/VoiceRuntime.cs`). Лечится перезапуском редактора; перед запуском удалить `Temp/__Backupscenes`.
- Таймеры продукта идут по `Time.unscaledTime`; тесты должны ждать по тому же времени.
- Телепорт игрока через закрытый барьер подсказок откатывается сервером (`HintDirector.ServerEnforce`) — это правило, не ошибка.
- Арт (ворон, фигура Некроманта, предметы) — временные формы; арт делает Закир.

## Validation
- Полный прогон EditMode 13 ноября: 1328 из 1348. После правок три оставшихся группы перезапущены отдельно: 53 из 53.
- Не проходят 17 чужих тестов: `HeadBindingThreadTests` (14), `HeadBindingDepthTests` (2), `FogRenderTests` (1). Ветка эти файлы не меняет; на main не перепроверялось.
- В редакторе проверено скриптом, без клавиатуры: старт хоста, ворон и субтитры на старте, награды, покупка в шаре, зал с фигурой и столом. Кадры: `output/dialogue-castle/shots/`.
- Не проверено: прохождение руками с клавиатурой, игра двух и более настоящих клиентов, хаб в игре после последней пересборки.

## Open Questions
См. три вопроса в `docs/game-design/dialogue-castle-decisions.md`.

## Immediate Next Steps
1. Пройти `CastleTutorialLab` руками (Host), затем вдвоём (Host + Client).
2. Пройти обучение в хабе `PortalFloor`.
3. Получить решения владельца по трём открытым вопросам.
4. Сверить 17 чужих падений с main.
