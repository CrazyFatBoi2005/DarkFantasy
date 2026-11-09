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

### Реализация §2/§6, 9 ноября 2026

Решение: отдельный, заранее выделенный набор пакетных проб проверяет центр и четыре точки подошвы исходного кандидата, шесть сдвигов из §2, предельный длинный шаг и опору отрыва для стоп-шага. Принятый сдвиг фиксируется до касания; он не заменяет существующий планировщик известных лестничных пролётов. Все расстояния — из измеренных L, ширины таза и текущего шага; предельная хорда отрыва–посадки одной стопы = 1,2 × максимальный **stride** (S в спецификации цикла шага). Реальная досягаемость и запрет перекрещивания имеют приоритет. Отсутствующая опора не заменяется плоскостью пола. Обратная связь после интеграции: `UHPAGaitState.TerrainFeedback` с `Blocked=1` и `Reason=NoSupport`; контроллер отвечает за торможение.

Опора 0,75 остаётся предварительным тестом. Для открытого края фактически требуются все четыре края на поверхности: это консервативнее исходного черновика, но не разрешает ставить половину стопы над пустотой. Поднятая точка подошвы не может нарушать существующий бюджет проникновения 0,002 L. Классификация использует завершённые пробы этого кадра и физическую высоту конца хорды; старая логическая высота цели не является измерением рельефа. Четыре луча — дискретное приближение, не доказательство опоры всей площади подошвы. Центр и исходные четыре луча переиспользуются из обычного пакета; дополнительные кандидаты используют фиксированные массивы и запрашиваются только после неподтверждённого исходного отпечатка. Во время этого одного кадра ожидания стопа уже отвергнута и удерживается; окончательный Blocked приходит после полного поиска. Боковые дорожки профиля переноса находят камень под краем подошвы, но не участвуют в измерении сетки лестницы. Доказанная свежими пробами непрерывная наклонная плоскость/связанный перегиб остаётся у прежнего планировщика склонов: падение за длинный шаг по склону не равно дискретному уступу. Носок на подступенке выше масштаба камней передаётся прежнему планировщику ступеней только при полном валидном отпечатке, доступной высоте и нормалях; отсутствие опоры не обходится этой передачей.

Источники и границы вывода:

| Вывод | Источники | Уверенность |
|---|---|---|
| Выбор будущих устойчивых опор до касания | [Matthis, Yates & Hayhoe 2018](https://pmc.ncbi.nlm.nih.gov/articles/PMC5937949/), [Muller et al. 2024](https://elifesciences.org/articles/91243) | высокая для наблюдаемого взгляда/опор; планирование — вывод |
| На неровной земле шаг короче и изменчивее | [Voloshina et al. 2013](https://doi.org/10.1242/jeb.081711), [авторская копия](https://rvc-repository.worktribe.com/output/1409004/biomechanics-and-energetics-of-walking-on-uneven-terrain) | высокая; эксперимент не задаёт коэффициенты UHPA |
| Бег по малым неровностям сохраняет средний шаг; регулируются контакт и вариативность, а не обязательный выбор плоской площадки | [Voloshina & Ferris 2015](https://pubmed.ncbi.nlm.nih.gov/25617451/), [Dhawale & Venkadesan 2023](https://elifesciences.org/articles/67177) | высокая для малых перепадов; не переносить на щели и камни 0,2 L |
| Щель зависит от пропорций тела и положения опорной ноги у края | [Burton 1994](https://pubmed.ncbi.nlm.nih.gov/15753067/) | высокая; универсального множителя 1,2 в статье нет |
| Фиксация стоп, ограничение разгибания и разделяющая плоскость; пружины поверхности | [UE PlantSettings](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/FootPlacementPlantSettings?application_version=5.2), [UE InterpolationSettings](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/FootPlacementInterpolationSettings?application_version=5.2) | высокая для готовых механизмов; это не планировщик щелей |

Визуальный референс: [Muller et al., Video 1](https://static-movie-usa.glencoesoftware.com/mp4/10.7554/738/64b1ccc4c8967bdf07c6aa32baf650fad270d6de/elife-91243-video1.mp4), скелет реального человека над восстановленной каменистой тропой (CC BY 4.0). Это косой вид; точное совпадение углов/тайминга с UHPA не утверждается. [GASP](https://dev.epicgames.com/documentation/en-us/unreal-engine/game-animation-sample-project-in-unreal-engine) использует Leg IK для фиксации уже заданных IK-целей; сам по себе этот узел не доказывает безопасный выбор опоры.

Числа 0,75, 35°, ±0,15/0,3 stride, ±0,1 ширины, 1,2 и 0,01 L — **гипотезы проекта**, вынесенные в начальные значения `UHPAGaitProfile`. Полупериод фильтра 0,05 с — инженерная гипотеза из уже используемой шкалы сглаживания таза, не измерение из биомеханики. При микроспуске фильтруется высота; подъём поверхности не задерживается, чтобы фильтр не погружал стопу. Отвергнутая стопа не продвигается дальше последнего проверенного отпечатка; после появления опоры перенос возобновляется с текущей позы за номинальное время шага, без сброса общей фазы. Пропавшая или слишком глубокая опора во время восстановления снова удерживает стопу. В беге на измеренной неровной опоре сохраняется существующая пружина таза и упреждение реальной посадки: исчезновение ограничения опорной ноги при отрыве иначе подбрасывает таз, а появление нового ограничения при касании резко опускает его; после выхода с рельефа сглаживание затухает с тем же профильным полупериодом. Обычный бег без этих флагов сохраняет старую кривую. Для бега исследования малых неровностей не обосновывают обязательное сокращение каждого шага или поиск самого плоского места: исходный безопасный отпечаток сохраняется. Упреждение и фильтр таза — инженерный вывод, а не предписанный статьями коэффициент; жёсткость всей ноги и податливость сустава при контакте — разные величины.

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

### Уточнение реализации, 9 ноября 2026

Ограничение бега — политика проекта: вход строго ниже −15°, выход при ≥ −12°; это **гипотезы**, а не измеренный универсальный переход человека. Уклон определяется по нормали из существующего пакетного запроса вдоль фактической скорости относительно опоры, независимо от поворота тела. На остановке решение сохраняется. Меняется режим/доля опоры без сброса фазы; скорость корня остаётся ответственностью контроллера. Порог и гистерезис находятся в инициализаторах `UHPAGaitProfile` и захватываются в settings.

Основания: [Hunter, Hendrix & Dean 2010](https://pubmed.ncbi.nlm.nih.gov/20399434/) обнаружили компромисс между энергетической выгодой расслабленного спуска и вариативностью периода шага; [Park et al. 2019](https://doi.org/10.1016/j.gaitpost.2018.11.007) — рост разгибающего момента колена при беге под уклон 9°. Эти работы обосновывают осторожную политику, но не задают наши угловые пороги.

## 5. Лестницы

Ступень распознаётся по профилю: два плато с вертикальной гранью между ними. Высота подступенка `r`, глубина проступи `d`.

- **Ритм:** одна ступень на шаг, если `r ≤ 0,45·L` и `d ≥ длина стопы × 0,7`; иначе шаг ставится на каждую ступень приставным способом (вторая нога на ту же ступень). Длина шага подгоняется под `d` (кратно), частоту задаёт скорость контроллера.
- **Подъём:** колено поднимается так, чтобы пятка прошла грань с запасом `clearance`. Посадка — на переднюю часть проступи, носок не выходит за край больше чем на `0,1·длина стопы`.
- **Спуск:** посадка носком (θ_heel = −10°), затем опора на всю стопу. Пятка свисает не больше чем на `0,25·длина стопы`.
- **Таз** идёт по сглаженной «линии лестницы» (экспонента, `τ = 0,25` с). Вертикальное покачивание на каждой ступени уменьшено вдвое.
- **Площадка** — обычная ходьба.
- **Перила и ориентация корпуса** — позже (фаза F).

### Основания и проверка оставшихся требований, 9 ноября 2026

- Приставной шаг на высоких ступенях: ведущая нога поднимается на следующую проступь, отстающая сначала присоединяется к ней; один полный цикл покрывает одну проступь. Порог `StairStepToRiseFraction = 0,45 L` — профильная **гипотеза**. Существующие станции 0,25/0,4 L сохраняются; отдельный тестовый пролёт использует 0,5 L.
- [Reid et al. 2007](https://pubmed.ncbi.nlm.nih.gov/17986909/) измерили разные нагрузки ведущей и отстающей ноги при приставном шаге; это не просто укороченный попеременный шаг. [Smutnick & Bohannon 2009](https://pubmed.ncbi.nlm.nih.gov/19892093/) сравнили ступени 20,3 и 40,6 см: высокая требует большего сгибания ведущей ноги. Их абсолютные размеры/углы не перенесены в настройки разных скелетов.
- Визуальный ориентир: [CMU, субъект 83](https://mocap.cs.cmu.edu/search.php?subjectnumber=83), [83_02 — шаг вправо/вверх](https://mocap.cs.cmu.edu/subjects/83/83_02.avi), [83_27 — лестница вперёд](https://mocap.cs.cmu.edu/subjects/83/83_27.avi). Захват 120 Гц, анимированные превью 30 кадров/с. Обзорный ракурс без видимой геометрии ступеней пригоден для качественной оценки переноса веса и отсутствия дрожания, но не для численной подгонки зазоров. [Условия CMU](https://mocap.cs.cmu.edu/faqs.php): копирование/изменение данных разрешены; исходные файлы остаются только в scratch.
- Практика движка: [Epic Foot Placement](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/FootPlacementPelvisSettings?application_version=5.2) разделяет пружинную интерполяцию таза, компенсацию движения капсулы и предел досягаемости. Здесь найденный скачок вызван запаздыванием пружины относительно ограничения новой опорной ноги; упреждение касания должно ограничивать и итоговую сглаженную позу.
- Исправления известного рельефа: у манекена на станции 5 упреждение касания ограничивает итог пружины, пока активна детекция лестницы. На станции 8 при узкой проступи центр пары учитывает разницу в одну проступь; геометрическая поправка применяется к целевой длине шага через существующий `GaitResponseSeconds`, а не накапливается каждый подшаг. На верхней площадке постоянная высота больше не означает «та же проступь»: каждая нога должна продвинуться хотя бы на одну проступь от отрыва.
- Численный предел перешагивания включителен: для сравнения двух мировых высот предусмотрен только бюджет округления `4 ε_float × max(|h|, |h_support|, L)` (два сэмпла, вычитание, произведение для предела). Номинальные 0,5 L на высоких ступенях проходят, 0,5001 L по-прежнему превышают предел; это не новый физический зазор.
- Спуск на 0,5 L отличается от спрыгивания: свежая достижимая проба одной ступени разрешается, когда контроллер уже **стоит на опоре и спускается по наклонной линии**. Горизонтальная опора перед обрывом и полёт не дают такого разрешения. Проверка требует настоящих опорных стоп и приставных касаний на всех внутренних проступях; одного возвращения корня и отсутствия проникновения недостаточно (они не обнаруживают зависшие над лестницей стопы).
- Первое касание после площадки планируется по последнему **реально наблюдавшемуся** подступенку подтверждённого пролёта: запоминаются интервал кромки, направление, верхняя/нижняя высота и глубина проступи. Посадка должна совпасть с этой нижней плоскостью в пределах одной проступи, отрыв — с верхней в локальном диапазоне длины ноги. Память не экстраполирует бесконечную лестницу за площадку и не возникает от одиночного обрыва. При переносе опоры эта статическая память не применяется.


### Площадка и новый пролёт (9 ноября 2026)

Новая станция «Лестница с площадкой»: три подступенка 0,2 L, площадка 2 L, затем три подступенка 0,3 L. Это геометрические гипотезы витрины, существующие лестницы не изменены. Подтверждённый длинный плоский участок очищает старую сетку пролёта только после фактического входа на него (обычная короткая проступь и пол перед первым подступенком — нет); следующая серия проб заново измеряет высоту и ритм. Срок годности наблюдения — один реально прошедший цикл (`age += dt × max(f, f_min)`), а не всё прошедшее время, пересчитанное по мгновенно возросшей частоте: иначе догоняющий шаг сам преждевременно стирал свою сетку. При передаче посадки от камней к лестнице свежая проба обновляет высоту и отступ носка до касания. Наклон корня над маленькой кочкой сам по себе не считается такой передачей: перепад опоры должен превышать обычный подъём стопы из профиля. Основание для проверки: [Francksen et al. 2020](https://www.sciencedirect.com/science/article/pii/S0003687020300892) — неожиданный подступенок повышает риск зацепа/неправильной постановки; намеренно воспроизводить человеческую ошибку в UHPA не нужно.

## 6. Неровная земля

- Каждая нога ставится на свою пробу (камни разной высоты); таз — от нижней опорной ноги.
- Стопа наклоняется по нормали под ней в пределах голеностопа. На остром камне (опора < 0,75) точка посадки сдвигается (п. 2).
- Тело не должно «дрожать» на мелкой неровности: высоты и нормали под ногой сглаживаются, если перепад меньше `0,01·L`.

## 6а. Стены

- Капсула контроллера не проходит сквозь стены. UHPA отвечает за то, чтобы стопа и рука не входили в геометрию у стены.
- **Стопа:** точка посадки за стеной отбрасывается (профиль пути упирается в вертикальную грань), шаг укорачивается до грани минус `0,05·L`; при упоре — стоп-шаг.
- **Руки:** мах ограничивается тем же способом, что зазор от одежды, но по пробам окружения: 2 коротких луча от плеча вперёд/назад вдоль маха (в общем пакете). Кисть не заходит за поверхность ближе `0,03·L`.
- **Опора рукой (необязательно):** при упоре в стену на скорости ≥ ходьбы ближняя рука ставится ладонью на стену на высоте груди на 0,3–0,5 с, корпус чуть отклоняется назад.

### Wall implementation reference and design (2026-11-09)

Evidence is about protective **forward falls** and slow wall press-ups; transferring the sequence to a walking wall stop is an inference, not an exact motion-capture reproduction.

| Claim | Source 1 | Source 2 | Confidence |
|---|---|---|---|
| Orient the hand before contact, then yield through elbow flexion | [Borrelli 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC8895474/) | [Chou 2009](https://pubmed.ncbi.nlm.nih.gov/19643518/) | High for sequence; wall-stop transfer inferred |
| Flat palm, fingers upward, elbow bent below/outside shoulder | [NHS wall press-up photo](https://www.nhs.uk/live-well/exercise/strength-exercises/) | [South Tees side photos/video](https://www.southtees.nhs.uk/resources/combined-press-ups/) | High for pose; these are slow exercises |
| Aperture response scales to shoulder width | [Warren & Whang 1987](https://pubmed.ncbi.nlm.nih.gov/2958586/) | [Hackney & Cinelli 2011](https://pubmed.ncbi.nlm.nih.gov/21429749/) | High; no published arm-tuck angle |
| Separate target/hint, environmental sensing and contact persistence | [Unity Two Bone IK](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.3/manual/constraints/TwoBoneIKConstraint.html) | [Epic Foot Placement](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Plugins/AnimationWarpingRuntime/FAnimNode_FootPlacement) | High for mechanism; no automatic wall-hand behavior claimed |

Chou's 24.6° neutral / 40.3° internally rotated / 3.9° externally rotated elbow flexion comes from **15 young men in a one-arm 5 cm simulated fall**. These are not upright wall-stop targets. Borrelli supports preparation and post-contact yielding, but no universal exact absorption time. [GASP](https://dev.epicgames.com/documentation/unreal-engine/game-animation-sample-project-in-unreal-engine?lang=en-US) warns that root-offset translation without collision checks can clip: motion matching alone does not provide wall clearance. [Ubisoft's IK Rig talk](https://www.gdcvault.com/play/1023279/IK-Rig-Procedural-Pose) supports skeleton-independent procedural environmental reaction.

Chosen design: horizontal probes in the existing shared batch; persistent world wall planes constrain the full four-point sole at planning and final output, and constrain the hand after the actual shoulder transform. The controller continues to own the root. A once-per-host actual velocity loss into a reachable wall starts a single world-fixed near-palm brace; occupied hands, crawl, airborne jumps, mantle and vault retain their limb ownership. No gait phase reset.

Alternatives considered: lowering all arm swing globally loses the unaffected arm's counterbalance; foot-only downward terrain profiles cannot observe a tall vertical face. Local plane constraints preserve the ordinary gait away from observed walls. Runtime always emits a pose.

Profile hypotheses (all exposed in `UHPAGaitProfile` initializers): foot margin 0.05 L; free-hand margin 0.03 L plus measured palm depth; brace planted contact 0.4 s plus 0.08 s reach and 0.12 s return; minimum incoming Froude 0.15 (normal station walk 0.20, slow Watcher 0.072); backward lean 4°. Brace target is half a measured upper-arm length below the shoulder; all distances scale with the rig. The corridor is 1.4 measured shoulder widths; close pass starts 0.15 L from shoulder. Additional profile controls: wall reachable within 0.9 arm reach; low probe 0.8 arm reach below shoulder; side lookahead at least 0.5 L and at least one measured arm reach. Root-cardinal, ahead/behind-side and shoulder-origin front/back/side rays total at most 30 per body; registered owners and fixed slot arrays are reused. The neutral outboard hand envelope determines the wall-side sagittal swing scale; it follows the existing gait velocity response time without changing phase. Full contact uses calibrated palm depth and a world-fixed point; the palm-normal/thumb frame makes fingers point upward. Plane projection is bounded and repeated for oblique corners. These are engineering settings, not published constants. Final measured results belong in [the phase-B note](../notes/phase-b-terrain.md).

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


### Obstacle station performance pass — 9 November 2026

Technique: **curve-driven foot locking, cached swing geometry, bounded per-foot terrain corrections**. Follow the working grounding paths in [ALS Community foot IK](https://github.com/ShadowfallStudios/ALS-Community/blob/main/Source/ALSV4_CPP/Private/Character/Animation/ALSCharacterAnimInstance.cpp#L293-L486), [ALS Refactored foot locking](https://github.com/Sixze/ALS-Refactored/blob/main/Source/ALS/Private/AlsAnimationInstance.cpp#L1172-L1377), and the [Final IK Grounder manual](https://www.root-motion.com/finalikdox/html/page9.html). ALS traces once downward per enabled foot, interpolates offsets, and drives contact locking with curves. Grounder documents one ray per foot plus a root ray at fastest quality, and additional capsule/sphere casts at best quality. Neither source performs a full swing-trajectory candidate search in its grounding update. [Epic's Game Animation Sample](https://dev.epicgames.com/documentation/en-us/unreal-engine/game-animation-sample-project-in-unreal-engine) uses mocap/Motion Matching and Leg IK; its documentation does not establish a specific curb scan algorithm or trace count. These source claims were independently checked.

UHPA's engineering adaptation is to lock the accepted crossing landing, retain bounded support projection for a preparatory landing, cache the swept horizontal sole envelope on flat contact planes, and cache the verified three-section/eight-samples-per-section arc-length curve. Time advances through that curve without rebuilding its geometry. Changed chord, obstacle bounds/height, sole envelope or clearance invalidate the curve. Rotation, direction, selected roll profile, backward weight, pivots and liftoff correction invalidate the swept envelope; nonhorizontal contact normals bypass that cache. Baked rig geometry is immutable for a source; changing settings invalidates its envelope. When geometry already proves a preparatory step is needed, discard no CPU on far-landing candidates whose results cannot be used. The existing late landing, support reach, inner knee workspace, ankle and whole-sole clearance guards remain authoritative. The frame loop always produces a pose.

Deviations and reasons:

- ALS/Grounder modify an existing animation; UHPA synthesizes it. A simple raised apex alone cannot preserve the accepted whole-sole near/top/far clearance of broad obstacles. Retain the spatial curve and its lead/trail timing, caching its arc-length table instead of replacing it with an unvalidated parabola. The original sample count is a computation budget, not a new tuning value.
- Forward batched lookahead and conservative edge refinement establish both faces and safe floor beyond the obstacle. Downward foot traces alone cannot prove isolated-obstacle crossing or distinguish a high blocker. The high-face/landing/support guards remain active; no independent Physics calls are introduced.
- Human evidence supports broad/later lead elevation and earlier trail elevation ([Hofmann & Dürr, Fig. 2](https://pmc.ncbi.nlm.nih.gov/articles/PMC9510118/)). [Patla & Greig 2006](https://pubmed.ncbi.nlm.nih.gov/16413969/) also establishes ongoing visual regulation during approach. Per-step caching is an engineering budget decision, not a claim that human control is entirely open-loop. The downloaded publisher figure was opened and compared with side/rear films; no new biomechanical constants are inferred from it.
- Coarse [Burst function-pointer calls](https://docs.unity3d.com/Packages/com.unity.burst@1.8/manual/csharp-function-pointers.html) keep the complete landing/sweep/ankle loops native from the editor's Mono host. Delegates are cached and synchronously warmed during source construction. Keep ordinary gait and vault host recapture on their established paths; compiling the entire gait update would bypass the vault's intentional host-math recapture.
- The default showcase ticks all stations. Profiling identified vault trajectory validation during obstacle viewing, so this pass also removes unrelated mantle data from vault candidate rollback/validation copies. Rollback preserves both fields actually changed by capture (Vault and Jump). Flight validation reads only the compact vault plan. The managed numerical-threshold fallback retains host candidate capture but dispatches its full flight-validation loops through Burst too; its previous Mono trajectory loop could hitch while the user watched another station. No mantle behavior/files are changed.

A trial that froze preparatory landings too was rejected: it changed mannequin support timing and violated the existing ankle/sole assertions. Reverting that single behavior change restored all-rig clearance; optimization retains the established preparation behavior. Fully removing its online support projection would require a new validated controller/animation contract. Forward batched scans remain bounded at the existing count; this pass caches swing geometry rather than assuming ALS downward grounding traces can establish both obstacle faces.

The additional measured showcase hitch was native vault planning, not the curb actor alone. `VaultContactLimits` recomputed `q · identity · inverse(q)` even when the requested angular correction was zero. Floating-point drift prevented fixed-point termination. Skip that mathematical identity; stop repeated contact passes only on bit-identical position/rotation; skip a boosted candidate only when its speed is bit-identical to its previous failed boost. Candidate order, trajectory grid, physical thresholds and host recapture remain. The `VaultFlightDispatchTests` regression compares actual accepted/rejected plans against the managed validator; a generic-foot footprint test prevents large tables returning to its six nested copies.

Curves live in two root gait fields, rather than in the generic foot shared with four crawl contacts. Final foundation gait state is 9,248 bytes; with the exact supplied mantle WIP it is 12,776 bytes. Public State/Output views return by readonly reference; hosts bind a reference when they need live state and take a value only for snapshots. Vault rollback saves only Vault+Jump, and trajectory validation borrows only the compact vault plan. This avoids Unity Mono ARM64's [10,000-byte outgoing value-copy limit](https://github.com/Unity-Technologies/mono/blob/unity-main/mono/mini/memory-access.c#L23); no whole-gait size cap is imposed on mantle's legitimate growth.

Research cross-check:

| Claim | Source 1 | Source 2 | Confidence |
| --- | --- | --- | --- |
| Cheap grounding uses bounded per-foot traces and smoothed offsets rather than a trajectory-candidate search | [ALS implementation](https://github.com/ShadowfallStudios/ALS-Community/blob/main/Source/ALSV4_CPP/Private/Character/Animation/ALSCharacterAnimInstance.cpp#L293-L486) | [Final IK Grounder](https://www.root-motion.com/finalikdox/html/page9.html) | High, for grounding; not proof of a complete curb step-over solver |
| Obstacle dimensions affect approach/crossing trajectories | [Patla & Rietdyk 1993](https://www.sciencedirect.com/science/article/pii/096663629390042Y) | [Hofmann & Dürr 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC9510118/) | High |
| Approach still uses online visual regulation | [Patla & Greig 2006](https://pubmed.ncbi.nlm.nih.gov/16413969/) | [2018 virtual-obstacle experiment](https://pmc.ncbi.nlm.nih.gov/articles/PMC6139439/) | High; caching is engineering, not an open-loop biological claim |

**Editor protocol (verified 10 November).** Unity 6000.5.10f1, Mono host, Burst enabled, non-batch graphical Editor PlayMode, default 14 Watchers/all stations active. Each setup has 3,600 real yielded frames with fixed 60 Hz director ticks; table excludes the first 60 ticks. Record total director Stopwatch time, yielded-frame intervals, and station markers around terrain collection plus gait/graph evaluation. Final runs also record Darwin thread CPU time (`CLOCK_THREAD_CPUTIME_ID`,16) around the director tick. Film/export occurs in a separate test and is excluded from timing. The supplied mantle patch was applied and reversed exactly for each comparison; none of it is committed. Consecutive captures share a machine with other editors, so absolute before/after ratios include load variation; the per-station and fixed-point evidence identify the code work.

| Setup | Mean tick, before → after ms | p99 tick, before → after ms | Maximum tick, before → after ms | Maximum yielded interval, before → after ms |
| --- | ---: | ---: | ---: | ---: |
| Foundation | 6.889 → 4.129 | 27.759 → 11.636 | 176.964 → 20.096 | 276.018 → 22.446 |
| Foundation + supplied mantle WIP | 13.451 → 4.460 | 75.470 → 10.852 | 193.939 → 27.458 | 211.248 → 95.796 |

Curb window = first forward pass, root between−7L and−5L. Station cost includes collection and gait/graph evaluation; shared batch scheduling and root-controller work remain in the total director timing.

| Setup | Curb station mean / max, before → after ms | Clear-walking station mean / max after ms |
| --- | ---: | ---: |
| Foundation | 0.991/2.727 → 0.313/0.400 | 0.274/0.348 |
| With mantle WIP | 2.263/5.374 → 0.364/0.498 | 0.296/0.393 |

Final maximum thread CPU: 19.918 ms foundation,25.378 ms with WIP. Foundation has no post-warmup tick above 25 ms; WIP has one of 3,540, at 27.458 ms. Thus the approximate25 ms goal is approached with WIP, but a strict 25 ms cap is not demonstrated. Its95.796 ms editor interval occurs at frame 3400 with only 13.836 ms inside the measured UHPA tick (6.387 ms thread CPU); no claim that global editor/UI/render stalls are eliminated. The final vault planning maximum is15.624/21.018 ms (foundation/WIP), down from an intermediate48.807 ms planning spike before the identity/fixed-point optimization. No host fallback was identified from the diagnostic plan-count recorder; its native dispatch is verified by the separate native/managed regression rather than claimed as the measured primary cause.

An isolated Mono access benchmark on the final state layouts,10,000 calls marked NoInlining: foundation snapshot2.544 ms vs readonly0.058 ms; WIP3.821 ms vs0.042 ms. These emulate the old by-value getter on the final layout, not a separate historical frame benchmark. Copies were secondary to repeated geometry/IK work; no claim that copies alone caused the hitch.

**Visual comparison.** Opened Hofmann/Dürr Fig. 2 and 60 fps Watcher side/rear PNGs after each implementation iteration. Final 15 fps sheets preserve broad/later lead clearance and earlier trailing-foot lift; no new visible knee flips, snaps or turn-back toggling. The existing brief root wait at the support bound is retained. This is qualitative similarity, not fitted mocap; the tall-box abduction remains cautious. First 450 final-frame samples retain zero resets/nonfinite outputs, with minimum evaluated sole−0.0000153L (foundation) /−0.0000145L (WIP). Final all-rig acceptance is reported in terrain notes after the strict suites.

Local scratch root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/obstacle-perf/`. Final curb sheets: `final-opt-foundation/curb-{side,rear}-15 fps.png`, `final-opt-mantle/curb-{side,rear}-15 fps.png`; raw60 fps PNGs/metrics are in each `film/`. All four obstacle side/rear sheets (same obstacle code, before only the later vault arithmetic optimization) are `final-foundation-editor/{curb,log,box,wide}-{side,rear}-15 fps.png`. Baseline sheets: `baseline-detail/{side,rear}-curb-15 fps.png`. Reference: `research/hofmann-durr-2022-figure2.png`. Timelines: `baseline-{foundation,mantle}-editor/perf.txt.csv`, `final-opt-{foundation,mantle}/perf.txt.csv`; exact aggregate definitions/results in `performance-summary.json` and `summarize_perf.py`. Recording tools were archived under `recording-tools-final-20261110-0010` and removed from Assets before final suites. Diagnostic captures permit unrelated Unity Vivox403 log errors; strict acceptance suites run in fresh processes without log-ignore flags.

All numeric clearance, height and timing settings remain the existing profile hypotheses. No mantle files, scenes or profile initializers are changed by this performance pass.



**Final strict verification (10 November).** Film tools and diagnostic station markers were removed before the suites. UHPA EditMode **617/617**; all four UHPA PlayMode assemblies **308/309**. The sole failure is the user-listed `CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds` zombie knee/shin floor support. The previously known station 5 mannequin hips test passed this run. Native dispatch tests validate an accepted low-hurdle plan, a deliberately intersecting plan and an empty crossing interval against managed math; allocation/Burst checks pass. The default Watcher curb test reused the curve on **74/74** invariant consecutive-frame pairs and crossed with both evaluated feet. No thresholds or acceptance assertions were loosened.

| Final evaluated obstacle measurement (rounded) | Watcher | Mannequin | Slow Watcher |
| --- | ---: | ---: | ---: |
| Minimum sole / L | −0.00002 | −0.00001 | −0.00002 |
| Ankle range, degrees | −49.38…43.52 | −49.00…41.99 | −49.00…42.86 |
| Maximum knee-direction change, degrees/frame | 26.31 | 24.62 | 21.02 |

All three rigs finish walk/slow/run obstacle passes and stop at both high ends. Vault regression retains **18/18** crossings, no misses/resets/nonfinite outputs, zero printed wall penetration, high approach speed ratios .8906/.8501/.8907, middle minimum .9999, no low palm contact, and hips acceleration 18.2/17.3/11.6 g. Evidence: `/private/tmp/obstacle-final-edit.xml`, `/private/tmp/obstacle-final-play.xml` and matching logs; these local artifacts are deliberately untracked. The supplied mantle WIP and temporary bootstrap were removed after verification. No standalone build, exact mocap fit or strict global editor frame cap is claimed.

## Foundation integration — 9 November 2026

The integration retains the established planted-foot locking/reach/interpolation approach documented by [Epic FootPlacement PlantSettings](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/FootPlacementPlantSettings?application_version=5.2) and [InterpolationSettings](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/FootPlacementInterpolationSettings?application_version=5.2). Human reference remains stable individual footholds on rough terrain ([Muller et al. 2024](https://elifesciences.org/articles/91243)) and proportion-dependent gap crossing ([Burton 1994](https://pubmed.ncbi.nlm.nih.gov/15753067/)). No new planner or numeric tuning is introduced by this merge. The inherited nine local candidates and 1.2-stride limit are project hypotheses, not an algorithm claimed to ship in UE; this is the retained deviation from the engine's animation-driven placement, because UHPA generates its own gait.

| Integration reference claim | Source 1 | Source 2 | Confidence |
| --- | --- | --- | --- |
| Planted locks and measured extension bounds are established engine controls | [UE PlantSettings](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/FootPlacementPlantSettings?application_version=5.2) | [UE LockType](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/FootPlacementLockType?application_version=5.2) | High; not a source for UHPA tuning |
| Rough walking selects individual footholds and flatter routes | [Muller 2024](https://elifesciences.org/articles/91243) | [Matthis 2018](https://pmc.ncbi.nlm.nih.gov/articles/PMC5937949/) | High for observations, not this procedural algorithm |
| Gap crossing depends on actor/layout scale and support-foot position | [Burton abstract](https://pubmed.ncbi.nlm.nih.gov/15753067/) | [Publisher record](https://www.tandfonline.com/doi/full/10.1080/00222895.1994.9941669) | High; both records describe one experiment, not 1.2-stride tuning |

Landing ownership/order is deliberate: (1) existing reach and isolated-obstacle protection/stop plane; (2) measured foothold selection for other landings; (3) wall separating-plane validation; (4) small height/normal filtering, with rising support never filtered below its surface. A confirmed isolated span owns its far-side footprint and bypasses generic foothold replacement. Isolation requires the sampled floor through a reserved longitudinal landing run beyond the conservative far edge to remain on the supporting plane. That run is the measured sole span plus twice the existing obstacle clearance, reusing foundation `ObstacleSoleExtents`. The original sixteen obstacle sample positions remain unchanged; two additional floor-tail samples per foot prove the landing run without coarsening edge detection. No new tuning values are added. A first return sample alone was insufficient: caching that span could hide the next rock just outside the horizon. This is an engineering inference derived from measured sole geometry, not a rule quoted from UE or biomechanics. It is a conservative admission proof for the existing obstacle reducer, not a new search/planner, and does not prove unsampled lateral support. UE's documented separating plane separates the two feet; applying environment wall planes is UHPA's existing collision constraint. The isolated-obstacle representation has a single height across the sole. The sampled top normal bounds the lateral height variation over the measured footprint relative to the support plane; variation exceeding the existing 0.002 L sole-clearance budget rejects this representation and leaves the surface to measured foothold selection. The same clearance budget validates the far-floor plane across both measured sole axes: absolute centre-height error plus the maximum relative-plane rise over measured half-width/half-length must fit the budget. This applies to the first return and every sampled floor point through the reserved landing endpoint. Raised obstacle tops retain the foundation longitudinal height-profile treatment, so curved transverse logs are not rejected as pitched landing floors. A recorded running regression had a return sample only 0.00145 m above floor, but its longitudinal normal slope rose beyond the reserved sole budget; height-only validation cached a false flat landing. This conservative representation check is an engineering inference, not a quoted engine/biomechanics rule or a new planner. It avoids both overwriting a stable tilted-stone landing with an obstacle preparation step and underestimating a stone beneath the sole edge. Flat curbs, transverse logs and boxes retain the foundation planner; no obstacle-internal ownership policy changes remain. A wall correction that would move a measured candidate off its sampled footprint rejects it for a fresh search, rather than inventing support at the corrected location. Existing stair/recovery timing, obstacle toe-up and vault approach policy remain independent.

One public blittable `UHPATerrainFeedback` carries all host advice. Existing obstacle blockage takes priority; completed failed support searches (including an unsteppable wide gap) use `NoSupport`, with the queried target as Point and no suggested traversal. Pending searches do not claim a blockage. No separate `TerrainBlocked` state or duplicate enum remains.

Batch capacity adds the obstacle scans and face ray to the foothold probes: `2*(1+8+4+16) + 2*CrawlSlotsPerSide + 2 + 80 + 32 + 4`. The 80 alternative casts reuse original centre/sole slots; 32 side-profile casts widen clearance without changing centre-height stair perception. The four tail casts run on initial obstacle scans, not refinement. Total capacity is 188 probes per body, an increase of 116 over foundation. All runtime collision evidence remains in the shared batch.

Showcase one-based stations 13/14 remain walls/obstacles. Stations 15/16/17 append rocks, gaps/edges and landing stairs, on the free northern row at x=-S/0/+S, z=4S. There are 17 default Watchers or 51 actors in the three-body tests. Source-branch film labels s12/s13/s14 correspond to merged indices14/15/16.

### Merged verification (10 November 2026)

Final candidate13 focused verification passes: strict three-body obstacle replay, running test and diagnostic film **3/3**; six-station Watcher film plus all uneven-terrain showcase tests **4/4**. Final full EditMode **674/674** (`run01/edit-final13.xml`). The permanent obstacle test retains its original 180 s deadline and unchanged physical assertions. Final all-four-assembly PlayMode **310/311** (`run01/play-final13.xml`, 693.05 s): only the declared zombie crawl knee/shin support failure remains (−0.00259016 m versus −0.00138985 m limit, frame 90). Main terrain including station-5 mannequin hips, half-leg stairs, obstacles, walls, vault and all uneven tests pass; no new failures. Recording tools were removed before the full suites; the temporary relay bootstrap and generated outputs were removed afterward.

New height gates reuse foundation's inclusive `StepExceedsHeightLimit` on actual world heights. This fixes a false half-leg stair rejection: measured 0.452460766 m versus nominal 0.452460468 m, a 0.000000298 m rounding difference already accepted by foundation. Six boundary regressions still reject 0.5001 L; no physical limit or recovery timing was relaxed. Focused half-leg descent passes for all three bodies with 14 plants each and no sole penetration in printed precision.

| Watcher measurement | Source final | Merged13 |
| --- | ---: | ---: |
| Rocks evaluated minimum, matched first 30 s (L) | −0.00000075 | −0.00000075 |
| Rocks rendered minimum, matched first 30 s (L) | −0.00000768 | −0.00000658 |
| Obstacle knee-direction peak (degrees/frame) | 26.09 | 26.31 |
| Obstacle ankle range (degrees) | −49.00…43.93 | −49.39…43.51 |

All 28,800 non-timing metric rows and 32 generated Watcher contact sheets match candidate10 exactly; the final fix changes the mannequin running case. Running mannequin rendered minimum improves from −0.05159893 L to −0.000005812786 L over the same 720 frames, with zero resets/nonfinite inputs. Side/rear 20 fps sheets of frames 570–657 show the formerly embedded forefoot clearing the rock without changing the running sequence. The extended 80 s Watcher recording has zero resets/nonfinite inputs across all six stations. Obstacle rendered sole minimum is −0.00001700 L; rocks reach −0.00112858 L late in the extended route, within the unchanged 0.003 L test tolerance. The latter has no matched 80 s source baseline. Initial rejected merge01 rocks reached −0.11448 L evaluated/−0.10702 L rendered; these were integration failures, not a historical foundation baseline. Final 17-Watcher `director.Tick` median/p99/max **6.42/16.99/52.68 ms**, maximum allocation **0 B**; rendering/PNG excluded and concurrent-machine load uncontrolled. No whole-rendered-frame performance guarantee is claimed.

All six side/rear contiguous 20 fps details and route summaries were opened against the requested source sheets; late obstacle return windows were inspected separately. Rocks retain upright alternating contacts; gaps/landing stairs retain their source sequence; vault split-hurdle, wall palm stop and obstacle lead/trail clearance remain. The previously failing obstacle return step now has a 19.79° knee-direction change rather than a visible pop. Obstacle approach phase differs slightly and the tallest-box crossing remains deliberately cautious; this is a source-motion comparison, not fitted human mocap. Overview confirms separate northern station footprints and no backing floor under gaps.

Local artifact root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/terrain-merge/`. Final sheets are `film13/sheets/s12`…`s17-{side,rear}-{summary,detail20fps}.png`, with extra `s14-{side,rear}-late-{f3536,return-box,wide-return}20fps.png`. Metrics: `film13/sheets/metrics-summary.json` and `obstacle-joints-summary.json`; half-leg diagnostic: `high-trace08/mannequin-side-20fps.png`. Running comparison: `run-trace10/before-side20fps.png` and `run-trace13/after-{side,rear}20fps.png`. Recordings and generated test content are excluded from git.

Limitations: single-height validation conservatively delegates tilted/nonuniform terrain to footholds; sampled support does not prove continuous full-mesh collision on arbitrary concave/moving geometry. No exact human timing fit or user visual acceptance is claimed. The parallel obstacle-performance branch is not merged; a later cached scan must retain the calibrated-width/deviation admission checks, original sixteen edge samples and additional landing-run tail evidence. Obstacle planner internals are unchanged by this integration.
