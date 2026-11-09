# Спецификация: рельеф (фаза B) — горки, лестницы, препятствия

Автор: лид (Claude), 7 ноября 2026. Статус: **черновик**. Числа — стартовые гипотезы, подбираются по витрине рельефа вместе с пользователем. Опирается на [цикл шага](gait-cycle.md) и пакетные запросы поверхности (фаза A, задача 6).

## Принципы

- **Корнем по-прежнему владеет контроллер.** Для `CharacterController` лестница — наклонная плоскость (обычная практика). Стопы же ставятся на **настоящую** геометрию ступеней.
- **Поза есть всегда.** Если поверхность не подходит, планировщик меняет шаг (короче, длиннее, выше подъём) или сообщает контроллеру «путь заблокирован». Растягивать ногу и проваливать стопу нельзя.
- **Восприятие только пакетное.** Все пробы всех тел идут в один `UHPASurfaceQueryBatch` за кадр. Чтения коллайдеров вне пакета нет.

## 1. Восприятие: профиль пути стопы

В начале переноса и при каждом уточнении цели (до `u = 0,7`) для ноги строится **профиль высоты** между точкой отрыва и целью посадки:

- `N = 8` равномерных точек по горизонтали; в каждой — сферический луч вниз радиусом `0,25 × ширина стопы`, от высоты `таз + 0,2·L` до `цель − 0,6·L`;
- результат — массив высот `z_k` и нормалей `n_k` (blittable, в состоянии ноги).

Ещё для цели посадки делаются **4 пробы под точками подошвы** (пятка, носок, края): по ним считается **опора стопы** — доля точек, которые лежат на поверхности в пределах `0,02·L` от общей плоскости.

## 2. Выбор точки посадки

Цель из цикла шага (п. 6 спецификации шага) — это кандидат. Если опора ≥ 0,75 и уклон под стопой ≤ `maxFootSlope` (35°), кандидат принимается. Иначе перебираются сдвиги вдоль направления движения `Δ ∈ {−0,15; +0,15; −0,3; +0,3}·S`, затем поперёк `±0,1·w`, и берётся первый подходящий. Это даёт «попадание на ступень» и обход края.

Если подходящей точки нет:

- для щели — удлинить шаг до `1,2·S_max`, если за щелью есть опора;
- иначе — **стоп-шаг** (подстановка ноги) и сигнал контроллеру `TerrainBlocked` (причина + точка).

## 3. Подъём стопы над профилем

Пик подъёма в переносе: `h_max = max(базовый h_max; max_k(z_k − линия отрыв→посадка) + clearance)`, `clearance = 0,04·L`.

- Форма та же (асимметричный пик), но пик сдвигается к точке профиля с максимальной высотой — стопа «переступает» препятствие там, где оно стоит.
- **Перешагивание** допустимо, пока `max_k(z_k) − z_отрыва ≤ 0,5·L` (колено поднимается до бедра). Выше — препятствие высокое: стоп-шаг и `TerrainBlocked`.
- Если по нормалям профиля видна вертикальная грань (носок упрётся), стопа в переносе держит носок вверх (θ = +10°), пока грань не пройдена.

### §1–§3 obstacle implementation — 2026-11-09

Accepted task scope: isolated flat-ground curbs/logs/boxes/wide low obstacles; a high box and wall stop the controller. Watcher is the visual acceptance body; mannequin and slow Watcher remain regression bodies. Root ownership stays with the host. Heights are measured from the support plane, in leg lengths L.

Research (primary sources; behavior evidence, not a source for universal tuning constants):

| Claim | Primary source | Corroborating source | Confidence |
| --- | --- | --- | --- |
| Obstacle height changes foot trajectory; width requires longer crossing steps when ordinary placement is insufficient | [Patla & Rietdyk 1993](https://www.sciencedirect.com/science/article/pii/096663629390042Y) | [Hofmann & Dürr 2022, Fig. 2](https://pmc.ncbi.nlm.nih.gov/articles/PMC9510118/) | High |
| Lead and trail require independent planning; trail takeoff too close increases toe catches | [Patla et al. 1996](https://pubmed.ncbi.nlm.nih.gov/12529222/) | [Chou & Draganich 1998](https://pubmed.ncbi.nlm.nih.gov/9796668/) | High |
| Toe-only clearance misses contact at other parts of the sole and obstacle | [Loverro et al. 2013](https://pmc.ncbi.nlm.nih.gov/articles/PMC3747961/) | [2024 obstacle-placement experiment](https://www.frontiersin.org/journals/sports-and-active-living/articles/10.3389/fspor.2024.1411037/full) | High |

The inspected motion reference is Hofmann & Dürr Fig. 2: lead arc broad/later, trail lift earlier. These are qualitative shape comparisons; we have not fitted or copied mocap joint channels. [UE FootPlacement](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/AnimNode_FootPlacement?application_version=5.5) and [Unity Two Bone IK](https://docs.unity.cn/Packages/com.unity.animation.rigging%401.3/manual/constraints/TwoBoneIKConstraint.html) support the architecture of adapting pose to queried terrain; this implementation preserves UHPA's existing batched queries and IK ownership.

Perception: retain the eight-point swing profile and four landing sole probes; add sixteen downward rays per foot and one high-face ray in the same pre-sized batch. The scan covers the trailing takeoff through the root's forward horizon. An isolated bump requires its takeoff/start to agree with the assumed support plane and a confirmed return to that plane; missing samples do not establish a safe landing. At flat/ramp joins an off-plane departing support falls back to the existing connected-terrain planner; it must not become an obstacle above the controller’s newly changed tangent. The on-plane takeoff itself supplies initial floor evidence, so the first forward sample may already lie on a close curb. Cache each span in world space, then reuse its scan budget to refine the conservative front/rear intervals. Recognized isolated bumps do not seed the stair detector, and passable stair rises do not become blocking walls. The high-face ray follows the support plane at `(StepOverFraction + .002)·L`; `.002·L` is numerical classification tolerance, not an added clearance margin.

The batch now uses `RaycastCommand` for its line-probe contract. Unity documents [zero-radius SphereCast output as undefined](https://docs.unity3d.com/ja/current/ScriptReference/Physics.SphereCast.html), so a radius-zero sphere cast cannot be assumed equivalent to a ray. This is an implementation correction to the draft spherical-probe wording in §1; a nonzero sphere radius remains outside this implementation.

Foot planning: derive leading/trailing extents from the swept four-point sole, including contact-to-ankle offsets, toe-off correction and roll. Span, sweep and path projections all use obstacle Near→Far, so lateral-only preparation does not invent a crossing and lateral drift does not release rear clearance early; both geometries have EditMode regressions. Reserve a floor landing beyond the rear edge. Take a preparatory step if the minimum crossing chord exceeds `max(current stride, measured obstacle width + swept leading + swept trailing + 2·clearance)`, or the posed reach envelopes do not overlap. Preparation reserves the neutral landing footprint; airborne clearance reserves the larger swept footprint. After reach clipping, validate a safe-before fallback against the planned landing root before reporting InsufficientLandingSpace; stopping landings reapply this protection after their own reach clipping. Preserve accepted crossing targets. The clearance envelope rises before the leading sole enters, holds across wide tops and releases after the trailing sole leaves; required prelift happens before horizontal travel. Arc-length sampling sets constant-speed path progress within an actual crossing, avoiding a mid-swing speed peak. At swing start or first span acquisition during movement, initialize `SwingSeconds=(1−duty)·Stride/speed` from actual distance cadence, matching Retarget; extend it only for required root transit. Paused/neutral transfers use the existing profile cadence fallback. Combine base swing lift and obstacle clearance with a maximum, rather than adding two full lifts. Ordinary terrain retains its profile path.

Controller cooperation: `ConstrainObstacleRoot` bounds horizontal root travel against planted supports only; airborne feet do not constrain the motor. Planner and motor retain the `.04·L` profile clearance reserve. The planner treats that reserve softly when the current root is already physically reachable: it may accept the current position while the motor waits, allowing the foot to transfer without moving the root backward. Planted heel-roll protection uses the existing maximum-pelvis-drop reach budget and profile toe-roll limits; the ordinary body/pelvis model is retained. Transfers continue while the motor waits, without resetting gait or moving planted contacts. Phase uses the longest currently airborne foot's `SwingSeconds`, so a shorter transfer cannot accelerate a longer one. The low-obstacle root path stays flat. For obstacle legs, transport the rig's bind bend by the shortest rotation from its bind hip–ankle direction to the current hip–ankle direction; share this hint between anatomical ankle measurement and final IK. This avoids projecting a fixed pelvis hinge toward zero during a lateral correction. After the pelvis update, a bounded iterative guard adjusts swing roll against shin-relative dorsiflexion/plantarflexion and restores sole clearance; it also covers high-wall stopping swings after the low span has cleared. Ground-relative toe-up remains subordinate.

A local obstacle swing guard handles the rig's inner reach boundary: `d_min=√(a²+b²+2ab·cos(maxKneeFlexion))`, with reserve `(1−LegExtensionLimit)·L`. Route a requested ankle outward along its own side in root X near this workspace boundary, retaining clearance and the crossed-feet constraint. The greater of existing obstacle clearance and half the measured hip width (the existing swing-separation distance) provides a smooth anticipation band before the hard inner boundary; the exact inner constraint still has priority. Iterate this correction with ankle-angle and sole-clearance checks; do not solve it by raising the ordinary pelvis model. [Chen, Lu & Lin 2004](https://scholars.lib.ntu.edu.tw/server/api/core/bitstreams/341991f7-f8dd-4615-91d8-9ecb68b78024/content) found increased leading hip abduction with obstacle height in healthy young adults. This supports the outward motion's biomechanical plausibility. Its magnitude, reserve and shortest-arc hinge transport are rig-derived engineering choices, not prescribed human motion values; the study did not establish the same height effect for the trailing limb.

The showcase's run pass keeps running across clear flat intervals and uses the existing walk target when a seen/cached bump plus clearance exceeds ordinary profile run lift (`FootLiftFraction·RunLiftFactor·L`). It suppresses the Running hint during that cautious step and during settling/turning. This cutoff is a derived engineering/controller policy, not a biological threshold or full-speed hurdling implementation. [Begg et al. 1998](https://pubmed.ncbi.nlm.nih.gov/10200379/) observed slower crossing with taller obstacles; [Mauroy et al. 2013](https://pubmed.ncbi.nlm.nih.gov/23064979/) describes the distinct COM/takeoff adaptations used for running jumps over high barriers. Neither source specifies this run-to-walk cutoff.

Profile hypotheses: `StepOverFraction=.5` is product policy, not a biological limit; `ObstacleLookaheadFraction=1.5`, `ObstacleClearanceFraction=.04` and `ObstacleToeUpDegrees=10` remain engineering/visual hypotheses. `AnklePlantarflexionDegrees=50` is a tunable animation bound informed by the [AMSSM examination reference's 40–50° range](https://sportsmedref.amssm.org/physical-examination/lower-leg-ankle-foot/), not a universal human maximum or a measured obstacle-crossing angle. These values are authored in `UHPAGaitProfile` initializers, mirrored in settings and validated. Sixteen lookahead samples and bounded path/sole iterations are computation budgets; uncertainty initially spans the adjoining sample intervals and shrinks through refinement. Patla's absolute toe clearance is not substituted for a normalized constant.

Public `UHPATerrainFeedback` is a blittable per-body value with blocked byte, reason, world point/normal and suggested-action enum, exposed by `GaitSource.TerrainFeedback`. Isolated excessive height or insufficient landing space reports blocking; a traversable low span suggests StepOver. A blocked face does not establish mantle/vault eligibility: their existing action queries retain authority. The showcase brakes, finishes its stopping step, turns and resumes. The obstacle station is appended; pass modes cycle walk/slow/run.

Verification: full EditMode **545/545**; full four-assembly PlayMode **302/304**, with exactly the two known crawl-zombie / terrain-mannequin-hips failures and no new failures. All three obstacle rigs cross every low obstacle with both feet in walk/slow/run and stop at both high ends; actual soles, anatomical ankles and knee continuity pass. The ramp-start plane invariant has six connected-terrain regressions plus a close-curb positive case. Fresh film36's 3,000 body/frame samples exactly match the accepted film35 obstacle path. Final 20 fps side/rear contact sheets were opened and compared with the reference. Default 13-Watcher showcase Tick: mean3.542 ms, p99 6.929 ms, max22.110 ms; rendered/editor frame intervals were not benchmarked. Measurements, iteration comparison, artifact paths and visual limitations are recorded in the [phase-B notes](../notes/phase-b-terrain.md).

## 4. Горки (до 30°)

Пусть `θ` — уклон опоры вдоль движения, вверх положительный.

- **Длина шага:** вверх `S × (1 − 0,9·sin θ)`, вниз `S × (1 − 0,6·sin|θ|)`; частота шага при той же скорости растёт сама.
- **Корпус:** наклон в сторону уклона `lean_slope = 0,5·θ` (вверх — вперёд, вниз — назад до −8°), плюс прежний наклон от ускорения.
- **Таз:** высота считается от **нижней** из двух стоп; бюджет опускания прежний (`maxPelvisDropFraction`). Если его не хватает, шаг укорачивается дальше, но не ниже `0,4·L`.
- **Стопа:** ориентация по нормали, но в пределах голеностопа (тыльное сгибание 20°, подошвенное 30°). Когда уклон больше предела, нога идёт на носке (вверх) или с опорой на пятку (вниз): точка контакта — носок или пятка, лодыжка поднимается.
- **Поперёк склона:** нога со стороны подъёма сгибается сильнее (цель стопы на своей высоте), таз не крутится вслед за склоном, корпус остаётся вертикальным.
- **Спуск бегом** ограничен: при `θ < −15°` бег переходит в ходьбу (гистерезис 3°).

## 5. Лестницы

Ступень распознаётся по профилю: два плато с вертикальной гранью между ними. Высота подступенка `r`, глубина проступи `d`.

- **Ритм:** одна ступень на шаг, если `r ≤ 0,45·L` и `d ≥ длина стопы × 0,7`; иначе шаг ставится на каждую ступень приставным способом (вторая нога на ту же ступень). Длина шага подгоняется под `d` (кратно), частоту задаёт скорость контроллера.
- **Подъём:** колено поднимается так, чтобы пятка прошла грань с запасом `clearance`. Посадка — на переднюю часть проступи, носок не выходит за край больше чем на `0,1·длина стопы`.
- **Спуск:** посадка носком (θ_heel = −10°), затем опора на всю стопу. Пятка свисает не больше чем на `0,25·длина стопы`.
- **Таз** идёт по сглаженной «линии лестницы» (экспонента, `τ = 0,25` с). Вертикальное покачивание на каждой ступени уменьшено вдвое.
- **Площадка** — обычная ходьба.
- **Перила и ориентация корпуса** — позже (фаза F).

## 6. Неровная земля

- Каждая нога ставится на свою пробу (камни разной высоты); таз — от нижней опорной ноги.
- Стопа наклоняется по нормали под ней в пределах голеностопа. На остром камне (опора < 0,75) точка посадки сдвигается (п. 2).
- Тело не должно «дрожать» на мелкой неровности: высоты и нормали под ногой сглаживаются, если перепад меньше `0,01·L`.

## 6а. Стены

- Капсула контроллера не проходит сквозь стены. UHPA отвечает за то, чтобы стопа и рука не входили в геометрию у стены.
- **Стопа:** точка посадки за стеной отбрасывается (профиль пути упирается в вертикальную грань), шаг укорачивается до грани минус `0,05·L`; при упоре — стоп-шаг.
- **Руки:** мах ограничивается тем же способом, что зазор от одежды, но по пробам окружения: 2 коротких луча от плеча вперёд/назад вдоль маха (в общем пакете). Кисть не заходит за поверхность ближе `0,03·L`.
- **Опора рукой (необязательно):** при упоре в стену на скорости ≥ ходьбы ближняя рука ставится ладонью на стену на высоте груди на 0,3–0,5 с, корпус чуть отклоняется назад.

## 6б. Залезание на уступ (по кнопке)

Решение 7 ноября: могут все, запуск кнопкой действия у уступа. Корнем владеет контроллер: он запрашивает у UHPA проверку уступа и затем ведёт корень по траектории, которую считает UHPA (так устроено в ALS — гравитация на время залезания выключена, корень идёт по кривой); UHPA ставит руки и ноги в найденные точки контакта (вместо подгонки клипов).

**Решения 8 ноября:** предел — **до плеч, 0,82 роста** (выше — отказ «слишком высоко», подпрыгивание не делаем); проверка уступа **только по нажатию кнопки** (подсказка «можно залезть» — позже, в фазе C).

- **Классы** (Δh — высота края над опорной стопой; `L` — длина ноги, `H` — рост):

| Δh | Способ | Основание |
|---|---|---|
| ≤ 0,5 L | обычное перешагивание (§3) | принято |
| 0,5–0,88 L | одна ладонь на край, ведущая стопа сразу наверх | Warren 1984: шаг выше ≈ 0,88 L люди считают невозможным просто шагом |
| 0,88 L – 0,69 H | обе ладони, упор, ведущая стопа наверх | гипотеза; ALS меняет низкое залезание на высокое на ≈ 0,69 H |
| 0,69 H – 0,82 H | обе ладони, подтягивание и упор, сначала колено, потом стопа | гипотеза |

- **Проверка (`UHPAMantleQuery`, пакетная, один раз по кнопке, ≈ 8 лучей):** 3 луча вперёд на 0,3 / 0,55 / 0,75 H (грань, высота, нависание); 3 луча вниз над верхом (в центре и под кистями ±0,13 H): уклон ≤ 35°, высоты сходятся в пределах 0,02 L; 1 луч в точке вставания (глубина верха ≥ длины стопы); место над уступом для тела. Результат: точка края, нормаль грани и верха, Δh, класс, `Allowed`/причина.
- **Движение** (переделано 8 ноября после разбора кадров, подробно — [заметка](../notes/mantle.md)): одна непрерывная кривая таза через ключевые позы — подход к стене с приседом (загрузка), подъём дугой к упору на прямых руках, короткое замедление у края (не остановка, как у APEX), вставание над ведущей стопой; корень идёт за тазом. Скорость подхода сохраняется, на выходе — шаг ходьбы. `T = k·√(L/g) + c·Δh/L`, k = 0,9, c = 0,6 (≈ 0,6 / 0,85 / 1,05 с у Watcher при подходе шагом; гипотезы).
- **Поза ног** (третий проход 8 ноября, [заметка](../notes/mantle.md#поза-ног-третий-проход)): сгибание бедра ведущей ноги относительно таза ≤ 120° (AAOS, настройка профиля), колено не входит в корпус; стопа идёт на верх, только когда таз достаточно высоко; если тело так не может (короткие руки или ноги), залезание идёт коленом первым.
- **Колени без подскоков** (четвёртый проход 8 ноября, [заметка](../notes/mantle.md#подскоки-ног-четвёртый-проход)): колено сгибается вокруг оси шарнира (всегда спереди линии «бедро–стопа»), не по постоянной подсказке; переносы стопы не короче номинальных и идут равномерно по пути; стопа не перескакивает с грани на верх. Проверки: колено за кадр < 0,3 L, поворот сгиба < 30°, сгиб вбок < 0,5, стопы не перекрещены.
- **Кисти:** на верхе, на полладони от края, ≈ 0,26 H друг от друга, ладонью вниз. Стоят в мире с фазы 1 до отпускания.
- **Отказы с причиной:** нет грани, нет верха, слишком низко (это походка), слишком высоко, верх слишком крутой, верх слишком узкий, нет места, не лицом к грани (> 45°, гипотеза), уступ движется, руки заняты (с одной занятой — только низкий класс), в воздухе.
- **Прерывание:** опора исчезла — гравитация возвращается контроллеру, UHPA плавно уходит в походку.
- Ловкач (если классы примут): выше диапазон, короче время.
- Тесты: кисти на краю, пока ладонь держит вес (ошибка < `0,01·L`), стопы не входят в грань, нет растяжения конечностей, корень не телепортируется; таз не останавливается, руки выпрямляются в упоре, отстающая нога согнута.
- Источники: Warren 1984 (affordances, 0,88 L), Snapp-Childs и Bingham 2009, APEX (arXiv 2602.11143), ALS-Community `ALSMantleComponent`.

## 7. Обратная связь с контроллером

`UHPATerrainFeedback` (blittable, читается игрой раз в кадр):

- `Blocked` + причина (высокое препятствие, нет опоры, слишком крутая горка) + точка;
- рекомендуемое ограничение скорости на горке и лестнице (`SpeedScale`);
- `OnStairs`, `SlopeDegrees`.

Контроллер сам решает: остановиться, обойти или перейти к лазанию (это вне фазы B).

## 8. Витрина рельефа

Сцена по образцу витрины походки, те же клавиши. На каждой станции три тела:

1. Горка 10° · 2. Горка 20° · 3. Горка 30° (подъём, спуск, поперёк)
4. Лестница низкая (r = 0,25·L) · 5. Лестница высокая (r = 0,4·L) · 6. Лестница с площадкой и сменой высоты
7. Бордюр и бревно (перешагивание) · 8. Камни · 9. Щель и край · 10. Высокая стена (ожидается остановка) · 11. Ходьба вдоль стены и упор · 12. Залезание на кубы разной высоты (по кнопке)

## 9. Приёмка

- **EditMode:** профиль и выбор посадки на синтетической геометрии; пик подъёма над препятствием; формулы горки; ритм лестницы при разных `r` и `d`; независимость от частоты кадров.
- **PlayMode** (три тела, каждая станция):
  - ни одна точка подошвы не ниже поверхности больше чем на `0,003·L`;
  - нет пересечения носка с гранью ступени в переносе;
  - скольжение опорной стопы в пределах допуска;
  - на станции 10 — `Blocked` и остановка без растяжения ноги;
  - ноль аллокаций.
- **Нагрузка:** 54 тела на смешанном рельефе, прирост к фазе A не больше 30% главного потока.
- **Визуально:** пользователь проходит витрину рельефа.
