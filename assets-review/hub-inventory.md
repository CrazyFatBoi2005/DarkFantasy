# Инвентарь для планировщика хаба

Сгенерировано из ревью 2026-07-30. Только то, что решено оставить: **1010 моделей, 12 паков, все CC0.**

## Задача

Хаб — дом некроманта ([design/15-hub.md](../design/15-hub.md)). **Одна комната, максимум две.** Шесть обязательных точек:

1. **Дверь хозяина** — выдача/сдача свитков (дверь, к которой не пройти — только постучать)
2. **Портал** — выход на вылазку (точка сбора всей партии, физически встать внутрь)
3. **Яма** — пожертвования туш, дроп, ставки (дыра в полу)
4. **Лавка/казино зубной мафии** — прилавок, полки, странный масштаб (феи)
5. **Стол сшивания** — вернуть конечности, распределить статы (верстак/стол)
6. **Стена надписей** — обучение пиктограммам (плоская стена под декали, хорошо освещённая)

## Ограничения рендера (ASCII, 64 колонки)

- Читается **силуэт и крупная форма**, мелкая деталь умирает в ячейке — не ставить мелочь как акцент.
- **Свет — ресурс**: свеча/факел/очаг, темнота честная. Каждая из шести точек должна читаться от своего источника света.
- Насыщенный цвет = магия. Портал — единственное законное яркое пятно.
- Масштаб игрока: капсула ~1.8 м. Дверные проёмы от 2.2 м, потолок комнаты 4–6 м.

## Как читать таблицы

`размер` = габарит X×Y×Z в метрах (Y — высота). `трис` — треугольники. `мат` — материалы (= дроуколы). Пометка `пивот!` — пивот не в основании, при расстановке оборачивать в пустышку.

Путь модели: `Assets/AssetReview/<пак>/<подпапка>/<имя>.fbx` — подпапка указана в заголовке пака.


## castle-kit — 76 шт
Kenney, мультяшный low-poly, экстерьер замка (стены/башни/ворота). Подпапка: `FBX_Models`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| bridge-draw | 1.00×0.10×0.83 | 40 | 1 |  |
| bridge-straight | 0.93×1.18×0.93 | 192 | 1 |  |
| bridge-straight-pillar | 0.93×1.18×0.93 | 156 | 1 |  |
| door | 0.15×0.60×0.36 | 188 | 1 |  |
| flag | 0.10×0.86×0.43 | 144 | 1 |  |
| flag-banner-long | 0.04×2.17×0.63 | 68 | 1 |  |
| flag-banner-short | 0.04×0.78×0.63 | 68 | 1 |  |
| flag-pennant | 0.10×0.86×0.57 | 118 | 1 |  |
| flag-wide | 0.10×0.86×0.55 | 256 | 1 |  |
| gate | 0.15×0.91×0.66 | 146 | 1 |  |
| ground | 1.00×0.00×1.00 | 2 | 1 |  |
| ground-hills | 1.00×0.29×1.00 | 116 | 1 |  |
| metal-gate | 0.07×0.73×0.69 | 190 | 1 |  |
| rocks-large | 1.20×0.50×1.35 | 150 | 1 |  |
| rocks-small | 1.03×0.50×1.10 | 140 | 1 |  |
| siege-ballista | 1.63×0.91×1.20 | 676 | 1 |  |
| siege-ballista-demolished | 1.75×0.51×1.55 | 618 | 1 |  |
| siege-catapult | 1.73×1.33×1.21 | 928 | 1 | пивот! |
| siege-catapult-demolished | 1.68×0.32×1.67 | 842 | 1 |  |
| siege-ram | 2.09×1.18×1.00 | 1112 | 1 |  |
| siege-ram-demolished | 2.08×0.72×1.65 | 776 | 1 |  |
| siege-tower | 1.97×2.68×1.21 | 1598 | 1 |  |
| siege-tower-demolished | 2.17×2.10×1.85 | 1390 | 1 |  |
| siege-trebuchet | 1.85×1.96×1.26 | 1518 | 1 |  |
| siege-trebuchet-demolished | 1.94×0.31×2.10 | 804 | 1 |  |
| stairs-stone | 0.23×0.68×0.82 | 104 | 1 |  |
| stairs-stone-square | 0.23×0.68×0.82 | 100 | 1 |  |
| tower-base | 1.00×1.31×1.00 | 332 | 1 |  |
| tower-hexagon-base | 0.90×1.31×0.78 | 68 | 1 |  |
| tower-hexagon-mid | 0.95×0.46×0.82 | 404 | 1 |  |
| tower-hexagon-roof | 0.98×0.83×0.85 | 68 | 1 |  |
| tower-hexagon-roof-secondary | 0.98×0.75×0.85 | 114 | 1 |  |
| tower-hexagon-top | 0.86×0.13×0.75 | 168 | 1 |  |
| tower-hexagon-top-wood | 0.86×0.46×0.75 | 164 | 1 |  |
| tower-slant-roof | 1.17×2.14×1.14 | 534 | 1 |  |
| tower-square | 1.00×1.31×1.00 | 176 | 1 |  |
| tower-square-arch | 0.93×1.01×0.93 | 308 | 1 |  |
| tower-square-base | 1.00×1.01×1.00 | 28 | 1 |  |
| tower-square-base-border | 1.00×0.45×1.00 | 20 | 1 |  |
| tower-square-base-color | 1.00×1.01×1.00 | 68 | 1 |  |
| tower-square-mid | 0.93×1.01×0.93 | 76 | 1 |  |
| tower-square-mid-color | 0.93×0.20×0.93 | 52 | 1 |  |
| tower-square-mid-door | 0.93×1.01×0.93 | 344 | 1 |  |
| tower-square-mid-open | 0.93×1.01×0.93 | 240 | 1 |  |
| tower-square-mid-open-simple | 0.93×0.88×0.93 | 176 | 1 |  |
| tower-square-mid-windows | 0.93×1.01×0.93 | 364 | 1 |  |
| tower-square-roof | 1.00×2.01×1.00 | 144 | 1 |  |
| tower-square-top | 1.00×0.30×1.00 | 148 | 1 |  |
| tower-square-top-color | 1.00×0.38×1.00 | 156 | 1 |  |
| tower-square-top-roof | 1.00×1.00×1.00 | 116 | 1 |  |
| tower-square-top-roof-high | 1.00×1.35×1.00 | 116 | 1 |  |
| tower-square-top-roof-high-windows | 1.00×1.08×1.00 | 258 | 1 |  |
| tower-square-top-roof-rounded | 1.00×0.95×1.00 | 116 | 1 |  |
| tower-top | 1.00×0.13×1.00 | 320 | 1 |  |
| tree-large | 0.89×1.85×0.89 | 229 | 1 |  |
| tree-log | 0.25×0.28×1.00 | 64 | 1 | пивот! |
| tree-small | 0.74×1.35×0.72 | 164 | 1 |  |
| tree-trunk | 0.40×0.38×0.34 | 38 | 1 |  |
| wall | 1.00×1.31×1.00 | 178 | 1 |  |
| wall-corner | 1.00×1.31×1.00 | 168 | 1 |  |
| wall-corner-half | 1.00×1.31×1.00 | 144 | 1 |  |
| wall-corner-half-tower | 1.50×1.44×1.50 | 632 | 1 |  |
| wall-corner-slant | 1.00×1.31×1.00 | 140 | 1 |  |
| wall-doorway | 0.50×1.31×1.00 | 500 | 1 |  |
| wall-half | 1.00×1.31×1.00 | 126 | 1 |  |
| wall-half-modular | 0.60×1.31×1.00 | 80 | 1 |  |
| wall-narrow | 0.50×1.31×1.00 | 126 | 1 |  |
| wall-narrow-corner | 0.50×1.31×0.50 | 96 | 1 |  |
| wall-narrow-gate | 0.63×1.31×1.00 | 192 | 1 |  |
| wall-narrow-stairs | 0.96×1.31×1.00 | 262 | 1 |  |
| wall-narrow-stairs-rail | 0.99×1.45×1.03 | 430 | 1 |  |
| wall-narrow-wood | 1.00×1.31×1.00 | 266 | 1 |  |
| wall-narrow-wood-fence | 1.05×1.45×1.00 | 326 | 1 |  |
| wall-pillar | 1.00×1.31×1.00 | 186 | 1 |  |
| wall-stud | 0.27×1.11×0.17 | 16 | 1 |  |
| wall-to-narrow | 1.00×1.31×1.00 | 214 | 1 |  |

## fantasy-town-kit — 167 шт
Kenney, мультяшный low-poly, городок (крыши/стены/лестницы/фонтаны/лавки). Подпапка: `FBX_Models`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| balcony-wall | 0.10×1.00×1.00 | 64 | 1 |  |
| balcony-wall-fence | 0.10×1.00×1.00 | 102 | 1 |  |
| banner-green | 0.05×0.84×0.50 | 102 | 1 | пивот! |
| banner-red | 0.05×0.84×0.50 | 98 | 1 | пивот! |
| blade | 0.11×2.00×0.43 | 180 | 1 |  |
| cart | 0.89×0.54×1.34 | 608 | 1 |  |
| cart-high | 0.89×0.86×1.39 | 1028 | 1 |  |
| chimney | 0.21×1.00×0.34 | 32 | 1 |  |
| chimney-base | 0.34×1.00×0.52 | 78 | 1 |  |
| chimney-top | 0.25×0.62×0.34 | 78 | 1 |  |
| fence | 0.07×0.38×1.00 | 84 | 1 |  |
| fence-broken | 0.25×0.38×1.00 | 124 | 1 |  |
| fence-curved | 1.00×0.38×1.00 | 308 | 1 |  |
| fence-gate | 0.07×0.38×1.00 | 560 | 1 |  |
| fountain-center | 1.00×0.14×1.00 | 4 | 2 |  |
| fountain-corner | 1.00×0.28×1.00 | 60 | 2 |  |
| fountain-corner-inner | 1.00×0.28×1.00 | 146 | 2 |  |
| fountain-corner-inner-square | 1.00×0.28×1.00 | 46 | 2 |  |
| fountain-curved | 1.00×0.28×1.00 | 266 | 2 |  |
| fountain-edge | 1.00×0.28×1.00 | 36 | 2 |  |
| fountain-round | 2.00×0.28×2.00 | 1002 | 2 |  |
| fountain-round-detail | 2.00×0.48×2.00 | 1628 | 2 |  |
| fountain-square | 2.00×0.46×2.00 | 270 | 2 |  |
| fountain-square-detail | 2.00×0.48×2.00 | 334 | 2 |  |
| hedge | 0.25×0.25×1.00 | 54 | 1 |  |
| hedge-curved | 1.00×0.25×1.00 | 280 | 1 |  |
| hedge-gate | 0.25×0.25×1.00 | 76 | 1 |  |
| hedge-large | 0.40×0.60×1.00 | 90 | 1 |  |
| hedge-large-curved | 1.00×0.60×1.00 | 252 | 1 |  |
| hedge-large-gate | 0.40×0.60×1.00 | 164 | 1 |  |
| lantern | 0.22×1.56×0.23 | 158 | 1 |  |
| overhang | 0.28×0.33×1.00 | 68 | 1 | пивот! |
| pillar-stone | 0.16×1.00×0.16 | 124 | 1 |  |
| pillar-wood | 0.16×1.00×0.16 | 44 | 1 |  |
| planks | 1.00×0.06×1.00 | 96 | 1 |  |
| planks-half | 0.50×0.06×1.00 | 84 | 1 |  |
| planks-opening | 1.00×0.06×1.00 | 144 | 1 |  |
| poles | 0.10×1.00×1.00 | 28 | 1 |  |
| poles-horizontal | 0.10×1.00×1.00 | 40 | 1 |  |
| road | 1.00×0.03×1.00 | 12 | 1 |  |
| road-bend | 3.00×0.05×3.00 | 280 | 1 |  |
| road-corner | 1.00×0.05×1.00 | 150 | 1 |  |
| road-corner-inner | 1.00×0.05×1.00 | 146 | 1 |  |
| road-curb | 1.00×0.05×1.00 | 12 | 1 |  |
| road-curb-end | 1.00×0.05×1.00 | 36 | 1 |  |
| road-edge | 1.00×0.05×1.00 | 36 | 1 |  |
| road-edge-slope | 1.00×0.25×1.00 | 38 | 1 |  |
| road-slope | 1.00×0.23×1.00 | 12 | 1 |  |
| rock-large | 1.67×1.16×1.55 | 200 | 1 |  |
| rock-small | 1.00×1.02×1.33 | 128 | 1 |  |
| rock-wide | 1.09×1.02×1.57 | 156 | 1 |  |
| roof | 1.07×0.65×1.00 | 64 | 1 |  |
| roof-corner | 1.07×0.65×1.07 | 36 | 1 |  |
| roof-corner-inner | 1.00×0.62×1.00 | 30 | 1 |  |
| roof-corner-round | 1.07×0.65×1.07 | 44 | 1 |  |
| roof-flat | 1.00×0.12×1.00 | 20 | 1 |  |
| roof-gable | 1.10×0.57×1.07 | 72 | 1 |  |
| roof-gable-detail | 1.10×0.68×1.21 | 128 | 1 |  |
| roof-gable-end | 1.09×0.57×1.07 | 50 | 1 |  |
| roof-gable-top | 1.00×0.38×1.00 | 56 | 1 |  |
| roof-high | 1.07×1.18×1.00 | 64 | 1 |  |
| roof-high-corner | 1.07×1.18×1.07 | 36 | 1 |  |
| roof-high-corner-round | 1.07×1.18×1.07 | 48 | 1 |  |
| roof-high-cornerinner | 1.00×1.14×1.00 | 30 | 1 |  |
| roof-high-flat | 1.00×0.14×1.00 | 20 | 1 |  |
| roof-high-gable | 1.10×1.16×1.14 | 72 | 1 |  |
| roof-high-gable-detail | 1.10×1.31×1.27 | 140 | 1 | пивот! |
| roof-high-gable-end | 1.12×1.16×1.14 | 52 | 1 |  |
| roof-high-gable-top | 1.00×0.64×1.00 | 56 | 1 |  |
| roof-high-left | 1.14×1.26×1.00 | 84 | 1 | пивот! |
| roof-high-point | 1.10×1.00×1.10 | 44 | 1 |  |
| roof-high-right | 1.14×1.26×1.00 | 84 | 1 | пивот! |
| roof-high-window | 1.07×1.18×1.00 | 258 | 1 |  |
| roof-left | 1.14×0.72×1.00 | 84 | 1 |  |
| roof-point | 1.10×0.50×1.10 | 44 | 1 |  |
| roof-right | 1.14×0.72×1.00 | 84 | 1 |  |
| roof-window | 1.07×0.65×1.00 | 176 | 1 |  |
| stairs-full | 1.02×0.50×1.00 | 68 | 1 |  |
| stairs-full-corner-inner | 1.00×0.50×1.00 | 84 | 1 |  |
| stairs-full-corner-outer | 1.02×0.50×1.02 | 100 | 1 |  |
| stairs-stone | 1.02×1.00×0.50 | 136 | 1 |  |
| stairs-stone-corner | 1.02×1.00×1.00 | 144 | 1 |  |
| stairs-stone-handrail | 1.02×1.45×0.50 | 272 | 1 |  |
| stairs-stone-round | 0.86×1.00×0.49 | 154 | 1 |  |
| stairs-wide-stone | 1.02×1.00×1.00 | 136 | 1 |  |
| stairs-wide-stone-handrail | 1.02×1.45×1.00 | 272 | 1 |  |
| stairs-wide-wood | 1.02×1.00×1.00 | 424 | 1 |  |
| stairs-wide-wood-handrail | 1.02×1.45×1.00 | 560 | 1 |  |
| stairs-wood | 1.02×1.00×0.50 | 432 | 1 |  |
| stairs-wood-handrail | 1.02×1.45×0.50 | 568 | 1 |  |
| stall | 0.65×0.36×1.00 | 106 | 1 |  |
| stall-bench | 0.26×0.23×0.94 | 180 | 1 |  |
| stall-green | 1.00×1.24×1.00 | 322 | 1 |  |
| stall-red | 1.00×1.24×1.00 | 270 | 1 |  |
| stall-stool | 0.26×0.23×0.26 | 180 | 1 |  |
| tree | 1.02×2.41×1.02 | 168 | 1 |  |
| tree-crooked | 1.02×2.41×1.02 | 178 | 1 |  |
| tree-high | 1.02×2.97×1.02 | 200 | 1 |  |
| tree-high-crooked | 1.02×2.97×1.02 | 210 | 1 |  |
| tree-high-round | 1.02×2.75×1.02 | 126 | 1 |  |
| wall | 0.10×1.00×1.00 | 32 | 1 |  |
| wall-arch | 0.10×1.00×0.30 | 32 | 1 |  |
| wall-arch-top | 0.10×1.00×1.00 | 146 | 1 |  |
| wall-arch-top-detail | 0.16×1.00×1.00 | 168 | 1 |  |
| wall-block | 1.00×1.00×1.00 | 76 | 1 |  |
| wall-block-half | 1.00×0.50×1.00 | 76 | 1 |  |
| wall-broken | 0.12×1.00×1.00 | 166 | 1 |  |
| wall-corner | 1.00×1.00×1.00 | 52 | 1 |  |
| wall-corner-detail | 0.16×1.00×0.16 | 176 | 1 |  |
| wall-corner-diagonal | 1.00×1.00×1.00 | 48 | 1 |  |
| wall-corner-diagonal-half | 0.55×1.00×0.97 | 34 | 1 |  |
| wall-corner-edge | 1.00×1.00×1.00 | 40 | 1 |  |
| wall-curved | 1.00×1.00×1.00 | 120 | 1 |  |
| wall-detail-cross | 0.10×1.00×1.00 | 80 | 1 |  |
| wall-detail-diagonal | 0.10×1.00×1.00 | 56 | 1 |  |
| wall-detail-horizontal | 0.10×1.00×1.00 | 46 | 1 |  |
| wall-diagonal | 1.00×1.00×1.00 | 38 | 1 |  |
| wall-door | 0.10×1.00×1.00 | 376 | 1 |  |
| wall-doorway-base | 0.10×1.00×1.00 | 64 | 1 |  |
| wall-doorway-round | 0.10×1.00×1.00 | 172 | 1 |  |
| wall-doorway-square | 0.10×1.00×1.00 | 70 | 1 |  |
| wall-doorway-square-wide | 0.10×1.00×1.00 | 46 | 1 |  |
| wall-doorway-square-wide-curved | 0.10×1.00×1.00 | 166 | 1 |  |
| wall-half | 0.10×0.50×1.00 | 32 | 1 |  |
| wall-rounded | 1.00×1.00×1.00 | 136 | 1 |  |
| wall-side | 0.10×1.00×0.26 | 22 | 1 |  |
| wall-slope | 0.10×1.00×1.00 | 32 | 1 |  |
| wall-window-glass | 0.10×1.00×1.00 | 178 | 1 |  |
| wall-window-round | 0.10×1.00×1.00 | 278 | 1 |  |
| wall-window-shutters | 0.18×1.00×1.00 | 286 | 1 |  |
| wall-window-small | 0.10×1.00×1.00 | 102 | 1 |  |
| wall-window-stone | 0.15×1.00×1.00 | 140 | 1 |  |
| wall-wood | 0.10×1.00×1.00 | 32 | 1 |  |
| wall-wood-arch | 0.10×1.00×0.30 | 32 | 1 |  |
| wall-wood-arch-top | 0.10×1.00×1.00 | 146 | 1 |  |
| wall-wood-arch-top-detail | 0.16×1.00×1.00 | 168 | 1 |  |
| wall-wood-block | 1.00×1.00×1.00 | 76 | 1 |  |
| wall-wood-block-half | 1.00×0.50×1.00 | 76 | 1 |  |
| wall-wood-broken | 0.11×1.00×1.00 | 166 | 1 |  |
| wall-wood-corner | 1.00×1.00×1.00 | 52 | 1 |  |
| wall-wood-corner-diagonal | 1.00×1.00×1.00 | 48 | 1 |  |
| wall-wood-corner-diagonal-half | 0.55×1.00×0.97 | 34 | 1 |  |
| wall-wood-corner-edge | 1.00×1.00×1.00 | 40 | 1 |  |
| wall-wood-curved | 1.00×1.00×1.00 | 120 | 1 |  |
| wall-wood-detail-cross | 0.10×1.00×1.00 | 80 | 1 |  |
| wall-wood-detail-diagonal | 0.10×1.00×1.00 | 56 | 1 |  |
| wall-wood-detail-horizontal | 0.10×1.00×1.00 | 46 | 1 |  |
| wall-wood-diagonal | 1.00×1.00×1.00 | 38 | 1 |  |
| wall-wood-door | 0.10×1.00×1.00 | 376 | 1 |  |
| wall-wood-doorway-base | 0.10×1.00×1.00 | 64 | 1 |  |
| wall-wood-doorway-round | 0.10×1.00×1.00 | 172 | 1 |  |
| wall-wood-doorway-square | 0.10×1.00×1.00 | 82 | 1 |  |
| wall-wood-doorway-square-wide | 0.10×1.00×1.00 | 46 | 1 |  |
| wall-wood-doorway-square-wide-curved | 0.10×1.00×1.00 | 166 | 1 |  |
| wall-wood-half | 0.10×0.50×1.00 | 32 | 1 |  |
| wall-wood-rounded | 1.00×1.00×1.00 | 136 | 1 |  |
| wall-wood-side | 0.10×1.00×0.26 | 22 | 1 |  |
| wall-wood-slope | 0.10×1.00×1.00 | 84 | 1 |  |
| wall-wood-window-glass | 0.10×1.00×1.00 | 122 | 1 |  |
| wall-wood-window-round | 0.20×1.00×1.00 | 294 | 1 |  |
| wall-wood-window-shutters | 0.10×1.00×1.00 | 122 | 1 |  |
| wall-wood-window-small | 0.20×1.00×1.00 | 134 | 1 |  |
| wall-wood-window-stone | 0.15×1.00×1.00 | 202 | 1 |  |
| watermill | 0.85×1.80×1.80 | 600 | 1 | пивот! |
| watermill-wide | 1.05×1.80×1.80 | 600 | 1 | пивот! |
| wheel | 0.24×0.48×0.47 | 192 | 1 |  |
| windmill | 0.47×3.11×3.11 | 732 | 1 | пивот! |

## food-kit — 169 шт
Kenney, мультяшный low-poly, еда и посуда. Подпапка: `FBX_Models`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| advocado-half | 0.10×0.21×0.17 | 98 | 1 |  |
| apple | 0.20×0.19×0.20 | 136 | 1 |  |
| apple-half | 0.10×0.19×0.20 | 124 | 1 |  |
| avocado | 0.15×0.21×0.17 | 44 | 1 |  |
| bacon | 0.13×0.03×0.52 | 40 | 1 |  |
| bacon-raw | 0.13×0.03×0.52 | 40 | 1 |  |
| bag | 0.22×0.60×0.41 | 46 | 1 |  |
| bag-flat | 0.65×0.19×0.47 | 114 | 1 |  |
| banana | 0.14×0.20×0.63 | 104 | 1 |  |
| barrel | 0.76×0.68×0.68 | 308 | 1 |  |
| beet | 0.10×0.27×0.10 | 100 | 1 |  |
| bowl | 0.50×0.21×0.58 | 84 | 1 |  |
| bowl-broth | 0.53×0.29×0.58 | 210 | 1 |  |
| bowl-cereal | 0.50×0.42×0.64 | 120 | 1 |  |
| bowl-soup | 0.50×0.21×0.58 | 132 | 1 |  |
| bread | 0.44×0.04×0.36 | 116 | 1 |  |
| broccoli | 0.38×0.42×0.38 | 220 | 1 |  |
| burger | 0.40×0.29×0.40 | 294 | 1 |  |
| burger-cheese | 0.38×0.22×0.38 | 226 | 1 |  |
| burger-cheese-double | 0.38×0.32×0.38 | 392 | 1 |  |
| burger-double | 0.40×0.36×0.40 | 468 | 1 |  |
| cabbage | 0.38×0.31×0.40 | 140 | 1 |  |
| cake | 0.64×0.27×0.64 | 750 | 1 |  |
| cake-birthday | 0.64×0.36×0.64 | 1146 | 1 |  |
| cake-slicer | 0.72×0.07×0.19 | 36 | 1 |  |
| candy-bar | 0.29×0.06×0.07 | 72 | 1 |  |
| candy-bar-wrapper | 0.29×0.08×0.12 | 48 | 1 |  |
| carrot | 0.34×0.72×0.34 | 148 | 1 |  |
| carton | 0.23×0.59×0.23 | 94 | 1 |  |
| carton-small | 0.23×0.39×0.23 | 74 | 1 |  |
| cauliflower | 0.38×0.31×0.40 | 152 | 1 |  |
| celery-stick | 0.05×0.54×0.09 | 52 | 1 |  |
| cheese | 0.68×0.22×0.68 | 576 | 1 |  |
| cheese-cut | 0.39×0.02×0.26 | 160 | 1 |  |
| cheese-slicer | 0.62×0.03×0.19 | 44 | 1 |  |
| cherries | 0.09×0.17×0.16 | 134 | 1 |  |
| chopstic-decorative | 0.02×0.02×0.45 | 36 | 1 |  |
| chopstick | 0.02×0.02×0.45 | 12 | 1 |  |
| coconut | 0.25×0.25×0.25 | 76 | 1 |  |
| coconut-half | 0.25×0.12×0.25 | 92 | 1 |  |
| cookie | 0.22×0.05×0.19 | 68 | 1 |  |
| cookie-chocolate | 0.12×0.06×0.14 | 136 | 1 |  |
| cooking-fork | 0.68×0.07×0.07 | 36 | 1 |  |
| cooking-knife | 0.72×0.04×0.13 | 39 | 1 |  |
| cooking-knife-chopping | 0.60×0.04×0.22 | 80 | 1 |  |
| cooking-spatula | 0.68×0.07×0.19 | 72 | 1 |  |
| cooking-spoon | 0.67×0.02×0.17 | 56 | 1 |  |
| corn | 0.34×0.32×0.30 | 128 | 1 |  |
| croissant | 0.35×0.19×0.48 | 162 | 1 |  |
| cup-saucer | 0.36×0.04×0.36 | 116 | 1 |  |
| cupcake | 0.35×0.42×0.31 | 204 | 1 |  |
| cutting-board | 0.58×0.06×0.82 | 120 | 1 |  |
| cutting-board-japanese | 0.49×0.08×0.84 | 104 | 1 |  |
| cutting-board-round | 0.80×0.06×0.80 | 156 | 1 |  |
| dim-sum | 0.16×0.12×0.19 | 56 | 1 |  |
| donut | 0.24×0.09×0.28 | 108 | 1 |  |
| donut-chocolate | 0.24×0.09×0.28 | 120 | 1 |  |
| donut-sprinkles | 0.24×0.10×0.28 | 180 | 1 |  |
| egg | 0.12×0.17×0.14 | 44 | 1 |  |
| egg-cooked | 0.41×0.03×0.38 | 92 | 1 |  |
| egg-half | 0.12×0.10×0.14 | 80 | 1 |  |
| eggplant | 0.20×0.40×0.21 | 124 | 1 |  |
| fish | 0.20×0.32×0.62 | 233 | 1 |  |
| fish-bones | 0.31×0.07×0.64 | 384 | 1 |  |
| frikandel-speciaal | 0.64×0.11×0.17 | 308 | 1 |  |
| frying-pan | 0.66×0.12×1.02 | 200 | 1 |  |
| frying-pan-lid | 0.58×0.11×0.60 | 156 | 2 |  |
| ginger-bread | 0.26×0.03×0.24 | 80 | 1 |  |
| ginger-bread-cutter | 0.29×0.04×0.27 | 136 | 1 |  |
| glass-wine | 0.23×0.50×0.20 | 232 | 1 |  |
| grapes | 0.28×0.42×0.24 | 592 | 1 |  |
| honey | 0.33×0.32×0.33 | 140 | 1 |  |
| hot-dog | 0.59×0.15×0.20 | 272 | 1 |  |
| hot-dog-raw | 0.59×0.10×0.11 | 92 | 1 |  |
| ice-cream | 0.23×0.46×0.27 | 80 | 1 |  |
| ice-cream-cne | 0.18×0.30×0.21 | 44 | 1 |  |
| ice-cream-cup | 0.20×0.18×0.23 | 68 | 1 |  |
| ice-cream-scoop-chocolate | 0.23×0.16×0.27 | 80 | 1 |  |
| ice-cream-scoop-mint | 0.23×0.16×0.27 | 56 | 1 |  |
| knife-block | 0.64×0.66×0.22 | 157 | 1 |  |
| leek | 0.27×0.85×0.27 | 172 | 1 |  |
| lemon | 0.17×0.23×0.20 | 104 | 1 |  |
| lemon-half | 0.17×0.11×0.20 | 116 | 1 |  |
| loaf | 0.58×0.44×0.36 | 116 | 1 |  |
| loaf-baguette | 0.83×0.25×0.25 | 122 | 1 |  |
| loaf-round | 0.77×0.29×0.51 | 116 | 1 |  |
| lollypop | 0.04×0.38×0.19 | 108 | 1 |  |
| maki-roe | 0.12×0.09×0.10 | 56 | 1 |  |
| maki-salmon | 0.12×0.07×0.10 | 56 | 1 |  |
| maki-vegetable | 0.12×0.07×0.10 | 56 | 1 |  |
| meat-cooked | 0.48×0.06×0.58 | 116 | 1 |  |
| meat-patty | 0.30×0.06×0.35 | 104 | 1 |  |
| meat-raw | 0.48×0.06×0.58 | 110 | 1 |  |
| meat-ribs | 0.54×0.06×0.38 | 164 | 1 |  |
| meat-sausage | 0.15×0.07×0.39 | 320 | 1 |  |
| meat-tenderizer | 0.54×0.12×0.28 | 322 | 1 |  |
| mincemeat-pie | 0.53×0.17×0.61 | 164 | 1 |  |
| mortar | 0.40×0.21×0.46 | 92 | 1 |  |
| mortar-pestle | 0.11×0.34×0.13 | 56 | 1 |  |
| muffin | 0.30×0.25×0.26 | 84 | 1 |  |
| mug | 0.34×0.27×0.28 | 232 | 1 |  |
| mushroom | 0.12×0.14×0.14 | 80 | 1 |  |
| mushroom-half | 0.06×0.14×0.14 | 68 | 1 |  |
| mussel | 0.09×0.04×0.16 | 38 | 1 |  |
| mussel-open | 0.10×0.08×0.16 | 90 | 1 |  |
| onion | 0.21×0.25×0.25 | 68 | 1 |  |
| onion-half | 0.11×0.25×0.25 | 108 | 1 |  |
| orange | 0.17×0.17×0.17 | 120 | 1 |  |
| pan | 0.66×0.18×0.76 | 236 | 1 |  |
| pan-stew | 0.66×0.18×0.76 | 344 | 1 |  |
| pancakes | 0.44×0.12×0.50 | 512 | 1 |  |
| paprika | 0.17×0.20×0.17 | 132 | 1 |  |
| paprika-slice | 0.16×0.03×0.16 | 96 | 1 |  |
| peanut-butter | 0.24×0.29×0.24 | 172 | 1 |  |
| pear | 0.20×0.27×0.20 | 136 | 1 |  |
| pear-half | 0.10×0.27×0.20 | 126 | 1 |  |
| pepper | 0.10×0.08×0.32 | 100 | 1 |  |
| pepper-mill | 0.16×0.55×0.16 | 252 | 1 |  |
| pie | 0.95×0.15×0.95 | 292 | 1 |  |
| pineapple | 0.24×0.47×0.24 | 196 | 1 |  |
| pizza-cutter | 0.54×0.06×0.26 | 96 | 1 |  |
| plate | 0.89×0.09×0.89 | 140 | 1 |  |
| plate-broken | 0.89×0.09×0.89 | 336 | 1 |  |
| plate-deep | 0.89×0.14×0.89 | 140 | 1 |  |
| plate-dinner | 0.89×0.22×0.89 | 354 | 1 |  |
| plate-rectangle | 0.86×0.13×0.72 | 68 | 1 |  |
| plate-sauerkraut | 0.89×0.18×0.89 | 580 | 1 |  |
| popsicle | 0.07×0.49×0.18 | 78 | 1 |  |
| popsicle-chocolate | 0.10×0.49×0.20 | 132 | 1 |  |
| popsicle-stick | 0.02×0.34×0.04 | 36 | 1 |  |
| pot | 0.66×0.36×0.82 | 228 | 1 |  |
| pot-lid | 0.66×0.12×0.62 | 132 | 1 |  |
| pot-stew | 0.66×0.36×0.82 | 370 | 1 |  |
| pot-stew-lid | 0.66×0.12×0.62 | 176 | 2 |  |
| pudding | 0.25×0.20×0.29 | 56 | 1 |  |
| pumpkin | 0.42×0.23×0.42 | 188 | 1 |  |
| pumpkin-basic | 0.42×0.30×0.36 | 80 | 1 |  |
| radish | 0.34×0.58×0.34 | 166 | 1 |  |
| rice-ball | 0.08×0.13×0.12 | 104 | 1 |  |
| rollingPin | 0.81×0.14×0.16 | 140 | 1 | пивот! |
| salad | 0.50×0.27×0.58 | 170 | 1 |  |
| sandwich | 0.43×0.17×0.43 | 176 | 1 |  |
| sausage | 0.37×0.12×0.14 | 92 | 1 |  |
| sausage-half | 0.19×0.12×0.14 | 100 | 1 |  |
| skewer | 0.60×0.09×0.11 | 116 | 1 |  |
| skewer-vegetables | 0.60×0.11×0.11 | 156 | 1 |  |
| soda-can-crushed | 0.25×0.18×0.25 | 212 | 1 |  |
| soy | 0.17×0.04×0.19 | 68 | 1 |  |
| steamer | 0.64×0.60×0.64 | 492 | 1 |  |
| strawberry | 0.12×0.18×0.12 | 156 | 1 |  |
| styrofoam | 1.28×0.82×0.76 | 152 | 1 |  |
| styrofoam-dinner | 1.28×0.82×0.76 | 240 | 1 |  |
| sub | 0.28×0.22×0.68 | 574 | 1 |  |
| tajine | 0.82×0.14×0.86 | 164 | 1 |  |
| tajine-lid | 0.76×0.44×0.80 | 136 | 1 |  |
| tomato | 0.17×0.14×0.17 | 132 | 1 |  |
| tomato-slice | 0.18×0.03×0.18 | 140 | 1 |  |
| turkey | 0.95×0.38×0.70 | 368 | 1 |  |
| utensil-fork | 0.50×0.02×0.08 | 44 | 1 |  |
| utensil-knife | 0.60×0.02×0.08 | 18 | 1 |  |
| utensil-spoon | 0.48×0.03×0.12 | 46 | 1 |  |
| waffle | 0.32×0.04×0.32 | 588 | 1 |  |
| watermelon | 0.46×0.48×0.46 | 1376 | 1 |  |
| whipped-cream | 0.14×0.10×0.16 | 80 | 1 |  |
| whisk | 0.72×0.16×0.16 | 150 | 1 |  |
| whole-ham | 0.38×0.44×0.64 | 128 | 1 |  |
| wholer-ham | 0.34×0.40×0.83 | 116 | 1 |  |
| wine-red | 0.19×0.70×0.17 | 132 | 1 |  |
| wine-white | 0.20×0.66×0.18 | 124 | 1 |  |

## modular-cave-kit — 40 шт
Kenney, модульная пещера (коридоры/комнаты, сетка 4 м). Подпапка: `FBX_Models`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| corridor | 4.00×4.05×4.00 | 884 | 1 |  |
| corridor-corner | 4.00×4.40×4.00 | 624 | 1 |  |
| corridor-end | 4.00×4.05×4.00 | 1324 | 1 |  |
| corridor-intersection | 4.00×4.05×4.00 | 244 | 1 |  |
| corridor-junction | 4.01×4.05×4.00 | 564 | 1 |  |
| corridor-transition | 8.00×4.05×8.00 | 2276 | 1 |  |
| corridor-wide | 8.00×4.40×8.23 | 1624 | 1 |  |
| corridor-wide-corner | 8.00×4.40×8.00 | 1516 | 1 |  |
| corridor-wide-end | 8.12×4.40×8.23 | 2428 | 1 |  |
| corridor-wide-intersection | 8.00×4.05×8.00 | 256 | 1 |  |
| corridor-wide-junction | 8.00×4.40×8.12 | 940 | 1 |  |
| gate | 4.40×4.40×1.40 | 592 | 1 |  |
| gate-metal-bars | 4.40×4.40×1.40 | 720 | 1 |  |
| gate-overhang | 4.00×0.80×2.06 | 104 | 1 | пивот! |
| gate-rock | 4.00×4.05×2.46 | 360 | 1 |  |
| ladder | 1.15×2.90×0.28 | 160 | 1 |  |
| room-corner | 12.12×4.40×12.12 | 3612 | 1 |  |
| room-large | 20.00×4.40×20.23 | 8080 | 1 |  |
| room-large-variation | 20.00×4.40×20.23 | 7956 | 1 |  |
| room-small | 12.00×4.40×12.00 | 3356 | 1 |  |
| room-small-variation | 12.00×4.40×12.00 | 3868 | 1 |  |
| room-wide | 20.00×4.40×12.23 | 5460 | 1 |  |
| room-wide-variation | 20.00×4.40×12.23 | 6704 | 1 |  |
| stairs | 4.00×8.55×8.00 | 2386 | 1 |  |
| stairs-wide | 8.00×8.55×8.00 | 2506 | 1 |  |
| template-corner | 4.00×4.40×4.00 | 564 | 1 |  |
| template-detail | 2.65×4.35×2.81 | 320 | 1 |  |
| template-floor | 4.00×0.00×4.00 | 4 | 1 |  |
| template-floor-big | 8.00×4.35×8.00 | 636 | 1 |  |
| template-floor-detail | 4.00×0.10×4.00 | 204 | 1 |  |
| template-floor-detail-a | 4.00×0.10×4.00 | 204 | 1 |  |
| template-floor-layer | 4.02×0.50×4.00 | 168 | 1 |  |
| template-floor-layer-hole | 4.04×3.09×4.00 | 384 | 1 |  |
| template-floor-layer-raised | 4.02×3.00×4.00 | 312 | 1 |  |
| template-wall | 4.00×4.05×2.16 | 440 | 1 |  |
| template-wall-corner | 1.00×4.05×1.00 | 60 | 1 |  |
| template-wall-detail-a | 4.00×4.40×2.02 | 420 | 1 |  |
| template-wall-half | 2.00×4.05×1.81 | 192 | 1 |  |
| template-wall-stairs | 4.00×4.50×1.13 | 104 | 1 |  |
| template-wall-top | 4.00×4.50×1.13 | 148 | 1 |  |

## modular-dungeon-kit — 39 шт
Kenney, модульное подземелье (коридоры/комнаты, сетка 4 м). Подпапка: `FBX_Models`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| corridor | 4.00×4.15×4.00 | 900 | 1 |  |
| corridor-corner | 4.00×4.23×4.00 | 858 | 1 |  |
| corridor-end | 4.00×4.15×4.00 | 1348 | 1 |  |
| corridor-intersection | 4.00×4.05×4.00 | 340 | 1 |  |
| corridor-junction | 4.01×4.15×4.00 | 620 | 1 |  |
| corridor-transition | 8.00×4.15×8.00 | 2524 | 1 |  |
| corridor-wide | 8.00×4.23×8.00 | 2348 | 1 |  |
| corridor-wide-corner | 8.00×4.23×8.00 | 1766 | 1 |  |
| corridor-wide-end | 8.00×4.23×8.00 | 3514 | 1 |  |
| corridor-wide-intersection | 8.00×4.05×8.00 | 352 | 1 |  |
| corridor-wide-junction | 8.00×4.23×8.00 | 1350 | 1 |  |
| gate | 4.40×4.40×1.40 | 592 | 1 |  |
| gate-door | 4.40×4.40×1.40 | 984 | 1 |  |
| gate-door-window | 4.40×4.40×1.40 | 1048 | 1 |  |
| gate-metal-bars | 4.40×4.40×1.40 | 720 | 1 |  |
| room-corner | 12.00×4.23×12.00 | 4718 | 1 |  |
| room-large | 20.00×4.23×20.00 | 9776 | 1 |  |
| room-large-variation | 20.00×4.23×20.00 | 9304 | 1 |  |
| room-small | 12.00×4.23×12.00 | 4388 | 1 |  |
| room-small-variation | 12.00×4.23×12.00 | 4464 | 1 |  |
| room-wide | 20.00×4.23×12.00 | 7268 | 1 |  |
| room-wide-variation | 20.00×4.23×12.00 | 8864 | 1 |  |
| stairs | 4.40×8.55×8.40 | 3074 | 1 |  |
| stairs-wide | 8.40×8.55×8.40 | 3194 | 1 |  |
| template-corner | 4.00×4.23×4.00 | 774 | 1 |  |
| template-detail | 1.79×4.23×1.79 | 176 | 1 |  |
| template-floor | 4.00×0.00×4.00 | 4 | 1 |  |
| template-floor-big | 8.00×4.23×8.00 | 492 | 1 |  |
| template-floor-detail | 4.00×0.10×4.00 | 204 | 1 |  |
| template-floor-detail-a | 4.00×0.10×4.00 | 204 | 1 |  |
| template-floor-layer | 4.02×0.50×4.00 | 168 | 1 |  |
| template-floor-layer-hole | 4.04×3.09×4.00 | 384 | 1 |  |
| template-floor-layer-raised | 4.02×3.00×4.00 | 312 | 1 |  |
| template-wall | 4.00×4.15×1.99 | 448 | 1 |  |
| template-wall-corner | 1.00×4.05×1.00 | 84 | 1 |  |
| template-wall-detail-a | 4.00×4.23×1.99 | 614 | 1 |  |
| template-wall-half | 2.00×4.15×1.81 | 276 | 1 |  |
| template-wall-stairs | 4.00×4.50×0.63 | 170 | 1 |  |
| template-wall-top | 4.00×4.50×0.62 | 330 | 1 |  |

## q_fantasy-props-megakit — 94 шт
Quaternius, PBR trim-sheet, интерьерные пропсы (мебель/книги/свечи/бочки). Подпапка: `FBX_Exports`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| Anvil | 1.08×0.40×0.56 | 750 | 1 | пивот! |
| Anvil_Log | 0.93×0.82×1.07 | 3808 | 3 | пивот! |
| Axe_Bronze | 0.83×0.05×0.29 | 826 | 1 |  |
| Bag | 0.65×0.55×0.80 | 858 | 2 | пивот! |
| Banner_1 | 1.61×0.19×2.39 | 448 | 3 |  |
| Banner_1_Cloth | 0.81×0.06×2.25 | 138 | 2 |  |
| Banner_2 | 1.61×0.19×2.08 | 429 | 3 |  |
| Banner_2_Cloth | 0.81×0.06×1.93 | 119 | 2 |  |
| Barrel | 0.70×0.70×0.90 | 824 | 2 | пивот! |
| Barrel_Apples | 0.70×0.70×0.90 | 2480 | 3 | пивот! |
| Barrel_Holder | 1.36×0.74×1.26 | 2676 | 2 | пивот! |
| Bed_Twin1 | 1.88×2.41×0.81 | 1600 | 3 | пивот! |
| Bed_Twin2 | 1.88×2.41×0.76 | 1584 | 3 | пивот! |
| Bench | 2.78×0.54×0.53 | 404 | 2 | пивот! |
| Book_5 | 0.21×0.29×0.06 | 96 | 1 | пивот! |
| Book_7 | 0.25×0.33×0.07 | 724 | 2 | пивот! |
| Book_Simplified_Single | 0.06×0.21×0.27 | 52 | 1 | пивот! |
| Book_Stack_1 | 0.28×0.23×0.21 | 208 | 1 | пивот! |
| Book_Stack_2 | 0.28×0.23×0.20 | 446 | 2 | пивот! |
| Bookcase_2 | 1.46×0.43×2.54 | 2148 | 2 | пивот! |
| BookGroup_Medium_1 | 1.06×0.25×0.30 | 416 | 1 | пивот! |
| BookGroup_Medium_2 | 1.10×0.25×0.29 | 468 | 1 | пивот! |
| BookGroup_Medium_3 | 1.04×0.25×0.29 | 468 | 1 | пивот! |
| BookGroup_Small_1 | 0.29×0.23×0.30 | 104 | 1 | пивот! |
| BookGroup_Small_2 | 0.23×0.24×0.28 | 104 | 1 | пивот! |
| BookGroup_Small_3 | 0.24×0.24×0.28 | 130 | 1 | пивот! |
| BookStand | 0.51×0.51×1.45 | 1526 | 1 | пивот! |
| Bottle_1 | 0.11×0.11×0.36 | 312 | 1 | пивот! |
| Bucket_Metal | 0.49×0.45×0.36 | 540 | 1 | пивот! |
| Bucket_Wooden_1 | 0.43×0.38×0.29 | 976 | 2 | пивот! |
| Cabinet | 1.36×0.36×1.00 | 2388 | 2 | пивот! |
| Cage_Small | 0.85×0.89×0.81 | 4588 | 1 | пивот! |
| Candle_1 | 0.09×0.11×0.13 | 212 | 1 | пивот! |
| Candle_2 | 0.09×0.10×0.25 | 210 | 1 |  |
| CandleStick | 0.26×0.18×0.15 | 730 | 1 | пивот! |
| CandleStick_Stand | 0.73×0.73×1.31 | 5738 | 2 | пивот! |
| CandleStick_Triple | 0.44×0.14×0.46 | 2528 | 2 | пивот! |
| Carrot | 0.18×0.22×0.57 | 634 | 1 | пивот! |
| Cauldron | 0.99×0.94×0.82 | 2020 | 1 | пивот! |
| Chain_Coil | 1.07×0.91×0.09 | 3744 | 1 | пивот! |
| Chair_1 | 0.58×0.55×1.12 | 496 | 2 | пивот! |
| Chalice | 0.12×0.12×0.26 | 458 | 1 | пивот! |
| Chandelier | 1.30×1.30×1.46 | 5680 | 3 | пивот! |
| Chest_Wood | 1.27×1.08×1.28 | 2546 | 2 |  |
| Coin | 0.07×0.01×0.07 | 304 | 1 |  |
| Coin_Pile | 0.20×0.15×0.07 | 960 | 1 | пивот! |
| Coin_Pile_2 | 0.28×0.20×0.06 | 1062 | 1 | пивот! |
| Crate_Metal | 0.86×0.86×0.87 | 2738 | 2 | пивот! |
| Crate_Wooden | 0.84×0.91×0.93 | 1576 | 2 | пивот! |
| Dummy | 0.81×0.58×1.86 | 2858 | 3 | пивот! |
| FarmCrate_Apple | 0.71×0.41×0.24 | 4028 | 3 | пивот! |
| FarmCrate_Carrot | 0.71×0.57×0.41 | 5262 | 3 | пивот! |
| FarmCrate_Empty | 0.71×0.41×0.24 | 1928 | 2 | пивот! |
| Key_Gold | 0.06×0.12×0.01 | 1366 | 1 | пивот! |
| Key_Metal | 0.05×0.11×0.01 | 546 | 1 | пивот! |
| Lantern_Wall | 0.36×1.30×1.34 | 2822 | 1 | пивот! |
| Mug | 0.19×0.15×0.18 | 268 | 2 | пивот! |
| Nightstand_Shelf | 0.69×0.39×1.22 | 262 | 1 | пивот! |
| Peg_Rack | 1.18×0.10×0.35 | 712 | 2 | пивот! |
| Pickaxe_Bronze | 0.81×0.14×1.20 | 776 | 1 | пивот! |
| Pot_1 | 0.54×0.49×0.23 | 1068 | 1 | пивот! |
| Pot_1_Lid | 0.54×0.49×0.28 | 1292 | 1 | пивот! |
| Potion_1 | 0.11×0.11×0.14 | 440 | 1 | пивот! |
| Potion_2 | 0.13×0.13×0.26 | 472 | 1 | пивот! |
| Potion_4 | 0.15×0.15×0.20 | 536 | 1 | пивот! |
| Pouch_Large | 0.23×0.12×0.16 | 730 | 2 | пивот! |
| Rope_1 | 0.56×0.60×0.10 | 1748 | 1 | пивот! |
| Rope_2 | 0.81×0.85×0.12 | 1460 | 1 | пивот! |
| Rope_3 | 1.23×0.95×0.10 | 1748 | 1 | пивот! |
| Scroll_1 | 0.24×0.06×0.06 | 512 | 2 |  |
| Scroll_2 | 0.23×0.06×0.06 | 672 | 2 |  |
| Shelf_Arch | 1.25×0.31×1.59 | 1286 | 2 | пивот! |
| Shelf_Simple | 1.18×0.29×0.31 | 480 | 1 | пивот! |
| Shelf_Small_Bottles | 1.14×0.28×0.65 | 5234 | 3 | пивот! |
| Shield_Wooden | 0.61×0.18×0.62 | 1404 | 3 | пивот! |
| SmallBottle | 0.06×0.05×0.12 | 130 | 1 |  |
| SmallBottles_1 | 0.21×0.06×0.14 | 486 | 1 |  |
| Stall_Cart_Empty | 3.02×1.06×2.63 | 3936 | 3 | пивот! |
| Stall_Empty | 1.85×0.93×2.63 | 1496 | 3 | пивот! |
| Stool | 0.47×0.47×0.59 | 152 | 1 | пивот! |
| Sword_Bronze | 0.27×0.06×1.13 | 1540 | 1 |  |
| Table_Fork | 0.05×0.26×0.01 | 108 | 1 | пивот! |
| Table_Knife | 0.04×0.29×0.01 | 54 | 1 | пивот! |
| Table_Large | 2.85×1.10×0.81 | 986 | 2 | пивот! |
| Table_Plate | 0.33×0.34×0.02 | 172 | 1 | пивот! |
| Table_Spoon | 0.05×0.27×0.02 | 164 | 1 | пивот! |
| Torch_Metal | 0.22×0.39×0.65 | 970 | 1 | пивот! |
| Vase_2 | 0.69×0.69×0.52 | 598 | 1 | пивот! |
| Vase_4 | 0.36×0.36×0.49 | 598 | 1 | пивот! |
| Vase_Rubble_Medium | 0.80×0.60×0.17 | 1113 | 1 | пивот! |
| WeaponStand | 1.39×0.98×1.11 | 2084 | 2 | пивот! |
| Whetstone | 1.14×0.90×1.17 | 1100 | 3 | пивот! |
| Workbench | 2.02×1.02×0.90 | 1368 | 2 | пивот! |
| Workbench_Drawers | 0.42×0.30×0.24 | 364 | 2 | пивот! |

## q_medieval-village-megakit — 176 шт
Quaternius, PBR, модульные дома (стены/полы/двери/крыши/пропсы). Подпапка: `FBX_Medieval_Village_MegaKit[Standard]`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| Balcony_Cross_Corner | 2.10×2.10×1.23 | 264 | 1 | пивот! |
| Balcony_Cross_Straight | 2.00×0.21×1.23 | 132 | 1 | пивот! |
| Balcony_Simple_Corner | 2.10×2.10×1.23 | 2240 | 1 | пивот! |
| Balcony_Simple_Straight | 2.00×0.21×1.23 | 1120 | 1 | пивот! |
| Corner_Exterior_Brick | 0.53×0.58×3.02 | 3102 | 1 | пивот! |
| Corner_Exterior_TopDown | 0.09×0.09×2.47 | 16 | 1 |  |
| Corner_Exterior_TopOnly | 0.09×0.09×0.23 | 8 | 1 | пивот! |
| Corner_Exterior_Wood | 0.21×0.24×3.00 | 12 | 1 |  |
| Corner_ExteriorWide_Brick | 0.71×0.76×3.04 | 2882 | 1 | пивот! |
| Corner_ExteriorWide_Wood | 0.29×0.33×3.00 | 36 | 1 | пивот! |
| Corner_Interior_Big | 0.33×0.37×3.00 | 24 | 1 |  |
| Corner_Interior_Small | 0.21×0.24×3.00 | 12 | 1 | пивот! |
| Door_1_Flat | 1.12×0.12×2.10 | 314 | 2 |  |
| Door_1_Round | 1.12×0.12×2.32 | 470 | 2 |  |
| Door_2_Flat | 1.11×0.26×2.10 | 6032 | 2 | пивот! |
| Door_2_Round | 1.11×0.26×2.33 | 6188 | 2 | пивот! |
| Door_4_Flat | 1.12×0.21×2.09 | 1044 | 2 |  |
| Door_4_Round | 1.11×0.21×2.32 | 1228 | 2 |  |
| Door_8_Flat | 1.12×0.20×2.10 | 986 | 2 |  |
| Door_8_Round | 1.15×0.20×2.32 | 1142 | 2 |  |
| DoorFrame_Flat_Brick | 1.57×0.49×2.38 | 1880 | 1 | пивот! |
| DoorFrame_Flat_WoodDark | 1.57×0.39×2.31 | 56 | 1 | пивот! |
| DoorFrame_Round_Brick | 1.60×0.48×2.59 | 2046 | 1 | пивот! |
| DoorFrame_Round_WoodDark | 1.41×0.54×2.56 | 320 | 1 | пивот! |
| Floor_Brick | 2.00×2.00×0.02 | 4 | 1 | пивот! |
| Floor_RedBrick | 2.00×2.00×0.02 | 4 | 1 | пивот! |
| Floor_UnevenBrick | 2.00×2.00×0.02 | 4 | 1 | пивот! |
| Floor_WoodDark | 2.00×2.00×0.02 | 32 | 1 | пивот! |
| Floor_WoodDark_Half1 | 1.00×2.00×0.02 | 32 | 1 | пивот! |
| Floor_WoodDark_Half2 | 1.00×2.00×0.02 | 32 | 1 | пивот! |
| Floor_WoodDark_Half3 | 2.00×1.00×0.02 | 16 | 1 |  |
| Floor_WoodDark_OverhangCorner | 1.00×1.76×0.02 | 16 | 1 | пивот! |
| Floor_WoodDark_OverhangCorner2 | 0.96×1.75×0.02 | 26 | 1 | пивот! |
| Floor_WoodLight | 2.00×2.00×0.02 | 32 | 1 | пивот! |
| Floor_WoodLight_OverhangCorner | 1.00×1.76×0.02 | 16 | 1 | пивот! |
| Floor_WoodLight_OverhangCorner2 | 0.96×1.75×0.02 | 26 | 1 | пивот! |
| HoleCover_90Angle | 2.12×2.12×0.21 | 20 | 1 | пивот! |
| HoleCover_90Half | 1.12×1.12×0.21 | 16 | 1 |  |
| HoleCover_90Stairs | 0.32×2.12×0.21 | 18 | 1 | пивот! |
| HoleCover_Straight | 2.00×0.24×0.21 | 12 | 1 | пивот! |
| HoleCover_StraightHalf | 1.00×0.24×0.21 | 10 | 1 | пивот! |
| Overhang_Plaster_Corner | 3.10×3.10×3.12 | 440 | 2 | пивот! |
| Overhang_Plaster_Corner_Front | 3.12×3.12×3.14 | 142 | 2 | пивот! |
| Overhang_Plaster_Long | 2.00×2.20×3.03 | 204 | 2 | пивот! |
| Overhang_Plaster_Short | 2.00×1.32×3.12 | 222 | 2 | пивот! |
| Overhang_Roof_Plaster | 2.00×2.02×0.27 | 38 | 2 | пивот! |
| Overhang_Roof_UnevenBricks | 2.00×2.02×0.27 | 38 | 2 | пивот! |
| Overhang_RoofIncline_Plaster | 2.00×1.43×0.27 | 36 | 2 | пивот! |
| Overhang_RoofIncline_UnevenBricks | 2.00×1.43×0.27 | 36 | 2 | пивот! |
| Overhang_Side_Plaster_Long_L | 0.48×2.31×6.12 | 314 | 2 | пивот! |
| Overhang_Side_Plaster_Long_R | 0.48×2.31×6.12 | 314 | 2 | пивот! |
| Overhang_Side_Plaster_Short_L | 0.48×1.44×6.12 | 302 | 2 | пивот! |
| Overhang_Side_Plaster_Short_R | 0.48×1.44×6.12 | 302 | 2 | пивот! |
| Overhang_Side_UnevenBrick_Long_L | 0.48×2.31×6.12 | 292 | 3 | пивот! |
| Overhang_Side_UnevenBrick_Long_R | 0.48×2.31×6.12 | 292 | 3 | пивот! |
| Overhang_Side_UnevenBrick_Short_L | 0.48×1.44×6.12 | 294 | 3 | пивот! |
| Overhang_Side_UnevenBrick_Short_R | 0.48×1.44×6.12 | 294 | 3 | пивот! |
| Overhang_UnevenBrick_Corner | 3.10×3.10×3.12 | 420 | 3 | пивот! |
| Overhang_UnevenBrick_Corner_Front | 3.12×3.12×3.12 | 60 | 3 | пивот! |
| Overhang_UnevenBrick_Long | 2.00×2.20×3.03 | 196 | 3 | пивот! |
| Overhang_UnevenBrick_Short | 2.00×1.32×3.12 | 214 | 3 | пивот! |
| Prop_Brick1 | 0.35×0.25×0.21 | 108 | 1 | пивот! |
| Prop_Brick2 | 0.40×0.22×0.24 | 94 | 1 | пивот! |
| Prop_Brick3 | 0.38×0.21×0.25 | 126 | 1 | пивот! |
| Prop_Brick4 | 0.26×0.21×0.25 | 126 | 1 | пивот! |
| Prop_Chimney | 0.94×1.00×3.18 | 618 | 2 | пивот! |
| Prop_Chimney2 | 0.94×0.99×3.00 | 130 | 1 | пивот! |
| Prop_Crate | 1.08×1.08×1.06 | 230 | 1 | пивот! |
| Prop_ExteriorBorder_Corner | 0.70×0.70×0.14 | 18 | 1 | пивот! |
| Prop_ExteriorBorder_Straight1 | 2.00×0.70×0.14 | 16 | 1 | пивот! |
| Prop_ExteriorBorder_Straight2 | 2.00×0.70×0.14 | 16 | 1 | пивот! |
| Prop_MetalFence_Ornament | 1.95×0.16×2.85 | 3988 | 1 |  |
| Prop_MetalFence_Simple | 1.95×0.16×2.87 | 2744 | 1 |  |
| Prop_Support | 0.20×2.04×1.71 | 16 | 1 | пивот! |
| Prop_Vine1 | 1.53×0.22×2.60 | 82 | 1 | пивот! |
| Prop_Vine2 | 1.39×0.21×2.60 | 45 | 1 | пивот! |
| Prop_Vine4 | 1.02×0.15×1.59 | 31 | 1 | пивот! |
| Prop_Vine5 | 2.30×1.12×2.99 | 117 | 1 |  |
| Prop_Vine6 | 4.14×1.47×2.47 | 114 | 1 |  |
| Prop_Vine9 | 4.14×1.47×1.47 | 44 | 1 | пивот! |
| Prop_Wagon | 1.95×4.02×1.53 | 1672 | 1 | пивот! |
| Prop_WoodenFence_Extension1 | 2.04×0.11×0.84 | 32 | 1 |  |
| Prop_WoodenFence_Extension2 | 2.03×0.11×0.84 | 28 | 1 |  |
| Prop_WoodenFence_Single | 2.06×0.12×0.84 | 40 | 1 |  |
| Roof_2x4_RoundTile | 3.29×4.23×2.67 | 1112 | 2 | пивот! |
| Roof_Dormer_RoundTile | 1.97×2.44×2.67 | 902 | 4 | пивот! |
| Roof_Front_Brick2 | 2.61×0.75×1.77 | 78 | 2 | пивот! |
| Roof_Front_Brick4 | 4.40×1.13×3.07 | 252 | 2 | пивот! |
| Roof_Front_Brick4_Half_L | 2.41×0.49×3.20 | 140 | 2 |  |
| Roof_Front_Brick4_Half_R | 2.42×0.49×3.20 | 146 | 2 |  |
| Roof_Front_Brick6 | 6.70×1.13×4.52 | 328 | 2 | пивот! |
| Roof_Front_Brick6_Half_L | 3.41×0.49×4.52 | 186 | 2 |  |
| Roof_Front_Brick6_Half_R | 3.40×0.49×4.52 | 186 | 2 |  |
| Roof_Front_Brick8 | 8.51×1.13×5.45 | 364 | 2 | пивот! |
| Roof_Front_Brick8_Half_L | 4.33×0.49×5.45 | 204 | 2 |  |
| Roof_Front_Brick8_Half_R | 4.35×0.49×5.45 | 204 | 2 |  |
| Roof_FrontSupports | 5.49×0.65×0.23 | 60 | 1 | пивот! |
| Roof_Log | 1.15×10.70×1.39 | 164 | 1 | пивот! |
| Roof_Modular_RoundTiles | 0.66×2.25×0.51 | 136 | 1 | пивот! |
| Roof_RoundTile_2x1 | 3.30×1.95×2.66 | 612 | 2 | пивот! |
| Roof_RoundTile_2x1_Long | 4.35×1.95×3.33 | 628 | 2 | пивот! |
| Roof_RoundTiles_4x4 | 5.51×5.56×4.25 | 1996 | 2 | пивот! |
| Roof_RoundTiles_4x6 | 5.51×7.57×4.23 | 2520 | 2 | пивот! |
| Roof_RoundTiles_4x8 | 5.51×9.68×4.23 | 3116 | 2 | пивот! |
| Roof_RoundTiles_6x10 | 8.25×11.85×5.67 | 4300 | 2 | пивот! |
| Roof_RoundTiles_6x12 | 8.25×13.66×5.67 | 4752 | 2 | пивот! |
| Roof_RoundTiles_6x14 | 8.25×15.71×5.67 | 5372 | 2 | пивот! |
| Roof_RoundTiles_6x4 | 8.25×4.99×5.67 | 2192 | 2 | пивот! |
| Roof_RoundTiles_6x6 | 8.25×8.03×5.67 | 3244 | 2 | пивот! |
| Roof_RoundTiles_6x8 | 8.25×9.68×5.67 | 3796 | 2 | пивот! |
| Roof_RoundTiles_8x10 | 9.95×11.86×6.78 | 4480 | 2 | пивот! |
| Roof_RoundTiles_8x12 | 9.95×14.13×6.78 | 6356 | 2 | пивот! |
| Roof_RoundTiles_8x14 | 9.95×15.71×6.78 | 5484 | 2 | пивот! |
| Roof_RoundTiles_8x8 | 9.95×10.33×6.78 | 3888 | 2 | пивот! |
| Roof_Support2 | 0.20×0.77×0.74 | 84 | 1 | пивот! |
| Roof_Tower_RoundTiles | 5.65×5.43×7.36 | 4024 | 4 | пивот! |
| Roof_Wooden_2x1 | 2.26×1.56×1.25 | 224 | 2 | пивот! |
| Roof_Wooden_2x1_Center | 2.00×1.50×1.21 | 52 | 2 | пивот! |
| Roof_Wooden_2x1_Center_Mirror | 2.00×1.50×1.21 | 52 | 2 |  |
| Roof_Wooden_2x1_Corner | 1.54×1.56×1.18 | 82 | 2 | пивот! |
| Roof_Wooden_2x1_L | 2.13×1.56×1.25 | 158 | 2 | пивот! |
| Roof_Wooden_2x1_Middle | 2.00×2.00×0.14 | 24 | 1 | пивот! |
| Roof_Wooden_2x1_R | 2.13×1.56×1.25 | 158 | 2 | пивот! |
| Stair_Interior_Rails | 1.72×4.56×3.93 | 3144 | 1 | пивот! |
| Stair_Interior_Simple | 1.68×4.62×3.04 | 208 | 1 |  |
| Stair_Interior_Solid | 1.77×4.71×3.05 | 306 | 1 | пивот! |
| Stair_Interior_SolidExtended | 1.77×6.16×3.05 | 376 | 1 | пивот! |
| Stairs_Exterior_NoFirstStep | 2.00×2.08×1.00 | 52 | 2 | пивот! |
| Stairs_Exterior_Platform | 2.00×2.00×1.00 | 32 | 2 | пивот! |
| Stairs_Exterior_Platform45 | 2.00×2.00×1.00 | 55 | 2 | пивот! |
| Stairs_Exterior_Platform45Clean | 2.00×2.00×1.00 | 45 | 2 | пивот! |
| Stairs_Exterior_PlatformU | 2.00×2.00×1.00 | 68 | 2 | пивот! |
| Stairs_Exterior_SidePlatform | 2.00×2.00×1.00 | 30 | 2 | пивот! |
| Stairs_Exterior_Sides | 2.00×2.00×1.00 | 16 | 1 | пивот! |
| Stairs_Exterior_Sides45 | 2.00×2.00×1.00 | 28 | 1 | пивот! |
| Stairs_Exterior_SidesU | 2.00×2.00×1.00 | 56 | 1 | пивот! |
| Stairs_Exterior_SingleSide | 0.20×2.00×1.00 | 12 | 1 | пивот! |
| Stairs_Exterior_SingleSideThick | 0.40×2.00×1.00 | 12 | 1 | пивот! |
| Stairs_Exterior_Straight | 2.00×2.08×1.20 | 62 | 2 | пивот! |
| Stairs_Exterior_Straight_Center | 2.00×2.08×1.02 | 50 | 1 | пивот! |
| Stairs_Exterior_Straight_L | 2.00×2.08×1.20 | 56 | 2 | пивот! |
| Stairs_Exterior_Straight_R | 2.00×2.08×1.20 | 56 | 2 | пивот! |
| Wall_Arch | 2.00×0.06×3.00 | 196 | 1 |  |
| Wall_BottomCover | 2.00×0.43×0.24 | 36 | 1 | пивот! |
| Wall_Plaster_Door_Flat | 2.00×0.41×3.12 | 92 | 3 |  |
| Wall_Plaster_Door_Round | 2.00×0.41×3.12 | 137 | 3 |  |
| Wall_Plaster_Door_RoundInset | 2.00×1.09×3.12 | 180 | 3 |  |
| Wall_Plaster_Straight | 2.00×0.41×3.12 | 86 | 2 |  |
| Wall_Plaster_Straight_Base | 2.00×0.41×3.12 | 64 | 3 |  |
| Wall_Plaster_Straight_L | 2.00×0.41×3.12 | 72 | 3 |  |
| Wall_Plaster_Straight_R | 2.00×0.41×3.12 | 72 | 3 |  |
| Wall_Plaster_Window_Thin_Round | 2.00×0.41×3.12 | 166 | 3 |  |
| Wall_Plaster_Window_Wide_Flat | 2.00×0.41×3.12 | 96 | 3 |  |
| Wall_Plaster_Window_Wide_Flat2 | 2.00×0.41×3.15 | 122 | 2 |  |
| Wall_Plaster_Window_Wide_Round | 2.00×0.41×3.12 | 124 | 3 |  |
| Wall_Plaster_WoodGrid | 2.00×0.41×3.12 | 248 | 2 |  |
| Wall_UnevenBrick_Door_Flat | 2.00×0.41×3.12 | 74 | 3 |  |
| Wall_UnevenBrick_Door_Round | 2.00×0.41×3.12 | 136 | 3 |  |
| Wall_UnevenBrick_Straight | 2.00×0.41×3.12 | 56 | 3 |  |
| Wall_UnevenBrick_Window_Thin_Round | 2.00×0.41×3.12 | 158 | 3 |  |
| Wall_UnevenBrick_Window_Wide_Flat | 2.00×0.41×3.12 | 88 | 3 |  |
| Wall_UnevenBrick_Window_Wide_Round | 2.00×0.41×3.12 | 116 | 3 |  |
| Window_Roof_Thin | 0.85×1.18×1.18 | 46 | 2 | пивот! |
| Window_Roof_Wide | 1.42×1.18×1.18 | 66 | 2 | пивот! |
| Window_Thin_Flat1 | 0.79×0.44×1.56 | 112 | 2 | пивот! |
| Window_Thin_Round1 | 0.89×0.34×1.60 | 418 | 2 | пивот! |
| Window_Wide_Flat1 | 1.61×0.68×1.58 | 160 | 2 | пивот! |
| Window_Wide_Round1 | 1.36×0.53×1.73 | 354 | 2 | пивот! |
| WindowShutters_Thin_Flat_Closed | 0.85×0.14×1.42 | 96 | 1 | пивот! |
| WindowShutters_Thin_Flat_Open | 1.35×0.38×1.42 | 96 | 1 | пивот! |
| WindowShutters_Thin_Round_Closed | 0.87×0.14×1.52 | 112 | 1 | пивот! |
| WindowShutters_Thin_Round_Open | 1.60×0.38×1.52 | 112 | 1 | пивот! |
| WindowShutters_Wide_Flat_Closed | 1.35×0.14×1.42 | 120 | 1 | пивот! |
| WindowShutters_Wide_Flat_Open | 2.48×0.46×1.42 | 120 | 1 | пивот! |
| WindowShutters_Wide_Round_Closed | 1.35×0.14×1.65 | 136 | 1 | пивот! |
| WindowShutters_Wide_Round_Open | 2.30×0.47×1.65 | 136 | 1 | пивот! |

## q_medieval-weapons — 24 шт
Quaternius, flat-color, оружие. Подпапка: `FBX_q_medieval-weapons`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| Arrow | 0.27×2.73×0.24 | 224 | 4 | пивот! |
| Axe | 1.17×0.25×5.26 | 1130 | 4 |  |
| Axe_Double | 2.06×0.26×6.35 | 1892 | 4 |  |
| Axe_Small | 1.17×0.25×2.96 | 966 | 4 |  |
| Bow_Evil | 1.56×0.23×5.69 | 772 | 3 |  |
| Bow_Golden | 1.58×0.24×5.44 | 776 | 3 |  |
| Bow_Wooden | 1.47×0.24×5.44 | 728 | 3 |  |
| Bow_Wooden2 | 1.47×0.24×5.44 | 664 | 3 |  |
| Claymore | 0.98×0.27×6.59 | 1031 | 5 |  |
| Dagger | 0.56×0.21×2.61 | 726 | 5 |  |
| Dagger_2 | 0.65×0.26×3.10 | 736 | 5 |  |
| Hammer_Double | 2.22×0.81×4.97 | 1918 | 4 | пивот! |
| Hammer_Small | 1.49×0.81×4.33 | 1474 | 4 | пивот! |
| Scythe | 3.03×0.28×5.58 | 1310 | 4 |  |
| Shield_Celtic_Golden | 2.10×1.41×4.28 | 832 | 4 | пивот! |
| Shield_Heater | 2.01×0.60×2.56 | 1888 | 4 | пивот! |
| Shield_Heater_2 | 2.01×0.60×2.56 | 1212 | 4 | пивот! |
| Shield_Round | 2.00×0.60×2.00 | 1056 | 4 | пивот! |
| Shield_Round_2 | 2.00×0.60×2.00 | 1204 | 5 | пивот! |
| Spear | 0.53×0.32×9.72 | 1202 | 4 |  |
| Sword | 1.14×0.26×5.45 | 872 | 5 |  |
| Sword_2 | 1.22×0.31×5.36 | 942 | 5 |  |
| Sword_Big | 1.02×0.24×6.44 | 830 | 5 |  |
| Sword_Golden | 1.22×0.24×5.97 | 1006 | 5 |  |

## q_modular-dungeon — 48 шт
Quaternius, flat-color, подземелье (арки/колонны/сундуки/столы). Подпапка: `FBX_.Updated_Modular_Dungeon_-_May_2019`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| Arch | 4.10×0.99×4.01 | 4484 | 3 | пивот! |
| Arch_bars | 2.48×0.03×3.39 | 1603 | 1 |  |
| Arch_Door | 2.42×0.33×3.19 | 1220 | 4 |  |
| Arch_Door_bottompivot | 2.42×0.33×3.19 | 1220 | 4 | пивот! |
| Bag_Coins | 0.44×0.22×0.12 | 976 | 2 | пивот! |
| Bag_Standing | 0.22×0.21×0.25 | 456 | 2 | пивот! |
| Banner | 2.36×0.22×3.80 | 564 | 4 |  |
| Banner_wall | 1.64×0.59×2.85 | 440 | 3 |  |
| Barrel | 1.04×1.03×1.35 | 1384 | 3 | пивот! |
| Barrel2 | 1.03×1.02×1.35 | 1088 | 2 | пивот! |
| Brick | 0.71×0.40×0.19 | 140 | 1 | пивот! |
| Bucket | 0.38×0.40×0.53 | 360 | 3 | пивот! |
| Chair | 0.63×0.70×1.16 | 1298 | 3 | пивот! |
| Chest | 1.18×0.90×0.82 | 1676 | 3 |  |
| Chest_Gold | 1.18×0.90×1.62 | 22512 | 4 |  |
| Cobweb | 1.21×0.91×0.75 | 1108 | 1 | пивот! |
| Cobweb2 | 1.34×1.03×0.85 | 868 | 1 | пивот! |
| Coin_Pile | 0.14×0.14×0.09 | 3220 | 1 | пивот! |
| Column | 1.30×1.30×4.06 | 440 | 2 | пивот! |
| Column2 | 1.30×1.30×4.07 | 548 | 2 | пивот! |
| Crate | 1.38×1.31×1.31 | 2502 | 2 | пивот! |
| Decorative_Wall | 1.74×0.44×1.52 | 1104 | 2 | пивот! |
| Fence_90_Modular | 1.39×1.39×1.29 | 112 | 2 | пивот! |
| Fence_End_Modular | 1.39×0.78×1.29 | 102 | 2 | пивот! |
| Fence_Straight_Modular | 2.00×0.78×1.29 | 104 | 2 | пивот! |
| Floor_BricksSeparate | 0.95×1.20×0.26 | 236 | 1 | пивот! |
| Floor_BricksSeparate2 | 1.31×1.17×0.48 | 484 | 1 | пивот! |
| Floor_Modular | 2.00×2.00×0.25 | 1176 | 1 | пивот! |
| Pedestal | 1.95×1.96×2.19 | 1844 | 1 | пивот! |
| Pedestal2 | 1.74×1.74×2.31 | 1182 | 1 | пивот! |
| Skull | 0.60×0.44×0.46 | 1392 | 1 | пивот! |
| Spikes | 1.76×1.76×1.18 | 504 | 1 | пивот! |
| Stairs_Modular | 2.01×2.05×2.02 | 1420 | 1 | пивот! |
| Stairs_SideCover | 0.44×2.06×2.03 | 892 | 1 | пивот! |
| Stairs_SideCoverWall | 0.44×2.03×2.03 | 1252 | 1 | пивот! |
| Statue_Horse | 1.74×5.86×3.38 | 1850 | 2 |  |
| Sword_WallMount | 1.07×0.85×0.21 | 2382 | 6 | пивот! |
| Table_Big | 1.58×3.30×0.85 | 916 | 3 | пивот! |
| Table_Small | 1.30×1.98×0.85 | 804 | 3 | пивот! |
| Torch | 0.28×0.44×1.15 | 386 | 2 | пивот! |
| Trap_empty | 1.99×1.99×0.12 | 1456 | 1 | пивот! |
| Trap_spikes | 1.99×1.99×1.17 | 2032 | 2 | пивот! |
| Trapdoor | 1.74×1.70×0.21 | 504 | 4 | пивот! |
| Trapdoor_open | 1.74×2.66×0.20 | 564 | 4 | пивот! |
| Vase | 0.31×0.31×0.36 | 220 | 1 | пивот! |
| Wall_Modular | 2.00×0.44×2.01 | 1656 | 3 | пивот! |
| WallCover_Modular | 2.01×0.51×0.43 | 280 | 1 | пивот! |
| Woodfire | 0.78×0.83×0.83 | 224 | 3 | пивот! |

## q_stylized-nature-megakit — 68 шт
Quaternius, стилизованная природа (деревья/камни/трава). Подпапка: `FBX_q_stylized-nature-megakit/FBX (Unity)`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| Bush_Common | 1.91×1.58×1.97 | 900 | 1 | пивот! |
| Bush_Common_Flowers | 1.91×1.58×1.97 | 1368 | 2 | пивот! |
| Clover_1 | 0.80×1.15×0.76 | 379 | 1 |  |
| Clover_2 | 0.85×1.26×0.84 | 615 | 1 |  |
| CommonTree_1 | 4.31×7.27×4.58 | 6265 | 2 |  |
| CommonTree_2 | 4.46×7.64×4.28 | 5648 | 2 |  |
| CommonTree_3 | 4.06×9.43×4.24 | 3505 | 2 |  |
| CommonTree_4 | 3.83×9.44×3.76 | 4066 | 2 |  |
| CommonTree_5 | 3.67×7.01×4.22 | 3182 | 2 |  |
| DeadTree_1 | 6.15×9.50×5.75 | 6169 | 1 |  |
| DeadTree_2 | 6.73×11.49×6.38 | 6557 | 1 |  |
| DeadTree_3 | 6.39×13.28×6.43 | 5802 | 1 |  |
| DeadTree_4 | 7.96×12.77×7.73 | 5702 | 1 |  |
| DeadTree_5 | 8.36×16.44×8.41 | 5648 | 1 |  |
| Fern_1 | 9.05×2.69×8.49 | 288 | 1 |  |
| Flower_3_Group | 1.49×2.06×1.59 | 755 | 2 |  |
| Flower_3_Single | 0.91×2.07×0.88 | 285 | 2 |  |
| Flower_4_Group | 1.78×2.49×1.37 | 1690 | 2 |  |
| Flower_4_Single | 1.07×2.42×0.77 | 642 | 2 |  |
| Grass_Common_Short | 0.64×1.33×0.74 | 155 | 1 |  |
| Grass_Common_Tall | 0.90×1.87×0.99 | 326 | 1 |  |
| Grass_Wispy_Short | 1.32×1.07×1.21 | 494 | 1 | пивот! |
| Grass_Wispy_Tall | 1.54×1.67×1.59 | 622 | 1 |  |
| Mushroom_Common | 0.56×0.46×0.78 | 880 | 1 |  |
| Mushroom_Laetiporus | 1.36×0.77×1.10 | 3216 | 1 | пивот! |
| Pebble_Round_1 | 0.50×0.10×0.37 | 136 | 1 |  |
| Pebble_Round_2 | 0.45×0.09×0.41 | 114 | 1 |  |
| Pebble_Round_3 | 0.45×0.10×0.48 | 128 | 1 |  |
| Pebble_Round_4 | 0.41×0.10×0.45 | 126 | 1 |  |
| Pebble_Round_5 | 0.42×0.10×0.35 | 124 | 1 |  |
| Pebble_Square_1 | 0.44×0.13×0.44 | 104 | 1 |  |
| Pebble_Square_2 | 0.39×0.14×0.28 | 78 | 1 |  |
| Pebble_Square_3 | 0.37×0.16×0.32 | 52 | 1 |  |
| Pebble_Square_4 | 0.34×0.17×0.29 | 48 | 1 |  |
| Pebble_Square_5 | 0.35×0.15×0.45 | 72 | 1 |  |
| Pebble_Square_6 | 0.46×0.14×0.26 | 65 | 1 |  |
| Petal_1 | 0.46×0.24×0.46 | 13 | 1 |  |
| Petal_2 | 0.67×0.24×0.63 | 15 | 1 |  |
| Petal_3 | 0.62×0.19×0.60 | 15 | 1 |  |
| Petal_4 | 0.33×0.25×0.24 | 30 | 1 |  |
| Petal_5 | 0.83×0.29×0.80 | 15 | 1 |  |
| Pine_1 | 4.95×7.32×4.54 | 3947 | 2 |  |
| Pine_2 | 5.73×7.38×5.22 | 3648 | 2 |  |
| Pine_3 | 3.61×7.39×4.00 | 4964 | 2 |  |
| Pine_4 | 5.80×10.24×5.37 | 3370 | 2 |  |
| Pine_5 | 6.42×8.72×6.22 | 1646 | 2 |  |
| Plant_1 | 1.27×1.01×1.39 | 120 | 1 |  |
| Plant_1_Big | 2.89×3.76×3.13 | 360 | 1 |  |
| Plant_7 | 1.05×0.25×0.96 | 48 | 1 | пивот! |
| Plant_7_Big | 1.31×0.25×1.36 | 112 | 1 |  |
| Rock_Medium_1 | 3.23×2.26×2.99 | 342 | 1 | пивот! |
| Rock_Medium_2 | 3.05×1.90×2.48 | 244 | 1 |  |
| Rock_Medium_3 | 3.42×2.32×3.48 | 522 | 1 | пивот! |
| RockPath_Round_Small_1 | 1.06×0.11×1.48 | 998 | 1 |  |
| RockPath_Round_Small_2 | 1.14×0.10×1.35 | 1126 | 1 |  |
| RockPath_Round_Small_3 | 1.18×0.11×1.29 | 1002 | 1 |  |
| RockPath_Round_Thin | 1.46×0.11×2.09 | 2254 | 1 |  |
| RockPath_Round_Wide | 2.11×0.11×2.13 | 3500 | 1 |  |
| RockPath_Square_Small_1 | 1.02×0.15×0.97 | 783 | 1 |  |
| RockPath_Square_Small_2 | 0.99×0.15×0.97 | 559 | 1 |  |
| RockPath_Square_Small_3 | 0.84×0.17×1.08 | 568 | 1 |  |
| RockPath_Square_Thin | 1.56×0.18×1.99 | 1793 | 1 |  |
| RockPath_Square_Wide | 2.05×0.18×1.99 | 2256 | 1 |  |
| TwistedTree_1 | 13.52×16.73×11.55 | 9564 | 2 |  |
| TwistedTree_2 | 10.56×18.95×9.20 | 9134 | 2 |  |
| TwistedTree_3 | 11.36×16.07×11.51 | 10089 | 2 |  |
| TwistedTree_4 | 10.38×18.74×11.29 | 9600 | 2 |  |
| TwistedTree_5 | 9.49×15.66×9.39 | 10104 | 2 |  |

## retro-fantasy-kit — 105 шт
Kenney, PSX-стиль, текстуры 64px — ближе всего к арт-направлению. Подпапка: `FBX_Models`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| barrels | 0.59×0.49×0.30 | 656 | 2 |  |
| battlement | 1.00×0.40×0.30 | 112 | 2 |  |
| battlement-corner-inner | 1.00×0.40×1.00 | 172 | 2 |  |
| battlement-corner-outer | 1.00×0.40×1.00 | 196 | 2 |  |
| battlement-half | 0.50×0.40×0.30 | 80 | 2 |  |
| bricks | 0.51×0.17×0.46 | 144 | 1 |  |
| column | 0.20×1.00×0.20 | 24 | 2 |  |
| column-damaged | 0.20×1.00×0.20 | 60 | 2 |  |
| column-paint | 0.20×1.00×0.20 | 24 | 2 |  |
| column-paint-damaged | 0.20×0.80×0.20 | 60 | 2 |  |
| column-wood | 0.30×1.00×0.30 | 104 | 3 |  |
| detail-barrel | 0.25×0.30×0.25 | 120 | 1 |  |
| detail-crate | 0.30×0.30×0.30 | 24 | 1 |  |
| detail-crate-ropes | 0.30×0.30×0.30 | 88 | 2 |  |
| detail-crate-small | 0.20×0.20×0.20 | 24 | 1 |  |
| dock-corner | 1.10×0.50×1.10 | 60 | 2 |  |
| dock-side | 1.00×0.50×1.10 | 48 | 2 |  |
| fence | 1.00×0.50×0.00 | 8 | 1 |  |
| fence-top | 1.00×0.16×0.00 | 8 | 1 |  |
| fence-wood | 1.00×0.30×0.10 | 68 | 1 |  |
| floor | 1.00×0.05×1.00 | 20 | 2 |  |
| floor-flat | 1.00×0.00×1.00 | 4 | 1 |  |
| floor-stairs | 1.00×0.35×1.00 | 68 | 2 |  |
| floor-stairs-corner-inner | 1.00×0.35×1.00 | 92 | 2 |  |
| floor-stairs-corner-outer | 1.00×0.35×1.00 | 92 | 2 |  |
| floor-steps | 1.00×0.20×1.00 | 72 | 2 |  |
| floor-steps-corner-inner | 1.00×0.20×1.00 | 108 | 2 |  |
| floor-steps-corner-outer | 1.00×0.20×1.00 | 100 | 2 |  |
| ladder | 0.30×1.00×0.05 | 172 | 1 |  |
| overhang | 1.00×0.31×0.30 | 152 | 1 |  |
| overhang-fence | 1.00×0.30×0.30 | 52 | 1 |  |
| overhang-round | 1.50×0.12×1.50 | 56 | 1 |  |
| overhang-round-railing | 1.50×0.40×1.50 | 184 | 1 |  |
| pulley | 0.10×1.00×0.60 | 84 | 2 | пивот! |
| pulley-crate | 0.37×1.00×0.73 | 172 | 3 | пивот! |
| roof | 1.00×1.00×1.00 | 88 | 4 |  |
| roof-corner | 1.00×1.00×1.00 | 96 | 4 |  |
| roof-edge | 1.00×1.00×1.00 | 64 | 4 |  |
| roof-high-side | 1.00×1.00×1.00 | 16 | 3 |  |
| roof-high-side-corner | 1.00×1.00×1.00 | 12 | 3 |  |
| roof-high-side-corner-inner | 1.00×1.00×1.00 | 20 | 3 |  |
| roof-side | 1.00×0.50×1.00 | 16 | 3 |  |
| roof-side-corner | 1.00×0.50×1.00 | 12 | 3 |  |
| roof-side-corner-inner | 1.00×0.50×1.00 | 20 | 3 |  |
| stairs-corner | 1.00×1.00×1.00 | 216 | 1 |  |
| stairs-stone | 0.50×1.00×1.00 | 200 | 3 |  |
| stairs-wood | 0.50×1.00×1.00 | 192 | 1 |  |
| structure | 1.00×1.00×1.00 | 256 | 1 |  |
| structure-cross | 1.00×1.00×1.00 | 272 | 1 |  |
| structure-pole | 0.10×1.00×0.10 | 24 | 1 |  |
| structure-poles | 1.00×1.00×1.00 | 96 | 1 |  |
| structure-wall | 1.00×1.00×1.00 | 168 | 3 |  |
| structure-wall-cross | 1.00×1.00×0.10 | 124 | 1 |  |
| tower | 1.00×1.00×1.00 | 56 | 2 |  |
| tower-base | 1.10×1.00×1.10 | 120 | 2 |  |
| tower-edge | 1.20×0.40×1.20 | 88 | 1 |  |
| tower-paint | 1.00×1.00×1.00 | 56 | 2 |  |
| tower-paint-base | 1.10×1.00×1.10 | 120 | 2 |  |
| tower-top | 1.20×0.30×1.20 | 416 | 2 |  |
| tree-large | 0.92×1.70×0.92 | 16 | 1 |  |
| tree-shrub | 0.92×0.70×0.92 | 16 | 1 |  |
| wall | 1.00×1.00×1.00 | 24 | 2 |  |
| wall-detail | 0.20×1.00×0.50 | 24 | 2 |  |
| wall-door | 1.00×1.00×1.00 | 56 | 3 |  |
| wall-flat-gate | 1.00×1.00×0.00 | 22 | 1 |  |
| wall-fortified | 1.00×1.00×1.00 | 104 | 3 |  |
| wall-fortified-door | 1.00×1.00×1.00 | 136 | 4 |  |
| wall-fortified-gate | 1.00×1.00×1.00 | 176 | 3 |  |
| wall-fortified-gate-half | 1.00×1.00×1.00 | 152 | 3 |  |
| wall-fortified-half | 0.50×1.00×1.00 | 64 | 3 |  |
| wall-fortified-paint | 1.00×1.00×1.00 | 104 | 3 |  |
| wall-fortified-paint-door | 1.00×1.00×1.00 | 136 | 4 |  |
| wall-fortified-paint-gate | 1.00×1.00×1.00 | 296 | 4 |  |
| wall-fortified-paint-half | 0.50×1.00×1.00 | 64 | 3 |  |
| wall-fortified-paint-window | 1.00×1.00×1.00 | 136 | 4 |  |
| wall-fortified-window | 1.00×1.00×1.00 | 136 | 4 |  |
| wall-gate | 1.00×1.00×1.00 | 96 | 2 |  |
| wall-gate-half | 1.00×1.00×1.00 | 64 | 2 |  |
| wall-half | 0.50×1.00×1.00 | 24 | 2 |  |
| wall-low | 1.00×0.50×1.00 | 24 | 2 |  |
| wall-paint | 1.00×1.00×1.00 | 24 | 2 |  |
| wall-paint-detail | 0.20×1.00×0.50 | 24 | 2 |  |
| wall-paint-door | 1.00×1.00×1.00 | 56 | 3 |  |
| wall-paint-flat | 1.00×1.00×0.10 | 86 | 3 |  |
| wall-paint-gate | 1.00×1.00×1.00 | 240 | 3 |  |
| wall-paint-half | 0.50×1.00×1.00 | 24 | 2 |  |
| wall-paint-window | 1.00×1.00×1.00 | 64 | 3 |  |
| wall-pane | 1.00×1.00×0.00 | 4 | 1 |  |
| wall-pane-door | 1.00×1.00×0.05 | 28 | 2 |  |
| wall-pane-paint | 1.00×1.00×0.00 | 8 | 1 |  |
| wall-pane-paint-door | 1.00×1.00×0.05 | 28 | 2 |  |
| wall-pane-paint-window | 1.00×1.00×0.05 | 40 | 2 |  |
| wall-pane-painted-wood | 1.00×1.00×0.00 | 12 | 2 |  |
| wall-pane-painted-wood-door | 1.00×1.00×0.05 | 36 | 3 |  |
| wall-pane-painted-wood-window | 1.00×1.00×0.05 | 44 | 3 |  |
| wall-pane-window | 1.00×1.00×0.14 | 48 | 3 |  |
| wall-pane-wood | 1.00×1.00×0.00 | 12 | 2 |  |
| wall-pane-wood-door | 1.00×1.00×0.05 | 36 | 3 |  |
| wall-pane-wood-window | 1.00×1.00×0.05 | 44 | 3 |  |
| wall-window | 1.00×1.00×1.00 | 64 | 3 |  |
| water | 1.00×0.20×1.00 | 32 | 1 |  |
| wood-floor | 1.00×0.12×1.00 | 24 | 1 |  |
| wood-floor-half | 1.00×0.12×0.50 | 24 | 1 |  |
| wood-floor-quarter | 0.50×0.12×0.50 | 24 | 1 |  |
| wood-floor-railing | 1.00×0.40×1.00 | 72 | 1 |  |

## survival-kit — 4 шт
Kenney, выжившие 4 шт (бутылки, рыба). Подпапка: `FBX_Models`

| имя | размер (м) | трис | мат | заметка |
|---|---|---:|---:|---|
| bottle | 0.05×0.15×0.06 | 96 | 1 |  |
| bottle-large | 0.07×0.14×0.08 | 96 | 1 |  |
| fish | 0.20×0.10×0.06 | 233 | 1 |  |
| fish-large | 0.31×0.16×0.10 | 233 | 1 |  |

---

## Чего нет — надо сделать

Дописано 2026-07-30 при планировании PortalFloor. Задание на сборку —
[portalfloor-buildplan.md](portalfloor-buildplan.md), замысел — [design/24-hub-floors.wip.md](../design/24-hub-floors.wip.md).

Ни одного из этих объектов ни в одном из 12 паков нет. Порядок — по стоимости.

| Объект | Стоимость | Чем закрыть |
|---|---|---|
| **Материал воды** `M_HubWater` | почти ноль | Значение около кости `#C9BFA3`, чуть холоднее и десатурированнее, `_Smoothness = 0`, без normal map, **без ряби и бликов**. Вода обязана быть самой светлой поверхностью в кадре — иначе в 64 колонках пропадает и она, и всё тёмное на ней. Измерено, см. `design/concepts/hub-portalfloor-mood-ascii.png` |
| **Материал скалы** `M_HubRock` | почти ноль | Тёмный камень, темнее пола зала |
| **Всплеск рыбки** | почти ноль | Партикл-кольцо на воде. Сама рыбка **есть**: `survival-kit/FBX_Models/fish.fbx` (0.20×0.10×0.06) и `fish-large.fbx` (0.31×0.16×0.10). Но читается всё равно кольцо: `fish-large` с 8 м даёт ≈2 ячейки, тело на грани различимости. Ставить рыбку только у причала, где игрок близко |
| **Кит** | час в Блендере | Один вытянутый блочный меш с сужением к хвосту, ≈18 × 4 × 4 м, ~200 трис, без текстуры. На дистанции 40–60 м кит — это масса и силуэт, больше ничего не читается. Всплытие — анимация одной кости по Y |
| **Пиктограммы**, 6 декалей: рука, дверь, огонь, стрелка, череп, яма | полдня | Словарь из `design/15-hub.md` §3, свежей красной краской = «свой». **Стрелка нужна первой** — она размечает ворота и коридор. Одна декаль ставится многократно, так и задумано. Нужны и в локациях (`design/17-creatures-and-traps.md`), так что это не расход только на хаб |
| **Клип «указать рукой»** для NPC | скачать с Mixamo | В проекте 24 клипа Mixamo, указующего среди них нет — только idle, ходьба и агрессия. Самая дешёвая навигация на этаже и бесплатная характеристика |
| **Умный NPC** — целые конечности, целая одежда, очки | зависит от `design/11-animations.md` | Ригнутый зомби из `design/concepts/zombie-psx.glb`, но одетый и не разобранный. Разница с игроком должна читаться силуэтом (`design/15-hub.md` §7). Отдельная задача, блокаут не блокирует |

### Что моделить НЕ надо

| Просилось | Почему не надо |
|---|---|
| Гнутая кольцевая стойка | ProBuilder-кольцо. Как запасной вариант — восьмиугольник из `retro-fantasy-kit/wall-low` (1×0.5×1), в 64 колонках читается круглым |
| Круглая стена Ø18 | ProBuilder, 24-угольник. Гнутых стеновых модулей нужного радиуса ни в одном паке нет |
| Модель рыбки | Уже есть в `survival-kit`, см. выше |
| Плитки воды на озеро | Озеро — одна плоскость 400×400. `retro-fantasy-kit/water.fbx` (1×0.2×1) на озеро — это 160 000 объектов. Плитка годится только на мелкий участок у причала |
