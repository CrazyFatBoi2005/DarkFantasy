# Новый рендер: ориентир YAPYAP, сохранение игровых принципов

Дата: 2026-11-05. Статус: направление принято пользователем; техническая реализация не начата.

## Решено

Текущий рендер плохо читается и утомляет глаза. Новый рендер проектируем и пишем с нуля, ориентируясь на **YAPYAP**. ASCII больше не обязательная основа изображения, но существующий ASCII-код, материалы, настройки и рабочий вариант **не удалять**. Сохранить переключаемый вариант для сравнения и возврата. Новую реализацию вести отдельно; не превращать её в очередную цепочку косметических поправок ASCII.

Сохраняем игровые принципы, а не каждый старый визуальный артефакт или шейдер. Это решение заменяет прежнее требование обязательного ASCII и запрет на замену рендера. Фиксированные240 столбцов остаются настройкой старого режима, не ограничением нового.

## Что именно изучить в YAPYAP

Первичный источник: [официальная страница и игровые материалы YAPYAP в Steam](https://store.steampowered.com/app/3834090/YAPYAP/). Референс выбран пользователем; устройство чужого рендера пока не установлено.

Собрать кадры и фрагменты движения: тёмный интерьер, открытая сцена, лицо и руки крупно, предмет в руке, быстрый поворот, яркий эффект, прозрачности. Для каждого разобрать силуэт, свет/тень, материалы, размер деталей, цвет, контраст, резкость, стабильность во времени и то, как сохраняется понятность действий. Отделять видимое поведение от гипотез о реализации. Не утверждать наличие конкретного dithering, toon shader или внутреннего разрешения без доказательств.

Dark Souls и Bloodborne дополняют художественное направление мира и персонажей; это не требование воспроизвести их дорогой графический конвейер. Главный ориентир нового рендера — YAPYAP.

## Обязательная инвентаризация наследуемого поведения

До реализации составить таблицу «текущее поведение → владелец состояния → новый способ отображения → проверка». Проверить фактический код; следующие пути — точки входа, не исчерпывающий список:

- **Текстуры вопросов и скрытого знания:** неизвестный предмет должен оставаться неизвестным до раскрытия, включая своё имя и визуальные подсказки. Проверить `Assets/Game/Rendering/UnknownMaskFeature.cs`, `UnknownMask.shader`, `Assets/Game/Editor/UnknownPatternBuilder.cs`, `Assets/Game/Scripts/Knowledge/`. Не сводить эффект к обычному материалу с вопросительным знаком и не раскрывать скрытые детали через тени, контуры или другой проход.
- Различие персонального знания игроков и общего мира. Рендер отображает состояние, не изменяет правила знания.
- Туман как отдельная система: фоновое состояние, маршруты с внутренними точками и изменением высоты, обратное прохождение, сохранение значения вне маршрута, приоритеты и настройки Inspector.
- Частицы, 2D-огонь, глаза, прозрачные рисунки/поверхности и траектория броска: корректные порядок отрисовки, глубина и затухание туманом. Близкая траектория не исчезает из-за глубины далёкого фона.
- Локальные источники света и настоящая темнота, без прежнего ощущения «день плюс густой туман». Сохранить различимость свечи, фонаря и факела; числа интенсивности/дальности можно пересмотреть после сравнения.
- Осмотр предметов, подсказки взаимодействия, карты/квестовые рисунки, интерфейс и проверка характеристик с закрыванием глаз. Альфа и читаемость рисунков не должны разрушаться постобработкой.
- Совпадение состояния предмета и персонажа между первым/третьим лицом; корректные камеры, слои и скрытие собственной головы.
- Одинаковая художественная интенсивность на разных разрешениях/соотношениях сторон. Отдельно решить внутреннее разрешение нового рендера, не наследовать240 колонок механически.

Дополнить список всеми найденными специальными проходами и состояниями. Не считать слова «и т.д.» разрешением забыть ещё не перечисленный эффект.

## Этапы

1. Снять исходные кадры/видео и измерения производительности в контрольной сцене; зафиксировать все эффекты и настройки.
2. Подготовить визуальный разбор YAPYAP и проверяемый бриф. Главные критерии: понятность объектов/действий, комфорт, стабильность движения, нужная атмосфера.
3. Создать минимальный отдельный рендер и переключение старый/новый на одной сцене, при одинаковых камере, материалах и движении. Сначала геометрия и свет, затем стилизация; добавлять по одному эффекту.
4. Перенести перечисленные игровые возможности через явные интерфейсы/данные. Состояние игры не дублировать в двух рендерах. Проверять каждый перенос отдельно.
5. Командное сравнение статичных кадров и записей движения; устранение визуального шума и неприятных скачков яркости.
6. Замеры и настройка качества на согласованном целевом железе; только после функционального и визуального приёма выбрать новый режим основным. ASCII сохранить.

## Приёмка

- Один маршрут: стояние, ходьба, быстрые повороты, ползание, тёмный интерьер, источник света, густой/слабый туман, неизвестный предмет и его раскрытие, бросок, огонь, глаза, осмотр квестового рисунка.
- Записи как минимум в720p,1080p,1440p и широком формате; одинаковая сцена и экспозиционные условия. Не сравнивать разные сцены как доказательство улучшения рендера.
- В движении нет навязчивого мерцания мелких деталей, скачков контраста или засветки всего кадра небольшим эффектом. Лицо, руки, интерактивный предмет и маршрут различимы на рабочих дистанциях.
- Провести комфортный игровой сеанс командой и записать замечания; отсутствие жалоб на одном кадре не доказывает отсутствие утомления.
- Замерить CPU/GPU-время, память и аллокации, различать стоимость освещения, прозрачностей и полноэкранных эффектов. Целевые FPS/железо ещё выбрать; не обещать оптимизацию без замеров.
- Проверить переключение/возврат, загрузку сцен и нескольких камер; старый ASCII не повреждён. Сохранены все согласованные игровые эффекты.

Результат этого документа — план, не готовый рендер. Связано с [новой базой игрока и50 концептами](player-model-redesign-plan.md).

## Prototype implementation status — 2026-11-05

First isolated prototype source is in `Assets/Game/Rendering/Readable/`, with editor setup in `Assets/Game/Editor/ReadableRendererSetup.cs` and a single-camera runtime switch in `Assets/Game/Scripts/Rendering/ReadableRendererPreview.cs`. This is infrastructure, not an approved YAPYAP look.

- Native-resolution image, no ASCII glyph grid; continuous highlight shoulder and adjustable saturation/exposure.
- Unknown opaque objects use the existing knowledge rendering-layer bit and a separate surface question pass before fog. This first pass is unlit: visibility in total darkness still needs design/visual validation.
- Builder clones the legacy renderer settings, retaining separate world fog and special billboard passes. Legacy assets remain available.
- Editor menu: `Dark Fantasy/Rendering/Readable Prototype/Build Separate Renderer`, then select a single lab world camera and use `Add Preview To Selected Camera`. In Play Mode, toggle `Readable` on the preview component. This disables the configured legacy controllers and releases the fixed canvas; disabling preview restores them.
- This is a single-world-camera lab tool. Multi-camera isolation, camera stacks, shadows/SSAO identity leakage, transparent unknown materials and full inspector integration remain to be validated.

**Not installed or visually validated yet:** Unity MCP reports no connected editor and native screenshot capture is unavailable. Shader imports appeared in `Logs/Editor.log`, but latest script compilation is not confirmed; an asset version mismatch was logged while editing setup. No runtime assets were built, no scene switched, no performance or motion checks performed. Next: restore editor connection, refresh/compile, build renderer, test on an isolated copy of the lighting lab, then compare known/unknown items, fog, fire, throw preview, inspection and UI at 720p/1080p/1440p/ultrawide.

## Live integration and comparison — 2026-11-06

The previous connection blocker is resolved. Unity MCP HTTP session connected; a temporary one-shot reconnect helper was removed after recovery. Built `Readable_Renderer.asset`, `UnknownSurface.mat` and `ReadableTone.mat`; appended the new renderer to `PC_RPAsset.asset` without changing the default.

Created `Assets/Game/Scenes/Tests/ReadableRendererLab.unity` as a copy of DarkFantasy_Test, with a ceiling meeting the room walls. Attached ReadableRendererPreview to the Player camera. Disabled secondary cameras and the copied fog route for a constant-fog comparison. Enabled the copied ASCII controller as the legacy baseline (it was disabled in the source scene). Default preview mode is Readable; in Play Mode toggle Readable on Player's Camera. Open the lab alone so other scenes' lights/controllers do not interfere.

Captured `output/readable-renderer/legacy-play.png` and `readable-play.png`: identical paused Play Mode instant, camera, 1920x1080 target, lights and fog. External scene roots were temporarily disabled for capture and restored; ambient probe matched the authored dark ambient. These are direct Unity camera renders, no generated art or brightness editing. Original ASCII fixed canvas is 1080p / 240 columns, matching this capture size. No video, GPU benchmark or multi-resolution validation yet.

Validation: both shaders report no compilation errors. Render regression `ReadableRendererTests.UnknownSurfaceHidesOriginalColourAndRespectsOcclusion` passed (1/1, job d5c6a0652841464592aa0db611cae305): known colours differ, unknown red/blue render identically, concealment actually draws, and questions are occluded by walls. Live switching confirmed legacy controller enabled in legacy mode and disabled in readable mode, with new renderer index 1 and direct screen target. Final console contained two Unity audio-device/allocator errors, no reported rendering/C# errors.

Remaining: this is a readable baseline, not a finished YAPYAP style. Unknown material is still unlit; lighting response of its question pattern needs a separate decision. Fog/transparency inheritance needs broader visual checks. Lighting still has strong low-angle highlights on the current character. Multi-camera isolation remains unsupported by the lab switch. FullClassOutfits was restored as active; lab saved and closed.

## Material studies — 2026-11-06, awaiting art selection

Open `Assets/Game/Scenes/Tests/ReadableMaterialLab.unity`, enter Play, and select **Material Study - A Stone, B Tile, C Timber → Finish**. B is selected for preview, not approved for production. The source renderer lab and its original materials are preserved. In the study, turning off Readable on the player camera restores source materials and disables the local accent.

All three use matte diffuse lighting with a bounded response to nearby lights, a soft cool half-tone and no view-dependent specular term. The character retains its painted albedo. The comparison lamp is a short-range spot above and to one side of the character, with soft shadows. A uses offset stone blocks; B uses muted green and ochre inlays on walkable slabs and stone columns; C uses timber boards and darker stone. Material patterns are anchored to surfaces. The stone collars are common to all four shots. The baseline disables both the study material treatment and comparison lamp. These are artistic interpretations, not an implementation claim about YAPYAP.

Matched paused Play Mode frames at 1600×900: `output/matte-studies/comparison.jpg`, full frames A/B/C.png, plus `motion.mp4` (camera motion, animation frozen). Tested restoration of baseline floor and accent when switching back to ASCII; knowledge/occlusion regression passed 1/1. No GPU profile; the extra local shadow and procedural surface costs are not yet budgeted.

## Painted Tile (B) — PSX motion prototype, 2026-11-06
B is selected. In ReadableMaterialLab the player camera has ReadablePsxMotion. Selected matte geometry uses partly quantized projected XY on a virtual 240-line grid (snap .75), partial affine interpolation (.45) for both UV albedo and procedural tile coordinates, and a separate slow coherent idle deformation (.32 virtual pixels). Depth-only geometry uses the same projection; shadow maps stay in light space. The question mask layer is exempt, and UI, fire and materials outside the study do not receive this shader. Disabling the camera component restores static B. Set only Idle Pixels to zero to keep camera-dependent motion while making paused geometry stable at rest. These strengths are test values, not approved tuning.

Paired capture: output/psx-painted-tile/comparison.mp4 — 120 frames at 24 fps, identical frozen scene and camera poses; 2 seconds stationary and 3 seconds moving; enlarged region shown below. Clock sampled deterministically for both takes. Control images: disabled B stationary is pixel-identical; new B with idle enabled differs over time; new B with idle set to zero is pixel-identical at two stationary phases. Not a GPU benchmark or whole-game rollout.

Idle follow-up: replaced independent horizontal/vertical waves with a small horizontal pulse (~3.2 nudges/sec), eased out and back with a short rest. Motion-triggered vertex quantization and affine mapping are unchanged. Matched frozen-camera comparison: `output/psx-painted-tile/soft-jitter.mp4`. Verified the modified image changes during a pulse and returns pixel-for-pixel to its resting frame between pulses.
