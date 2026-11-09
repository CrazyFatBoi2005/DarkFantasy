# Фаза B: рельеф — склоны и лестницы (заметка о реализации)

Дата: 8 ноября 2026. Спецификация: [terrain-phase-b.md](../specs/terrain-phase-b.md). Здесь — что сделано, чем измерено и что открыто.

## Known terrain fixes — 9 November 2026

**Done:** final-spring touchdown anticipation during active stairs; narrow sideways pair-centre/cadence correction and plateau progress; profile-backed downhill run restriction (below −15°, release at −12°); step-to above 0.45 L with a test-only 0.5 L course. Inclusive step-height comparisons account only for float roundoff. A local confirmed-riser cache permits smooth first descent after a plateau without treating isolated walk-off ledges as stairs. Sources and hypotheses: [spec §§4–5](../specs/terrain-phase-b.md).

**Verified:** station-5 mannequin hips 38.52 → 27.01 g (35 g guard unchanged); station-8 mannequin cadence 8.142 → 5.606 Hz (physical cadence ratio 2.06 → 1.42), foot peak 76 g, no measured sole penetration/reset. High course: each rig makes 14 descending touchdowns / 7 paired landings on all seven interior treads, with planted support; hips peaks Watcher 10.91 g, mannequin 14.23 g, slow Watcher 11.05 g. Real 20°/30° station running requests select walking downhill. JumpDrop complete-route failure did not recur in repeated focused runs; no separate jump rewrite. Full EditMode (package + playground): **539/539 passed**. Full four-assembly PlayMode: **304/305 passed**, only the known `CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds` zombie knee/shin failure; terrain acceptance and JumpDrop pass. JumpDrop passed five focused runs plus this full suite.

**Visual:** 20 fps side/rear PNGs were tiled with ffmpeg and opened. Final normal captures: scratch `terrain-fixes/final09/contacts/`; final 0.5 L ascent/first-descent/descent: `terrain-fixes/final16/contacts/`; downhill: `terrain-fixes/fix06/downhill/`. Compared with CMU83_02/83_27 previews: lead/trail order and support transfer are continuous; the previous repeated tiny swings, hover and first-descent snap are absent. The CMU camera is oblique and has no visible stair geometry, so this is a qualitative comparison, not an angle/timing fit; the high-riser pose remains a deep crouch.

**Performance / not verified:** final capture-free benchmark (60 warm + 1440 measured frames): default 12 Watchers mean 3.720 / p99 10.227 / max 57.160 ms; comparison 36 actors mean 13.274 / p99 34.143 / max 76.434 ms, no GC during measured ticks. Thus the 36-actor maximum exceeds the 60 ms target under the concurrent Unity load; isolated performance and a regression comparison against the base are not proven. Earlier diagnostics also had outliers (75.091 ms without capture, 139.603 ms while encoding PNGs). Moving high stairs and human visual acceptance are not verified. Downhill policy controls animation gait; the external controller still owns root speed. The known crawl zombie-knee failure is unchanged and out of scope. No new shipped station or mantle edit. All temporary tools/generated outputs were removed or archived in task scratch.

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


- Не сделано по спецификации: площадка и смена высоты (§5), неровная земля, стены, бордюры, обратная связь `UHPATerrainFeedback`.
- **Плавность:** остался рывок вверх в самом начале переноса, когда кромка ступени прямо перед носком (≤ 113 g на высокой лестнице). Правильное решение — «сначала поднять, потом нести»: задержать движение вперёд при препятствии впереди. Перескок стопы при старте разворота или ходьбы во время шага доводки исправлен (фаза продолжает открытый перенос; 48–65 g → 21–36 g; тест `WalkingOffAfterATurnKeepsTheOpenSwing`).
- **Ровная ходьба, основной стенд (замеры ночью):** таз стал плавнее на всех станциях с движением (например, 47 → 12 g). Пики стоп при остановке посреди шага снижены инерциализацией смены цели посадки (только для хостов без профиля пути): «Вперёд–назад» 162 → 96 g, «Боком» 58 → 33 g. Остались старые пики (были и до этой ночи): отрыв первого шага на станции «Старт–стоп» (до 170 g) и скачок опорной стопы на носке при **мгновенной** остановке (412 g в синтетическом тесте; в стенде маршруты тормозят плавно).
- Числа 0,002 L / 0,005 L / четверть стопы / ×3 скорости догона — наши инженерные пороги, а не опубликованные значения. Подлежат проверке на глаз и на других моделях.
- Ось «вверх» в профиле — мировая Y.
