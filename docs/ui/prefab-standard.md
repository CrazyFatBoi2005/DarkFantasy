# Общий стандарт игрового UI

Игровые экраны, HUD и подсказки в мире собираются только из экземпляров общих Unity-префабов UI и их вариантов. Это правило распространяется на новые элементы и на переработку существующих экранов. Если подходящего элемента нет, сначала создай его в библиотеке и добавь в каталог ниже, затем используй на экране.

Перед работой обязателен [визуальный стандарт с утверждёнными источниками](visual-standard.md), подключённый также из корневого AGENTS.md. Общие префабы должны обеспечивать единые шрифты, цвета и состояния в реальном кадре. Кандидат PR117 от 26 ноября отклонён пользователем по оформлению; технические проверки не означают художественной приёмки.

## Источники оформления

- [AshenPanel](ashen-panel.md) задаёт устройство секции: рамка с nine-slice и контейнер Content. [Исходный префаб](../../Assets/Game/Art/UI/AshenEquipment/AshenPanel.prefab).
- [GameplayHud](../../Assets/Game/Art/UI/AshenEquipment/GameplayHud.prefab) — действующий образец читаемости текста, подсказок и клавиш. [Departure Mono](../../Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf) — пиксельный шрифт HUD. Проверяй реальный шрифт в Unity, включая резервный для кириллицы, цифр и знаков. Библиотека задаёт шрифт, размеры и цвет для каждой текстовой роли.
- [ControlBindings](../../Assets/Game/Scripts/UI/ControlBindings.cs) — источник отображаемых назначений. Префаб клавиши получает действие и показывает текущее назначение. После переназначения проверяй и подсказки в мире.
- Сохраняй принятые назначение цвета редкости и читаемость состояния фокуса, выбора и недоступности. Игровое изображение может оставаться отдельным рендером: модель на осмотре, иллюстрация карты, глаз, портальное стекло. Текст, рамки и управление поверх него подчиняются этому же стандарту.

## Как собрать экран

1. Выбери основу и вложи префабы секций, текста, кнопок, клавиш и нужных индикаторов. Для устойчивого отличия используй вариант общего префаба. Для динамического списка создавай экземпляры общего префаба строки.
2. Контроллер экрана привязывает данные, ввод и события. Источник внешнего вида хранится в префабе. Одноразовые копии стиля в сцене, IMGUI или коде создания виджетов переноси в библиотеку при миграции.
3. Для каждого нового элемента запиши в каталог путь, назначение, доступные состояния и использующие его экраны. Добавь доступный пример в Unity. Проверь, что изменение общего элемента доходит до его экземпляров.
4. Снимай состояния в Play Mode. Проверяй читаемость при малом разрешении, масштабировании и смене языка, фокус с мыши и клавиатуры, возврат и обновление подсказок после смены назначения.

## Каталог

| Элемент или образец | Источник | Назначение |
| --- | --- | --- |
| Секция | [AshenPanel.prefab](../../Assets/Game/Art/UI/AshenEquipment/AshenPanel.prefab) | Контейнер Frame + Content |
| Составной игровой HUD | [GameplayHud.prefab](../../Assets/Game/Art/UI/AshenEquipment/GameplayHud.prefab) | Образец подсказок и типографики |
| Общие секции | [Panel](../../Assets/Game/Resources/UI/Library/Panel.prefab), [Section](../../Assets/Game/Resources/UI/Library/Section.prefab) | Один Panel для окон, HUD, Атласа и подсказок диалога. Section наследует AshenPanel |
| Текстовые роли | [Body](../../Assets/Game/Resources/UI/Library/Text/Body.prefab), [Hud](../../Assets/Game/Resources/UI/Library/Text/Hud.prefab), [Equipment](../../Assets/Game/Resources/UI/Library/Text/Equipment.prefab), [Terminal](../../Assets/Game/Resources/UI/Library/Text/Terminal.prefab) | Departure Mono из утверждённого HUD — игровые роли и меню; PT Serif из принятой тканевой экипировки — её роль. Размерные варианты наследуют источник |
| Ткань экипировки B | [Полотно](../../Assets/Game/Resources/UI/Library/EquipmentColumnB.prefab), [карман](../../Assets/Game/Resources/UI/Library/EquipmentPocketB.prefab), [нашивка](../../Assets/Game/Resources/UI/Library/EquipmentTitleB.prefab) | Варианты EquipmentCloth в игровом окне экипировки. Карман остаётся декоративным, фокус и выбор отображает кнопка слота |
| Заголовок лавки | [WorldHeading](../../Assets/Game/Resources/UI/Library/Text/WorldHeading.prefab) | Файлы шрифтов действующих мировых подсказок: Grenze Gotisch / Bona Nova SC, с выбором по алфавиту |
| Кнопки и ввод | [Button](../../Assets/Game/Resources/UI/Library/Button.prefab), [TerminalButton](../../Assets/Game/Resources/UI/Library/TerminalButton.prefab), [TerminalInput](../../Assets/Game/Resources/UI/Library/TerminalInput.prefab), [Slider](../../Assets/Game/Resources/UI/Library/Slider.prefab) | Фокус, выбор, недоступность; меню, диалоги и голос |
| Клавиша и иконки | [Keycap](../../Assets/Game/Resources/UI/Library/Keycap.prefab), [PickupPalm](../../Assets/Game/Resources/UI/Library/PickupPalm.prefab), [ControlIcon](../../Assets/Game/Resources/UI/Library/ControlIcon.prefab) | Текущее действие, ладонь прицела и микрофон |
| Диалог | [Caption](../../Assets/Game/Resources/UI/Library/Dialogue/Caption.prefab), [ChoiceRow](../../Assets/Game/Resources/UI/Library/Dialogue/ChoiceRow.prefab), [ChoiceViewport](../../Assets/Game/Resources/UI/Library/Dialogue/ChoiceViewport.prefab), [Subtitle](../../Assets/Game/Resources/UI/Library/Dialogue/Subtitle.prefab) | Solo, Group, рабочий, наблюдатели и субтитры; длинные списки прокручиваются |
| Колесо | [WheelDisc](../../Assets/Game/Resources/UI/Library/Dialogue/WheelDisc.prefab), [WheelPanel](../../Assets/Game/Resources/UI/Library/Dialogue/WheelPanel.prefab) | Владельцы и веса секторов, вращение, групповой результат |
| Лавка | [OfferCard](../../Assets/Game/Resources/UI/Library/Shop/OfferCard.prefab), [Window](../../Assets/Game/Resources/UI/Library/Shop/Window.prefab), [Confirmation](../../Assets/Game/Resources/UI/Library/Shop/Confirmation.prefab), [Amount](../../Assets/Game/Resources/UI/Library/Shop/Amount.prefab) | Семь предметов, выбор, редкость, подтверждение, квитанция; валюта — иконка, не отсутствующий символ шрифта |
| Онлайн-комнаты | [SessionList](../../Assets/Game/Resources/UI/Library/Sessions/SessionList.prefab), [SessionRow](../../Assets/Game/Resources/UI/Library/Sessions/SessionRow.prefab) | Список комнат в меню и на ферме; строка недоступна для закрытой или полной комнаты |
| Текст в мире | [WorldHintText](../../Assets/Game/Resources/UI/Library/WorldHintText.prefab), [WorldKeycaps](../../Assets/Game/Resources/UI/Library/WorldKeycaps.prefab) | Существующие авторские материалы, окклюзия, шрифты и геометрия подсказок |

[Полный каталог с потребителями и состояниями](shared-library.md) · [пример в Unity](../../Assets/Game/Scenes/Tests/UiPrefabLibrary.unity) · [результаты проверки миграции](prefab-library-audit.md). Библиотека создана нативными API Unity; художественная приёмка экранов выполняется по игровым кадрам в [задаче Зака](../team/tasks/nxvermind/ui-prefab-library.md).
