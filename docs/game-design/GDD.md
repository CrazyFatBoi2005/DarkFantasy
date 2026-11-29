# DarkFantasy — accepted design excerpt

Scope: confirmed item interaction decisions from November 1 and world/hub direction from November 2, 2026. The restored historical design archive is indexed in design/README.md; newer decisions here supersede conflicting archival proposals.

## Актуализация — 2026-11-11

Игрок — скелет, не зомби. Старые описания выбора зомби-модели ниже являются историей итераций и не определяют текущую идентичность игрока. ASCII-рендер выведен из использования по запросу пользователя; используется Readable renderer. Это не меняет лор существ и NPC, описанных как зомби.

## Возврат в игровую область

После необратимого падения тело рассыпается, а череп возвращается нитью на посещённую безопасную площадку. Если посещённые площадки ещё не открыты или закрылись, игрока принимает защищённый резерв текущего участка. Для каждой достижимой фазы резерв вмещает всю команду. Опасные зоны, площадки и точки посадки выставляются вручную в сцене каждой локации. Фиксированного числа мест на площадке нет. Если не осталось ни одного живого участника, вылазка провалена и группа откатывается к последней контрольной точке и теряет прогресс, полученный после неё. [Правила разметки и проверки](thread-return-authoring.md).

## Item interaction

The first-person player aims at nearby items. A small open-palm cursor appears only when the aimed item can be picked up with the available hand. The cursor and pickup share target eligibility. Walls block selection; occupied hands and currently unsupported two-handed items do not show a pickup cursor.

E interacts and picks up with an empty hand. Q is the release control. Tap Q with a one-handed item while aiming at a suitable surface in reach to place it. A tap into open space makes a quick throw. Hold and release Q for an aimed throw. A tap releases a bulky throwable at the hand. Heavy items that cannot be thrown use Q to place on a valid surface. The throw preview shows the arc and first-contact marker. Cancelling via focus loss, menu unlock or pause keeps the item in hand.

## Throw timing and strength

Throw speed oscillates according to `(sin(x) + 1) / 2 * power`, normalised to 0–1. The implementation starts the cycle at its minimum. The player must coordinate direction and release timing: waiting longer does not guarantee a stronger throw. Visible trajectory changes provide feedback about the current result.

Maximum power depends on hero strength: base launch speed multiplied by a per-hero strength multiplier. Each hero is intended to have stats and perks, but this slice only supplies the strength input. No progression curve, perk catalogue or character roster is approved here.

## Rendering and forecast limits

Trajectory and contact marker are depth-tested world geometry and follow the common gameplay renderer. Preview uses the same initial launch velocity, centre of mass, gravity and damping as release. Collision checks use a conservative enclosing sphere. Obstacles are treated at their current poses; the preview stops at first contact and does not predict bounces or rotation.

## Provisional tuning

Current defaults: base speed 6 m/s (preserves the existing field), cycle 1.6 s, tap threshold 0.35 s, strength multiplier 1, preview horizon 3 s. These are implementation defaults and playtest hypotheses, not validated balance targets.

## World and hub direction — 2026-11-02

Rework existing starting locations with gothic architecture referencing Dark Souls 3 and Baldur’s Gate 3. The user endorsed exploring early learned oracles in a dark-fantasy civilization. The hub population is predominantly zombies, with fairies and other inhabitants also present. All subjects of the alchemist are zombies; the alchemist is not a zombie. “Зубная мафия” (Tooth Mafia) is an organization of fairies who trade teeth and sometimes knock them out. Their relationship to the alchemist is not yet defined. This does not establish the player’s condition, inhabitants of other locations, zombie intelligence, hostility, or the cause of undeath. Specific architecture and gameplay changes still require proposals and GPT Image previews followed by user approval.

## Oracle visual identity

The name “Оракул” and an emblem depicting a neural structure are an accepted visual direction. Exact geometry, materials and placement remain proposals.

## Classes — 2026-11-02

The user approved replacing the proposed Alchemist player class with the working-name Kostoprav (Костоправ): a zombie who detaches and retrieves their own head. The proposed core is switching control between the detached head's viewpoint and the body, using the head for scouting, narrow openings and voluntary teammate-assisted throws. Exact controls, body perception, head mobility, retrieval, loss recovery and limits remain unresolved; this approval is a concept decision, not an implementation specification. This player class does not replace or redefine the established alchemist NPC.

The user set a maximum of four players, rejected character-level progression, and wants mandatory class selection before the session or in the first mission. The current proposed roster is Strongman, Mage, Acrobat/Rogue (Ловкач), and Kostoprav; the first three still need individual design review. Players should share the main activities rather than have permanent delegated chores. Required obstacles must be completable regardless of class, with different class approaches.

The user's proposed replayability structure is a linear story and authored locations, a hub poster listing artifacts to acquire, class and loot variation, and failed missions retried with different requested items. Detailed failure scope, persistence, duplicate-class rules and ability/item dependency remain open. No balance values are approved.

### Kostoprav split control and perception — accepted 2026-11-02

The player switches control between a detached rolling head and a walking body that can pick up and handle items. The inactive part stays in place; the body retains held items. Exact inputs, separation/reassembly and recovery rules remain to be designed.

The head provides ordinary vision for scouting and orientation. The headless body perceives only black-and-white boundaries of surfaces immediately around itself, independent of lighting. This is deliberately uncomfortable navigation: obstacles become apparent almost at contact, with no clear advance view of passages or distant space. Darkness gives a narrow advantage over ordinary unlit vision because immediate boundaries remain perceptible, not because the body gains convenient night vision. Do not tune the radius for comfortable walking or picking up items. The exact radius and visual treatment require playtesting. This supersedes earlier proposals of a comfortably readable nearby area or viewing body control exclusively through the detached head.

### Class appearance — latest user direction, 2026-11-02

All four classes use identical underlying zombie bodies and the original zombie's characteristic asymmetric eyes (one large tall ivory eye, one smaller rounded ivory eye, tiny black pupils, dark socket rims). The scalp is smooth, intact and bald, without the earlier tuft/dent/hole. Existing costume concepts are endorsed subject to these corrections. Keep the original plain shoe and add a second shoe specific to each costume on the previously bare foot. Differences come from costume overlays, not class-specific anatomy. This latest instruction supersedes earlier visual proposals for differing physiques, forehead stitches or two wholly new matching shoes. Master references are image concepts; exact shared geometry must be enforced on the model during integration. This appearance approval does not independently approve lobby selection policies or all ability details.

### Modular base character — 2026-11-02

The user explicitly chose one base model, with class hats, shoes, belts and other costume pieces modeled separately and fitted to it. Four base reference views are requested: front, anatomical left, anatomical right, back. Do not generate four independently rigged class bodies. The working references show a common plain ragged tunic with no belt and both feet bare, allowing all footwear to remain separate; this undressed-base presentation is an implementation proposal, not a new requirement to remove the original shoe from final class looks. The original plain shoe remains a separate shared accessory for the left foot, with a class shoe on the right. Asset list and attachment proposals are in modular-character-assets.md.

### Toothless base and collectible teeth — 2026-11-02

The user requires a better-centered anatomically plausible nasal aperture and a base zombie with NO initial teeth. The mouth must support tooth attachment slots. Teeth are ordinary, basic and identical across players; each acquired tooth is installed into a randomly chosen free slot. Existing teeth must not be baked into the base mesh or texture. This supersedes older references showing starting teeth. Slot count, exact layout, acquisition timing/sources and full-mouth overflow remain open. An eight-slot (four upper/four lower) layout is a working proposal, not an approved balance value. See teeth-and-mouth.md for modeling requirements and proposed placement rules. Do not infer tooth currency, stat benefits or a relationship to the Tooth Mafia.

### Latest PSX base direction and generation preferences — 2026-11-02

Latest user correction: the intended zombie is small and low-stature, using the supplied compact skeleton as a frame/proportion reference. It does not establish replacing the zombie with exposed bones. Match genuine coarse PSX/low-poly examples: simple polygonal shapes and low-resolution painted textures, without the previous studio-render surface detail. Nose should be a small soft centered mark; do not display tooth sockets or detailed mouth interiors in concept art. Base remains toothless. Socket transforms for later tooth placement remain a production requirement, not visible holes. Eight slots were never approved.

User authorizes Meshy generation only on their commands, using the cheapest suitable model and 3000 polygons for base models. Do not silently change that requested budget or spend generation credits while merely preparing images. A lower final triangle budget can be tested later if silhouette and animation permit. Distinguish generator polygon count from actual exported triangles.

### Matching fingers and 1000-triangle base — latest November 3 instruction

User reports that inconsistent hand drawings produce a claw on one side and fingers on the other, and requests fingers on BOTH hands with a 1000-polygon base target. This explicitly supersedes the earlier 3000 target. Use simplest cheapest suitable Meshy model on a generation command. Updated references propose five matching simple digits per hand (thumb plus four fingers), separated enough to be readable, without realistic fine hand detail. The image series is a concept; actual count and hand topology require inspection of the future mesh. No paid generation is implied merely by editing reference images.

## Menu and hub implementation — 2026-11-03 integration

The approved terminal menu uses Departure Mono, Russian/English, adaptive layout and animated pixelated HOST/JOIN illustrations. Unselected choices are smaller and grayscale. Streamer mode masks the room code while retaining copy functionality. HOST/JOIN connects into PortalFloor; all connected players must gather physically inside its portal for three continuous seconds. Leaving resets the countdown. Escape opens the session/settings menu. The current destination is the Maze testbed, not campaign content. Canonical source: design/15-hub.md and newer design/24-hub-floors.md; implementation and verification: docs/ui/adaptive-menu.md. This section does not replace the item, character or narrative decisions above.

## Shared ASCII rendering — 2026-11-03

Accepted preset B: 240 columns at 16:9, 45% ASCII and 55% original scene. Fixed internal world canvas height 1080; UI remains at display resolution. Wide screens add horizontal view and proportional columns. See [runtime behavior and validation](ascii-runtime.md). Parameters remain adjustable.

## Shared base and collectible teeth — 2026-11-03

The supplied Gloom Sprout is the default shared player body (measured1544 triangles), with native finger weights. Walking/running clips feed existing hybrid procedural locomotion; supplied get-up clips feed existing recovery. Teeth are common separate3D objects, installed into a random free invisible mouth socket on pickup. Existing occupied slots stay stable; a full mouth leaves the pickup available. Eight positions are a configurable prototype, not an approved final count. No tooth stats, prices or Mafia extraction mechanics accepted yet. See [integration](gloom-sprout-integration.md) and [teeth implementation](../collectible-teeth.md). Clothing kits remain [proposals](wardrobe-class-kits-proposal.md).

### Footwear update — 2026-11-03

User supersedes the common-left/special-right shoe plan: both feet use the class-specific shoe design. Common brown C01 cancelled. Generate one shoe design, mirror its geometry for the opposite foot; retain two wardrobe slots. See wardrobe-class-kits-proposal.md for revised pair budgets and isolated references.

## Cold fog and lighting — 2026-11-03

Accepted cold distance fog and scene lighting pass over ASCII B. Shared camera fog replaces native material fog; UI and unknown hints retain readability. Near surfaces use cool fill and warm local lights. No additional palette reduction/dithering. See [parameters and validation](cold-fog-lighting.md).

## Fog visibility correction — 2026-11-03

Objects inside fog lose contrast and edge/detail readability. Sky and distant geometry converge; post-ASCII depth diffusion softens distant strokes. Nearby faces and native UI stay clear. Unknown world marks also dim with fog while identity remains concealed. See [current rendering and checks](fog-visibility-loss.md).

## 2026-11-04 — Equipment-driven characteristics, no stat progression

Accepted user direction: remove the old allocation/upgrade of character stats; the user finds it tedious. Loot remains and may influence dice results. Prioritize more items and meaningful interactions between them. Classes and equipped items must contribute to each player's characteristics. Requested implementation scope includes a base item, composable mechanics/rules, and a new reusable scene for item/mechanic experiments.

This supersedes stat-point progression in design/14-stats-and-rolls.md and the XP-to-stat-points reward in design/20-core-mechanic.md. Exact characteristics, class bonuses, dice modifier rules, stacking, equipment slots and persistence remain under discussion. No new numeric balance or replacement XP reward is accepted. The old party-size stat budget must be reconsidered rather than copied into the new system. No implementation completed for this request yet.

## 2026-11-04 — Six characteristics retained

User explicitly approved keeping Strength, Dexterity, Constitution, Intelligence, Wisdom and Charisma without manual stat progression. Class base values and equipment modification/combination rules are the next design discussion; no numeric class profiles, stacking rules or equipment limits approved yet.

## 2026-11-04 — Fixed equipment prototype and deferred crafting

Accepted: retain six direct stat modifiers (STR/DEX/CON/INT/WIS/CHA), without manual progression; initial class numbers are playtest settings. Implement fixed typed equipment slots now. Free placement (including multiple hats and gloves worn on head/feet) and stitching same-type items are ideas explicitly deferred, not approved mechanics to implement now. See [deferred ideas](equipment-experiments-deferred.md) and [prototype rules and usage](item-mechanics-lab.md). Prototype effect combinations remain tunable; no production lobby/network or physics tuning is implied.

### Route-based fog (approved 2026-11-04)

Fog is an independent togglable component with a baseline state. Each transition has two complete endpoint states and a scene-edited 3D route; intermediate points only shape the path. Progress follows arc distance and reverses on return; leaving the corridor retains the achieved value. Separate transitions compose multiple changes. Each player camera maintains its own state; inspector priority resolves overlaps. Particle/throw visibility uses their own depth. See [route-fog.md](route-fog.md).


## 2026-11-04 — Подключение экипировки к игровому персонажу и сети

По запросу пользователя игровое состояние отделено от визуала, характеристики кешируются, экипировка подтверждается хостом. NetPlayer использует ту же систему, что лаборатория; реальные модели сохранены. Учтены 11 утверждённых слотов. Сила подключена к физическому броску, остальные характеристики — к проверкам. Числа остаются гипотезами плейтеста. Реализация и ограничения: [сетевая экипировка](network-equipment.md).

## Farm sheep quest and immersive inspection — 2026-11-04

The user specifies a farm pen containing 50 visually identical sheep, exactly one with hidden human eyes. Holding the correct sheep and succeeding at a Charisma check causes human eyes to emerge. Intelligence affects personal inspection text, not this Charisma check. Object inspection supports rotation and a translucent panel to the right with description or thought transcript. The necromancer issues a quest drawing, each player has their own copy, inspected through the same system. Immersive interpretation is the intended experience. Sheep colour, exact farm layout, retry rules, reveal visibility/persistence and animation details remain proposals. This does not yet establish the farm as campaign quest #1.

Canonical details and separate work packages: [farm](farm-sheep-quest.md), [inspection](item-inspection-thoughts.md), [sheep concept/animation](sheep-art-animation.md), [quest door](necromancer-quest-door.md). Design and concept phase; runtime implementation has not been performed for this request.

## Sheep interaction and embodied dice checks — 2026-11-04

The user approved the fluffier sheep concept; face and eyes remain approved. E near a sheep turns it toward the player for a close head grip and torch/candle illumination. Ordinary sheep struggle and turn their heads chaotically; the cursed sheep remains completely still and stares. This explicitly supersedes the earlier proposal of no behavioural clue before revelation. Successful Charisma reveals its human eyes and triggers an unnatural human-voiced “Бее”. The user clarified: one hand holds the sheep’s head; the other holds a torch or candle and can be moved to direct the light.

Checks are embodied mental effort: close eyes → show dice UI and checked stat icon → roll → show stat-adjusted result and success/failure → open eyes. User requested implementing this reusable mechanic. See [dice checks](immersive-dice-checks.md) and [farm](farm-sheep-quest.md). The user will create and animate the sheep externally; deliver four reference views, no Meshy integration or spend.

## Reusable inspectable items and conditional mailbox door — 2026-11-04

User explicitly requests a general inspectable item type/capability linked to actual item objects: eligible items open an inspection menu with a rotating object. The quest drawing is the first item, not the sole supported object. Personal Intelligence-based thoughts remain part of the accepted design.

Necromancer door is a large METAL door with a compartment for issuing and receiving letters/items. Interaction issues or accepts an item according to gameplay conditions; external events may change these conditions. This supersedes earlier wooden-door presentation. Generic door interaction must not hardcode the farm's quest state. Farm references are currently being gathered by the user.

## Речь персонажей

Реплики персонажей передаются текстом. Звуки остаются невербальными по всей игре. При выводе текста звучат короткие сигналы без слов, у персонажей свои тембры и темп. Первое подтверждение сразу раскрывает текст и останавливает звук. Тембр Фрэнка низкий, ритм медленный и неровный. [Описание и подключение](../superpowers/specs/2026-11-25-dialogue-voice-design.md).

## Звуки бросков и столкновений — TODO, 2026-11-04
Принято: едва заметный отскок камня; громкость ударов всех физических предметов зависит от скорости столкновения. Нужны разные звуки камня по металлу, земле, плоти и жидкости, а также тихое подтверждение попадания в голову по характеру Call of Duty. Полный список производства и подключения: [TODO звуков](throw-audio-todo.md). Готов только слабый отскок; текущая зависимость громкости уже работает у камня, остальные звуковые задачи не считать реализованными.

## Тяжёлые предметы — 2026-11-04
Лёгкие предметы занимают одну руку. Тяжёлые требуют двух рук и специальной возможности персонажа (будущий силач); разделение по классам позже. Тяжёлые пока только переносятся и ставятся. Перед игроком показывается проверяемое положение постановки. Прототип и ограничения: [перенос двумя руками](heavy-carry.md).

## Скрытность

Незаметность для NPC при скрытном движении и использовании укрытий; Силачу штраф, воришке бонус. Обзор следует голове, проверки раз в 2–3 секунды и стадия подозрения дают время уйти. База: 5 секунд заполнения, 10 секунд затухания. Подробные правила, архитектура и тестовая сцена: [stealth.md](stealth.md).

## Перезапуск визуального производства — 2026-11-05
Пользователь отклонил текущий рендер по читаемости/комфорту и последний концепт базы по артефактам. Принято: новый рендер с нуля с ориентиром YAPYAP, сохранение игровых принципов (включая текстуры вопросов/неизвестного знания), сохранение ASCII как отдельного варианта без обязательного применения. Новая модель: сначала исследование популярных френдслопов и персонажей, отзывчивости/рта/анимаций, затем50 концептов зомби, командный выбор, подготовка выбранного арта и генерация новой модели. Dark Souls и Bloodborne — дополнительные художественные ориентиры. Это заменяет курс на одно лишь уменьшение головы текущей базы до80%; существующие анимации желательно переиспользовать после проверки совместимости. Планы: [модель](player-model-redesign-plan.md), [рендер](render-rebuild-yapyap.md). Сейчас подготовлена документация, исследование/50 артов/новая модель/новый рендер ещё не выполнены.

## Ферма Фрэнка — обновление 2026-11-07

Актуальные принятые решения и отдельно предложения: [дизайн фермы](farm/level-design.md). Технические пакеты: [индекс](farm/README.md). Ферма — первый уровень, цель около 20 минут (15 комфорта + 5 тревоги); старт в лесу. Части скелета и чужие тела — переиспользуемые механики всей игры. Детали см. в канонических документах, реализация не заявлена.

### Авторские хваты предметов
Для Watcher утверждена [мастерская хватов](grip-workshop.md): предмет, рука и пальцы настраиваются независимо на реальной модели, проверяются при ходьбе и сохраняются в профиль для игры. Первый набор — факел, фонарь с кольцом, свеча. Походка UHPA сохраняется при удержании; другая модель кисти требует отдельной калибровки.

### Палитра Readable — 7 ноября 2026
Принята C «Пепельная ночь» вместо предыдущего восьмицветного ряда: холодные тени, нейтрально-пепельные полутона, костяной свет. Точные цвета и проверка — [каноническую палитру](color-palette.md). Локальные акценты не добавлялись.

## Артефакты — уточнения 8 ноября 2026

Настройки каждого артефакта определяют цели, эффекты, стоимость и восстановление. Обычное применение и самоиспользование наследуют настройки и могут иметь отдельные эффекты, стоимость, запасы и кулдауны. ЛКМ применяет предмет, самоиспользование вызывается отдельной настраиваемой командой. Невозможное применение не расходует ресурс; состоявшееся оплачивается. [Принятые решения](artifact-system.md).

Реализация и границы: [runtime guide](artifact-system-runtime.md). Фермерский баланс и конечная модель не утверждены.

## Объединение реализации — 8–9 ноября 2026

[Печать свиного облика](pig-transformation-artifact.md): превращение другого игрока на 5 секунд, бесконечные применения с общим кулдауном 15 секунд. Модель временная; бонус скрытности +3 и дальность 8 м остаются настройками прототипа, а не утверждённым балансом. [Единая лаборатория](artifact-catalog.md) объединяет артефакты и их карточки.

Для визуала фермы актуальны [пакет уровня](farm/README.md) и [отчёт интеграции](../integration/2026-11-08.md). Старые формулировки выше не заменяют поздние решения в канонических документах. Серый вариант атмосферы требует отдельного согласования; наличие превью не меняет палитру C.

UI развивается на варианте B и общей AshenPanel: [контекст](../ui/context/README.md), [HUD](../ui/gameplay-hud.md). Перенос исходников и префабов не равен завершению всех экранов или установке HUD во все уровни.


## 2026-11-09 — уточнение нижней приёмки
[Принята двухэтажная смена](Конвеер%20Фрэнка/Нижняя%20приёмка%20—%20двухэтажная%20смена.md): верхняя группа видит животное и управляет клеткой X/Z; нижняя читает знаки загонов и направляет голосом. Прежний блок-аут с управлением у второй группы отклонён. Команды фиксируются до конца смены; осмотр 3/5 секунд; раскрытие в загоне после размещения и листа прибытия. Это требования, ещё не реализация.

## Ворон-посланник — 14 ноября 2026

Выбран чёрный телесный ворон А: крепкий корпус, тяжёлый клюв, угловатые перья, сдержанная жутковатость. Пользователь добавил потёртый кожаный ошейник с небольшой костяной печатью. Точные рисунок/крепление — предложения новых видов. [Образ и комплект для моделирования](necromancer-raven-art.md); создан исходный Meshy-ассет, локальный риг и лаборатория ниже, игровая интеграция ещё не выполнена.

## Лаборатория полёта ворона — 14 ноября 2026

По запросу пользователя создан отдельный тест: взлёт с условного дерева, перелёт и посадка на другое; цикл возвращается после паузы. Позы 8 fps. Это лаборатория ассета; сценарные и сетевые подсказки не подключены. [Результат и фактические проверки](necromancer-raven-flight-lab.md). Художественная приёмка остаётся открытой.

15 ноября пользователь попросил повысить плавность при сохранении 8 fps. Переработаны ритм взмаха и переходы клипов; перемещение остаётся непрерывным. Эти художественные настройки не меняют частоту игрового цикла.

## 2026-11-11 — Equipment UI

Seven cells (four clothing, amulet, two switchable hand positions), actual player/model thumbnails and pre-hub class assignment. Slot choice opens owned compatible items, shifts the entire paperdoll right and keeps all seven slots visible. The last inspected card stays on the right; equipping is separate and Back restores base composition. [Implementation and evidence](../ui/window-system.md).

### 2026-11-16 — Gothic inventory and anatomical focus

After reviewing the minimal version, the user chose more Gothic decoration on the outer window and around the character, while retaining simple readable slots. Inventory opens with a frontal character and subdued live location background. Explicit slot selection smoothly focuses its body region; Back returns overview. Presentation must preserve the actual gameplay gaze/body pose on close. [Approved design](../superpowers/specs/2026-11-16-gothic-equipment-focus-design.md); implementation/validation status belongs in the UI guide.

The user additionally requested a still character without twitching. Inventory holds one calm standing presentation and stable framing bounds; only explicit camera transitions move. Gameplay animation, physics and global 8-fps pose cadence remain active.

### 2026-11-16 — Selected Dark Cathedral presentation

The user selected B — «Тёмный собор»: detailed carved stone frames and a substantial pale-edged character arch replace Gothic minimalism. Seven cells, real item models, compatible-item browsing and the retained right-side card remain accepted. The character must remain still, large and naturally articulated. The previous implementation's distant/broken closeups are rejected; use the [selected implementation contract](../superpowers/specs/2026-11-16-dark-cathedral-implementation.md). Runtime validation is tracked separately in the UI guide.

Follow-up visual requirement: Gothic stone UI must match the setting's low-poly / PSX rendering. B supplies the architectural composition, while the current fine carving is a checkpoint awaiting that stylistic pass. User requested current screenshots now and continuation later.

### 2026-11-16 — Approved cloth/open presentation supersedes the stone arch

The selected final reference replaces the arch and heavy stone with slim charcoal cloth columns/title tab and open right-side information. Four clothing cells form one vertical column; amulet/hand/blank reserve form the other. No long header/footer rules. Frontal overview body occupies about58–60% of the viewport height; explicit anatomical browsing, wide compatible-item chooser, all-seven-cell visibility and separate inspection/equip semantics remain. Actual player/item/location rendering and global palette C are preserved. [Implementation contract](../superpowers/specs/2026-11-16-cloth-equipment-implementation.md); current verification remains in the UI guide.

## Ворон-посланник — актуализация 16 ноября 2026

Пользователь заменил прежний образ на стройного чёрного ворона-пройдоху: гладкая голова, три естественных тёмных глаза и сломанный железный кандал на одной лапе. Татуировки, ошейник, очки и свечение глаз отменены. [Текущие требования и мастер](necromancer-raven-trickster-proposal.md). Выполнена новая генерация Meshy; исходник 1048 треугольников сохранён, отдельная локальная копия имеет 998. Это статический ассет: художественная приёмка сетки, новый риг с позами 8 fps и проверка в Unity ещё открыты. Старые лабораторные тесты не проверяют эту модель.

## 2026-11-29 — первая сборка замка-хаба в Unity

По прямому запросу пользователя собрана проходимая сцена Assets/Game/Scenes/Game/CastleHub.unity в рабочем дереве C:/Users/zakor/.codex/worktrees/castle-portal-vfx/Dark fantasy (codex/castle-portal-vfx, draft PR #124). Один общий портал в центре, окно слева, ворота напротив, один ковёр с пылью, правый спуск к горе фонарей и железной двери некроманта с почтовым отсеком. Это первая игровая сборка для художественного просмотра, не финальная приёмка. Существующие Player, фонарь, DoorInteract и рендер переиспользованы. 19/19 целевых EditMode прошли; в Play проверены движение, пыль и её оседание, коллизия спуска через capsule.Move и дверь склада. Превью фермы — сохранённый игровой снимок. Групповой переход/квестовые ограничения/обработка писем не подключены, замена PortalFloor и перенос на текущий main не выполнены. Подробности и нативные кадры: docs/game-design/castle-hub-unity-implementation.md в дереве задачи. PR: https://github.com/CrazyFatBoi2005/DarkFantasy/pull/124.

2026-11-29, integration update: main69c7c0fc incorporated into the hub branch. README/decisions conflicts preserve both sides; source conveyor VFX reapplied with native Editor APIs,40360 non-portal records preserved. Current45/45 EditMode and fresh Play8.72m/dust/ramp/door passed. This supersedes the earlier pending-main status; see castle-hub-unity-implementation.md. No merge into main performed.
