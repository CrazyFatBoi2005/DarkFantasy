# Фаза B: рельеф — склоны и лестницы (заметка о реализации)

Дата: 8 ноября 2026. Спецификация: [terrain-phase-b.md](../specs/terrain-phase-b.md). Здесь — что сделано, чем измерено и что открыто.

## Сделано

| Тема | Решение | Источник / замер |
|---|---|---|
| Таз | Высота от **нижней** стопы; переносимая стопа считается по своей хорде без подъёма | Усреднение опорных стоп давало 1,30 досягаемости у задней ноги на склоне |
| Профиль пути стопы | 8 высот под хордой отрыв → посадка, хост собирает их пакетно (`UHPASwingProfile`) | Спецификация §1 |
| Подъём над препятствием | Сэмпл выше хорды держит подъём, пока пятка (носок) не пройдёт его край. Край ограничен шагом профиля и известными свободными точками: пятка посадки и носок отрыва. Снимается за последние 0,005 L | До этого пятка резала ступень на 0,2 L |
| Поверхность отрыва | В начале переноса подошва не опускается под плоскость поверхности отрыва, пока носок не пройдёт первый сэмпл вне её | Наклон носка вниз при отрыве (−30°) окунал носок на 5–7 мм на спусках |
| Посадка на ступень | Пробы под пяткой и носком (+0,005 L) сравниваются с пробой под точкой опоры из того же кадра. Сдвиг на четверть стопы, не больше одной стопы (или проступи), порог 0,002 L | Спецификация §2. Запас в шаг профиля (~0,14 м) не помещался на проступь 0,34 м |
| Пробы и подшаги | Пробы пятки/носка действуют один раз за кадр хоста (только первый подшаг 240 Гц) | Одна устаревшая проба на каждом подшаге уводила посадку на −3,5 м |
| Ритм лестницы | Шаг ≤ 2 проступи. Глубина проступи — **максимум** оценок пролёта, не меньше длины стопы | Минимум оценок проседал 0,41 → 0,09 м, походка сбрасывалась |
| Склон ≠ лестница | Кромка ступени засчитывается только после ровного участка | Без этого склон ≥ 10° читался как лестница, и походка сбрасывалась каждые несколько кадров |
| Голеностоп | Предел тыльного сгибания `AnkleDorsiflexionDegrees` = 40° (профиль, ползунок Tab). Пятка поднимается на носок: у опорной ноги — по текущей позе (догоняет в 3 раза быстрее фазового переката), у переносимой — по позе посадки. Во время мягкого сброса не действует | 40° — норма теста выпада (Bennell et al. 1998) и средний пик на подъёме 30° (Robbins, Grimmitt & Hoogkamer, UMass). Подъём 30°: было 65°, стало ≤ 45° |
| Поперёк склона | Стопа следует уклону вбок только в пределах инверсии/эверсии `AnkleInversionDegrees`/`AnkleEversionDegrees` (35/15°), дальше опирается на верхний край. Таз сохраняет свой наклон | Нормы подвижности AAOS. Поперечный склон 30°: эверсия упирается в 15°, таз ≤ 3° |
| Плавность переноса | (1) Для переносимой стопы терраин-хоста плоскость пробы посадки больше не ограничивает зазор: она подбрасывала стопу к высоте посадки в момент отрыва. (2) Подъём над кромкой нарастает и снимается на участке не круче 45°. (3) Над настоящим препятствием (выше прямой линии переноса) подъём нарастает и по времени, к пику обычного подъёма (`SwingPeak`). (4) Подъём уменьшается не быстрее линейного спуска к нулю к касанию. (5) Если проба далеко от новой цели, высота цели держится до свежей пробы. (6) Наклонённая подошва не уходит под плоскость поверхности посадки, когда носок над ней | Пики ускорения стопы (60 Гц) на лестницах: было до 450 g, стало ≤ 113 g |
| Плавность таза | Цель таза сглаживается критически демпфированной пружиной (Holden, «Spring-It-On»), полупериод `PelvisSmoothingHalfLife` = 0,05 с. Досягаемость опорной ноги ограничивает сглаженную высоту. При беге сглаживание выключается по доле бега | Пики ускорения кости таза: ровно 12–20 g → 2–7 g, лестницы 22–38 g → 9–27 g. Тест рывков таза в беге (Фруд 3) соблюдён |
| Нейтраль голеностопа | Голень перпендикулярна плоской подошве (поворот стопы `EndRotationInRoot`), **не поза привязки** | У коротконогих лабораторных тел в позе привязки голеностоп согнут; при привязке к ней ломалась противофаза рук и ног |
| Ходьба спиной вперёд | Перекат стопы — прямой, обращённый во времени: касание носком, в конце опоры пятка отрывается последней (вес `GaitMath.BackwardWeight`, плавно от 120° до 180° между направлением движения и лицом). Поза касания для предела голеностопа и упреждения таза — та же (носок, пятка поднята). Опора переносимой стопы при касании — по знаку переката. Удержание над поверхностью отрыва и подъём над кромкой берут настоящие передний и задний концы подошвы вдоль хорды (спиной вперёд ведёт пятка) | Winter, Pluck & Yang 1989 (ходьба назад ≈ обращённая прямая; касание носком — отрыв пятки). Харнесс, спиной: голеностоп 48,8–52,6° → ≤ 44,6°, подошва на спуске 0,4 L 0,0096 L → 0, подошвенное сгибание на подъёме 20° −57,5° → −23,5°. Стенд, станция 7: Watcher 48,8° → 41,2°, нижняя точка подошвы −0,024 L (Watcher) и −0,11 L (манекен) → 0. Величины углов переката — прямые (гипотеза) |

## Проверка

- **Харнесс** `TerrainGaitTests` (EditMode, аналитическая геометрия, тестовый скелет): склоны 10/20/30° вверх, вниз и поперёк, лестницы с подступенком 0,25 и 0,4 L, подъём и спуск. Общая приёмка: ни одного сброса походки, ≥ 15 шагов, подошва не ниже поверхности больше 0,003 L, опорная нога ≤ `LegExtensionLimit`, голеностоп ≤ предел + 6°, подошвенное сгибание ≥ −50°.
- **Стенд** `TerrainShowcaseTests` (PlayMode, настоящие Watcher и манекен, физические пробы): 18 тел на 6 станциях (включая поперечный склон 20°), 25 с. Ни одного сброса походки, все дошли до верха. Худшая точка подошвы — 0,0006 L. Голеностоп ≤ 45,0° (один кадр у вогнутого основания склона 30°).
- Полный набор UHPA: EditMode 380/380, PlayMode 297/298. Единственный провал — известный тест колен зомби в ползании (зомби отложен).

## Как подключить рельеф новому герою

Компонент пакета `UHPATerrainProbes` (`Packages/com.uhpa.animation/Runtime/Gait/UHPATerrainProbes.cs`) — один на тело, а `UHPASurfaceQueryBatch` — один общий на сцену. Порядок каждого кадра:

1. `batch.Clear()`.
2. Для каждого тела: `probes.Collect(batch, gaitSource.State, rigData.Body, settings, hips, rootPosition, rootRotation, height)`.
3. `batch.Schedule(); batch.Complete()`.
4. Для каждого тела: собрать обычный `UHPAGaitInput`, вызвать `probes.Fill(batch, ref input)`, затем `gaitSource.SetInput(input)`.

Ёмкость пакета — `тела × UHPATerrainProbes.MaximumProbes`. Больше ничего от героя не нужно: привязка скелета и данные стопы берутся из обычного запекания. Пример использования — `GaitShowcaseLoop` (стенд рельефа).

## Открыто

- Залезание на уступ сделано отдельно: [mantle.md](mantle.md).


- Не сделано по спецификации: ограничение бега под горку (§4), площадка и смена высоты (§5), приставной шаг на высоких ступенях > 0,45 L (§5), неровная земля, стены. Бордюры и обратная связь `UHPATerrainFeedback` реализованы ниже (2026-11-09).
- **Плавность:** остался рывок вверх в самом начале переноса, когда кромка ступени прямо перед носком (≤ 113 g на высокой лестнице). Правильное решение — «сначала поднять, потом нести»: задержать движение вперёд при препятствии впереди. Перескок стопы при старте разворота или ходьбы во время шага доводки исправлен (фаза продолжает открытый перенос; 48–65 g → 21–36 g; тест `WalkingOffAfterATurnKeepsTheOpenSwing`).
- **Ровная ходьба, основной стенд (замеры ночью):** таз стал плавнее на всех станциях с движением (например, 47 → 12 g). Пики стоп при остановке посреди шага снижены инерциализацией смены цели посадки (только для хостов без профиля пути): «Вперёд–назад» 162 → 96 g, «Боком» 58 → 33 g. Остались старые пики (были и до этой ночи): отрыв первого шага на станции «Старт–стоп» (до 170 g) и скачок опорной стопы на носке при **мгновенной** остановке (412 g в синтетическом тесте; в стенде маршруты тормозят плавно).
- Числа 0,002 L / 0,005 L / четверть стопы / ×3 скорости догона — наши инженерные пороги, а не опубликованные значения. Подлежат проверке на глаз и на других моделях.
- Ось «вверх» в профиле — мировая Y.


## Obstacle crossing and feedback — 2026-11-09

- **Done:** isolated-obstacle batched scans, whole-sole before/far placement, lead/trail clearance, toe-up preference, knee workspace/hinge transport, ankle guards, and public blittable feedback. Appended station 13 contains curb/log/.5 L box/wide low/.7 L blocker/wall; its host brakes, gathers, turns and cycles walk/slow/run. Mantle/vault queries remain unchanged. [Design and primary sources](../specs/terrain-phase-b.md#1-восприятие-профиль-пути-стопы).
- **Verified:** final EditMode **545/545** (`run21/edit.xml`). Targeted slope/drop/native-query/film rerun **8/9**, with only the exact known mannequin hips acceleration failure (`film36/test.xml`). **Full PlayMode 302/304** (`run22/play.xml`): only the two user-known failures remain—Crawl zombie knee/shin support, and Terrain `5 · манекен hips acceleration peak` (38.525 g against 35 g). Jump/drop, slopes, stairs, vault and mantle have no new failures. The new start-plane invariant fixes false bumps at ramp joins; close-curb detection is retained. Film36's 3,000 body/frame samples exactly match film35, excluding timing.

| Evaluated measurement | Watcher | Mannequin | Slow Watcher |
| --- | ---: | ---: | ---: |
| Lowest sole (L) | −0.00000755 | −0.00000594 | −0.00000864 |
| Ankle range (degrees) | −49.00…43.93 | −49.02…41.75 | −49.00…42.39 |
| Maximum knee-direction change (degrees/frame) | 26.09 | 24.54 | 21.20 |

- **Measured iteration comparison:** Watcher sole minimum film26 −0.03750 L → film35 −0.00000755 L; knee-direction peak film29 81.89° → film35 26.09°. This is an implementation comparison, not a measured foundation baseline. Default 13-Watcher showcase, 3,600 ticks: mean **3.542 ms**, p99 **6.929 ms**, max **22.110 ms**, including batched queries/gait/graph evaluation.
- **Visual verification:** 20 fps side/rear frames and contact sheets opened for all four lows, the stopping step, and slow/run box passes. Primary reference: [Hofmann & Dürr Fig. 2](https://pmc.ncbi.nlm.nih.gov/articles/PMC9510118/). Early trail lift and broad lead clearance are present; the tallest-box abduction/clearance remains conspicuously cautious and is not fitted mocap. Final fresh sheets: scratch `film36/final-{curb,log,box,wide,stop}-{side,rear}.png`; slow/run sheets: `film35/final-{slow-box,run-box}-{side,rear}.png`. Full scratch path and provenance are in the [verification handoff](../../../.claude/handoffs/2026-11-09-181902-uhpa-obstacles.md).
- **Not done / not verified:** full-speed hurdling, arbitrary uneven-ground combinations and exact mocap channel/amplitude matching are outside this flat-lane implementation. The run pass keeps flat running and chooses existing walk pace above ordinary run lift. Render/GPU/editor frame intervals were not benchmarked; the performance figures measure `director.Tick`. Tuning remains profile hypotheses. Recording tools were removed before final suites; the temporary relay test bootstrap was removed after verification.
