# Visual direction — retro dark fantasy

## Superseding direction, 2026-11-05

User rejects current render readability and visual comfort. Build a new renderer from scratch with YAPYAP as the primary visual reference; ASCII is optional but must remain available, not deleted. Preserve gameplay presentation principles, including unknown/question textures. Dark Souls and Bloodborne inform character/world design. See [render plan](render-rebuild-yapyap.md) and [player model research + 50 concepts](player-model-redesign-plan.md). Older requirements below to validate only through ASCII and not replace the renderer are superseded. No new renderer or model has been implemented under this decision.

## Accepted direction, 2026-11-03

The user confirmed both the graphics and mood of six supplied references: an angular pixel-textured skeleton, a heavy gothic castle beneath an oppressive sky, a purple-night forest road, an isolated house in a field, a stone settlement with wooden walkways and ravens, and an absurd goblin in a dark interior.

Use coarse retro 3D forms, visibly low-resolution/dirty textures, strong silhouettes, unsettling sparse spaces, gothic stone architecture, and strange inhabitants with mundane absurdity. Colour examples include purple/blue skies, muted earth/stone, sickly green accents and small local light sources. These are visual references rather than numeric rendering requirements. Gothic architecture references from earlier decisions remain relevant; this update clarifies the intended rendering character and mood.

For agents: identify which properties a reference supplies (shape, texture, lighting, composition, character or humour). Keep atmosphere compatible with readable routes and interactions. Verify silhouettes/light masses in the existing ASCII renderer; no renderer replacement is approved by this direction.

## Review collection — proposals awaiting individual ratings

Second collection contains six supplied reference images plus 48 selected Pinterest images (29 environments, 19 inhabitants). Selection is a proposal, not approval of every image or implied game content. Preserve the user's ratings and comments separately from curator observations.

- Hosted review: https://darkfantasy-reference-atlas-nov03.crazysadboy.chatgpt.site/retro/
- Collection source and images: ../../output/pinterest-atlas/dist/retro/
- Standalone offline review: ../../output/pinterest-retro-atlas.html
- First collection stays available at the Site root. Its localStorage key is separate from edition 2.

User notes currently save in browser localStorage. Exported JSON is the transfer format for later moodboard work. Do not infer user comments or completed ratings from the collection's explanatory captions.

## Обязательный ориентир для света и композиции — 2026-11-06

При разработке освещения и материалов учитывать [игровые кадры Майка Клубники](../../output/moodboards-approved-selection/mike-klubnika/index.html) наряду с YAPYAP. Источник относится к дискомфорту, свету, управлению взглядом и масштабу, не к обязательному переносу индустриального сеттинга или VHS-помех. Карточки отделяют авторские объяснения от нашего прочтения кадров. Предложение для первого теста на 224 строках: тёплый рабочий стол у холодного проёма, одна выразительная тень от настоящего препятствия, контроль узнаваемости руки и напарника по обе стороны границы света. На том же проходе измерить время GPU с тенями и без: внутреннее разрешение само по себе не удешевляет карту теней. Новая конфигурация освещения ещё не принята.

**Уточнение задачи, 7 ноября:** работать над светом и тенями во всей сцене, прежде всего избегать сильных засветов. Дверь — лишь один возможный пример. Проверять близкий свет на коже, камне и металле, перекрытие источников, читаемость теней и отдельно горящее пламя. Дальность видимости остаётся отложенной. Первое изменение в общем тональном проходе: светлые области сжимаются раньше, без подъёма фонового света. [Контроль на глянцевой поверхности](../../output/light-contrast/comparison.png).
