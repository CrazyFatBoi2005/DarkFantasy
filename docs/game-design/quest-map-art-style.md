# Стиль карт и рисунков-поручений

Принято пользователем 2026-11-04. Эталон рисовки — [quest-parchment-v2.png](../../output/quest-paper/quest-parchment-v2.png). Пользователь одобрил именно неумелую, почти детскую манеру. Фон этого эталона НЕ переносить в новые рисунки.

## Неизменная рисовка

- Немного грубых, дрожащих линий; неправильная перспектива, асимметрия и неловкие пропорции.
- Сухой тёмно-коричневый уголь: зернистые штрихи, просветы, каракули вместо ровной заливки, неодинаковый нажим.
- Простые узнаваемые символы. Овца — облако шерсти, ноги-палочки, вытянутая тёмная морда и уши в стороны.
- Никакой натуралистичной анатомии, профессиональной гравюры, подробной штриховки, объёмного света или аккуратной векторной графики.
- Чуть жутко и нелепо; без подписей, если они не запрошены. Редкий приглушённый цвет допустим для смысловой детали (розоватые белки глаз).

## Слои и редактирование

Рисунок всегда сохранять самостоятельным PNG с настоящим альфа-каналом. Бумага — отдельная текстура, накладывается позже. Не запекать в слой рисунка фон, складки, пятна, тени, рамку или волокна бумаги. Шероховатость угольного штриха сохранить. Пустоты между и внутри контуров прозрачны. Это позволяет вручную исправлять рисунок, не затрагивая бумагу. Исходники версионировать, не заменять одобренный эталон.

## Композиция первого поручения

Вертикальный формат; последовательность сверху вниз со стрелками: дом у фермы слева → загон справа → овца слева → глаза справа → ритуал с овцой по центру внизу. Такой порядок запрошен для этого листа; содержание будущих карт задаётся отдельно.

## Повторяемый базовый промпт

Use the approved reference quest-parchment-v2.png for drawing style ONLY, never its paper background. Naive unskilled childlike charcoal doodles by someone who cannot draw well: very few thick wobbly uneven lines, inaccurate perspective, asymmetric shapes, clumsy proportions, patchy scribbled fills, dry charcoal grain and rubbed-out gaps within the strokes, obvious imperfect hand pressure. Simple readable symbols, slightly eerie and funny. NO realistic anatomy, NO professional engraving, NO detailed crosshatching, NO 3D volume, NO polished cute cartoon, NO precise vector lines. Dark warm brown charcoal; only sparse muted accent color when required by the subject. Generous negative space, rough hand-drawn directional arrows where requested. No words, letters, numbers or labels unless explicitly requested. Standalone transparent RGBA PNG ink layer: actual alpha transparency outside marks AND in unfilled shapes, no parchment, paper, stains, folds, fibers, background color, white fill, baked checkerboard, frame or drop shadow. Preserve rough pigment texture inside marks. Content and layout: [INSERT THE REQUESTED SCENES AND ORDER].

Всегда прикладывать визуальный эталон к image_gen, а не полагаться только на текст. Перед выдачей сверять читаемость, манеру и альфа-канал; одинаковый промпт не гарантирует пиксельную идентичность.

Точные промпты версий: [v2](../../output/quest-paper/prompt-v2.md), [v3](../../output/quest-paper/prompt-v3.md). Генерация — встроенный image_gen с transparent_background=true для всех новых слоёв рисунка.

## Готовый предмет QuestGuide

Префаб: `Assets/Game/Prefabs/Items/QuestGuide.prefab`. Название «Лист некроманта», категория Document, HeldItem + InspectableItem. Фронт использует `Assets/Game/Art/QuestGuide/QuestGuide_Albedo.png` (1024×1536); `QuestGuide_Drawing.png` — прозрачный рисунок, `QuestGuide_Paper.png` — отдельная бумага. Albedo является производной композицией; ручные правки делать в Drawing/Paper, затем пересобирать композицию. Префаб создан отдельно от сцены и выделен в Project; автоматически в игровой мир не размещён. Существующий экземпляр лаборатории продолжает использовать прежний материал с тем же рисунком.

### Размещение в основной тестовой сцене

QuestGuide добавлен в `DarkFantasy_Test` на ящик рядом со стартовыми предметами: (2.59, 0.535, -6.10). На локальном Player подключены осмотр и характеристики; R осматривает предмет под взглядом/в руке, E берёт по существующим правилам. Live smoke через API: Open=true, движение и ItemHands отключены на время осмотра, после Close восстановлены, имя «Лист некроманта», Интеллект0. Во время проверки остались прежние диагностики memoryless depth/GlideBlackBox патруля; исключений новых компонентов не обнаружено.

### Исправление основы бумаги

По замечанию пользователя заменена ошибочная техническая подложка на состаренную золотистую бумагу, восстановленную image_gen из одобренного quest-parchment-v2 удалением всех рисунков. Источник `output/quest-paper/quest-paper-base-v1.png`; рабочий `QuestGuide_Paper.png`. ComposeApprovedDrawing использует именно отдельные QuestGuide_Drawing/Paper, обновляет производный Albedo и лабораторный материал; оборот тоже использует чистый пергамент. Белый tint материала сохраняет цвет самой текстуры.
