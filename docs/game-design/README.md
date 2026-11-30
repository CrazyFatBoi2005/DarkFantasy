# DarkFantasy design context

- [Music, SFX and volume settings](music-and-sfx.md): separate category controls beneath a common Master mixer gain, persistent settings and publication validation limits.

- [Визуальный стандарт игрового UI](../ui/visual-standard.md): шрифты и цвета из утверждённых сцен, обязательный маршрут из корневого AGENTS.md; [исправление и новая проверка PR117](../ui/evidence/2026-11-27-style/README.md) пока ожидают визуальной приёмки.

**Актуально с 11 ноября:** игрок — скелет; описание игрока как зомби и старые планы ASCII-рендера устарели. Исторические исследования не являются задачами на восстановление этих систем.

- **[Утверждённая палитра C — «Пепельная ночь»](color-palette.md):** точные цвета, изображение палитры, сравнение в Unity и правила применения. Основной ReadableTone уже использует C.

- [Дебаф: вместо речи — звуки костей](skeleton-voice-debuff-proposal.md) — идея от 7 ноября 2026; условия активации отложены, предварительный план сохранён, реализация не начата.

- [Карта игроков и хват Watcher](player-map-runtime.md) — открытие и убирание карты, мастерская, разметка этажей и подключение локаций.

## UHPA

Актуальный порядок работ: [роадмап UHPA](../uhpa/ROADMAP.md) и [фаза A](../uhpa/plans/phase-a-foundation.md). Требования и ограничения: [дизайн и состояние](../uhpa/UHPA-design-and-status.md); прежние проверки: [история этапов](../uhpa/notes/history-stages-1-5.md).

- [UHPA — спецификация](../superpowers/specs/2026-11-05-uhpa-design.md): принятые требования, предлагаемая архитектура, повреждения, работа ИИ и критерии проверки. Требования, архитектурные предложения и общий порядок этапов согласованы.
- [Поэтапный план разработки и внедрения](uhpa/development-roadmap.md): автономный модуль, игровые интеграции и последующая сетевая проверка.
- [Подробные задачи этапов 1–3](../superpowers/plans/2026-11-05-uhpa-stages-1-3.md) — инженерная реализация завершена; художественная приёмка кандидатных профилей остаётся открытой.
- [Ответы на опросник](uhpa/questionnaire-answers.json) и [словарь сессии](../session-glossary.json). [Инженерный отчёт этапов 1–3](../uhpa/autonomous-report.md): 55/55 EditMode, 50/50 PlayMode и 30/30 сценариев; профили остаются кандидатами до оценки человеком. [Запуск полигона](../uhpa/README.md).

- [Здоровая походка, этап 4](../uhpa/healthy-locomotion.md): отдельная лаборатория, изображения, видео и настройка профиля. [Проверки этапа 4](../uhpa/notes/history-stages-1-5.md): 81 EditMode, 63 контроллерных и 21 прямой сценарий; [план реализации](../superpowers/plans/2026-11-06-uhpa-stage-4-locomotion.md).

- [Контакты с окружением, этап 5](../superpowers/plans/2026-11-06-uhpa-stage-5-surfaces.md): [основание 5.1](../uhpa/notes/history-stages-1-5.md) и [поиск поверхности 5.2a](../uhpa/notes/history-stages-1-5.md) и [ходьба на платформе 5.2b](../uhpa/notes/history-stages-1-5.md) проверены; [запуск платформы со скриншотом и видео](../uhpa/moving-platforms.md). [Независимые опоры 5.3a](../uhpa/notes/history-stages-1-5.md) также проверены; [статическая лаборатория](../uhpa/surface-contacts.md). [Движение по склону 5.3b1](../uhpa/notes/history-stages-1-5.md) проверено; [запуск и видео](../uhpa/slopes.md). [Проверка свободной траектории заданного объёма 5.3b2a](../uhpa/notes/history-stages-1-5.md) также готова, без подключения к ногам; [иллюстрация](../uhpa/foot-path-clearance.md). Следом — контактные переходы, калибровка стоп и контроллер ступени.

- [Reference-driven box climb](../uhpa/specs/climb.md): accepted two-hand, right-sole-outside-hands sequence; HOLD I7 attribution, extracted poses, adaptation and validation status.

- [Падение Watcher: скорость и камера](fall-feedback.md) — ускорение без предела и эффекты от первого лица.

## Руководство для чтения

- [Полный дизайн документ для нового участника](../onboarding/books/DarkFantasy-Game-Design.pdf): 44 страницы, последовательное описание игры, механик, мира, сюжета и текущих ограничений. [Браузерная версия](../onboarding/books/DarkFantasy-Game-Design.html).
- [Иллюстрированный практикум Unity и C#](../onboarding/books/Unity-CSharp-Practice.html): обучение с нуля, скриншоты, видеофрагменты, примеры и упражнения. [Версия PDF](../onboarding/books/Unity-CSharp-Practice.pdf).

Редакция от 5 ноября 2026 года. Исходные документы ниже сохраняют историю и статус своих решений; расхождения разобраны в полном документе. Файл GDD.md ниже является более ранней тематической выдержкой.

This index records decisions supported by the current project and the item/throw conversation. It is not a reconstruction of the missing earlier full GDD.

## Новое визуальное направление — 2026-11-05

- [Игровой Watcher в тестовой сцене](watcher-playable.md): риг, парящий череп, челюсть и проверка в движении.
- [Watcher: анимация на клипах захвата движения](watcher-clip-animation.md): решение от 12 ноября 2026, базовая локомоция, таблица действий и клипов для скачивания, измерения, открытые вопросы.

- **Актуальный выбор общей базы игрока:** [75 тел P01–P75](../../design/concepts/player-redesign/player-base-selection/75%20тел%20игрока.html). P51–P75 показывают вид спереди, профиль и сцену с фонарём. Отдельные командная и организаторская ссылки отправлены пользователю. Голоса хранятся на сервере. 7 ноября команда остановилась на **P54 «Пятник»** как основе для [мастер-референса](../../design/concepts/player-redesign/meshy-master-r2/master-sheet.png): компактные угловатые суставы, меньше намёка на мускулатуру.

- **Предыдущие сценки с обитателями (не отбор базы):** [«Поминальный двор» — 50 игровых PSX-образов и голосование](../../design/concepts/player-redesign/psx-vote/Поминальный%20двор%20—%2050%20напарников.html). Серия M не используется в голосовании за модель игрока.
- [Предыдущий поиск Z01–Z50](../../design/concepts/player-redesign/review/index.html) отклонён как слишком однотипный; [исследование с источниками](../../design/concepts/player-redesign/research/research.md) сохранено.

- [Новая модель игрока: исследование, 50 концептов, командный выбор, 3D](player-model-redesign-plan.md). Для подготовки референса выбран P54; готовая 3D-модель ещё не утверждена.
- [Новый рендер с ориентиром YAPYAP](render-rebuild-yapyap.md). ASCII сохраняется как отдельный вариант, но больше не обязателен; игровые эффекты знания/вопросов и другие принципы переносятся.
- [Что делает картинку похожей на PSX](psx-render-reference.md): четыре кадра с разбором, разница между текстурой и разрешением кадра, критерии проверки в движении.
- [Читаемость текста](world-text-rendering.md): экранные подписи, вывески и текст на страницах.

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
- [Масштаб мира](world-scale.md): метры в Unity, эталонный скелет и проверка габаритов.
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

- [Мастерская хватов](grip-workshop.md): положение предмета, кисти и пальцев; проверка на Watcher и сохранение для игры.

- [Источники света: примерка, хват и качание фонаря](light-source-fitting.md): три подбираемых предмета; 2D-огонь поручен другому агенту.

- [Скрытность и обзор NPC](stealth.md): обзор от головы, проверки, подозрение, классы и лаборатория.

- [Общий скилл стиля моделей](../../.agents/skills/darkfantasy-model-style/SKILL.md): эталон семейства, виды для Meshy и проверка сетки в игровом свете. [Исторические бюджеты PS1 с источниками](psx-render-reference.md#как-делали-модели-числа-с-контекстом).
- [Мудборд: игры Майка Клубники](../../output/moodboards-approved-selection/mike-klubnika/index.html) — игровой кадр и приём для каждой позиции каталога, первоисточники и разбор для нашего света и теней.
- [Левел-дизайн: рабочая зона, порог, свет и видимость](location-direction-proposals.md#принятые-принципы-постановки-локаций--6-ноября-2026) · [Разбор цвета Concrete Tremor](psx-render-reference.md#цвет-concrete-tremor-постеризация-и-цветные-тени).

## Ферма Фрэнка — актуальное проектирование 7 ноября

[Дизайн и пакеты для отдельных сессий](farm/README.md): лес вместо пещеры, большой дом, Фрэнк и семья, части скелета, артефакт, шум и финальная погоня. Старый компактный концепт не принят.

- [Ночной захват и побег](farm/night-capture.md) — захват у лестницы, два ключа, реакция Фрэнка на голос и необязательное спасение пленника.

- **[Инструкция подключения фокуса события, звука и шагов диалога](event-focus.md)** — `EVENT_FOCUS_INTEGRATION`; компоненты перенесены в основной проект, есть лаборатория и сигналы завершения.

- [Общая система событий шума](farm/noise-implementation.md) — принята пользователем, находится в основной копии; микрофон и мировые источники, независимые подписчики, NoiseLab.

- [Разборка и сборка скелета](skeleton-assembly-runtime.md): принятая лаборатория, R, сборка по E и суставная физика отделённых рук.

- [Согласованная реакция материалов на свет](material-light-consistency.md): исправление полос факела и предлагаемый общий стандарт для ассетов.

- [Система артефактов: принятые настройки](artifact-system.md).
- [Артефакты: реализация, лаборатория и проверки](artifact-system-runtime.md).

## Интеграция работ 8–9 ноября 2026

- [Состав объединённого снимка и ограничения проверок](../integration/2026-11-08.md).
- [Печать свиного облика](pig-transformation-artifact.md) и [единый каталог артефактов](artifact-catalog.md): функциональный прототип, художественные и сетевые ограничения описаны отдельно.
- [Актуальная ферма](farm/README.md), [контекст производства сцены](../scene-studio/franks-portal-arrival/brief.md), [список звуков](../audio/sound-list-2026-11-08.md).
- [UI — полный контекст](../ui/context/README.md), [экран экипировки B](../ui/equipment-art-b.md), [общая панель](../ui/ashen-panel.md), [первый игровой HUD](../ui/gameplay-hud.md). Наличие компонентов не означает подключение всего UI к каждой игровой сцене.

- [Последние правки открытой сцены: цельный рельеф, прибой и настоящий Game View](live-terrain-render-2026-11-09.md).

- [Ночной проход дома, берега и нижней приёмки — 9 ноября](../scene-studio/franks-house-lower-night/result.md): результаты, бюджеты, реальные проверки и оставшиеся ограничения.


## Нижняя приёмка на ферме Фрэнка

29 ноября 2026 автор выбрал «Прямой причал». Клетка обслуживает пять доков на одном ярусе. Из будки игрок видит груз и управляет его движением. С настила напарник читает каталог, знаки доков и заполняет накладную. Игроки могут меняться рабочими местами. Ночью два знакомых груза предшествуют овце с человеческими глазами. 30 ноября осмотр выделен в самостоятельную остановку до дока 1. Пустая клетка продолжает ход в выходной тоннель, другая подаётся к окну с новым грузом. От сервисной защёлки у приёмки носитель возвращается к лифту по короткому проходу. [Рабочая схема нижней приёмки](../levels/franks-lower-straight-dock.md#путь-клетки-через-приёмку)

При первом приходе к решётке старый рабочий помогает принять первую поставку. Инспектор открывает заслонку после стыковки. Два участника могут независимо листать каталог и выбирать док. Ночью седьмой груз даёт краткий перевод взгляда только первому инспектору. [Первое дежурство у причала](../superpowers/specs/2026-11-30-franks-lower-player-experience.md)

- [Смерть игрока, восстановление и контрольные точки](player-death.md) — правила, интеграция FranksConveyor и границы текущей реализации.
- [Катсцена провала группы](party-failure-cutscene.md) — красная луна, откат и сетевой сценарий проверки.
- [Магическая стена справа от портала](farm/portal-play-area-boundary.md) — первая постоянная граница игровой области.
- [Возврат нитью на нижнем обходе Конвейера Фрэнка](conveyor-thread-return.md) — первый участок и сценарии проверки.
- [Разметка возврата нитью для новых локаций](thread-return-authoring.md) — утверждённый контракт для зон и точек посадки.

- [Ворон некроманта: прежний образ А и история](necromancer-raven-art.md) — решение пользователя 14 ноября, исходный Meshy-ассет и история подготовки.

- [Ворон: лаборатория полёта и GIF](necromancer-raven-flight-lab.md) — плавность переработана 15 ноября при 8 fps; 13 целевых тестов и Play Mode пройдены, художественная приёмка открыта.

- [Equipment UI](../ui/window-system.md): seven slots, real model render, owned-item browser and evidence.

## Замок и групповые диалоги

- [Замок: учебный маршрут](castle-tutorial-spec.md) и [решения](dialogue-castle-decisions.md).
- [Диалоги игроков](dialogue-system-spec.md) и [подключение](group-dialogue-runtime.md).
- [UI: читаемость и темп диалога](ui-dialogue-pacing-review.md) — направление задачи 26 ноября и кандидат реализации; численные интервалы проверяются прохождением.
- [Костяной обод](bone-seal-wheel.md) — цветные доли голосов, вращение под неподвижной искрой и печать выбранного ответа.
- [Синтезированная речь персонажей](../superpowers/specs/2026-11-25-dialogue-voice-design.md).
- [Подсказки некроманта: подключение](necromancer-hints-runtime.md).
- [Фрэнк в игре: тело, походки, разговор, шаги](frank-character.md)
- [Обучение в замке — список объектов с референсом](castle-tutorial/object-list.md) · [список звуков](../audio/castle-tutorial-sound-list.md)

- [Текущий ворон-пройдоха: три глаза и кандал на лапе](necromancer-raven-trickster-proposal.md) — мастер V19, Meshy-исходники и статическая копия 998 треугольников; новый риг и Unity-проверка впереди.

- [Interaction targeting, sheep tether and item release](interaction-targeting.md) — separate aim and physical colliders, Unity authoring and E/Q rules.
