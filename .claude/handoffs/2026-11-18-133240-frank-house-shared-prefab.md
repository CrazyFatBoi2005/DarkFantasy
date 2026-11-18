# Handoff: общий префаб дома и примыкание заднего двора

## Session Metadata
- Created: 2026-11-18. Checkout: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-frank-living-room.
- Branch: codex/frank-living-room. Existing draft PR #71, target main. User explicitly authorized merging PR #71 into main after preserving concurrent scene work.
- Continues from: [меблировка](2026-11-18-013715-frank-house-library-furnishing.md). Supersedes its next steps and editor state; earlier art context remains valid.

## Current State Summary
По запросу пользователя сохранённый вручную дом из `94c801d9` упакован в общий FrankHouse.prefab. Исходная лаборатория и FranksConveyor используют его связные экземпляры. На Конвейере удалены старые shell/story props, старое крыльцо, висячий пробный фонарь/его бесхозный свет и статичные двери прежнего коридора. Ключ, письмо, входной замок, сигнал пробуждения, порог обхода Фрэнка переподключены. Под подвалом вырезан грунт. Последние уточнения: достроить каменный забор; лестница обязательно внутри заднего двора. Поэтому новые секции от прежнего восточного конца идут к переднему углу дома вокруг бокового прохода, включая окно и лестницу внутрь двора. Сохранены 571/571 локальных transform мебели; 47/47 актуальных EditMode-теста прошли. Полного побега/двух клиентов не проверяли.

## Codebase Understanding
### Architecture Overview
Общий источник: `Assets/Game/Art/FranksFarmArchitecture/FrankHouse/FrankHouse.prefab`. Вложенные префабы мебели/лестницы сохранены. 201 сценовый меш закреплён в assets. Нативный SaveAsPrefabAssetAndConnect сохраняет внешние ссылки лаборатории; отдельные тестовые дорожки вынесены и явно переданы FrankHousePlaytest для навигации овцы. Все дальнейшие изменения интерьера — в общем префабе.
### Critical Files
- `docs/game-design/farm/house-prefab.md`: каноническое устройство, координаты, ограничения.
- `Assets/Game/Editor/FrankHousePrefabIntegration.cs`: упаковка и перенос с явными сценно-зависимыми привязками.
- `Assets/Game/Editor/FrankHousePrefabIntegration.Terrain.cs`: точное отсечение треугольников прямоугольником, сохранены UV-каналы/цвета/нормали/подмеши вне подвала.
- `Assets/Game/Editor/FrankHousePrefabIntegration.Fence.cs`: повторное использование геометрии тела/навершия/шипов существующей стены, статичная коллизия и 50 проверочных лучей.
- `Assets/Game/Editor/Tests/FrankHousePrefabTests.cs`: общий источник обеих сцен, сохранённые overrides, подвал, ссылки, забор и положение лестницы.
- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.cs`, `ConveyorLevel.Checkpoints.cs`: необязательные связи с новым домом; прежние сцены имеют прежнее поведение по умолчанию.
- `docs/testing/frank-house-prefab/README.md`: проверки и визуальные пары через настоящий Readable+PixelPresent.
### Key Patterns Discovered
В Unity при программном изменении экземпляра префаба нужно RecordPrefabInstancePropertyModifications: без него положение/имя дома и storyDriven двери сбрасываются после Save/reload. Это исправлено и проверяется тестом. House размещён (-4.0716,6,5.0752), scale(1.04,1,1.04). Не менять масштаб для подгонки фермы.

## Work Completed
- Дом в обеих сценах — один prefab, без игрока/NetworkManager/тестовой овцы внутри.
- Старый дом и его отдельно добавленные коридорные заглушки удалены; окружение фермы сохранено.
- Вход, ключ у спальни, письмо, огонь фонаря, объём шума/контрольных точек и точка старой погони подключены.
- Грунт под подвалом заменён на отдельный mesh, исходный terrain asset не менялся.
- 13 секций каменного примыкания вокруг лестницы, с прежними материалами и металлическими шипами.
- Генераторы старой сцены/меблировки отказываются перезаписывать авторский префаб.

## Decisions Made
Никакого переноса окна в другую комнату: ограждение охватывает боковой проход, поэтому лестница входит в задний двор при сохранении одобренной планировки и броска овцы с земли. Забор принадлежит сцене фермы, а не дому. Старый waypoint погони переведён в нижний коридор, сама модель старой погони не переделывалась.

## Validation
- 47/47: FrankHousePrefabTests, FranksConveyorTests, FarmPartyCheckpointTests, FrankHouseInteriorTests. Включены повторная загрузка обеих сцен, положение экземпляра и сюжетный привод передней двери.
- Нативное сравнение старой сохранённой сцены с prefab: 571 transform мебели, точное совпадение позиции/поворота/масштаба.
- Native Validate: 13 дверей, постоянные меши, нет камеры/менеджера сессии, нет missing scripts; три луча без грунта под подвалом, три наружных луча с грунтом. CastleTutorialBuilder.ValidateNetworkIds дал null (валидно).
- 50 поперечных лучей на достроенном заборе без пропусков. Тест проверяет, что весь collider лестницы позади передней части ограды и внутри восточной границы.
- Нет актуальных CS/shader errors. В Metal редакторе встречается Graphics Ring Buffer warning.
- Попытки Play во время совместного просмотра пользователем возвращались в Edit Mode до запуска хоста. Это НЕ подтверждение runtime/кооперативного прохождения. Не обещать завершённый побег.

## Important Context
Пользователь редактирует сцену руками: не запускать старую генерацию, не сбрасывать его изменения и не включать Play без нужды. Editor 6000.5.10f1 сейчас открыт в данном worktree на FranksConveyor, Edit Mode. Только один настоящий Editor; два других Unity PID — AssetImportWorkers, не редакторы. Bootstrap и временная audit scene удалены. MCP stdio 6400, подключение возможно блокируется модальным Save dialog; CUA Cancel разблокировал его, не перезапускать редактор наугад.

## Immediate Next Steps
1. Пользователь оценивает соединение забора и вход в кабинет из заднего двора.
2. При свободном редакторе пройти вход/подвал/ключ/письмо/замок и полный побег; затем два клиента. Погоня всё ещё прежняя упрощённая логика, новая навигация Фрэнка не реализовывалась.
3. Пользователь теперь явно поручил смержить PR #71; после проверок разрешено завершить merge. После будущего merge проверить интеграцию и убрать Herdr worktree, только если редактор не использует его и сохранены локальные файлы.

## Environment State
Main checkout сильно изменён другими задачами — не трогать. Здесь до задачи были чужие изменения двух bear materials, FarmFont/SignFont и TMP fallback; они оставлены вне коммита. Побочный flicker cache исходных фонарей и настройки ProBuilder, появившиеся при текущих проверках, восстановлены отдельно; не коммитить их. Нерелевантные output state и UI screenshots остаются неотслеживаемыми.

## Related Resources
[PR #71](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/71), [общее устройство](../../docs/game-design/farm/house-prefab.md), [визуальная проверка](../../docs/testing/frank-house-prefab/README.md).


## Main integration and merge authorization update
User then explicitly requested merging into main and preserving the concurrent scene changes. Merged origin/main `5c3f8733` into this feature branch. Only the conveyor scene conflicted: loaded the complete main scene through Unity and replayed the native house/fence integration over it. Automatic C# merge retained the new party failure cutscene and rollback logic. Native preservation assertion: **7240 non-replaced transforms/mesh paths/collider flags and 14 existing level references unchanged**. New main fences, mine seams, raven, sheep inspection, player jump/fall and shared render settings retained. Review cameras now use the public ReadablePixelCanvas effective settings, including the shared settings prefab. Final before/after images were recaptured from main and integrated scene with the same 1/28 dither.

47/47 tests passed, additionally including FarmSheepIntakeTests, RavenArrivalTests, SharedRenderSettingsTests and LowerBunkerMineGeometryTests. A bounded local-host smoke then PASSED: shared player spawned, key opened entrance, Frank wake ignited bedroom fire, shared render settings active. No full escape or second client. Reports in docs/testing/frank-house-prefab/main-preservation.txt and play-smoke.txt. Earlier interrupted Play attempts above are superseded by this successful smoke, not a full gameplay acceptance.

Before integration, the pre-existing five local font/bear import cache files were backed up in /private/tmp/df-house-main-sync/local-import-cache and stashed with message “Preserve pre-existing local import caches before Frank house main integration”; stash ID is recorded in /private/tmp/df-house-main-sync/stash-id.txt. Restore them to local unstaged state after the integration commit, retain the stash if needed. Main working checkout is untouched. Source snapshots of both conveyor scenes are also in that temporary directory. No force push or reset of main. Cleanup after remote merge must wait while the user/editor uses this Herdr checkout; do not delete their active workspace.
