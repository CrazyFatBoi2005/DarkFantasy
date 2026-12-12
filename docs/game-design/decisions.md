# Accepted decisions

## 2026-11-01 — open palm for pickup feedback

The user chose an open-palm icon over a general crosshair or item outline, and approved conditional visibility. The icon communicates that an item is reachable and takeable; target selection is shared with E to keep the feedback actionable.

## 2026-11-01 — timing-based throwing

The user requested holding E to preview a throw, releasing to throw, sinusoidal power and a hero-strength dependency. They approved normalising `(sin(x)+1)` by 2, a base-power × hero-strength-multiplier relationship, world-space technical trajectory/first-contact marker, and common ASCII rendering. Short E presses retain placement.

Rationale: oscillation makes release timing part of aiming. Preview communicates the immediate result so the difficulty comes from timing rather than hidden force. Strength sets the maximum range without replacing the timing mechanic. Bounded reusable buffers and render objects keep the preview cost limited to active aiming.

The initial phase, 1.6-second period, 3-second forecast and current numeric defaults are provisional tuning choices. Physical verification and rendering tests establish implementation behaviour; they do not establish player difficulty or balance.

## 2026-11-02 — world direction and hub inhabitants

The user endorsed the early-oracle dark-fantasy direction. Their initial all-zombie hub description was superseded by the population clarification below. do not infer that oracles caused zombification or that zombies are mindless or hostile. Work on existing starting locations, using gothic architectural references. Present changes and GPT Image concepts before implementation approval.

## 2026-11-02 — Oracle identity

The user explicitly liked the name “Оракул” and the neural-structure emblem in the concept render. Retain this as the chosen visual motif. This supersedes the assistant’s suggestion to remove literal neural diagrams. Exact emblem geometry and placement are still to be designed and previewed.

## 2026-11-02 — hub population clarification and Tooth Mafia

Latest user clarification supersedes the all-zombie hub constraint: zombies predominate, but fairies and other inhabitants also live in the hub. All subjects of the alchemist are zombies. The Tooth Mafia (“Зубная мафия”) is an organization of fairies who trade teeth and sometimes knock them out. Do not infer their allegiance to the alchemist, the purpose of teeth, or a tooth-currency mechanic; these are not yet specified.

## 2026-11-02 — Kostoprav replaces the proposed player Alchemist

The user explicitly liked the detachable-head zombie class proposal after rejecting the reagent-based Alchemist as tedious. Adopt Kostoprav (working name) as the fourth class concept for further design. Its purpose is immediate, expressive interaction and exploration through separating the head from the body. Head scouting, viewpoint switching and voluntary teammate throws are the proposed foundation; detailed mechanics and recovery rules need design and testing. The existing alchemist NPC is unaffected. Other suggested classes and detailed class rules are not individually approved by this response.

## 2026-11-02 — headless perception is a severe navigation limitation

The user approved switching control between a rolling detached head and an item-handling walking body, and specifically corrected the proposed comfortable perception radius. The accepted body view shows only immediate black-and-white surface boundaries regardless of light. Movement should feel uncertain and almost tactile. It is useful in darkness only within this extremely short range. Preserve the need for the head's scouting and orientation; do not turn the body view into convenient night vision. Exact numeric radius remains a playtest hypothesis.

## 2026-11-02 — identical class bodies and original eyes

Latest user instruction: preserve original zombie eyes one-to-one in design, use identical bodies for all classes, smooth intact bald heads, and keep the original shoe while adding a costume-specific second shoe. Other costume directions are liked. This supersedes earlier proposals of distinct class physiques, head scars and fully replaced shoe pairs. Generate one isolated master reference per class for Tripo. Do not infer approval of the separate class assignment specification from approval of appearance.

## 2026-11-02 — one base model, separate class accessories

User explicitly requests one base zombie and separately modeled class hats, boots and belts. This replaces the workflow of generating four complete class meshes; previous full-character masters remain appearance references only. Prepare four views of one base character and a production list with attachment rules. Preserve identical anatomy, original asymmetric eyes and smooth intact scalp. Bare feet and belt-free common tunic in the new base references are a stated working assumption to simplify modular dressing.

## 2026-11-02 — empty starting mouth, separate teeth

User requests removing all starting teeth from the common zombie, modeling mouth attachment slots and inserting each acquired ordinary shared tooth into a random free slot. This gives visible progression without a separate class-body variant. Nose aperture should be centered and more anatomical. Existing tooth-bearing art is superseded for the base starting state. Eight slots are an assistant proposal pending confirmation; no stat bonuses, currency role or tooth-loss rules are approved.

## 2026-11-02 — compact PSX base and invisible tooth slots

User rejected visible dental sockets/interiors and overdefined nose, supplied coarse PSX references, then clarified a small low-stature skeleton frame. Preserve zombie identity but simplify geometry/texture and compact proportions. Tooth placement slots are model-authoring points, not painted gum holes. No initial teeth. User requests Meshy generation on command only, cheapest suitable model and 3000 polygons for base models. Do not launch paid generation merely because the connector was enabled.

## 2026-11-03 — matching fingered hands and lower base budget

User explicitly chooses fingers on both hands and 1000 polygons after seeing a 532-triangle example. Previous mixed mitten/finger reference is rejected because generation reproduces the asymmetry. Current base target is 1000 triangles in Smart Topology, superseding 3000; preserve identical anatomy between classes. No detailed knuckles or nails needed. Five simple digits per hand are the proposed ordinary-hand interpretation used for updated art.

## 2026-11-03 — Retro-3D visual character and mood

User confirmed that both the graphics and mood of six supplied images are desired: coarse geometry, pixelated/dirty textures, gothic environments, unsettling spaces and absurd inhabitants. Preserve this distinction from merely borrowing depicted objects. Individual new references remain proposals for user rating. See [visual direction](visual-direction.md). No renderer replacement or specific location implementation is approved by this confirmation.

## 2026-11-02 — terminal menu and physical party gathering

The user approved the terminal menu, adaptive RU/EN layout, animated zombie art for HOST/JOIN, muted/shrunk inactive choices and streamer code masking. The user chose connection room → physical hub → readiness through the shared portal. The prototype uses PortalFloor and a cancellable three-second gathering timer, with the existing Maze as a test destination. These UI/session changes are integrated alongside the existing item and locomotion work; see docs/ui/adaptive-menu.md for implementation limits and validation.

## 2026-11-03 — Fixed-canvas ASCII B

User selected B (240 columns, 45% ASCII) from the same-scene density comparison and authorized runtime integration plus resolution/motion checks. Fixed 1080-height world rendering keeps glyph scale stable; source detail preserves readability, while unknown hints retain concealment. See [implementation and checks](ascii-runtime.md). Retuning remains allowed.

## 2026-11-03 — Supplied shared base and teeth prototype

User authorized default spawn with supplied Gloom Sprout and tooth prefabs/pickup/random free-slot installation. Keep supplied1544-triangle mesh/native skeleton instead of forcing future generation1000-triangle budget onto this asset. Reuse approved hybrid locomotion. Prototype8 sockets configurable; Mafia sources and costume boards await agreement, do not treat them as accepted economy or class mechanics.

## 2026-11-03 — Matching class shoe pairs

Both shoes are class-specific; no common brown left shoe. One class shoe generation can supply mirrored left/right meshes. Prepared23 isolated accessory references; Meshy cost confirmation pending, no paid generation submitted.

## 2026-11-03 — Cold atmosphere and readable lighting

User selected cold fog plus lighting after PSX study. Retain240 columns/45% ASCII, add depth fog and cool ambient fill, preserve warmer local sources and near-face readability. Values remain adjustable. See [cold fog and lighting](cold-fog-lighting.md).

## 2026-11-03 — Fog must obscure contours

User rejected haze that made outlines clearer. Replaced it with shared atmospheric attenuation and depth-aware diffusion after ASCII, corrected color upload, and verified equal-distance12m contrast loss. Earlier excluded-sky/hint exemptions are superseded; near-face readability and identity concealment stay intact. See [validation](fog-visibility-loss.md).

## 2026-11-04 — Equipment-driven characteristics, no stat progression

Accepted user direction: remove the old allocation/upgrade of character stats; the user finds it tedious. Loot remains and may influence dice results. Prioritize more items and meaningful interactions between them. Classes and equipped items must contribute to each player's characteristics. Requested implementation scope includes a base item, composable mechanics/rules, and a new reusable scene for item/mechanic experiments.

This supersedes stat-point progression in design/14-stats-and-rolls.md and the XP-to-stat-points reward in design/20-core-mechanic.md. Exact characteristics, class bonuses, dice modifier rules, stacking, equipment slots and persistence remain under discussion. No new numeric balance or replacement XP reward is accepted. The old party-size stat budget must be reconsidered rather than copied into the new system. No implementation completed for this request yet.

## 2026-11-04 — Six characteristics retained

User explicitly approved keeping Strength, Dexterity, Constitution, Intelligence, Wisdom and Charisma without manual stat progression. Class base values and equipment modification/combination rules are the next design discussion; no numeric class profiles, stacking rules or equipment limits approved yet.

## 2026-11-04 — Fixed equipment prototype and deferred crafting

Accepted: retain six direct stat modifiers (STR/DEX/CON/INT/WIS/CHA), without manual progression; initial class numbers are playtest settings. Implement fixed typed equipment slots now. Free placement (including multiple hats and gloves worn on head/feet) and stitching same-type items are ideas explicitly deferred, not approved mechanics to implement now. See [deferred ideas](equipment-experiments-deferred.md) and [prototype rules and usage](item-mechanics-lab.md). Prototype effect combinations remain tunable; no production lobby/network or physics tuning is implied.

## 2026-11-04 — Use real models in mechanics experiments

User requires real project models instead of placeholders. ItemMechanicsLab now uses Gloom Sprout and existing fitted hat, boots and belt. Missing glove/garment art is excluded from its selectable catalog; do not silently generate paid assets. Architecture is an extensible tested prototype, not claimed production-ready or performance-profiled.

## 2026-11-04 — Reversible route fog and effect depth

Accepted a separate fog controller and one-component-per-transition 3D routes, complete A/B fog states, geometric intermediate points, arc-length progression, retained off-route state, independent per-player state and inspector priorities. User explicitly authorized implementation including particle and throw-preview fog fixes. Environment fog now precedes transparent effects; monolith embers attenuate their own emission, and trajectory participates in depth prepasses. Scoped 73 tests and standalone resolution/toggle checks passed; see [route-fog.md](route-fog.md).


## 2026-11-04 — Подключение экипировки к игровому персонажу и сети

По запросу пользователя игровое состояние отделено от визуала, характеристики кешируются, экипировка подтверждается хостом. NetPlayer использует ту же систему, что лаборатория; реальные модели сохранены. Учтены 11 утверждённых слотов. Сила подключена к физическому броску, остальные характеристики — к проверкам. Числа остаются гипотезами плейтеста. Реализация и ограничения: [сетевая экипировка](network-equipment.md).

### 2026-11-04 — семь стартовых предметов и перчатки
Пользователь утвердил по 7 вещей каждому классу и замену всех планируемых наручей/обмоток перчатками. Перекрёстные ремни Ловкача отложены для будущего лута. Перчатки занимают отдельные слоты кистей, ворот остаётся одним предметом. Полный состав: [слоты аксессуаров](class-accessory-slots.md). Численное равенство не заменяет последующую настройку суммарных эффектов.

## 2026-11-04 — Ферма, человеческие глаза и рисунок-квест

Пользователь задал 50 одинаковых овец в загоне фермы, одна нужная: человеческие глаза проявляются, когда игрок взял её и прошёл Харизму. Осмотр предмета с вращением и полупрозрачными мыслями справа; текст зависит от Интеллекта. Дверь некроманта выдаёт рисунок-квест, у каждого игрока своя копия. Цель — иммерсивное решение задания. Развёрнутые требования: [farm-sheep-quest.md](farm-sheep-quest.md). Цвет, планировка, повторы проверок, сетевое раскрытие и место миссии в кампании пока не утверждены. Новое поручение не разрешает платную 3D-генерацию без согласованного концепта и бюджета.

## 2026-11-04 — Хват овцы, поведенческая подсказка и бросок

Утверждена пушистая овца v2, морда и глаза одобрены ранее. Обычные овцы сопротивляются и крутят головой; проклятая стоит неподвижно и смотрит. Это отменяет прежнее предложение одинакового поведения до проверки: спокойствие теперь намеренная подсказка. E запускает контакт с головой, свет освещает морду; уточнено пользователем: одна рука держит голову, другая держит свет и может двигаться, направляя освещение. Успех Харизмы раскрывает глаза и человеческое «Бее».

Бросок: закрытые глаза → UI с иконкой характеристики → кубы → итог с учётом статов → открытие глаз. Поручена реализация отдельному субагенту. Модель и анимации овцы пользователь готовит сам по четырём ракурсам, Meshy не запускать.

## 2026-11-04 — Направление походки овцы

После новой ручной правки костей пользователь запросил выраженное переднее сгибание с выносом копыт, задние ноги подбираются под корпус, без сильного сгибания задних копыт. Подтверждены два отдельных клипа — ходьба и бег. Параллельно запрошена текстура человеческих глаз по ранее одобренному виду. Рендеры и подготовленные ассеты не означают приёмку игровой интеграции.

## 2026-11-04 — Selected torch lighting direction for dark interiors

User selected the short-bright enclosed-room render after rejecting bright day-like fog and weak long-reaching light. Target: warm bright near pool, rapid attenuation, dark environment and dark fog; distant unlit silhouettes should disappear. Reference: output/lighting-studies/enclosed-short-2026-11-04/short-bright.png. Render parameters remain tuning hypotheses, and game integration has not been performed. See [torch-lighting-proposals.md](torch-lighting-proposals.md).

## 2026-11-04 — Minimum throw power
User requested raising the throw cycle floor to30% to avoid near-zero throws. Shared PowerFraction now returns0.3+0.7×(sin(phase)+1)/2; period/phase and strength multiplier unchanged. Base12m/s means3.6–12m/s before hero strength. Preview and release use the same rule. Supersedes earlier0–100% range.

## 2026-11-04 — Обозреваемый предмет и дверь с внешними условиями

Пользователь поручил реализовать общий тип/возможность «обозреваемый» для физических предметов и меню вращаемого осмотра. Первый пример — лист-квест, механизм пригоден другим предметам. Дверь теперь большая металлическая с отсеком для выдачи/приёма; направление передачи определяется игровыми условиями, которые меняются сторонними событиями. Предыдущая деревянная дверь отменена. Референсы фермы пользователь ищет самостоятельно.

## 2026-11-04 — зубы как физическая валюта
Зубы утверждены основной валютой и интерактивными предметами. Подбор устанавливает зуб во рот владельца; полный рот блокирует подбор. Перед оплатой зуб физически вырывают либо выбивают. Конкретная механика извлечения пока открыта. См. [зубы и рот](teeth-and-mouth.md).

### Равноценность форм зубов
Пользователь подтвердил: все пять форм имеют одинаковую значимость. Один зуб равен одной единице валюты, различие форм только визуальное.

## 2026-11-04 — Рисовка карт и отдельный слой рисунка

Пользователь одобрил неумелую детскую угольную манеру quest-parchment-v2. Новые рисунки сохранять прозрачным PNG отдельно от бумаги для безопасных ручных правок. Первый лист: дом слева → загон справа → овца слева → глаза справа → ритуал по центру. [Эталон и постоянный промпт](quest-map-art-style.md).

## 2026-11-04 — вместимость рта
Пользователь заменил 8 слотов требованием 33. Реализация: 17 сверху, 16 снизу; две дуги внутри рта с неровной посадкой. Полный рот блокирует подбор следующего зуба.

## 2026-11-05 — скрытность и обзор головы

Пользователь утвердил незаметность только для NPC; классовый штраф Силача и бонус воришки; проверки каждые 2–3 секунды, помеху при начале скрытности на виду, базовую шкалу 5/10 секунд и обзор от головы. Локальная реализация и гипотезы чисел описаны в [stealth.md](stealth.md); поиск, слух и сетевая передача ещё не реализованы.

## 2026-11-05 — новая база игрока и новый рендер
Решено пользователем: отказаться от текущего концепта как основы генерации; исследовать популярных социальных кооперативных персонажей и их анимацию, изготовить50 разных проверенных концептов зомби, передать команде выбор и использовать победителя для новой модели. Dark Souls/Bloodborne — художественные ориентиры. Причина: артефакты уже на этапе арта и неудовлетворительные пропорции/деформации.

Рендер писать заново с ориентиром YAPYAP из-за плохой читаемости и утомления глаз. Сохранить игровые принципы, особенно вопросы/неизвестное знание; ASCII не удалять, но не считать обязательным. Точная реализация и финальный концепт пока не выбраны. См. [план модели](player-model-redesign-plan.md) и [план рендера](render-rebuild-yapyap.md).

### 2026-11-06 — Painted Tile (B) as the renderer study baseline
B was selected after the material comparison. Keep its matte lighting, stone columns and patterned floor; continue developing motion in the renderer itself. The exact amount of vertex stepping, affine distortion and authored idle motion is still a proposal pending review.

## 2026-11-07 — залезание на уступы, лестницы-стремянки, стены (UHPA)

Пользователь решил: залезать на объекты (куб, ящик, уступ) могут **все** гуманоиды, но невысоко — ориентир до пояса-груди (гипотеза: 0,6–0,9 роста, уточняется плейтестом); Ловкач — выше и быстрее, это зависит от ещё не принятой системы классов. Запуск — **кнопкой действия у уступа**, без автоматического перелезания. Вертикальные лестницы (стремянка, трап) — **после фазы C**, когда станет ясно, нужны ли они в уровнях. Стены остаются задачей контроллера; UHPA не шагает в стену и держит руки вне окружения. Подробности — [роадмап UHPA](../uhpa/ROADMAP.md).

## 2026-11-07 — Первый уровень, ферма Фрэнка

Пользователь выбрал комфорт/юмор с последующей тревогой, загадками и совместными решениями. Пещера заменена лесом с извилистой тропой; компактная ферма отклонена, исследование большого дома направляется ключом перед спальней. Приняты необязательная история семьи Фрэнка и комната инструментов с артефактом разборки скелетов. Причина раздельных технических брифов: пользователь раздаст их отдельным сессиям, тестирование отдельно, сборка уровня в исходном чате. [Решения и открытые вопросы](farm/level-design.md), [пакеты](farm/README.md).

### Уточнение: перекрёстное управление подтверждено

После обмена головами камера каждого следует своему черепу, а WASD управляет его исходным телом с головой товарища. Каждый «везёт» другого. Это утверждённое правило, не инверсия осей. [Точный пример и оставшиеся вопросы](farm/04-cross-body-control.md).

## 2026-11-07 — фокус события

Пользователь подтвердил обычное торможение с сохранением физики; последнее событие заменяет предыдущее без очереди; после завершения взгляд остаётся на событии. Попросил опираться на игры Mike Klubnika. Подтверждённый референс Buckshot Roulette и границы нашей адаптации описаны в [документе реализации](event-focus.md). Скорость, звук и временные параметры требуют плейтеста.

## 2026-11-07 — шаги фокусируемого события

Пользователь принял прототип фокуса и попросил сохранить настройку звука и внутренних шагов, включая диалог. Добавлены настраиваемый сигнал игрока и EventFocusSequence: последовательные шаги с локальным звуком, UnityEvents и ожиданием длительности либо сигнала завершения. Диалоговая система остаётся внешней; интеграция описана в [руководстве](event-focus.md).

## 2026-11-07 — перенос фокуса в основной проект

Пользователь поручил перенести реализацию фокуса события и шагов диалога вместе с инструкцией. Компоненты, адаптеры ввода, лаборатория и тесты перенесены без замены текущих игровых сцен и чужих изменений. Руководство: [EVENT_FOCUS_INTEGRATION](event-focus.md).

## 2026-11-07 — мастерская ручных хватов

Одобрено пользователем: отдельная Unity-сцена для факела, фонаря и свечи на текущем Watcher. Раздельно редактируются положение предмета, поза руки и пальцы; есть ходьба/ступени и явное сохранение профиля для игры. Автохват — только начальное приближение. Авторская поза кисти имеет приоритет, UHPA продолжает управлять походкой. Общие профили не меняются до Save; несохранённые черновики теряются при Stop. См. [мастерскую](grip-workshop.md).

### Уточнение мастерской хватов
Пользователь отверг редактирование предмета в осях вложенного FBX как слишком сложное. Утверждены точка/плоскость ладони, точка предмета и совмещение одной кнопкой; поправки в осях ладони и простое сжатие пальцев. Старые авторские настройки сохраняются как исходная поза, расширенные суставы доступны дополнительно.

## 2026-11-07 — принята разборка/сборка скелета

Пользователь принял ручной тест и разрешил перенос в основной проект. Отделяются череп и руки; ноги остаются с туловищем. Руки имеют суставную физику. R разбирает своего игрока, а на чужом теле отсоединяет свою голову; E используется для подбора и установки частей. Текущие игровые сессии не переключать и дополнительные не запускать. Подробности и границы проверки: [реализация](skeleton-assembly-runtime.md).

## 2026-11-07 — независимая точка отображения переносимого предмета
Пользователь запросил связывать положение в FP через предмет: цель перед камерой → ответная точка на предмете → точка хвата → кисть. Сохранённые хваты и пальцы не переавторуются. В мастерской добавлены направляющие и отдельная вкладка настройки. Начальная общая цель (.79,.50,.30м) получена из пересечения текущих трёх предметов на горизонте, допускает поправку. Реальная рука ограничивает досягаемость; её пропорции не меняются. См. [мастерскую хватов](grip-workshop.md).

## 2026-11-07 — принята палитра C «Пепельная ночь»

После сравнения одного кадра ReadablePixelLab со скелетом пользователь поручил оставить C вместо прежней палитры. В ReadableTone.shader заменены восемь опорных цветов: #050609 #12151D #2C2D35 #424348 #595B59 #85867E #BDBAA9 #F1E6CC. Холодные тени, пепельные полутона, костяной свет. Начало накопления ramp = stops[0] сохраняет ненулевой теневой цвет. Сила палитры и освещение не менялись; дополнительные четыре акцента не внедрялись. Это замена ряда там, где включена палитровая обработка, не включение её во всех сценах. Сравнение: output/palette-c-comparison/comparison.png. Проверка постоянного шейдера: output/palette-c-accepted/original.png (имя original здесь означает основной шейдер, уже C). ShaderHasError=false. ReadableRendererTests: 1/1 упал на яркости неизвестной поверхности (5 при пороге 3); повтор на старом шейдере дал идентичный результат — существующая проблема.

## 2026-11-08 — Настраиваемые артефакты

Приняты два способа применения с наследованием эффектов/стоимости и независимо общими либо раздельными зарядами/кулдаунами. Расход при состоявшемся применении; обязательная недопустимая цель блокирует запуск. [Подробности](artifact-system.md).

## 2026-11-08 — Реализация и перенос артефактов

После одобрения плана реализованы общая основа, сетевое владение, независимые ресурсы, доставки и лаборатория. Саморазборка использует существующую систему скелета; чтение костей адаптировано к активной UHPA. Пользователь запросил повторную проверку и перенос в основной проект с сохранением текущих изменений. Фактические проверки и оставшиеся ограничения — в [runtime guide](artifact-system-runtime.md).


## Approved stone portal concept — 2026-11-08
User approved the GPT Image concept with “Да, прикольено”. Canonical image: design/concepts/portal-stone/approved-portal-r3.png. Accepted visual direction: substantial deep stone arch, broad worn masonry and buttress-like bases, dense opaque muted-blue magical veil, worn level cart passage. Approval is of this concept, not the prior Unity r2 implementation or a generated 3D model. Stone geometry and magical curtain must remain separate; prepare a clean empty-opening stone master before image-to-3D. Meshy generation and spending remain unauthorized. Sign readability/direction/volume and road refinements remain outstanding.


## 2026-11-08 — route and cart approval
User chose quiet unsettling everyday traffic: silent driver, covered cargo, creaking wheels. User approved two connecting paths between portal and house: wide winding cart road and shorter narrow forest path. Both join before house/near portal; no bypass to backyard. House-approach paintover design/concepts/franks-house-approach/proposal-r1.png is awaiting user response.


2026-11-08: User approved house approach concept design/concepts/franks-house-approach/proposal-r1.png with “Да, переносим в сцену”. Implement heavy dark porch, worn plaster/timber, ruts/puddles, purposeful facade props and left cliff glimpse, preserving house layout and interactions.


2026-11-08: User approved descent as a freight magical room: doors close and room transfers the team below. Preserve bidirectional team/sheep transport; do not substitute mechanical chain elevator. Visual concept and interaction/timing still require implementation and checks.


## 2026-11-08 — утверждён объёмный магический указатель r4
Пользователь принял `design/concepts/magical-sign-r4/proposal-r4.png` и поручил перенос в Unity с сохранением глубины магии и букв, сравнением концепт/игра и видео переливания/движения букв. Контур стрелки целиком из магии; внутри глубокого облака находятся настоящие объёмные готические буквы с обводкой, текстурой и F-косами. Физическая металлическая рама и плоский camera-facing текст не соответствуют принятому решению. Сохраняются голубой акцент, палитра C и направление на дорожную точку. Это приёмка концепта, не реализации. Детали и владение: `docs/scene-studio/franks-portal-arrival/artifacts/visual-revision-r4.md`.


## 2026-11-08 — sign r4 implementation accepted; ground rejected
User accepted the actual sign with “табличка окей” after Unity comparison and videos. Preserve its current appearance; remaining earlier stylistic deviations are no longer blockers to acceptance. Mandatory feature-review-and-fix started for correctness/architecture/performance/test coverage. User rejected ground textures as ugly and boring; ground material direction is now next art scope. Ground concept pending, no new ground look approved yet.


## 2026-11-08 — approved ground road r1
User explicitly accepted design/concepts/ground-road-r1/proposal.png and requested Unity transfer. Compacted gray-brown soil, curved wagon ruts with occasional damp hollows, irregular transition to conifer litter/roots/sparse grass. Preserve palette C, lighting, accepted sign and existing route topology. Implementation currently scoped portal landing and forest road; house-ground defect documented for later. Concept approval is not finished art acceptance.


## 2026-11-08 — renewed location direction and master gate
User explicitly chooses reference1 portal-wayfinding/approved-concept.png as primary spatial architecture: spawn on road beside steep descent to river; route continues through dense dark low-light forest, used for escape from Frank. Reference2 approved portal shape remains; reference4 house approach strongly endorsed. User requests regenerate master3 and show before Meshy. New portal-master-r5.png generated via built-in GPT Image, pending approval; empty passage, no attached pavement, legible deep masonry. Prior budget5 geometry+10 texture remains gated on image approval.
User requests wind-driven bending trees and foliage; existing sea/wind sound praised and should be preserved. Water should use layered hand-drawn 2D cyclic waves optimized for pixelized screen. Occasional distant 2D ships are optional, not required scope. Geography specified river by spawn; exact river/sea connection unresolved, do not silently substitute ocean. Render seems to compress color too strongly: inspect matching captures with grading/pixel effects isolated before proposing changes; preserve palette C until concrete comparison approved. These are accepted directions, not implemented or verified behavior.


## 2026-11-09 — ветер, серый густой лес и сводный звук
Пользователь поручил команде общую систему ветра: единое направление/сила/порывы, индивидуальная GPU-реакция растительности, неподвижные корни, авторский базовый наклон; всеобщая физическая симуляция не требуется. Художественная сила ветра проверяется по игровому видео, а не количеству подключённых растений.
Для нового мрачного референса пользователь уточнил: «густые деревья, но более серые» — не заменять лес оголёнными деревьями. Согласовано подготовить три одинаковых кадра: текущий, только постобработка, обработка+пасмурный свет/туман. Эти три варианта подготовлены временно с восстановлением исходных настроек; окончательный вариант пока не выбран. Палитра C остаётся каноном.
По просьбе пользователя собран [сводный список звуков за 8 ноября](../audio/sound-list-2026-11-08.md): новые решения отделены от старого backlog, предложений и подтверждений реализации.

### Уточнение серой атмосферы — 9 ноября

Пользователь отклонил все три мягких превью: «Нужно заметно ближе к референсу». Густой лес сохраняется. Следующая итерация — более выраженное временное игровое сравнение света, тумана и обработки; постоянный вариант ещё не утверждён. Канонические ступени C не менять.

## 2026-11-09 — объединение работ за 8 ноября и ночного продолжения

Пользователь поручил собрать работы в main и отправить их в репозиторий. Интеграция ведётся в отдельном Herdr checkout, с сохранением исходных рабочих копий. Переносятся актуальные снимки main, фермы, UI, свиного облика и согласованного управления чужим телом; старые тестовые ветки не переигрываются поверх более поздних исправлений. [Состав, исключения и статус проверки](../integration/2026-11-08.md). Это решение о сохранении и объединении работы, а не новое художественное одобрение или заявление об успешном текущем прогоне тестов.

### 2026-11-09 — ночное производство дома и приёмки
Пользователь разрешил самостоятельный выбор мастеров Meshy в отдельных пределах: 5 кредитов на деревья, 50 на дом и предметы, 50 на нижний уровень. Тёплый жёлтый свет фонарей и огня разрешён в рамках C; это уточнение локальных акцентов, не замена восьмиступенчатого ряда. В новой постановке приёмки A видит признаки животного, B видит направление конвейера и управляет им, не видя содержимое. Реализация и границы проверки: [отчёт](../scene-studio/franks-house-lower-night/result.md). Принятие концептов не означает финальную приёмку моделей/игрового визуала.

### 2026-11-09 — задний двор только через дом; общий чекпоинт фермы

Пользователь подтвердил, что с леса или внешней стороны на задний двор можно попасть только через дом. Дневной вход и ночной вынос овцы используют его проход; боковые обходы не должны открывать короткий путь к подъёмнику или порталу. Две уже принятые лесные тропы к фасаду остаются. Исправление геометрии и проверка проходимости учитываются отдельно от этого правила.

При гибели одного участника вся команда возвращается к последнему общему чекпоинту. Чекпоинты частые: цель — быстро продолжить совместное приключение с друзьями. Временное падение и спасение из воды не считаются гибелью. Конкретные точки и снимки прогресса ещё проверяются. В локальной ферме подключён откат при поимке Фрэнком; полноценная сетевая сессия фермы и сетевой откат остаются отдельной работой. [Схема и технические границы](Конвеер%20Фрэнка/Конвеер%20Фрэнка%20—%20общий%20чекпоинт.md).


### 2026-11-09 — Review answers: terrace courtyard and rejected underground board

Accepted: three backyard terraces, feed near rear house door, winding carry route and dedicated sack drop/handoff spot. Preserve rear access only through house. User confirmed edits saved and clicked the Unity save dialog.

Rejected: the four-frame lower-floor concept (lift exit, inspection post, five closed-load routing gates, service corridor). Do not build this proposal. Clarification of the intended lower-floor organization is pending; previously accepted information asymmetry remains a requirement, not validation of this layout.


## 2026-11-09 — уточнение нижней приёмки
[Принята двухэтажная смена](Конвеер%20Фрэнка/Нижняя%20приёмка%20—%20двухэтажная%20смена.md): верхняя группа видит животное и управляет клеткой X/Z; нижняя читает знаки загонов и направляет голосом. Прежний блок-аут с управлением у второй группы отклонён. Команды фиксируются до конца смены; осмотр 3/5 секунд; раскрытие в загоне после размещения и листа прибытия. Это требования, ещё не реализация.

Принято пользователем 2026-11-09: после осмотра контейнер автоматически опускается на высоту загонов; группа 1 вручную управляет только X/Z. Способ подтверждения окончания осмотра пока не определён.

2026-11-09 — принято: ручная кнопка осмотра, автоматическое закрытие через 3 секунды и защитная пауза 5 секунд; отдельный рычаг отправки. При неверном результате листа животное автоматически возвращается к первому этапу осмотра, а не сбрасывает всю смену. Канон: «Нижняя приёмка — двухэтажная смена.md».

2026-11-09 — пользователь подтвердил порядок: животное остаётся в транспортной клетке до принятия листа при корректно выполненном размещении. Только после принятия — выпуск в загон; неверный лист — возврат к осмотру без выгрузки.

## Рабочий состав принят пользователем — 2026-11-09
Пользователь ответил «да, пока так» на предложенное распределение мудборда. Для следующего концепта и прототипа ночной смены принят рабочий порядок: 03 Window Watcher → 08 White Jackalope → 07 Pale Bull → 02 The Long Guest → существующая сюжетная овца. Состав предварительный, допускает пересмотр после проверки. Мастер 01 не заменяет сюжетную овцу. Это принятие концепции, не приёмка реализованных моделей/анимаций.

## План пользователя сверху — актуальная пространственная основа
Пользователь подтвердил план 2026-11-09 16:43: лифт в верхнем левом углу, длинный обходной коридор по верхней и правой границам; справа комната отдыха и кладовая. В рабочем зале загоны несколькими ярусами над водой; конвейер подаётся слева из тёмной зоны. Слева у подачи будка осмотра с лестницей; перед конвейером площадка второй группы. Вдоль нижней границы за стеклом недоступная игрокам комната смотрителя. Группа 1 в будке осматривает и управляет X/Z; группа 2 на площадке видит знаки и направляет. Пользователь подтвердил исходную нумерацию после оговорки.
Старый линейный разрез без выхода лифта, воды, помещений и комнаты смотрителя неполон. Следующий концепт следует плану пользователя. Число ярусов/загонов и способ выбора высоты дока пока не закреплены; не добавлять ручной Y без решения. Комната отдыха не означает автоматического удаления ранее упомянутого сарая из мира; точное отношение этих помещений требует уточнения при дальнейшей работе.

## Ревизия r6 — запущенная архитектура, не просто тёмный зал
Пользователь: «всё слишком облагорожено», ощущение заброшенного портала; приложены три референса коридоров (docs/scene-studio/franks-lower-art-pack/references/corridor-1..3.png). Принятое направление: тесные неровные каменные и кирпичные своды, выщербленные ступени, сырость/минеральные потёки, грубые железные решётки, глубокие тёмные проёмы, редкий утилитарный свет. Ровная декоративная кладка, чистые настилы, парадные арки и равномерные фонари не соответствуют направлению. Планировка и роли сохраняются.
Художественная интерпретация для концепта: старую запущенную оболочку продолжают использовать для работы, поддерживая только необходимые механизмы. Это не утверждение нового лора об истории комплекса. Не добавлять новый портал только из-за образного сравнения пользователя. Новые коридорные кадры — предложения, не игровая проверка. Сохранять проходимость; неровность ступеней не должна приводить к застреванию контроллера.

## r7 — магические двери и полный концепт
Пользователь подтвердил направление запущенных коридоров r6 («да, скорее так») и запросил магические двери + полный концепт локации в той же стилистике. Поддерживается прежняя планировка. Художественное предложение: тяжёлые сплошные каменно-железные двери с утопленными печатями и приглушённым голубым свечением в швах, без неонового контура и прозрачного портального полотна. Размещение у лифта, входа на рабочую площадку и будки — предложение концепта; не утверждать новые ограничения доступа сверх принятых.

## 2026-11-09 — десять точек нижней приёмки и начало Unity-прохода
Пользователь запросил десять связанных концептов, размещение по своей схеме и начало дизайна в Unity; отдельный бюджет Meshy Smart Topology — 100 кредитов. Созданы десять кадров и карта в `docs/scene-studio/franks-lower-production-2026-11-09/index.html`. Кадры являются художественными предложениями в принятом направлении r7; не доказательством точного Unity-вида. На шесть моделей с текстурами потрачено 90 кредитов, 10 не использованы.
Архитектурный проход установлен через редактор с резервной копией: закрытый северо-восточный обход, восточные бытовые комнаты, южная площадка, поднятая западная будка, два яруса над водой, южная комната смотрителя. Верхние загоны пока визуальный резерв. Сохранены объекты лифта, сарая, пользовательский waypoint и замок. Игровая система остаётся прежним прототипом; X/Z, окно 3/5, блокировки групп и автоматический возврат неверного листа этим проходом не реализованы.

## 2026-11-09 — визуальный канон концептов

Пользователь отклонил текстуры концептов нижнего уровня как несоответствующие игре. Канон визуального стиля — модель скелета. Кадры проекта и явно присланные стилевые образцы определяют язык граней, текстур и материалов. Референсы локаций задают геометрию, ощущения и цветопередачу; их фактура и техника изображения не меняют стиль игры. Правила и сохранённый пользовательский образец: [.agents/skills/concept-art/SKILL.md](../../.agents/skills/concept-art/SKILL.md). Старое одобрение планировки не означает принятия текстур. Прежние концепты/Unity этим документальным изменением не исправлены.

## 2026-11-09 — плотная стыковка окна осмотра
Клетка вплотную стыкуется с окном будки. Её внешний контур почти не виден: корпус и рама скрыты за краями проёма, за постоянными прутьями видно сразу внутреннее пространство клетки. Недопустим вид отдельного маленького ящика за окном и воздушный промежуток вокруг него. Концепты 09–10 обновлены; Unity ещё не изменена. Дополнение к стилю: чёткие грани и текстурные пятна без мыльности.

## 2026-11-09 — подтверждён опасный цикл приёмки
Повторное нажатие закрывает окно; опасное существо требуется закрыть до 3 секунд, автозакрытие на границе не спасает. Опасный загон не раскрывается группе 2 после приёмки. При провале гибнет сначала будка, затем мостик; общий чекпоинт срабатывает после всей последовательности. Канон: [нижняя приёмка](Конвеер%20Фрэнка/Нижняя%20приёмка%20—%20двухэтажная%20смена.md). Подтверждён дизайн, не реализация.

## 2026-11-11 — вывод legacy из рабочего проекта

По запросу пользователя: удалить устаревший ASCII-рендер и упоминания игрока как зомби; сохранить рабочие лаборатории движения, предметов, хватов и сетевой игры. Игрок — скелет. Поддерживаемые компоненты движения, камеры, восстановления и голоса переименовываются в Player* с сохранением GUID. Исторические исходники анимаций/моделей не удалять только из-за имени, если они используются рабочими лабораториями. Резервные сцены архивируются вне Assets. Старые исследования остаются историей, а не текущими требованиями.

## 2026-11-14 — образ ворона А и знак принадлежности

Пользователь выбрал концепт А из трёх вариантов и затем ошейник с костяной печатью из предложенных деталей. Сохраняем узнаваемую птицу и добавляем компактную деталь, обозначающую связь с некромантом. Точные форма печати, зарубка, размеры и посадка остаются предложениями до просмотра видов. [Комплект и ограничения](necromancer-raven-art.md). Модель не создавалась.

## 2026-11-14 — проверить ворона перелётом между двумя деревьями

Пользователь поручил сделать полёт и посадку в отдельной сцене, затем GIF. Реализован локальный риг и лабораторный маршрут, чтобы оценивать деформации и контакт с веткой до игровой интеграции. Новых платных запросов не было. [Сцена, GIF и проверки](necromancer-raven-flight-lab.md); это не художественное одобрение готовой анимации и не новая система событий.

## 2026-11-15 — повысить плавность полёта, сохранив 8 fps

Пользователь попросил более плавный полёт с соблюдением правила 8 fps. Ограничение смены поз сохранено; настройка взмаха, запаздывание концов крыльев, согласование стыков клипов и мягкий контакт с веткой выполнены внутри этого ограничения. Новый GIF показывает полный путь туда и обратно с непрерывным перемещением. Частота и амплитуда взмаха — текущие параметры лаборатории до художественной приёмки, не новое общее правило игры. [Детали и проверки](necromancer-raven-flight-lab.md).

## 2026-11-11 — Equipment UI

Seven cells (four clothing, amulet, two switchable hand positions), actual player/model thumbnails and pre-hub class assignment. Slot choice opens owned compatible items, shifts the entire paperdoll right and keeps all seven slots visible. The last inspected card stays on the right; equipping is separate and Back restores base composition. [Implementation and evidence](../ui/window-system.md).

### FranksConveyor — кони до дома Фрэнка, 16 ноября 2026

Бурый конь тянет существующую повозку на дороге мимо портала. Светлый конь гуляет снаружи на подходе к дому, в стороне от колеи; он не заходит в дом или в задний двор. Оба используют общий цикл с частотой смены поз 8 fps.


## 2026-11-13 — Дизеринг № 3 для общего пиксельного рендера

Утверждён вариант D / № 3: сила 0.85, 40 интервалов яркости, упорядоченная сетка 4×4. Применяется по умолчанию на камерах с ReadablePixelCanvas при выводе кадра мира. В глубоких тенях эффект плавно затухает. Палитра C, свет, внутреннее разрешение и интерфейс сохраняются. На отдельной камере эффект можно отключить через Disable Dithering.

## 2026-11-12 — тело Watcher на клипах захвата движения

Владелец поручил заменить анимацию Watcher: движение тела берётся из клипов захвата движения, код только выбирает, смешивает и слегка поправляет их. Код не строит позу всего тела с нуля. Процедурную локомоцию Watcher разрешено заменить полностью. Причина: процедурные позы ломали конечности (пример — боковая ходьба) и не дотягивали до ожидаемого качества. Если клипа нет, его не подменяют кодом; владельцу называют клип для скачивания. Решение касается только Watcher и не меняет рендер и других персонажей.

Сделан первый шаг — стойка, бег и спринт на клипах в `WatcherTerrainLab`; остальные действия пока на прежней системе. Состояние, список действий и клипов, измерения и открытые вопросы: [watcher-clip-animation.md](watcher-clip-animation.md). Скорости игрока не менялись; вопрос о них открыт.

## 2026-11-16 — Interactive well prototype

Use the approved 64×64 well and crank in an isolated review scene. The shaft mouth stays open. The prototype turns the crank while the player aims at the hub and holds E, with visible rotation as immediate feedback. Release or loss of focus stops the turn at the current angle. What turning causes is an open design question; no farm objectives or game state are attached. See the [review scene and video](../testing/interactive-well/README.md).

## 2026-11-16 — Один игрок во всех сценах, 8 fps на всех персонажах

Решение владельца. Во всех игровых и тестовых сценах, нынешних и будущих, игрок один: `Assets/Game/Prefabs/Player.prefab`. В нём собрано всё новое из разных веток: движение на UHPA и клипах Watcher, удержание предметов кооперативного игрока фермы, сеть и экипировка прежнего игрока-зомби, позы карты и воскрешения. Тело зомби (`NetPlayer`) из игры убрано, как и копии игрока внутри отдельных сцен.

Позы всех персонажей, игрока и NPC, показываются с частотой 8 кадров в секунду. Частота задана один раз в коде (`CharacterPoseCadence.Fps`). Компонент `PoseCadenceHold` удерживает позу между кадрами в самом конце кадра, чем бы она ни была построена: клипами, UHPA или аниматором. Камера, ввод и физика работают на частоте игры.

Почему: новые части жили в разных префабах игрока, поэтому на плейтесте фермы владелец увидел старое движение. Правило держит тест `SharedPlayerGuardTests`: он падает, если сцена строит своего игрока или у персонажа нет удержания позы.

## 2026-11-16 — Готический инвентарь и фокус частей тела

Пользователь счёл минималистичный экран слишком пустым и выбрал более выраженную готику: арочный контур персонажа и внешнее оформление, при простых слотах. Живой фон локации остаётся заметным, но приглушённым. При открытии персонаж показан фронтально; нажатие на слот приближает соответствующую часть тела. Возврат из выбора восстанавливает общий план. Пролёт мыши не меняет ракурс, просмотр не надевает предмет, игровой взгляд/поворот тела не сбрасываются.

Почему: свободное пространство должно объединять экран, а смена камеры — показывать прямую связь слота с областью экипировки. Это уточняет предыдущий запрос минимализма: убрать шум у ячеек, но сохранить характер Dark Fantasy. [Согласованная спецификация](../superpowers/specs/2026-11-16-gothic-equipment-focus-design.md). Длительность перехода и степень затемнения оцениваются по игровым кадрам, а не считаются окончательными численными правилами.

Последующее требование: убрать подёргивания и удерживать персонажа в спокойной стоячей позе внутри инвентаря. Поза инвентарного рендера и её границы фиксируются; камера движется только при смене области. Игровой анимационный цикл, ввод/физика и 8 fps поз не замораживаются.

## 2026-11-16 — «Тёмный собор» вместо готического минимализма

Пользователь выбрал вариант B: тёмный резной камень, светлые фаски, архитектурный орнамент и большая детализированная арка у персонажа. Каменные рамки нужны также у ячеек и боковых панелей. Это уточнение заменяет простые линейные рамки предыдущего решения. Текст остаётся живым UI, персонаж и предметы — настоящими игровыми моделями. Семь ячеек и пустая неподписанная вторая позиция руки сохраняются.

Повторные пользовательские кадры показали далёкого персонажа и сломанные голову/руки при осмотре; прежний контролируемый тест не доказывает исправление этих случаев. Для новой реализации выбран отдельный портрет из визуальных данных реального игрока: неподвижная стоячая поза, независимое от стен кадрирование и приглушённый настоящий фон локации. Это техническое решение сохраняет утверждённое поведение камеры и не меняет игровой риг. [Спецификация и критерии проверки](../superpowers/specs/2026-11-16-dark-cathedral-implementation.md). Статус реализации и текущие проверки — в UI guide.

Уточнение после игрового показа: весь дизайн рамок также должен соответствовать low-poly / PSX рендеру сеттинга. Готическая архитектура B остаётся основой; микрорезьбу и реалистичную гладкость нужно заменить более крупными гранями и грубой текстурой. Пользователь попросил пока показать текущий результат и продолжить эту стилизацию следующим проходом; текущие каменные спрайты не считать финальным художественным утверждением.

## 2026-11-16 — Утверждены тканевые колонки и открытое описание

После сравнения вариантов пользователь утвердил B: узкие тёмные тканевые подложки под двумя колонками слотов и заголовком, свободный центр и открытое описание справа. Арка, массивные каменные обводки и длинные линии сверху/снизу убраны. Четыре слота одежды идут одним столбцом; амулет и две позиции руки — другим. Пустая вторая позиция руки остаётся без подписи. Персонаж в общем плане занимает примерно58–60% высоты экрана, как на последнем присланном образце; более ранний слишком далёкий ракурс отменён.

Широкий отдельный список подходящих вещей сохраняет все семь ячеек: целиком сдвигаются персонаж и обе колонки. Осмотр приближает соответствующую область, Back возвращает общий план; описание меняется при осмотре предмета, экипировка — отдельным действием. Реальные модели и локация сохраняются. Пользователь прямо разрешил внедрение и публикацию PR. Это окончательный выбранный концепт, проверка его игровой реализации записывается отдельно. [Спецификация](../superpowers/specs/2026-11-16-cloth-equipment-implementation.md).

Последнее уточнение пользователя: основной целевой формат UI —16:9,1920×1080; дополнительная720-проверка не является визуальным ориентиром.

## 2026-11-16 — Фрэнк на клипах захвата движения

Фрэнк переведён с тестовой процедурной ходьбы на клипы библиотеки через гуманоидный аватар, по тому же правилу, что и Watcher (решение владельца от 12 ноября: тело из клипов, код только выбирает, смешивает и слегка поправляет). Охота сделана тонким слоем поверх клипа ходьбы, потому что отдельного клипа крадущегося шага нет. Тряска камеры зависит от расстояния до Фрэнка. Подробности: [frank-character.md](frank-character.md).


## 2026-11-16 — общая разметка возврата нитью

Пользователь утвердил редактируемые объекты Unity как стандарт для всех будущих локаций: отдельные объёмы необратимого падения, рамки посещения безопасных площадок и вручную расставленные места посадки. Последняя посещённая пригодная площадка имеет приоритет. Проверка пола, свободного места и исключения опасной зоны остаётся обязательной при каждой посадке. См. [контракт разметки](thread-return-authoring.md).


## 2026-11-16 — нити движения отделённого черепа

По запросу пользователя погибшее тело больше не удерживает нити черепа. WASD задаёт направление тяги; перед прыжком нити сначала стягиваются, затем рывком поднимают и тянут череп вперёд. Нить возврата из опасной зоны сохраняется. См. [смерть и движение черепа](player-death.md).

## 2026-11-16 — новый мастер ворона и Meshy V19

По прямым указаниям пользователя выбраны гладкая голова, три тёмных вороньих глаза, стройный силуэт и сломанный кандал на одной лапе; татуировки и прежний ошейник отменены. [Мастер спереди/слева/сзади](../../design/concepts/necromancer-raven/master-v19/README.md) отправлен в одну multi-image задачу Meshy. [Сохранён исходник и бюджетная копия 998 треугольников](../../output/necromancer-raven/meshy-three-eye-v19/README.md): цель 1000 дала 1048, поэтому отдельно выполнено бесплатное локальное уменьшение без изменения головы/глаз и текстуры. Технические проверки не означают художественного принятия или готовности нового рига. Позиция третьего глаза на лбу и левая лапа — решения для согласованности ракурсов; новые способности/физика цепи не назначены.

## 2026-11-17 — актуальный аватар Watcher

Пользователь подтвердил игровой силуэт скелета с открытыми рёбрами, парящим черепом и отдельной нижней челюстью. При работе над артом, анимацией и аксессуарами используем [актуальную модель Watcher](README.md#игровой-персонаж). Gloom Sprout и P54 сохраняют статус исторических референсов.

## 2026-11-17 — вариант B для света «Конвеера Фрэнка»

После [сравнения с камеры игрока](../testing/player-lighting-study.md) принят вариант B: ослабить общее заполнение, оставить читаемые ориентиры в ближней зоне и тёмные промежутки между ними. Первый проход — только в сцене «Конвейер Фрэнка», с существующей палитрой «Пепельная ночь». Уровни яркости из лаборатории служат ориентиром, а не общими настройками. Направленный звук из-за поворота отложен до этапа полировки; реализация звука в этот проход не входит.

## 2026-11-17 — гарантированное место возврата

Уточнение пользователя: площадка становится недоступной по правилам уровня или до посещения. Занятость посадок не должна оставлять игрока без возврата. Если открытых посещённых площадок не осталось, используем защищённый резерв текущей фазы, рассчитанный на всю группу; переход не закрывает прежний резерв, пока новый не готов. [Контракт разметки](thread-return-authoring.md).

## 2026-11-17 — места посадки и провал вылазки

По уточнению пользователя площадки возврата не имеют фиксированного числа слотов: три маркера в текущей сцене — разметка, а не предел. Вылазка продолжается, пока жив хотя бы один участник. При гибели последнего живого участника вся команда откатывается к последней контрольной точке. Правило действует для любого размера группы, включая соло, и не влияет на вместимость площадок. [Контракт разметки](thread-return-authoring.md).

## 2026-11-21 — English interface baseline

The user requested one consistent interface language and selected English. Current shared gameplay HUD, atlas, farm interactions/tasks/signage, dialogue controls/content and voice settings use English; affected serialized display labels and setup passes follow the same choice. This addresses the mixed Russian/English controls seen in the compact HUD. Player-entered names and the existing menu language selector are preserved; English is the default for new profiles. Validation and scope are recorded in docs/ui/gameplay-hud.md.

## 2026-11-23 — пробуждение и удары Фрэнка

Фрэнк может проснуться от шума после освобождения овцы. Если команда прошла дом тихо, погоня начинается на тропе. Удары Фрэнка не отрывают руки Watcher. Урон, паузы и восстановление после попадания калибруются в прототипе. [Правила охоты](farm/frank-hunt-proposal.md).


## 2026-11-23 — смертельный захват Фрэнка

По указанию пользователя Фрэнк одной рукой хватает Watcher за плечо, поднимает и свободной рукой бьёт в лицо. В момент удара Watcher погибает при любом запасе здоровья. По следующему уточнению пользователя толчок убран, захват остаётся единственной атакой Фрэнка. Руки Watcher и существующие правила восстановления сохраняются. Стороны рук, окно уклонения до хвата и длительности выбраны для плейтеста. [Правила охоты](farm/frank-hunt-proposal.md#атаки-и-травмы-watcher)


## 2026-11-24 — реакция Watcher на захват

В момент хвата Watcher проигрывает собственную реакцию тела, видимую напарникам. Игровой вид жертвы остаётся от первого лица до смертельного удара. Для просмотра атаки используются две отдельные записи с игровых камер жертвы и напарника. [Правила захвата](farm/frank-hunt-proposal.md#атаки-и-травмы-watcher)


## 2026-11-24 — хват Watcher и направление удара Фрэнка

По уточнению пользователя Watcher пытается отжать удерживающую руку Фрэнка, держась одной кистью за запястье и второй за предплечье. Он роняет вещи при хвате, а его взгляд остаётся на Фрэнке до удара. В открытом пространстве череп летит 3–5 метров по направлению удара. Тело рассыпается в пепел на месте. [Правила захвата](farm/frank-hunt-proposal.md#атаки-и-травмы-watcher)

## 2026-11-24 — ритм и опора атаки Фрэнка

Камера остаётся в точке хвата с лёгким покачиванием. При 8 кадрах в секунду два кадра занимает замах и один кадр занимает резкий хват. Подъём Watcher сочетается с поворотом плеч и шагом правой ногой назад. Удар правой рукой происходит с шагом той же ногой вперёд, затем корпус по инерции наклоняется вперёд. Левая нога остаётся опорной. [Правила захвата](farm/frank-hunt-proposal.md#атаки-и-травмы-watcher)

## 2026-11-24 — высокий хват и пауза перед ударом Фрэнка

Во время захвата Watcher висит за плечо вертикально, ногами вниз. Фрэнк поднимает удерживающую руку выше головы и выдерживает паузу, чтобы игрок успел увидеть угрозу до смертельного удара. При 8 кадрах в секунду анимация длится 3 секунды. Между хватом и ударом проходит около 1,125 с. [Правила захвата](farm/frank-hunt-proposal.md#атаки-и-травмы-watcher)

## 2026-11-24 — стойка Фрэнка и хват за ключицу

Захват использует ширину опоры модели Фрэнка. Он ставит правую ногу назад и вперёд по своей стороне, а левая стопа остаётся на месте. Левая кисть держит Watcher за внутреннюю часть ключицы непосредственно под черепом. В камере жертвы собственная модель скрыта целиком, чтобы отдельные руки не выглядели висящими в воздухе. Напарник видит хват и обе руки Watcher. [Правила захвата](farm/frank-hunt-proposal.md#атаки-и-травмы-watcher)

## 2026-11-24 — камера во время высокого хвата Фрэнка

По уточнению пользователя удерживающая кисть Фрэнка остаётся под камерой Watcher. Камера поднимается по вертикали вместе с черепом, сохраняя горизонтальную точку хвата. Фрэнк приподнимает голову и смотрит на Watcher. [Правила захвата](farm/frank-hunt-proposal.md#атаки-и-травмы-watcher)

## 2026-11-25 — интерфейс «Конвейера» после просмотра вариантов

Приняты действующие главное меню, экипировка, прицел, подбор и индикатор предмета в руках. Осмотр даёт основную часть экрана предмету. Описание открывается по запросу. В записке личное впечатление игрока идёт ниже текста и отличается цветом. Атлас использует большую область плана и компактные элементы управления. Тишина и погоня используют вертикальный индикатор микрофона справа. Подсказки Некроманта остаются в мире. Манифест используется у клерка во время сортировки.

При общей гибели команда видит красную луну с контуром глаза. Голос и ворон убраны из этой сцены. Откат сохраняет существующие правила.

В лавке все предложения видны сразу. Заголовок использует шрифт мировых подсказок, а редкость передаётся цветом названия и подсветкой предмета. Выбор компоновки и назначение редкости остаются на согласование. [Пять прототипов](../../design/ui/necromancer-gift-review/README.md).

## 2026-11-25 — synthesized dialogue

The user chose to reveal letters in time with the synthesized voice and to show the full current line on one press. Each speaker has a distinct tone, with tempo adjustable per line. Frank speaks more slowly and in a deep bass with slightly erratic timing. The exact mix and tuning can be judged in-game.

## 2026-11-25 · Быстрый присед Watcher

Обычное движение по Ctrl переходит на быстрые шаги на согнутых ногах. В приседе Watcher может поднимать и переносить двуручные предметы по действующим правилам тяжёлого хвата. Ползание после потери ноги остаётся отдельным состоянием.

Стартовая настройка скорости приседа — 75% обычной ходьбы. Темп и высоту позы проверяем в игре по контакту стоп, хвату и прохождению под балкой.

## 2026-11-27 — исправление визуального стандарта UI

Пользователь отклонил шрифты и цвета кандидата PR117 и уточнил: использовать оформление уже готовых утверждённых сцен. Новая сессия не отменяет сохранённые решения. Обязательный вход в контекст добавлен в корневой AGENTS.md: [визуальный стандарт UI](../ui/visual-standard.md) и утверждённые источники. Departure Mono берётся из меню/HUD, PT Serif сохраняется для принятой тканевой экипировки, заголовок лавки использует файлы шрифтов действующих мировых подсказок. Изменения общей библиотеки и новые кадры остаются кандидатом до просмотра пользователем; PR117 переведён в черновик. Наличие префабов и успешных тестов не считается приёмкой внешнего вида.

## 27 ноября 2026 — скример у окна и отключка пленника

После просмотра игрового фрагмента пользователь попросил сделать появление Фрэнка у окна резким и добавить отдельную сцену для пленника. Свободные игроки получают управление у порога и поднимают лестницу, пока пленник отключается. Пленник пропускает путь в подвал и приходит в себя в клетке. [Ночной захват](farm/night-capture.md)

## 27 ноября 2026 — последовательность захвата у окна

Пользователь уточнил постановку после просмотра записи. Фрэнк выскакивает с коротким рыком, хватает поднимающегося и втягивает его через открытый проём. Лестница падает после исчезновения пленника в комнате. Движение Фрэнка строится вокруг опоры на подоконник, подъёма тела и отступления. [Ночной захват](farm/night-capture.md)

## 27 ноября 2026 — звуки персонажей без речи

Пользователь задал правило для всей игры. Реплики передаются текстом. В сценах можно использовать нечленораздельные звуки персонажей, включая дыхание, хрип и рык. Выпад Фрэнка сопровождается коротким звуком из бесплатного набора itch.io.

## 27 ноября 2026 — рэгдолл, взгляд пленника и физика лестницы

По замечанию пользователя Фрэнк тянет пленника за плечо с физическими конечностями. Взгляд пленника следует за Фрэнком до удара. Лестница получает небольшой толчок от окна после того, как тело прошло в комнату, и падает под действием гравитации. Рык и сигнал фокуса у окна удалены. [Ночной захват](farm/night-capture.md)

## 27 ноября 2026 — плавность камеры и момент удара

Пользователь подтвердил остальную постановку и попросил сгладить движение камеры при протаскивании. Удар начинается после того, как весь рэгдолл прошёл раму. Фокус напарника на падении лестницы продолжается независимо от отключки. [Ночной захват](farm/night-capture.md)

## 2026-11-27 — вращающийся костяной обод

В групповом диалоге вращается обод, а верхняя искра остаётся указателем. Отличимые цвета связывают дуги, печати и строки соответствующего ответа; номер сохраняет связь и без цвета. Пользователь попросил более длинное торможение: оно начинается раньше и остаётся заметным в конце того же серверного окна. [Костяной обод](bone-seal-wheel.md).

## 2026-11-29 — прямой причал нижней приёмки

Автор выбрал схему A из трёх планировок за компактный ряд доков и короткий возврат с овцой к лифту. Она заменяет двухъярусную схему от 9 ноября. Группа из 2–4 игроков распределяет осмотр, пульт, каталог и накладную между двумя рабочими зонами и может меняться местами. Обращение к столу, сдача листа и оценка описаны в решении от 30 ноября. Пять дневных и два обычных ночных груза сами выходят в загоны. Последней ночью прибывает овца для переноски через сервисную защёлку. Её положение уточнено в решении об отдельной станции осмотра ниже. [Решение, схема и границы реализации](../superpowers/specs/2026-11-29-franks-conveyor-lower-level-design.md)

## 2026-11-30 — первое дежурство у причала

Автор утвердил усталого и тревожного рабочего за переговорным стеклом. Он ведёт игроков через первую настоящую поставку и отвечает на повторный стук. При осмотре второй ночной собаки сначала заметно отражение, затем она появляется в боковом окне. Сервер отдаёт краткий фокус первому инспектору. Его напарник продолжает работу. Сработавший эпизод переживает восстановление чекпойнта. Раздельные поля и печать позволяют исправить накладную до её сдачи. [Подробное ТЗ](../superpowers/specs/2026-11-30-franks-lower-player-experience.md)


## 2026-11-30 — отдельная приёмка, выход пустого вагона и видимые загоны

Автор отделил осмотр от первой ячейки. После выгрузки пустая клетка едет к концу прямой, поворачивает на 90° и возвращается к подаче за кулисами. Другой кузов приходит к окну с новой поставкой. Группа видит выгрузку и смену вагонов, в том числе последнюю дневную, с рабочих постов. У отдельной приёмки остаётся сервисная защёлка и короткая дорога к лифту с овцой. [Ход поставки и схема рельсов](../levels/franks-lower-straight-dock.md#путь-клетки-через-приёмку)

Клетка и пронумерованные загоны получили металлические прутья с текстурами из проектных паков 64×64. Из будки игрок различает морду и видовую реакцию каждого из шести животных. С настила напарнику видны уже выпущенные существа. Потолок, стены в углах и крепления над рельсами образуют замкнутый зал. [Поведение у решётки](../levels/franks-lower-creatures.md#поведение-за-смотровой-решёткой)

## 2026-11-30 — полевой определитель и осмотр своим светом

По отзыву автора книга открывается щелчком по обложке, а физические страницы задают направление перелистывания. У каждой поставки собственная особь. Приметы частично пересекаются, чтобы оператор и напарник сравнивали сочетание наблюдений. Внутреннее освещение вагона заменено использованием собственного фонаря или броском светящегося камня. При попадании животное реагирует и пробует выломать прутья. В седьмом осмотре сохраняется внезапный момент и требуется видимая угроза. Поведение в загонах разнообразнее и доступно для наблюдения с настила. [Спецификация](../superpowers/specs/2026-11-30-franks-lower-observation-design.md)

## 2026-11-30 — ночная гончая и ощущение механизмов нижней смены

В седьмой поставке вместо появления из стены игроки видят выпад реальной особи из глубины клетки. Гончая отличается от дневного пса силуэтом. Обе собаки двигаются с собачьей походкой, а семь грузовых особей получают коэффициент масштаба 1,5 относительно прежних экземпляров. Масштаб овцы сохраняется.

Игроки освещают клетку сами. Светокамни должны светиться собственной поверхностью. В корпусах шахтных фонарей используется существующая анимация огня. Обычный ход клетки плавно набирает и теряет скорость, а резкое торможение имеет отчётливый звуковой акцент. Книга использует присланный звук и небольшое изменение питча от действия к действию. Громкость шагов игроков и существ уменьшена в четыре раза. [Грузы и признаки](../levels/franks-lower-creatures.md#ночная-гончая-и-читаемость-признаков--30-ноября) · [Источники звука](../levels/franks-lower-audio.md)

## 2026-11-30 — Бумажная накладная нижнего конвейера

- Камера только у приёмщика наклоняется над листом. Приёмщик заполняет два поля и возвращает управление выходом из режима. Вид выбирается из видов каталога, загон — из номеров доков. Оба поля начинаются пустыми. Лист можно оставить и продолжить работу позднее.
- Печать закрепляет выбранные поля за текущей поставкой. Подписанный лист получает поставивший печать игрок. Его передают старому рабочему через окошко, когда клетка остановилась у загона. При отключении или выбытии держателя из смены напарник может забрать подписанный лист со стола.
- Рабочий принимает заполненный лист и начинает выгрузку. Сервер сравнивает вид, загон в накладной и фактический док после входа животного в загон. За верную сортировку каждый активный участник смены получает 10 «Наставления Некроманта» в существующий кошелёк, за ошибку смена продолжается с наградой 0. По одному результату на поставку. В отдельном запуске результат виден без записи в кошелёк общей вылазки.
- Служебная защёлка ночной овцы ведёт к отдельному сценарию спасения. Для неё накладная не требуется.

## 2026-11-30 — Светокамень как нагретый уголь

Автор отклонил пять эскизов свечения и выбрал образ раскалённого угля. Предпочтительный признак — широкое свечение под тёмной обугленной коркой. Другой оттенок допустим. Первый вариант для сравнения использует красный переход к оранжевому, карту жара 64×64 и локальный свет для чтения клетки. Конкретный оттенок принимается по кадрам с игрового расстояния.

## 2026-12-01 — единый ворон и диалоги NPC

У ворона один игровой префаб для всех сцен. Поверхность принадлежит сцене. Место посадки задаётся точкой контакта лап с поверхностью и направлением взгляда. В разных встречах тот же ворон может прилетать, садиться, говорить и улетать по своим сценариям.

Говорящие NPC используют общую структуру. Конфигурация NPC задаёт тембр звукового сопровождения и содержит доступные этому персонажу диалоги. Событие передаёт идентификатор диалога и момент, когда он становится доступен. Для точки посадки уже есть рабочий пример в системе подсказок. [Авторские точки маршрута ворона](necromancer-hints-runtime.md#полная-встреча-с-вороном)

Один базовый класс должен подходить ворону и Фрэнку. Перевод Фрэнка на общую структуру сохраняет его текущую игровую логику и правила встреч.

## 2026-12-12 — список онлайн-комнат вместо прямого IP

Хост создаёт комнату, и она появляется в списке у других игроков. Подключение идёт через Unity Multiplayer Services (Sessions поверх Relay), поэтому IP и проброс портов не нужны.

- Список раздельный по точке входа: главное меню показывает только комнаты хаба, ферма — только комнаты фермы. Почему: игрок должен до нажатия знать, куда попадёт, а запуск меню и фермы несовместим.
- Видны только комнаты той же версии сборки (версия игры и коммит Git). Почему: разные сборки на плейтестах иначе падают с непонятной ошибкой.
- В строке: название, хост, игроки «2/4», место и метка закрытой или полной комнаты. Закрытая — экспедиция уже ушла; такая строка видна, но недоступна.
- Хост выбирает видимость: «в списке» или «только по коду». Вход по коду сохранён.
- На ферме полноценный список из тех же общих префабов, что и в меню.
- Режим стримера не меняется: он по-прежнему скрывает код комнаты.
- Прямое подключение по IP остаётся скрытой опцией разработчиков: в редакторе, development-сборках и с флагом `-direct-connect`.

Решение принято пользователем в чате 2026-12-12. [Как устроено](../team/multiplayer-sessions.md)
