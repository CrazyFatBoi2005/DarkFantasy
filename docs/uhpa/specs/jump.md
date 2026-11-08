# UHPA: прыжок (спецификация, 8 ноября 2026)

Прыжок выполняет контроллер игрока: он владеет корнем, гравитацией и траекторией. UHPA рисует тело: присед, толчок, полёт, приземление с амортизацией и восстановление шагами. Это слой поверх походки, а не отдельный режим. Все величины — доли длины ноги `L` (`MinimumLegReach`) или роста, без метров в коде.

## Решения пользователя (8 ноября)

- Прыжок = анимация прыжка контроллера, а не автоматическое перепрыгивание и не только спрыгивание.
- **Короткая задержка толчка:** контроллер ждёт `JumpTakeoffSeconds` (по умолчанию 0,12 с, настройка профиля; 0 = мгновенно), UHPA за это время показывает присед. Реальный присед длится 0,5–0,9 с — для игры слишком медленно.
- **С разбега — толчок одной ногой** (опорной в текущем шаге), с места — двумя.

## Фазы

`Земля → Присед → Толчок → Подъём → Верх → Падение → Приземление → Восстановление → Земля`

| Переход | Чем управляется |
|---|---|
| Земля → Присед | событие хоста `JumpRequested` |
| Присед → Толчок | истекла `JumpTakeoffSeconds` или хост раньше прислал `Grounded = 0` |
| Подъём → Верх → Падение | знак вертикальной скорости, плавно |
| Падение → Приземление | время до земли (от хоста) меньше окна подготовки ног; жёстко — `Grounded = 1` |
| Приземление → Восстановление | пройден пик амортизации |
| Восстановление → Земля | доставлены шаги доводки (`SettleSteps`) |

Сход с края без кнопки сразу даёт фазу «Падение». Если контроллер не оторвался за время приседа, присед плавно снимается пружиной таза.

## Позы и числа

| Что | Значение | Источник |
|---|---|---|
| Присед: колено | ≈ 90°; таз ниже на 0,2–0,3 L | Sánchez-Sixto и др. 2018 (самовыбранная глубина ≈ 88–90°); доля L — геометрия |
| Руки | на приседе назад, на толчке вперёд-вверх | Lees и др. 2004: мах рук +10–15 % высоты |
| Полёт | колени подтягиваются к верхней точке (≈ 0,1 L) | гипотеза |
| Перед касанием | ноги почти прямые, колено 14–25° | биплоскостная флюороскопия (PubMed 21509113): 13,9° в момент касания |
| Амортизация: глубина таза d | от 0,05 L (шаг с бордюра) до 0,3–0,45 L (падение со скоростью √(2gL)), не глубже предела колена | DeVita и Skelly 1992: мягкое приземление 117°, жёсткое 77° |
| Амортизация: время | t = 2d / v, торможение a = v² / 2d — из физики, не подбирается | — |
| Корпус | вперёд на приседе и при приземлении | гипотеза |

## Что передаёт хост

- `JumpRequested` (событие), `Grounded` (уже есть), вертикальная скорость.
- Предсказанная точка и время приземления (хост знает свою гравитацию и управление в воздухе; UHPA гравитацию не предполагает).
- Пробы поверхности под точкой приземления (те же пробы пятки, носка и краёв подошвы).

## Предложения (не решено, по умолчанию)

- Жёсткое приземление выше скорости `√(2g·0,9L)` передаётся физическому падению фазы C — пока не делаем, только амортизация.
- Стиль приземления (мягкий или жёсткий) — настройка профиля героя.

## Интеграция

- Проверка сброса при скачке корня (`GaitCycle`, `RootJumpFraction`) в воздухе не действует.
- В воздухе фаза шага замирает, обе стопы отрываются; при приземлении — шаги доводки.
- Присед и амортизация — вторая критически демпфированная пружина таза (`GaitPose`), предел опускания таза расширяется на время прыжка.
- Витрина: станция прыжка (с места, с разбега, со ступеньки вниз) и тесты: нет сбросов походки, подошва не уходит в пол, колено при приземлении в пределе.


## Reference-quality pass — 8 November 2026

Research preceded the pose changes. Videos were downloaded at no more than 720p for analysis only; nothing downloaded was executed, and no login or consent action was used. Timing below is **presentation time observed in frames**, not extracted mocap curves. Camera perspective, edit timing, and repeated video frames limit precision.

### Selected standing reference

[MoCap Online / Motus Digital: Mobility](https://www.youtube.com/watch?v=CEP-UXbXjN4), published 20 November 2014. The [publisher's product page](https://mocaponline.com/products/mobility) identifies the pack as mocap and includes standing jumps. This is the permitted reputable mocap fallback, not Epic footage or motion matching.

The complete stationary bilateral jump at **30.2–32.4s** clears a cylinder moving toward the character. No approach run; preparation and recovery are visible from the side. Download: `mocaponline-20261109/source.mp4` (1280×720, 30fps). Inspected native-30fps sheets: `standing-29s-30fps-01.png` through `03.png` in that directory. Each is 6×6, starting at 29.0, 30.2 and 31.4s; the last contains 33 real frames. A brightness/gamma adjustment aids visibility without retiming or changing geometry.

| Event | Video time | Measured interpretation |
|---|---:|---|
| Countermovement starts | ~30.27s ±0.05s | Trunk/head lower, knees bend |
| Low point | ~30.70–30.80s | Arms start forward while hips reverse |
| Late propulsion | ~30.83–30.93s | Knee/hip extension and heel rise before flight |
| Toe-off | ~30.95s ±0.03s | Both feet leave after extension |
| Largest tuck | ~31.30–31.40s | Knees fold; arms sweep down/back |
| First contact | ~31.60s ±0.03s | Toes down, then heel settles |
| Maximum absorption | ~31.77–31.83s | Knee and trunk flexion after contact |
| Near-idle recovery | ~32.30–32.40s | Returns upright without another bounce |

Derived intervals: preparation ~0.68s, lowering ~0.43–0.53s, propulsion ~0.15–0.25s, flight ~0.65s, absorption ~0.17–0.23s, contact-to-recovery ~0.7–0.8s. The clip does not justify a full-depth countermovement in 0.12s.

Approximate projected geometry: rest hip/knee/ankle centers give a visible leg length of 165–180px; the apex hip-to-ankle vertical span is ~130px, suggesting **0.2–0.3L shortening**. Crouch hip drop is ~45px, about 0.25L. These are low-to-medium-confidence silhouette estimates; armour and perspective prevent calibrated joint measurements.

### Selected running reference

[Epic: Game Animation Sample Walkthrough | Inside Unreal](https://www.youtube.com/watch?v=mhVp_cC9MLc&t=790), 13 June 2024, corroborated by the [official event announcement](https://forums.unrealengine.com/t/inside-unreal-game-animation-sample-walkthrough/1898025).

The **13:11–13:13** action is the requested GASP kind: rear three-quarter camera, grid floor, single-leg running takeoff, asymmetric flight, landing into the next stride. Download: `epic-54-walkthrough-20261109/jumps-13m00.mp4` (bounded source 13:00–13:45, 1280×720, 60fps stream). Inspected 20fps sheets `run-jump-13m10p5-20fps-01.png` and `02.png`: 5×6, first starts 13:10.50, second 13:12.00, 52 frames total. Also inspected 60fps boundary sheets `run-takeoff-13m11-60fps.png` and `run-land-13m12-60fps.png` (6×5). Some source frames repeat.

| Event | Video time | Measured interpretation |
|---|---:|---|
| Last approach/support | ~13:10.9–13:11.2 | Support is partly hidden; precise stance time uncertain |
| Clearly airborne | by ~13:11.23–13:11.30 | One knee drives up, other leg trails |
| Broad split / opposite arm drive | ~13:11.45–13:11.80 | No simultaneous bilateral overhead hold |
| Landing leg unfolds | ~13:11.90–13:12.15 | One foot reaches down during descent |
| Contact | ~13:12.15 ±0.05s | Oblique view obscures exact toe contact |
| Deepest visible absorption | ~13:12.30 ±0.05s | Trunk and knee flex after contact |
| Following stride | ~13:12.40–13:12.60 | Forward motion continues |

Derived intervals: flight ~0.9s, absorption ~0.15s, contact-to-next-stride ~0.25–0.45s. Do not infer gravity or jump height from the recording. At 13:11.55, projected leg offsets are appreciably wider than the inherited ±0.25L pose, but foreshortening makes precise sagittal proportions unreliable. The implemented ±0.5L is a conservative design interpretation, bounded by measured chain reach, not a recovered mocap coordinate.

### Other references inspected

- User clip: `/Users/mike/Downloads/animation-samples-launch-header-01-3017858c41a0.mp4`, 1920×1080, 60fps, 8.6s. Its initial jump starts already airborne; the running jump is visible around 4.37–5.70s, with absorption ~0.12–0.17s before an edit at ~5.90s hides recovery. The supplied filename/user establishes its association with the launch montage; no direct CDN provenance URL was recovered. Inspected 20/60fps sheets remain in `research-new/`.
- [Epic launch showcase](https://www.youtube.com/watch?v=4ag7fSlEeKA): `epic-54-showcase-20261109/source.mp4`, 720p60; montage cuts prevent a complete standing benchmark.
- [GASP 5.5 Updates](https://www.youtube.com/watch?v=3RlnclPo-3U): bounded 14:35–15:50 clip in `epic-55-20261109/`; running/platform traversal, no clean complete standing jump selected.
- [Unreal Fest 2024: Motion Matching and GASP in UE5.4](https://www.youtube.com/watch?v=tNw9lD2PW3U): bounded 7:30–8:00 clip in `epic-fest-2024-20261109/`. The suspected stationary action was braking, so it was rejected as a standing reference.
- [Epic's project page](https://www.unrealengine.com/blog/game-animation-sample) supports the mocap/motion-matching provenance and jumping/traversal coverage. A challenged shell page was not bypassed; public videos and the web reader sufficed.

No complete standing jump was identified in the inspected Epic segments. The selected mocap fallback is explicit rather than mislabeling an edited or running action.

### Biomechanics and confidence

An independent research verifier checked the primary tables and these task distinctions.

| Principle | Source 1 | Source 2 | Confidence |
|---|---|---|---|
| Standing lowering precedes propulsion | [CMJ experiment](https://pmc.ncbi.nlm.nih.gov/articles/PMC11208864/) | [Standing footage](https://www.youtube.com/watch?v=CEP-UXbXjN4) | High for order; source timings remain task-specific |
| Running loading is brief and asymmetric | [Single-leg basketball jumps](https://pmc.ncbi.nlm.nih.gov/articles/PMC4234967/) | [Epic running footage](https://www.youtube.com/watch?v=mhVp_cC9MLc&t=790) | High for pattern; low for exact 3D proportions from video |
| Flexion develops after contact | [Heebner et al.](https://pmc.ncbi.nlm.nih.gov/articles/PMC5763249/) | [Standing footage](https://www.youtube.com/watch?v=CEP-UXbXjN4) | High; landing task changes magnitude |
| Arms transfer energy during propulsion | [Lees et al.](https://pubmed.ncbi.nlm.nih.gov/15519601/) | [Arm-swing study](https://pubmed.ncbi.nlm.nih.gov/16368613/) | High for principle, not exact 45°/120° targets |
| Forward trunk motion aids absorption | [Trunk-flexion experiment](https://pmc.ncbi.nlm.nih.gov/articles/PMC2657019/) | [Epic landing footage](https://www.youtube.com/watch?v=mhVp_cC9MLc&t=790) | High for direction, not a universal lean angle |

Verified numerical anchors:

- CMJ study: 10 men, mean H=1.81m, hands-on-hips maximal jumps; self-selected depth 0.364m, lowering 0.701s, propulsion 0.301s. Derived depth/H=0.201; lowering/total=0.700. These are not game input-delay prescriptions.
- [Hollville et al.](https://www.frontiersin.org/journals/physiology/articles/10.3389/fphys.2020.00917/full): extension starts proximally, hip at propulsion onset, knee ~15%, ankle ~33% through propulsion. The reported 55–56° plantarflexion is angular excursion, not absolute toe pitch; avoid the inconsistent duration-unit table.
- Running basketball study: dominant-leg approach ~7.925m/s, support 0.233s, lowering 0.054s, rise 0.179s; lowering/support=0.232. Included knee angle 139.2° corresponds to ~40.8° flexion.
- Heebner: bilateral 0.762m drop, knee 21.63° at contact → 91.50° peak, time to peak 0.23s, initial anatomical plantarflexion 21.25°. Forward **two-foot takeoff to single-leg landing**: knee 15.10° → 57.76°, peak 0.18s, plantarflexion 22.53°. This was not running takeoff. The table's time-unit label is erroneous; methods specify elapsed seconds.
- [Landing-strategy comparison](https://pmc.ncbi.nlm.nih.gov/articles/PMC4657414/): recreational participants mostly used forefoot→heel, whereas traceurs mostly avoided heel contact. This supports a strategy, not a universal heel-settle time. PMID10331892 instead compares heel→toe and forefoot-only and must not be cited as evidence for forefoot→heel.
- [Linthorne's jump-angle study](https://bura.brunel.ac.uk/handle/2438/544): takeoff angle depends on speed and task. For this ballistic host, derive `atan2(sqrt(2gh), horizontalSpeed)` from h and g rather than borrowing an athletic long-jump angle.

## Implementation design and constraints

The accepted 0.12-second controller delay and showcase heights (standing 0.45L, running 0.5L) remain. Neither reference supports a full human countermovement within that delay. The design preserves responsiveness and improves phase order; it does **not** claim human acceleration or exact mocap equivalence.

Alternatives considered: (1) lengthen the controller delay to the observed ~0.68s, which conflicts with the accepted response; (2) retain the old loading-until-air spring and change only poses, which leaves the main causal error; (3) reverse the pelvis target before launch, retain continuous springs, and use host trajectory time for leg transfer. Implement (3).

- Standing/running compression fractions derive from the verified .701/(.701+.301) and .054/.233 ratios. They select when the spring target reverses, not the exact minimum-pelvis timestamp. The spring response limits actual countermovement depth in the short input window.
- Standing apex lift 0.25L is the midpoint of the approximate 0.2–0.3L side-reference shortening. Running drive-leg lift remains twice standing lift; split grows to 0.5L per foot as a conservative silhouette interpretation of the oblique Epic reference. These are profile proportions, not calibrated 3D measurements.
- Root ascent time (latched launch speed / gravity) governs foot release and minimum precontact extension time. The host still owns root motion, height, gravity and landing prediction.
- The launch blend carries the last rendered foot velocity as well as its position; a frozen start pose stopped a running swing foot instantly. Air targets retain the existing leg-extension reserve and rotate about the ankle when bounding ankle range; only supported feet pivot about toes.
- Smooth squared-velocity tuck removes the apex cusp. Grounded Land explicitly means extended contact, never apex tuck at zero velocity.
- Arm angle and angular velocity persist across phases. Running arms drive opposite the lifted knee. Standing arms sweep down after propulsion; descent anticipates forward landing balance. Recovery blends back into the live gait before the jump layer ends.
- Toe push-off reuses the existing gait RunToeDegrees bound (35 degrees, inherited gait style). Landing uses a 21.25-degree ground-relative sole-pitch hypothesis informed by the study's anatomical plantarflexion value; these are different angles unless the shin is vertical. The heel settles during spring-derived absorption. All positions use measured sole pivots; final sole clearance and solved ankle range are enforced after the layer.
- Landing pelvis absorption replaces the gait's stance compression until peak absorption, then blends back over spring recovery. Summing the two produced a second deep running squat.
- Jump knees use the existing hinge-based `MantleCycle.KneeBend`; mantle itself is unchanged.

Retained artistic settings (45-degree backswing, 120-degree arm-drive target, 35-degree crouch lean, .25L crouch target, .05–.35L absorption) are existing project choices, not newly claimed measurements. Primary evidence supports direction/order and task dependence; those exact angles are not established by the cited research. Settings and profile initializers expose all added controls; the showcase reads the profile.

## Verification record

Scratch root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/jump-v2/`.

Committed baseline `a7f54ef5` was restored temporarily for filming, with the incoming partial landing fix preserved in scratch. `baseline-clean/` contains side and rear-three-quarter PNGs at 20fps and 60Hz `metrics.csv`. Films yield a real frame after every director tick so skinned meshes update. Camera-only layer isolation removes neighbouring station geometry; no saved scene or rig was changed.

Initial reproduced Watcher baseline: standing feet42.0g, hips14.9g; running feet92.3g, hips23.1g. Whole-jump ankle maxima46.9/60.8degrees include flight (the previous reported~48degree figure likely used a narrower contact window). These are finite-difference kinematic peaks, not ground-reaction force. All comparisons use the same host, camera and sampling setup.

Candidate and final verification results are recorded below when complete.
