# Decisions

## 2026-11-01 - PC interface scope
User confirmed the teacher waived mobile UI for a PC game. Build keyboard/mouse menus; adapt layout uniformly across viewport sizes. Do not introduce mobile gameplay controls just for the coursework.

## 2026-11-01 - Begin menu implementation
User explicitly authorized drawing with GPT Image 2 and starting menus/adaptive layout. Native Unity controls remain separate from generated background art so scaling, interaction and localization can evolve independently. The necromancer-room composition is provisional art direction derived from existing hub implementation, pending original GD recovery.

## 2026-11-01 - Preserve existing playtest interfaces
The existing IMGUI lobby remains available in direct-entry gameplay/test scenes. The new fullscreen menu suppresses that panel only while open in Lobby. The in-round HUD is unchanged; original GD is needed before a broader HUD redesign.

## 2026-11-02 - Меню-терминал утверждено
Пользователь явно выбрал терминальный референс с Departure Mono и потребовал сохранить адаптивность и RU/EN. Активное меню теперь нативное текстовое; прежняя иллюстрация выведена из игровых ресурсов в архив документации. Переключение языка сохраняет введённые значения и не меняет сетевой сеанс. Команды и «врущий» интерфейс не добавлялись. Исходные GD восстановлены из ветки docs/game-documentation и объединены с веткой меню.

## 2026-11-02 - Печать перебором символов
Пользователь потребовал печать всего текста при открытии меню: пять неверных символов, затем правильный. Реализован визуальный перебор каждой надписи, повторяемый при открытии/смене страницы/языка. Логический текст и поля не подменяются, выбранная строка и действия работают во время эффекта. Ручной ввод сразу виден настоящими символами.

## 2026-11-02 - Параллельная печать за 2–3 секунды
Пользователь отклонил медленный последовательный перебор. Теперь новая буква появляется каждый тик, предыдущие решаются параллельно после пяти неверных вариантов. Весь экран имеет общий бюджет 2.5 секунды, рассчитываемый по самой длинной надписи; частота кадров не удлиняет ожидание. Это заменяет прежнее правило «следующая буква только после правильной предыдущей».
