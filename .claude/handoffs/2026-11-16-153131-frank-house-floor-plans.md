# Handoff: Дом Фрэнка — окно, игрок и стыки в блок-ауте

## Current State Summary

Три уровня в тестовой сцене, PR [#33](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/33), ветка `codex/frank-house-first-floor`. План шире и глубже на 4% после ручного прохода. Южная резервная комната рядом с письмом убрана; комната с письмом расширена, остаток отведён спальне. 15 одинаковых проёмов 1,20 × 2,15 м, закрытые створки заполняют проёмы, внешние стены у подвала и между этажами состыкованы.

## Important Context

В `main` CoopPlayer переименован в общий `Assets/Game/Prefabs/Player.prefab`. Дом спавнит его в локальной сетевой сессии. Подсветка уже настроена внутри префаба; теперь она также учитывает штатную цель подбора. От входа снаружи направо: фиксированная вертикальная лестница: E — взяться внизу или за верхний поручень из кабинета, W/S — двигаться вверх и вниз; без ввода игрок стоит. С овцой в руках E на лестнице ничего не делает. Тестовую овцу можно подобрать через E и физически забросить через окно через Q. Овца занимает обе руки; тихий отпуск запускает уход по NavMesh. Сцена использует готовый AnimatedSheepV4: Walk включается при навигации, плавные взгляды по сторонам работают на земле. Сильный удар о коллайдер в руках или после броска воспроизводит блеяние на сервере; точка контакта для переноски проверяется после позы двух рук. Сервер также подтверждает событие шума. Оно повышает вероятность пробуждения Фрэнка, в тестовой сцене это включает свет и уведомление. Установку переносной лестницы, специальную анимацию и погоню здесь не добавляли.

## Files Modified

- `Assets/Game/Scenes/Tests/FrankHouseFirstFloor.unity` и `Assets/Game/Editor/FrankHouseFirstFloorSetup.cs` — сцена и сборщик. Меню **Dark Fantasy → Review → Open Frank House Greybox**.
- `Assets/Game/Scripts/FranksConveyor/HouseWindowLadder.cs` и `FrankHousePlaytest.cs` — подъём и локальный запуск сетевого игрока.
- `Assets/Game/Scripts/FranksConveyor/HouseSheep.cs` и `FrankSleepDisturbance.cs` — навигация, сигнал о столкновении и пробуждение.
- `docs/game-design/farm/house-layout.md` и `docs/testing/frank-house-first-floor/` — актуальная схема изменений, управление и кадры.

## Validation

Unity 6000.5.10f1: проверены 15 дверных проёмов, коллайдеры, стыки стен, подоконник и подвальная перегородка. В Play Mode сетевой Player заспавнился у входа, открыл дверь, поднял овцу и бросил её с земли в кабинет обычной физикой; после приземления овца осталась в кабинете. Затем тем же игроком проверен подъём через окно. Повторно проверены хват двумя руками, тихий отпуск на улице, проход 2,22 м по закрытому кабинету и ещё один звук при физическом ударе о стену. Дополнительно проверены исходный клип Walk на маршруте, поворот головы на месте и остановка клипа при хвате и полёте; добавлен GIF из Unity. Удар в руках проверен штатным движением: обычный шаг не создаёт шум, разбег создаёт одно блеяние, прижатие на 3 секунды его не повторяет, а новый удар после отхода срабатывает. Временная проверка вызывала штатные методы ввода программно; второй клиент не подключался.

## Immediate Next Steps

Пройти маршрут вручную в Unity и проверить читаемость подсказок, броска и масштаба. Рабочая ферма не менялась. После слияния PR #33 сверить `origin/main` и закрыть Herdr wC7, когда в ней нет нужных локальных файлов и редактор не использует копию.

## Carry pose and outline

Овца лежит поперёк рук; точки хвата опущены под корпус, IK использует ладони и глубину модели с поворотом. В Play Mode разрыв между ладонью и опорой снижен с 29–31 см до 8 мм при взгляде вниз, стоя и в движении. Подсветка после броска повторно масштабировала полученный от Unity меш и рисовала силуэт размером около 96 м. Убрано второе масштабирование; размер контура в проверке в полёте около 1,1 м. Дуга исчезает при отпускании, бросок в кабинет работает. Кадры до и после находятся в папке тестовой сцены.

Габарит овцы увеличен с 1,03 до 1,18 м. Габарит коллайдера и ладонные опоры масштабированы вместе с моделью. Расширение окна было отклонено; обзор окон и стен — отдельный архитектурный проход.

Перемычка окна опущена на 17 см: чистый проём 1,73 × 1,86 м, подоконник 0,57 м. В Play Mode проверены габарит 1,18 м и хват с максимальным расхождением 2,5 см, бросок из точки примерно в 3,7 м от стены (около 66% силы), посадка овцы в кабинете, управляемые подъём, остановка, разворот команды и спуск с верхнего поручня. Лимит двух редакторов соблюдён, второй клиент не запускали. [Архитектурный проход](../../docs/game-design/farm/house-architecture-pass.md): точки обзора с лестницы, с порога и за перегородкой; перенос стен и дальнейшее сужение окна остаются отдельными вариантами на проверку. Ветка остаётся в Herdr до командного ревью и слияния PR #33.

## Office sightline follow-up

PR #33 merged as `5d7782c6`. In `codex/frank-office-sightline` (Herdr wCA), the approved 1.77 m return continues the office window's north jamb. It hides the open hall door from the ladder without narrowing the window. The room adjacency, window, shared player and ladder mechanics are unchanged. The scene builder verifies sightline occlusion and room routes and captures matching before/after views. Unity 6000.5.10f1 Play Mode verified the 1.18 m sheep's ground throw and landing, the real player capsule around the wall to the hall and back, and mounting/descent at the window. If the sheep blocks the inner corner, walk around it along the short wall. Nighttime atmosphere and simultaneous traversal by two players were not checked. Keep wCA until the follow-up PR is merged; then verify the target and local files before cleanup.

Basement playtest follow-up, same PR #48: the exposed side beneath the guard and the turn now has walls down to the basement slab. The red flights, turning landing, and entrance remain open. Unity checked the two walk lines, the original tread / landing heights, and 12 side-collider rays. Matching before/after evidence: `docs/testing/frank-house-first-floor/basement-stair-side-{before,after}.png`.

## Roof and first exterior materials

Herdr wCG, branch `codex/frank-house-roof-texture`, stacked on PR #48 while it is open. Full gable roof with solid slopes, ridge, closed ends and the full upper-floor ceiling at the previous office headroom. First exterior pass reuses the farm's slate and lime plaster source textures as independent 64 × 64 point-filtered tiles in `Assets/Game/Art/FranksFarmArchitecture/HouseExterior/`. Room divisions, routes, palette and lighting unchanged. Unity 6000.5.10f1 checked coverage and saved material imports; Play Mode passed ground throw, climb, office route and descent. Route and throw checks were separated to avoid random sheep movement blocking the test path. The editor's existing Quick Search startup exception did not block checks. Matching entrance and yard captures are in the testing docs. Next: review the first textures at player distance before doing doors, trim and interiors. Keep the worktree until the PR is integrated and local files have been checked.

Playtest follow-up on PR #57: office window now 1.55 × 1.35 m with an 0.85 m sill. The existing crawl capsule and rig lower automatically at the sill. The single-box bulky throw preview sweeps the carried orientation; Play Mode confirmed the 1.18 m sheep reaches the office at 64% power and the player can climb in, reach the hall and descend back to ground. All 15 door openings are 1.60 × 2.30 m. The builder checked the shared player's capsule in both directions and at offsets, plus a wider proxy with Frank's authored 2.20 m height. No active Frank AI was tested. Coplanar framing at the gable, office jamb, basement retaining wall and landing was separated. Before/after comparisons cover the window, door and seams.

Playtest pace and sheep jam follow-up on PR #57: only the house scene caps walking at 75% and sprint at 90% (measured 4.09 → 3.07 and 6.55 → 5.89 m/s). The scene layout and shared prefab remain as before. The sheep could stop on the non-navigable office sill and block climbing; after 0.55 s stalled, the host clears it down to the side it reached, checking two destinations against colliders. Play Mode reproduced both directions, including an occupied near destination outside, and picked up the sheep from the ground after recovery. Ordinary ground throw, open door traversal and window descent also passed. Before/after shots and the pace diagram are in the review evidence folder.
