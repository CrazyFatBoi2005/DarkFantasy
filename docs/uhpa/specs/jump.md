# UHPA: прыжок (спецификация, 8 ноября 2026)

## Отклик прыжка игрока — 17 ноября 2026

В общем профиле игрового Watcher подготовка к отрыву сокращена с 120 до 33 мс после выбора действия. Клип и физический контроллер используют одно окно; высота, гравитация и приоритет перелезания сохранены. Проверка на открытой площадке: от пробела до физического отрыва не более 100 мс при 60 Гц с места и на бегу. Указанные ниже 120 мс остаются параметром пакета и лабораторных эталонов.

## Round two design — 9 November 2026

This section supersedes round one's flight/landing choices below. The current brief authorizes autonomous implementation, visual iteration and local commits. Keep the 0.12 s input delay, procedural poses, measured anatomy and the existing opening jump route. No roll, imported mocap or trajectory retuning.

Research before implementation: the round-one baseline was re-filmed in `jump-v3/baseline-01` and reproduces standing/running absorption .245/.250 L and running hip flexion 101.10°. The selected Epic running frames show a leading bent thigh, trailing thigh behind the pelvis, opposite arm forward, then shallow absorption. At 13:11.55, the recorded projected lead hip(312,430)→knee(284,421) is 107.8° from screen down, knee about74°; trailing thigh about29° behind down, knee about57°. The earlier 80–95° lead-thigh estimate was inconsistent with those landmarks and is superseded. Uncertainty is roughly15–25° from perspective/occlusion. The supporting knee at13:12.30 is approximately45–65° flexed. These are silhouette constraints, not recovered3D mocap; the procedural75° lead target is a conservative style hypothesis.

New [Epic run-off footage](https://www.youtube.com/watch?v=mhVp_cC9MLc&t=808): leaves the platform ~13:28.80±.05 s, contact ~13:29.20±.05, peak absorption ~13:29.35±.05, running recovery ~13:29.50–29.65. Height is not calibrated; the neighbouring 2.5 m label does not describe this platform. `jump-v3/research-20261109/epic-drop-13m27p5-20fps.png` was inspected before edits.

[Santello et al. 2001](https://pmc.ncbi.nlm.nih.gov/articles/PMC2278928/) studied bilateral drops of .2/.4/.6/.8 m (mean H=1.77 m). Figure estimates with vision: peak knee flexion about 53/67/80/83°, hip 28/47/55/67°; time to peak knee .20/.22/.26/.25 s. CM descent after contact about .22/.30/.38/.42 m. Graph uncertainty ±2°/.01 s/.02 m; L was not reported. These support height-dependent absorption, not a direct running pose. [World Athletics 2017 long-jump report](https://worldathletics.org/download/download?filename=541b2212-f18d-4960-af2f-11d84609cfaa.pdf&urlslug=Men%27s+long+jump+-+2017+IAAF+World+Championships+Biomechanical+report) reports .120–.130 s takeoff contact in elite running jumps: useful for shallow asymmetric propulsion, not evidence for compressing a standing squat into .12 s.

Design alternatives: extending input latency conflicts with the brief; speeding up the full squat preserves implausible acceleration; reducing the supported dip and completing its extension before launch preserves response and phase order. Choose the latter. Scale the existing depth by available preparation / reference preparation (.68 s standing, .233 s running); use a continuous lowering/extension curve with the existing source-derived phase fractions. These are explicit gameplay reductions, not physiological scaling laws.

- Running flight uses segment-length forward kinematics to construct ankle goals, then the existing hinge IK. `JumpLeadHipDegrees`/`JumpTrailHipDegrees` are sagittal **thigh pitches from the posed pelvis's down axis**, not trunk-to-thigh flexion or a calibrated conversion from image angles. Targets are conservative silhouette hypotheses (lead75°, lower than the projected107.8° to avoid treating foreshortening as3D flexion; trail−25°, knee flexion70°); final rendered thigh pitch and anatomical hip flexion are measured separately after IK. The forward shoulder80°/elbow35° targets interpret the Epic13:11.55 arm: independent visible centers shoulder(302,366), elbow(281,379), wrist(246,382), hip(321,425) give projected shoulder76.1° relative to torso down and elbow26.9° flexion. Main inspection gives72.3°/31.1°. Visual ranges are roughly70–85°/20–40°; ±2px landmark sensitivity spans62–89°/7–47°, so these are silhouette targets rather than calibrated 3D angles. The forward elbow opens from the inherited85° running bend during the flight transfer; the backward arm retains the existing45° endpoint. Maintain contralateral arms and close the split only in the final .12 s preparation window. Reach the flight pose by .22/.45 of ascent, a timing hypothesis from takeoff≈791.23s, established split≈791.45s, and broad apex≈791.65–791.70s (ascent≈.42–.47s).
- Standing arms drive up then sweep back/down by apex and return toward neutral before contact; landing balance follows absorption. Trunk lean scales with the smaller supported dip.
- Moving landings use impact height v²/(2g), rather than speed, across the existing .05–.35 L absorption budget up to the brief's 1.5 L case: approximately .15/.25/.35 L for .5/1/1.5 L. Shortening an initially straight equal-segment chain by .15 L corresponds to ~64° knee flexion, the upper end of the projected Epic landing; this does not predict the final knee angle of a preflexed or unequal-segment rig. This is an anatomical geometric design, not a measured pelvis curve. Larger drops progressively use deeper bilateral absorption; small ones transfer back to gait within a step period, preserving phase and frequency.
- Walk-offs retain the entry pose and arm asymmetry without a fictitious upward jump; the feet transfer toward a landing stance half a measured sole length ahead, placing the heel under/ahead of the root. A neutral ankle left slow-moving heels on the lip until late flight, followed by an abrupt release. This clearance distance comes from baked sole geometry (or the existing H-relative foot-length fallback). Station 11 adds real .5/1/1.5 L ledges and a closed access-slope/return circuit, with matched physical surfaces and host ground samples. Existing standing/running opening timings and all three bodies remain.

Numerical style endpoints above are profile settings; height and trajectories remain host-owned. Full stride absorption lasts up to `JumpStrideLandingHeightFraction` (.5L, from the smallest requested case; a tunable style hypothesis), blending toward the1.5L maximum. The final course reuses station1’s10° access slope, with run=h/tan(10°), continuous walking between approaches and the existing1.2s speed response. Earlier access stairs were replaced after their unrelated clearance transitions distracted from the drop cases; the confirmed sampled-chord ownership regression remains fixed. A level plateau provides1L after the ramp, the integral of the walk-to-drop speed transition, and2L at the requested edge speed. Its .5L and1.5L cases run off;1L walks off. A body-height lateral return closes the circuit. The original opening standing/running route is preserved.

Additional new footage: [London Parkour's side drop](https://www.youtube.com/watch?v=Y_OFA32v5Dk), corroborated by its [publisher page](https://londonparkour.com/tutorials/drops-side-view/), shows toe contact around5.70 s, heel settling5.75 s and deep absorption/forward hands5.95 s. Projected knee85–100°, trunk-to-thigh70–95°, uncertainty at least15°. Edited holds prevent using the .25 s interval as natural execution time; height is uncalibrated. [MoCap Central Core Motion updates](https://www.youtube.com/watch?v=Q60ZULm-QWI), supported by its [animation list](https://mocapcentral.com/pages/core-motion-animation-list), was inspected at12–19 s, but its many small simultaneous figures were rejected for quantitative phase matching. No numbers came from it. [Long-jump flight orientation research](https://pubmed.ncbi.nlm.nih.gov/3702652/) supports changing limb action to manage trunk rotation, not fixed bilateral arm elevation.

All new downloads are separate source folders under the supplied `jump-v3/` scratch root: `epic-drop-20261109/` (13:26–13:33,720p60), `london-drop-20261109/` (720p30), `mocapcentral-20261109/` (720p). No downloads were executed or imported. `research-20261109/reference-findings.md` records manual landmarks, graph-reading definitions, source-specific limitations and independent verification. Original standing/running downloads in `jump-v2/` were read-only.

| Round-two claim | Source 1 | Source 2 | Confidence |
|---|---|---|---|
| Running split/opposite arms, brief absorption into stride | Epic791–793 s | Epic808.8–809.65 s | High pattern; low exact3Dangles |
| Standing arms descend after drive | MoCap Online31.0→31.3 s | Flight-orientation paper, principle only | High visible order |
| Greater drop height increases absorption | Santello figures | London Parkour side view | High trend; moderate graph readings |
| Forefoot→heel is a supported option | London5.70→5.75 s | [Landing-strategy experiment](https://pmc.ncbi.nlm.nih.gov/articles/PMC4657414/) | High sequence, task dependent |
| Brief running support is plausible | World Athletics report | [Single-leg running jump study](https://pmc.ncbi.nlm.nih.gov/articles/PMC4234967/) | High task measurements; limited direct transfer |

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
| Присед → Толчок | цель пружины разворачивается внутри `JumpTakeoffSeconds`; полёт начинается только по `Grounded = 0` хоста |
| Подъём → Верх → Падение | знак вертикальной скорости, плавно |
| Падение → Приземление | время до земли (от хоста) меньше окна подготовки ног; жёстко — `Grounded = 1` |
| Приземление → Восстановление | пройден пик амортизации |
| Восстановление → Земля | пружина таза успокоилась; руки переданы походке, шаги доводки продолжаются в походке |

Сход с края без кнопки даёт фазу «Падение» после фильтра дребезга grounded (`sqrt(2 * JumpAbsorbMinFraction * L / g)`). Если контроллер не оторвался за время приседа, присед плавно снимается пружиной таза.

## Позы и числа

| Что | Значение | Источник |
|---|---|---|
| Присед | цель таза −0,25 L; с разбега — половина | существующая настройка; фактический присед ограничен коротким окном ввода, измерения ниже |
| Руки | на приседе назад, на толчке вперёд-вверх | Lees и др.: мах рук помогает разгону; точные углы остаются стилем профиля |
| Полёт | подъём стоп к верхней точке 0,25 L; ведущая нога с разбега — вдвое выше | пропорции по силуэту референса, не восстановленные mocap-координаты; см. исследование ниже |
| Перед касанием | ноги раскрываются, сохраняя запас до полного выпрямления | Heebner: 21,63° сгибания при двустороннем касании; предел длины цепи в пакете — 0,98, не подгонка под этот угол |
| Амортизация: глубина таза d | от 0,05 L при малой скорости до 0,35 L при скорости √(2gL) | существующие границы профиля; исследования подтверждают сгибание после контакта, а не эти точные доли |
| Амортизация: время до пика | t = e·d/v; ω = v/(e·d), x(t) = −v·t·exp(−ωt) | аналитический пик критически демпфированной пружины |
| Корпус | вперёд на приседе, при группировке в полёте и при приземлении | направление по референсам; точная величина — существующий профиль |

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
- Присед и амортизация — критически демпфированная пружина таза в `GaitJump`; предел опускания таза расширяется на время прыжка.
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

## Round-one implementation design and constraints (historical)

The accepted 0.12-second controller delay and showcase heights (standing 0.45L, running 0.5L) remain. Neither reference supports a full human countermovement within that delay. The design preserves responsiveness and improves phase order; it does **not** claim human acceleration or exact mocap equivalence.

Alternatives considered: (1) lengthen the controller delay to the observed ~0.68s, which conflicts with the accepted response; (2) retain the old loading-until-air spring and change only poses, which leaves the main causal error; (3) reverse the pelvis target before launch, retain continuous springs, and use host trajectory time for leg transfer. Implement (3).

- Standing/running compression fractions derive from the verified .701/(.701+.301) and .054/.233 ratios. They select when the spring target reverses, not the exact minimum-pelvis timestamp. The spring response limits actual countermovement depth in the short input window.
- Standing apex lift 0.25L is the midpoint of the approximate 0.2–0.3L side-reference shortening. Running drive-leg lift remains twice standing lift; split grows to 0.5L per foot as a conservative silhouette interpretation of the oblique Epic reference. These are profile proportions, not calibrated 3D measurements.
- Root ascent time (latched launch speed / gravity) governs foot release and minimum precontact extension time. The host still owns root motion, height, gravity and landing prediction.
- The launch blend carries the last rendered foot velocity as well as its position; a frozen start pose stopped a running swing foot instantly. Air targets retain the existing leg-extension reserve and rotate about the ankle when bounding ankle range; only supported feet pivot about toes.
- Smooth squared-velocity tuck removes the apex cusp. The trunk follows the same envelope using existing crouch lean and tuck proportions (half the contribution for the running style), then unfolds before contact. Grounded Land explicitly means extended contact, never apex tuck at zero velocity.
- Arm angle and angular velocity persist across phases. Running arms drive opposite the lifted knee. Standing arms sweep down after propulsion; descent anticipates forward landing balance. Recovery blends back into the live gait before the jump layer ends.
- Toe push-off reuses the existing gait RunToeDegrees bound (35 degrees, inherited gait style). Landing uses a 21.25-degree ground-relative sole-pitch hypothesis informed by the study's anatomical plantarflexion value; these are different angles unless the shin is vertical. The heel settles during spring-derived absorption. All positions use measured sole pivots; final sole clearance and solved ankle range are enforced after the layer.
- Landing pelvis absorption replaces the gait's stance compression until peak absorption, then blends back over spring recovery. Summing the two produced a second deep running squat.
- Jump knees use the existing hinge-based `MantleCycle.KneeBend`; mantle itself is unchanged.

Retained artistic settings (45-degree backswing, 120-degree arm-drive target, 35-degree crouch lean, .25L crouch target, .05–.35L absorption) are existing project choices, not newly claimed measurements. Primary evidence supports direction/order and task dependence; those exact angles are not established by the cited research. Settings and profile initializers expose all added controls; the showcase reads the profile.

## Round-one verification record (historical)

Scratch root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/jump-v2/`.

Committed baseline `a7f54ef5` was restored temporarily for filming, with the incoming partial landing fix preserved in scratch. `baseline-clean/` contains side and rear-three-quarter PNGs at 20fps and 60Hz `metrics.csv`. Films yield a real frame after every director tick so skinned meshes update. Camera-only layer isolation removes neighbouring station geometry; no saved scene or rig was changed.

Initial reproduced Watcher baseline: standing feet42.0g, hips14.9g; running feet92.3g, hips23.1g. Whole-jump ankle maxima46.9/60.8degrees include flight (the previous reported~48degree figure likely used a narrower contact window). These are finite-difference kinematic peaks, not ground-reaction force. All comparisons use the same host, camera and sampling setup.

### Round-one final filmed result (historical, 9 November 2026)

`final-film-v3/` is the final runtime capture. `film-v3.xml` passed. The actual rendered skeleton is sampled after a real frame; metrics are at 60Hz and sheets at 20fps. Both seven-phase boards and the full side/rear sequences were opened and inspected against the selected references.

| Watcher measurement | Baseline standing → final | Baseline running → final |
|---|---:|---:|
| Maximum foot-target acceleration | 41.98 → 35.84 g | 92.33 → 17.26 g |
| Maximum rendered hips acceleration | 14.92 → 10.16 g | 23.09 → 19.18 g |
| Maximum solved ankle dorsiflexion | 46.85 → 40.01° | 60.82 → 40.01° |
| Supported countermovement depth | .234 → .195 L | .112 → .043 L |

The shallower supported crouch is intentional: extension now starts before the controller launches. Full early-flight reach in the synthetic rig is .968–.980 of measured leg reach at 30/60/120Hz, retaining the .98 extension reserve. This is not evidence of full grounded extension in the short controller window.

Final rendered-bone checks: standing/running maximum ankle dorsiflexion 40.006/40.015°, hip flexion 61.36/101.10°, no resets, and worst sole penetration less than 0.000002L (floating-point-scale residual). Maximum ankle plantarflexion is 21.88/49.86°. Apex trunk lean peaks at 34.98/24.69° including the base gait contribution. Absorption reaches .245/.250L at .196s after contact. All numbers are from `metrics.csv`, `summary.json`, and `rendered-metrics.json`; acceleration values are finite differences, not forces or claims of physiological realism.

Final contact sheets, relative to the scratch root:

- `final-film-v3/comparison-standing.png`, `comparison-running.png`: seven comparable phases, source / Watcher side / Watcher rear, with independent timestamps.
- `final-film-v3/standing-side-reference-20fps.png`, `standing-rear-reference-20fps.png`.
- `final-film-v3/running-side-reference-20fps.png`, `running-rear-reference-20fps.png`.
- Individual 480×480 side/rear PNGs and full 60Hz CSV remain in the same directory. Reference downloads and original reference sheets remain in their source-specific directories listed above.

Visual assessment: the standing sequence now shows load reversal, toe push, flight tuck with trunk follow-through, arm sweep down, forefoot contact and flexion after contact. Running shows a larger asymmetric leg split and opposite arm drive, then resumes the live gait without a reset or the old abrupt foot transfer. The sole/ankle correction no longer raises the airborne foot around a fictitious support toe. No knee flips or obvious contact penetration were visible in the inspected sequences.

Remaining gap: this is an improvement toward the references, not mocap parity. The 0.12s preparation still compresses arm drive and grounded extension; substantial extension completes in early flight. The showcase's airborne durations (.517/.550s) differ from the selected footage (~.65/~.9s) because the host trajectory and heights remain unchanged. The running landing is more crouched and its recovery less athletic than Epic's. Exact 3D joint curves, ground-reaction forces, exhaustive standing coverage of Epic's entire library, and a broader style/trajectory redesign were not produced. No mocap was imported.

### Round-one automated validation (historical)

Final repeat after all runtime changes, including walk-off trunk continuity:

- Full `UHPA.Tests.EditMode`: **424/424 passed**, including all **23 JumpGaitTests**. Report `edit-final-v3.xml`; test time 98.39s. Checks cover 30/60/120Hz countermovement reversal, early-flight extension, absorption depth/time, ankle/hip limits, finite output, recovery, foot/arm continuity, unknown ETA, immediate takeoff, cancellation, per-foot surface capture, moving support and root turning.
- Full PlayMode across `UHPA.Tests.PlayMode`, `UHPA.Playground.Tests.PlayMode`, `UHPA.Playground.Showcase.Tests.PlayMode`, and `UHPA.Playground.Performance.Tests.PlayMode`: **297/299 passed**, no skipped tests, exactly the two permitted existing failures. Report `play-final-v3.xml`; test time 453.25s. All 30 damage-matrix scenarios passed.
- Known crawl failure: `CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds`, zombie left knee/shin y=−0.00259016m against −0.00138985m tolerance.
- Known terrain failure: `TerrainShowcaseTests.EveryBodyClimbsAndDescendsItsCourseCleanly`, station 5 mannequin hips peak=38.52456g against 35g limit. Both match the preceding complete run; neither was changed under the jump scope.
- Temporary film script and meta were removed before the full suites. After each Unity run, tracked ProjectSettings and latest-matrix outputs were restored. Untracked generated test artifacts were preserved under scratch `validation-generated-pre-final-v3/` and `validation-generated-final-v3/`, with manifests, instead of being committed.
- Read-only code/spec review completed. Its confirmed issues were fixed, including the final walk-off lean boundary; the full suites above ran after the fixes. No runtime changes followed the final film or these suites.


## Round-two continuation: terrain ownership and course verification

The fresh continuation first compiled the preserved WIP and passed 450/450 EditMode tests. The first physical-route film reproduced a mannequin foot jump of .470089 m at 33.55 s: heights sampled over a 1.254 m swing chord were reused after the landing was shortened to .464 m. Retaining the sampled endpoints and reprojecting their world positions, spacing and surface boundaries removes that false distant-riser lift. Legacy hosts supplying heights on the current chord need no new metadata. Tests cover remote obstacles versus real in-path obstacles at 30/60/120 Hz.

Flat terrain profiles now retain the same horizontal replan inertialization as an unprobed flat floor. Access to the ledges uses the established 10° slope mechanic. Its floor/ramp seam exposed overlapping per-lane floor geometry: neighbouring floors plus the station floor and ramp filled the existing four-hit query buffer, so otherwise valid toe queries were rejected. The course floor is now only `returnX + H` wide, covering access and return without extending beneath the adjacent actor. The query budget is unchanged. A trial planted-sole correction was removed after the geometry cause was confirmed; the existing probes handle the seam. The physical course test checks all four sole landmarks through approach, flight, landing and return.

The final review also found two classification errors:

- Repeated observations of the same .5 L lip were paired as successive stair risers. On the mannequin this raised frequency from 1.368 to 4.070 Hz just before flight. Riser pairing now requires distinct upper-surface heights within the existing .005 L plane tolerance. The real course asserts that its slopes and isolated drops never create a stair cadence. Film 08 measures 1.36842→1.36872 Hz from contact to +.5 s.
- A long step down the 30° terrain station exceeded the vertical step-over threshold despite continuous support. A fresh landing hit on either the liftoff plane or the grounded host's current plane remains supported; a lower parallel ledge does not. The host plane covers the crest transition where the trailing foot left the flat top but the root already rides the slope. Before crossing a plane boundary, a valid sampled chord must match the connected envelope of the liftoff and landing planes: the lower envelope at a crest, upper envelope at a slope-to-floor junction. Parallel cliff planes fail the endpoint check; a missing section fails the sample check. This prevents a mannequin foot being held .581 m above the floor at the 30° slope exit. New regressions explicitly provide grounded samples; the old pure terrain tests omitted that flag and bypassed this guard. A sampled-chord-off A/B left the failure unchanged, ruling out the metadata correction as its cause.

These fixes reuse measured geometry and existing numerical tolerances. They add no new animation style constants, no extra probe budget, and no changes to mantle or vault behavior.

## Round-two final filmed result — 9 November 2026

Final media: `jump-v3/resume-film-10/` under the scratch root below. The film yields a rendered frame after every director tick, records measured bones at 60 Hz, and renders side plus rear-three-quarter PNGs at 20 fps. All five phase boards and ten complete 20 fps sheets were opened against the reference frames. Watcher images cover standing, running and all three drops; the other two rigs are verified numerically. The CSV covers each actor through its third drop and recovery; the separate physical test covers every actor's complete closed route.

| Watcher measurement | Round-one final | Round-two final |
|---|---:|---:|
| Standing supported dip | .194834 L | .044117 L |
| Running supported dip | .042822 L | .064271 L |
| Standing landing absorption | .245097 L | .236650 L |
| Running landing absorption | .250191 L | .130655 L |
| Standing maximum anatomical hip flexion | 61.36° | 47.54° |
| Running maximum anatomical hip flexion | 101.10° | 86.51° |
| Running time to peak absorption | .195833 s | .112500 s |

Running apex thighs measure +75.03° / −24.93° from pelvis-down; both knees are about 70° flexed. Rendered shoulder pitches are −47.15° / +77.86°, with the forward arm opposite the lead leg. The old bilateral cannonball is replaced by a visible stride. Running cadence is 1.688→1.660 Hz from contact to +.5 s, with the next plant after .05 s. Standing arms drive early, then sweep down/back by apex. The standing dip is deliberately shallow. The running dip is slightly deeper than round one's lagging spring, but only .064 L and completes its extension before launch; the .12 s input delay remains unchanged.

| Watcher drop | Flight | Absorption | Peak after contact | Cadence: contact → +.5 s |
|---|---:|---:|---:|---:|
| .5 L, running | .26667 s | .134612 L | .112500 s | 1.67068 → 1.64637 Hz |
| 1 L, walking | .38333 s | .233761 L | .129167 s | 1.34530 → 1.34530 Hz |
| 1.5 L, running | .48333 s | .331463 L | .145833 s | 1.67094 → 1.66499 Hz |

Across all nine rig/drop combinations, contact-to-+.5 s cadence ratios are .985449–1.000407. There are no resets or nonfinite samples in the 9,765 recorded actor rows. Maximum active jump/drop dorsiflexion is 40.00513°, maximum hip flexion 86.51217° (below 120°). Lowest measured sole clearance including recorded approaches is −.00007922 L (−.00005943 m), within numerical tolerance. No knee inversion or gross pose pop was visible in the inspected Watcher event windows. All route geometry remains physically probed; the original standing/running opening is unchanged.

Forefoot-first contact is measured, followed by heel settling: the first heel contact after .5/1/1.5 L landing is .100/.200/.183 s, respectively, considering the first of the two feet. Simultaneous heel-and-toe support on that foot occurs at .133/.267/.217 s. The later foot can settle substantially later because recovery is a stride; this does not establish a source-matched bilateral heel-settle time.

### Honest visual and numerical limits

- The unchanged host flights are .517/.550 s versus the selected standing/running footage's approximately .65/.9 s. The .12 s response cannot reproduce the .68 s standing preparation; arm drive peaks in early flight.
- Epic's running camera is oblique and its drop height is uncalibrated. London Parkour uses edited holds and a wide-angle view. Its frames support landing pose order, not a calibrated 1.5 L trajectory or natural timing. Watcher uses more compact hands and steps out rather than reproducing London's bilateral stopping squat.
- Ordinary free-foot mid-swing on the access ramp reaches 58.54° dorsiflexion on the mannequin. This is outside the active jump/drop bound: existing base gait constrains predicted touchdown, not every free swing frame. That general gait limitation was not changed; the physical terrain suite's existing planted-foot limits remain intact.
- Finite-difference acceleration is mixed: standing peak foot acceleration 35.84→11.07 g and hips 10.16→16.96 g; running hips 19.18→14.74 g and peak foot 17.26→30.37 g. These are kinematic diagnostics, not ground-reaction forces or physiological validation. No universal smoothing claim is made.
- Rolls, imported mocap, trajectory retuning and exact mocap equivalence remain outside scope.

### Final film artifacts

Scratch root: `/private/tmp/claude-501/-Users-mike-Dark-Fantasy/7bf9e36a-28cc-416e-ad77-68e261791da1/scratchpad/jump-v3/`.

Under `resume-film-10/`:

- `comparison-standing.png`, `comparison-running.png`, `comparison-drop-05L.png`, `comparison-drop-10L.png`, `comparison-drop-15L.png`: same-phase reference / Watcher side / Watcher rear boards, independent timestamps.
- `{standing,running,drop-05L,drop-10L,drop-15L}-{side,rear}-reference-20fps.png`: ten full contact sheets.
- `metrics.csv`, `all-bodies.csv`, `summary.json`, `before-after.json`, `all-bodies-diagnostic.json`, `all-approach-failures.json`, `all-approach-foot-pops.json`: numerical evidence and source frame indices.

No frames, videos, film tools or generated scenes belong in the commit.

### Round-two automated validation

Final repeat after all runtime changes and removal of temporary film/trace helpers:

- Full `UHPA.Tests.EditMode`: **463/463 passed**, no skipped tests; `resume-final2-edit.xml`, 75.32 s.
- Full PlayMode across `UHPA.Tests.PlayMode`, `UHPA.Playground.Tests.PlayMode`, `UHPA.Playground.Showcase.Tests.PlayMode`, and `UHPA.Playground.Performance.Tests.PlayMode`: **298/300 passed**, no skipped tests; `resume-final2-play.xml`, 456.01 s. Exactly the two permitted existing failures remain.
- `CrawlShowcaseTests.ThreeBodiesAndHeldVariantsKeepEvaluatedSupportsForFiveSeconds`: zombie left knee/shin y=−.00259016454 m against −.00138984621 m tolerance, matching round one.
- `TerrainShowcaseTests.EveryBodyClimbsAndDescendsItsCourseCleanly`: **5 · манекен hips acceleration peak**, 38.5245552 g against 35 g, matching round one. The newly discovered station 3 regressions were fixed; all three station 3 bodies return to baseline measurements.
- Final film and complete station 11 route pass in `resume-film-10.xml`; the terrain test in that filtered run has only the same permitted station 5 failure. Focused Jump/Ledge/Terrain EditMode regressions pass **98/98** in `resume-edit-16-connected-planes.xml`.
- Code review found no remaining material issue in the new support classification or regressions. Visual review inspected all five phase boards and ten full 20 fps sheets; see `resume-film-10/final-visual-review-20261109.md`.
- Tracked Unity ProjectSettings and latest-matrix output were restored after every run. Untracked test outputs were moved into a timestamped `validation-generated-final-*` scratch directory with a manifest. No generated scene, film tool, frame or downloaded asset is committed. No runtime changes followed the final film or suites.
