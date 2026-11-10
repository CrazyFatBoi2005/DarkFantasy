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


- Integration status and verification are recorded below.
- **Плавность:** остался рывок вверх в самом начале переноса, когда кромка ступени прямо перед носком (≤ 113 g на высокой лестнице). Правильное решение — «сначала поднять, потом нести»: задержать движение вперёд при препятствии впереди. Перескок стопы при старте разворота или ходьбы во время шага доводки исправлен (фаза продолжает открытый перенос; 48–65 g → 21–36 g; тест `WalkingOffAfterATurnKeepsTheOpenSwing`).
- **Ровная ходьба, основной стенд (замеры ночью):** таз стал плавнее на всех станциях с движением (например, 47 → 12 g). Пики стоп при остановке посреди шага снижены инерциализацией смены цели посадки (только для хостов без профиля пути): «Вперёд–назад» 162 → 96 g, «Боком» 58 → 33 g. Остались старые пики (были и до этой ночи): отрыв первого шага на станции «Старт–стоп» (до 170 g) и скачок опорной стопы на носке при **мгновенной** остановке (412 g в синтетическом тесте; в стенде маршруты тормозят плавно).
- Числа 0,002 L / 0,005 L / четверть стопы / ×3 скорости догона — наши инженерные пороги, а не опубликованные значения. Подлежат проверке на глаз и на других моделях.
- Ось «вверх» в профиле — мировая Y.


## Walls §6a — 9 November 2026

**Done.** `UHPAWallProbes` adds horizontal rays to the same shared batch (30 maximum per body, fixed arrays/registered owner). Matching chest/foot planes distinguish tall faces from stair risers; ahead/behind side rays cover finite wall ends, and shoulder-origin rays cover front/back/side. `WallAvoidance` shortens landings using all four calibrated sole points and checks final output after swing separation. The posed-shoulder hand adapter preserves the silhouette baseline, reduces the wall-side sagittal swing according to available lateral room, and projects the hand away from surfaces. A latched approach handles partial final controller frames and starts one near-palm brace on a walk-speed stop. Full palm contact lasts 0.4 s, with separate 0.08 s reach/0.12 s return; palm flat, fingers up, elbow bent, slight trunk recoil, no gait reset. Slow approach/occupied hands and other limb-owning modes do not brace. Settings live in profile initializers, including probe proportions and contact timing.

For a new host, create one `UHPAWallProbes` per body alongside `UHPATerrainProbes`; call `walls.Collect(batch, body, profile.Capture(), rootPosition, rootRotation, groundPoint)` before the shared `Schedule/Complete`, then `walls.Fill(batch, ref input)` before `SetInput`. Pre-size the batch for the sum of both `MaximumProbes` values. Root collision/stopping remains the host's responsibility. No bone names or per-character wall calibration are required.

Appended station **13: «Стены: вдоль стены, коридор, упор в стену»**. Each rig has its own measured course: shoulder clearance 0.15 L, corridor 1.4 shoulder widths, front stop at the host capsule envelope. Default showcase remains one Watcher per station; tests use all three lanes. The root stays controller-owned; no new independent physics query and no mantle-file edits.

**Measured before → after, evaluated bones/sole landmarks, 60 Hz (L = measured leg reach):**

| Rig | Minimum sole-wall distance L | Minimum wrist-wall distance L | Full planted brace |
|---|---:|---:|---:|
| Watcher | −0.00170 → 0.04999 | 0.01400 → 0.10076 | none → 0.400 s |
| Mannequin | 0.00765 → 0.05000 | 0.00168 → 0.14347 | none → 0.400 s |
| Slow Watcher | −0.09306 → 0.04998 | 0.00113 → 0.13055 | none → none |

Planted palm-plane error ≤0.00001 L; volar normal dot against the wall =1.00000. Peak rendered hand travel at 60 Hz: 0.18917 / 0.20931 / 0.10681 L per frame. No resets or nonfinite outputs. Default 13-Watcher showcase `director.Tick`: maximum 17.193 ms, p99 after first second 7.261 ms (render/PNG encoding excluded). The final all39-actor diagnostic capture measured max48.839 ms (baseline86.703 ms); other Unity processes were active under different load, so this is not a controlled before/after performance comparison.

**Visual verification.** Actual NHS/South Tees wall-press-up photos and fall-arrest paper figures inspected, then 20 fps Watcher side/rear PNGs and ffmpeg contact sheets opened after iterations. Initial excessive tuck was rejected (elbow reached155°); final walking fold stays about45–47° for normal rigs and28° for slow Watcher. The final brace matches the flat palm/upward fingers/bent elbow silhouette, with a readable short recoil and return. It is a one-hand upright stop, while the photo references show two-hand leaning press-ups; timing is a profile hypothesis, not reproduced mocap. The diagnostic near corridor renderer is hidden to expose limbs; its collider remains. Rear camera changes side near the stop to show the planted hand.

Artifacts (local scratch, deliberately untracked): `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/walls/`. Baseline: `baseline-01/metrics.csv`, `baseline-01/side-sheet.png`. Final: `final-watcher/metrics.csv`, `final-watcher/side-brace-sheet.png`, `final-watcher/rear-brace-sheet.png`, `final-watcher/rear-pass-sheet.png`, `final-watcher/side-pass-20fps.png`, `final-watcher/rear-corridor-20fps.png`, `final-watcher/reference-and-watcher.png`. Default-budget capture: `after-03-default/metrics.csv`. Research/independent source verification and limitations are recorded in [spec §6a](../specs/terrain-phase-b.md#wall-implementation-reference-and-design-2026-11-09).

**Verified so far.** Final full UHPA EditMode 517/517 (including actual Burst execution and zero managed bytes across 1000 gait updates); final focused PlayMode2/2 (film plus the permanent all-rig station test). Full UHPA PlayMode 301/303; only the two user-listed known failures: zombie crawl support and station 5 mannequin hip acceleration 38.5246 g (limit 35 g). No new failures. Film tools were removed before the full suites; the temporary assistant-relay bootstrap and generated test assets were removed afterward. EditMode rules include rotated full soles, side/front and oblique corners, invalid samples, 30/60/120Hz contact timing, partial stop frames, stale approach clearing, Burst execution, and managed-allocation checks.

**Not verified / limitations.** No exact walking-wall-impact mocap was obtained; reference photos establish pose, fall-arrest studies establish sequence. No claim of continuous full-mesh collision on arbitrary concave/moving geometry: perception uses sampled static planes, four calibrated sole landmarks and palm depth. No user visual acceptance yet; no push.


## Vault round 3 — 9 November 2026

**Done.** Station12 chooses a hands-free running hurdle below .60 standing hip-to-floor leg proxy, retains full-speed hand vault on the middle wall, and brakes according to height before high walls with recovery afterward. Split legs reuse running-jump profile settings; trail abduction follows measured capsule geometry. All new tunables have profile initializers. Existing batch queries and cached Burst planning remain; no mantle edits. Research, hypotheses and measurement definitions: [vault round3](../specs/vault.md#round-3-low-running-hurdle-and-high-approach-9-november-2026).

**Verified.** Final strict test18/18 crossings across Watcher, mannequin and slow Watcher, both directions: no low palm weights/contact, zero printed wall penetration, no resets/misses/nonfinite outputs. High/run speed .8906/.8501/.8907, middle minimum .9999, recovery≈1.0. Hips acceleration baseline→final10.8→18.2/14.1→17.3/18.0→11.6g. All six15fps side/rear contact sheets opened; athlete comparison inspected. Default13-Watcher director CPU tick max21.3416ms,p99 7.5676ms (excludes rendering/PNG). Focused station+film2/2, targeted rules47/47, full EditMode554/554. Full PlayMode301/303: only the two declared known failures (zombie crawl support and station5 mannequin hips38.524555g >35g); no new failures. Film tools removed and generated output excluded from commit.

**Not verified / limits.** Watcher is more upright and recovers deeper than sprint-hurdle footage; final low flight .480s and landing1.208 standing-leg proxy beyond the back differ from thin-bar references. The high-wall speed fraction and proportional takeoff-speed scaling remain engineering hypotheses. Middle pose construction/full speed retained, but support timing changes with approach phase. No arbitrary continuous full-mesh collision or whole-rendered-frame performance guarantee; no user visual acceptance or push. Final local sheets: scratch `vault-v3/u-film/{watcher,mannequin,slow}/{side-15fps.png,rear-15fps.png}` under the task's supplied scratch root; full paths and comparison in the spec.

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


## Obstacle editor hitch fix — 10 November 2026

- **Done:** cache the accepted whole-sole swing curve and flat-contact swept bounds; warm coarse Burst landing/sweep/ankle entry points; borrow large State/Output by readonly reference. Keep the established preparatory support projection (freezing it broke mannequin clearance), existing batched perception, all profile values and all contact/hinge guards. The shared showcase hitch also involved vault planning: skip identity-angle quaternion work so fixed-point solves terminate, skip identical boosted candidates, and narrow rollback/flight copies. [Technique, sources, deviations and full timings](../specs/terrain-phase-b.md#obstacle-station-performance-pass--9-november-2026).
- **Measured in non-batch graphical Editor PlayMode, Mono + Burst, all 14 default Watchers, 3,600 frames/setup:** foundation p99/max tick **27.759/176.964 → 11.636/20.096 ms**; exact mantle WIP **75.470/193.939 → 10.852/27.458 ms**. Curb collect+gait+graph mean/max: **.991/2.727 → .313/.400 ms** base; **2.263/5.374 → .364/.498 ms** WIP, close to clear walking **.274/.348** and **.296/.393 ms**. Consecutive captures include shared-machine load variation. One final WIP tick exceeded 25 ms; strict 25 ms is not proven. Its 95.796 ms editor interval had 13.836 ms inside UHPA, so global editor stalls are not claimed fixed.
- **Verified:** strict EditMode **617/617**, full four-assembly PlayMode **308/309**, with only the known zombie crawl-support failure. The known mannequin hips test passed. All-rig obstacles retain sole error ≤ about .00002 L, ankle ranges −49.38…43.52 / −49.00…41.99 / −49.00…42.86°, knee turns 26.31/24.62/21.02° per frame, no resets or nonfinite poses. New curb test: **74/74** invariant frame pairs reuse the curve. Vault remains **18/18** crossings, no misses, zero printed wall penetration. Final XML/logs: `/private/tmp/obstacle-final-{edit,play}.{xml,log}`. No assertions were relaxed.
- **Visual / limits:** opened the human reference plus 60 fps side/rear captures and 15 fps sheets after each iteration. Broad lead clearance and earlier trail lift remain; no new visible flips/snaps or turn-back toggles. Existing brief support-bound root waiting and cautious tall-box abduction remain; no fitted mocap or standalone-build claim. Final curb sheets under supplied scratch `obstacle-perf/final-opt-{foundation,mantle}/curb-{side,rear}-15fps.png`; full absolute root and all four low-obstacle sheets are in the spec. Film tools, bootstrap, diagnostic markers and mantle WIP were removed; generated outputs are excluded. No push or user visual acceptance yet.

## 9 ноября: камни, щели, края и лестница с площадкой

**Сделано:** выбор опоры в общем пакете проб: исходный отпечаток, шесть сдвигов, длинный шаг до 1,2 максимального stride, стоп-шаг. Полный измеренный край, досягаемость, фильтр микрорельефа и плавное восстановление отвергнутой стопы; минимальный `TerrainBlocked/NoSupport`. Исходный отпечаток проверяется каждый кадр, альтернативы — после отказа. Добавлены в конец «Неровная земля (камни)», «Щели и края», «Лестница с площадкой» (0,2 L → площадка 2 L → 0,3 L); прежние станции не менялись.

Непрерывные склоны и обычные ступени сохраняют прежний планировщик. Свежие физические пробы не подменяются логической высотой стопы. Сетка лестницы очищается на площадке после входа на пролёт; старение считается прошедшими циклами походки, а не текущей частотой, умноженной на всё прошлое время. Источники, гипотезы и правила — [спецификация](../specs/terrain-phase-b.md).

**Проверено:** все **580 EditMode** прошли; полный **PlayMode 303/305**, только два разрешённых известных провала: zombie crawl support и `5 · манекен hips acceleration peak` (37,1 g). Новых провалов нет. after22: новые проходы/бег и отдельная регрессия боковой лестницы прошли; единственный провал целевого набора — известный `5 · манекен hips acceleration peak` (37,1 g). Физические коллайдеры и вычисленные подошвы: 30 с × три тела × три станции, бег двух тел 12 с; ноль сбросов/нечисловых входов, подошва около −0,00001 L. Watcher выбрал сдвиг 0,361 L, медленный Watcher удлинил шаг через щель на 0,313 L; все прошли край и остановились перед широкой щелью. С выключенным новым восприятием на той же геометрии камни давали −0,10150 L (Watcher) / −0,06247 L (манекен).

Нагрузка на этом Mac после прогрева: **54 тела**, Tick медиана 10,85 → 12,05 мс (+11,1%), максимум 49,77 мс, **0 B аллокаций внутри Tick**. Отдельно 600 кадров, 1280×720, все 54 тела в кадре, обычный Update + камера + синхронное завершение GPU: медиана 14,70 → 16,32 мс (+11,0%), p99 29,76, максимум 54,54 мс (Main Thread максимум 54,69). Для 15 Watcher максимум 21,41 мс. Весь кадр Editor/рендера/тестового инструмента не безаллокционный: медиана 1297 B против 1152 B контроля. Это ablation восприятия текущего кода, не историческая ветка фазы A; измерение не включает экранную презентацию.

**Визуально:** просмотрены боковые/задние листы 20 fps и прежние проблемные склоны/лестницы; устойчивые контакты, колени сгибаются вперёд, нет сброса цикла. Бег остаётся стилизованным: пик ускорения кости таза Watcher/манекена 40,35/35,25 → 18,18/11,51 g, точное совпадение с человеческим mocap не утверждается.

Артефакты в `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/uneven-ground/`:

- `after22-s12-{side,rear}-full.png`, `after22-s13-{side,rear}-full.png`, `after22-s14-{side,rear}-full.png` — новые станции.
- `after22/run-s12b{0,1}-{side,rear}-full.png` — бег Watcher/манекена; `after22-s7-{side,rear}-full.png` — прежняя боковая лестница.
- `after22/**/metrics.csv`, `frame-budget22/*/{frames.csv,summary.json}`, `edit-full-22.*`, `play-full-22.*` — измерения и тесты. Film/profiler tools удалены из Assets, проверенные копии — `verified22-Zz*.cs` только в scratch.

**Не проверено:** вся площадь подошвы между пробами, точные тайминги mocap, пользовательский playtest и историческая фаза A как контроль нагрузки. Зомби и задачи соседних веток не затрагивались.

## Foundation + uneven-ground integration — 9 November 2026

**Done:** merged footholds, micro filtering, support recovery, gap stop and landing-stair continuity with foundation obstacles/walls/vault round 3. One public `UHPATerrainFeedback` includes `NoSupport`; duplicate minimal state removed. Landing order: obstacle protection, measured footholds, wall validation, micro filter. Single-height obstacle admission uses measured sole geometry; original sixteen edge samples remain, with four landing-floor tail casts. Shared batch capacity adds 116 over foundation. Stations 15–17 occupy the free northern row: 17 Watchers / 51 three-body actors. New height gates reuse foundation's inclusive boundary; obstacle planner internals and physical limits are unchanged. [Sources and rationale](../specs/terrain-phase-b.md#foundation-integration--9-november-2026).

**Verified:** final focused obstacle/running/film **3/3**, final six-station film plus uneven showcase **4/4**. Final EditMode **674/674**; full four-assembly PlayMode **310/311**, only the declared zombie crawl knee/shin support failure. Station-5 mannequin hips passes; no new failures. All-body half-leg stair descent passes. Running mannequin rendered minimum −0.05160→−0.00000581 L, before/after 20 fps sheets opened. Six-station Watcher side/rear 20 fps sheets opened against source. Matched 30 s rocks source→merged rendered sole −0.00000768→−0.00000658 L. Extended 80 s rocks minimum −0.00112858 L (within 0.003 L tolerance), obstacle −0.00001700 L; resets/nonfinite 0. Obstacle Watcher knee peak 26.09→26.31°, ankle −49.39…43.51°. Final 17-Watcher Tick median/p99/max **6.42/16.99/52.68 ms**, **0 B** (capture/render excluded, load uncontrolled). Artifacts: supplied scratch `terrain-merge/film13/sheets/s12`…`s17-{side,rear}-{summary,detail20fps}.png`, plus late obstacle return windows and metric JSONs.

**Not verified / limits:** no continuous full-mesh collision proof, exact mocap timing fit, whole-rendered-frame performance guarantee or user visual acceptance. Parallel obstacle-perf changes are not included. Recording tools removed before full suites; temporary relay bootstrap and generated outputs removed afterward. No push.

## Step-over v2 — 10 November 2026

**Done:** oriented-foot and shin/thigh clearance against whole obstacle boxes (test helper `ObstacleLimbClearance`), analytic cached quintic lead/trail swing, paired-ankle pelvis reach, shared physical transfer clock with PCHIP ankle timing, and three final-pass fixes: obstacle lookahead 1.5 -> 2.25 L, ordinary-landing decision kept for the whole swing, obstacle ankle bound kept for the swing that began with an obstacle in view.

**Verified (PlayMode `ObstacleShowcaseTests`, 3 bodies x walk/slow/run):** foot/shin/thigh penetration 0 L for all nine combinations including the mannequin; ankle peaks 42.5 / 41.3 / 42.3 deg (Watcher / mannequin / slow Watcher); 0 resets; no `InsufficientLandingSpace` stops (only `ObstacleTooHigh` at the two blocking ends); gait state 9,984 bytes, foot state 640 bytes. Watcher walk/slow/run contact sheets (side, rear) inspected: clean clearance, no pop, steady pelvis. UHPA EditMode: 819 passed, 0 failed (full-project EditMode also has 7 failures in `DarkFantasy.*` zombie/stone/gloom tests, not in UHPA code and not re-run on the parent). PlayMode (all assemblies): 321 run, 320 passed, 1 failed (`CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds`, known zombie knee, out of scope). The 6 `DarkFantasy.*` EditMode failures were reproduced unchanged on parent `45dec050`.

**Timing pass:** walk crossing of the 0.5 L box now takes 1.7 s lead toe-off to trail touchdown (was 2.9 s, target 1.0-1.3 s not reached); root no longer stands still (mean 0.62 m/s, was 0 for ~1 s); extra gather step after landing gone. Cause was the trail root schedule finishing early plus a 1.87 s roll-timing minimum from product derivative bounds; both changed, with the corresponding EditMode expectations updated (peak rate up to 2x the setting, linear root progress).

**Known defects:** lead leg over-lifted and held (stiff goose-step) at the 0.5 L box; stop steps at the blocking ends still retarget the landing late (0.30 L/frame joint step on Watcher at a run stop). Two EditMode test fixes were made: the free-root lifecycle test now keeps stepping until both feet have landed (it stopped when the root passed while the trailing swing was still in the air), and a pair-ownership test plan now carries the span height.

**Not verified:** human timing fit, user visual acceptance, full-mesh collision on arbitrary geometry.
