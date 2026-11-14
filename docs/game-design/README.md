# DarkFantasy design context

- [Анимации персонажей —8fps](character-animation-cadence.md): вся анимация персонажей, включая перемещение и кат-сцены; частота игры независима.
- [Фрэнк — проверка ходьбы](frank-walk-review.md): модель, сцена, управление и проверка деформаций.

This index records decisions supported by the current project and the item/throw conversation. It is not a reconstruction of the missing earlier full GDD.

- [Accepted design](GDD.md): item targeting, E controls, oscillating throws, strength and shared rendering.
- [Decisions and rationale](decisions.md).
- [Open questions and playtest hypotheses](open-questions.md).
- [Throw implementation and tuning](../throw-trajectory.md).
- [Approved throw specification](../superpowers/specs/2026-11-01-throw-trajectory-design.md).

- [Camera-relative throw origin](camera-throw-origin.md): November 2 approved update; shared visible launch point and base speed 12 m/s supersede the earlier throw defaults.
- [Class system proposal](class-system-proposal.md): four-player class selection, composition-based architecture, implementation boundaries and visual concepts; pending approval.

- [Бросаемый камень и knockdown](stone-knockdown.md) — принятые правила прототипа.

- [Вставание, эффекты удара и камнеметательная пушка](head-impact-gameplay.md) — принятые правила и тестовый сценарий.
- [Modular character asset list](modular-character-assets.md): shared base, separate costume parts for four classes, appearance and attachment proposals.
- [Зубы, рот и нос](teeth-and-mouth.md): пустой стартовый рот, отдельный общий зуб, случайные свободные посадочные места; восемь слотов пока предложение.
- [Meshy defaults and PSX budgets](mesh-generation-defaults.md): user default 3000 triangles, cheapest suitable model on command, verified API pricing and lower-budget proposals.

- [Retro visual direction and reference review](visual-direction.md): accepted coarse retro-3D graphics and dark, strange mood; second image collection awaits individual ratings.

## Menu and physical hub

- [Menu implementation and validation](../ui/adaptive-menu.md).
- [Canonical design archive](../../design/README.md): restored design documents, including the vertical PortalFloor hub.
- [Portal session specification](../superpowers/specs/2026-11-02-portal-session-design.md).

- [User visual-reference ratings](visual-reference-review.md): all 54 edition-2 responses, exact comments, and three proposed groupings of the 35 positive references.

- [Fixed-canvas ASCII density review](ascii-density-review.md): user selected B (240 columns).
- [Fixed-canvas ASCII runtime](ascii-runtime.md): 45% ASCII, fixed 1080-height world canvas and native-resolution UI.

## Shared Gloom Sprout base and teeth

- [Base integration and validation](gloom-sprout-integration.md).
- [Collectible teeth implementation](../collectible-teeth.md).
- [Class accessory kits — approval proposal](wardrobe-class-kits-proposal.md).
- [Tooth Mafia acquisition — proposals](tooth-mafia-proposals.md).

- [Cold fog and lighting](cold-fog-lighting.md): accepted atmosphere update over ASCII B; tuned cool fill and warm local sources.

- [Fog visibility correction](fog-visibility-loss.md): distant contrast/detail attenuation, depth diffusion and near/UI readability.

- [Характеристики и фиксированная экипировка](item-mechanics-lab.md): правила, сцена и редактирование предметов.
- [Отложено: свободное размещение и сшивание](equipment-experiments-deferred.md): идеи пользователя, пока без реализации.

- [Route fog](route-fog.md): independent toggle, 3D route handles, reversible per-camera progress, retained off-route state, priorities and corrected ember/throw fog.

- [Слоты классовых предметов](class-accessory-slots.md): утверждены 11 слотов, независимые наручи, плечи и разъёмный ворот.

- [Сетевая экипировка и характеристики](network-equipment.md): состояние без визуальных зависимостей, NetPlayer, серверные проверки и границы реализации.

## Ферма и квест овцы — 2026-11-04

- [Ферма: 50 овец и человеческие глаза](farm-sheep-quest.md) — принятые требования и предлагаемый сценарий.
- [Осмотр предметов и личные мысли](item-inspection-thoughts.md).
- [Овца: концепт и анимация](sheep-art-animation.md).
- [Дверь некроманта и личный рисунок-квест](necromancer-quest-door.md).

- [Иммерсивные броски кубов](immersive-dice-checks.md) — закрытие глаз, проверяемая характеристика, результат и возвращение в мир.
- [Управление на выступах и отображение предмета в руке](player-control-and-held-feedback.md): исправления контакта/скорости, экспериментальные UI и вид от первого лица, проверки и ограничения.

- [Факел: варианты освещения](torch-lighting-proposals.md): сравнительные рендеры A/B/C, ожидаемая стоимость и план; ожидает выбора пользователя.

- [Текстура глаз проклятой овцы](sheep-cursed-eyes.md) — атлас наложен на модель; переключение доступно в Sheep Animation Lab.

- [TODO звуков бросков и столкновений](throw-audio-todo.md): поверхности, тихий head-hit и общее правило громкости от скорости.

- [Утверждённая рисовка карт и поручений](quest-map-art-style.md) — неумелый угольный рисунок; PNG с альфой отдельно от бумаги, сохранённый промпт и эталон.

- [Тяжёлые предметы и перенос двумя руками](heavy-carry.md): временное разрешение, хват, запрет броска и контур постановки.

- [Источники света: примерка, хват и качание фонаря](light-source-fitting.md): три подбираемых предмета; 2D-огонь поручен другому агенту.

- [Скрытность и обзор NPC](stealth.md): обзор от головы, проверки, подозрение, классы и лаборатория.
