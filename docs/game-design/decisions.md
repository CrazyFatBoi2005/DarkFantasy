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

## 2026-11-07 — принята палитра C «Пепельная ночь»

После сравнения одного кадра ReadablePixelLab со скелетом пользователь поручил оставить C вместо прежней палитры. В ReadableTone.shader заменены восемь опорных цветов: #050609 #12151D #2C2D35 #424348 #595B59 #85867E #BDBAA9 #F1E6CC. Холодные тени, пепельные полутона, костяной свет. Начало накопления ramp = stops[0] сохраняет ненулевой теневой цвет. Сила палитры и освещение не менялись; дополнительные четыре акцента не внедрялись. Это замена ряда там, где включена палитровая обработка, не включение её во всех сценах. Сравнение: output/palette-c-comparison/comparison.png. Проверка постоянного шейдера: output/palette-c-accepted/original.png (имя original здесь означает основной шейдер, уже C). ShaderHasError=false. ReadableRendererTests: 1/1 упал на яркости неизвестной поверхности (5 при пороге 3); повтор на старом шейдере дал идентичный результат — существующая проблема.

## 2026-11-14 — образ ворона А и знак принадлежности

Пользователь выбрал концепт А из трёх вариантов и затем ошейник с костяной печатью из предложенных деталей. Сохраняем узнаваемую птицу и добавляем компактную деталь, обозначающую связь с некромантом. Точные форма печати, зарубка, размеры и посадка остаются предложениями до просмотра видов. [Комплект и ограничения](necromancer-raven-art.md). Модель не создавалась.

## 2026-11-14 — проверить ворона перелётом между двумя деревьями

Пользователь поручил сделать полёт и посадку в отдельной сцене, затем GIF. Реализован локальный риг и лабораторный маршрут, чтобы оценивать деформации и контакт с веткой до игровой интеграции. Новых платных запросов не было. [Сцена, GIF и проверки](necromancer-raven-flight-lab.md); это не художественное одобрение готовой анимации и не новая система событий.

## 2026-11-15 — повысить плавность полёта, сохранив 8 fps

Пользователь попросил более плавный полёт с соблюдением правила 8 fps. Ограничение смены поз сохранено; настройка взмаха, запаздывание концов крыльев, согласование стыков клипов и мягкий контакт с веткой выполнены внутри этого ограничения. Новый GIF показывает полный путь туда и обратно с непрерывным перемещением. Частота и амплитуда взмаха — текущие параметры лаборатории до художественной приёмки, не новое общее правило игры. [Детали и проверки](necromancer-raven-flight-lab.md).
