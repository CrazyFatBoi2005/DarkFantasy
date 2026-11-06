# UHPA Контекст для следующей сессии

Корень проекта: `.` — текущая папка клонированного репозитория. Все пути ниже относительны этому корню.

```text
Проект: DarkFantasy
Ветка фазы A: feature/uhpa-foundation
Модуль: UHPA — Universal Humanoid Procedural Animation.

Основные документы:
1. AGENTS.md
2. docs/uhpa/UHPA-design-and-status.md
3. .claude/handoffs/2026-11-06-103036-uhpa-complete-current-goal-transfer.md
4. docs/game-design/uhpa/questionnaire-answers.json

Диздок содержит требования, 20 сохранённых ответов, принятые решения,
архитектуру, реализованные этапы, проверки и ограничения.

Текущий план: docs/uhpa/ROADMAP.md и docs/uhpa/plans/phase-a-foundation.md.
История: docs/uhpa/notes/history-stages-1-5.md.
Модуль сертификации стопы заморожен; только офлайн и тесты.

Первый цикл завершён на 5.3b2f (заморожен). Сейчас идёт фаза A;
выполнена задача 1 (уборка), следующая — задача 2 (запечённый профиль).

Последний этап первого цикла: 5.3b2f — непрерывная проверка выбранной
геометрии стопы на препятствия для заданной программы суставов.
На проверенном срезе прошли 204 EditMode и 47 целевых физических тестов.
Три тела, обе стопы, 80 подынтервалов и 400 снимков геометрии; выходов нет.
Полноценная ходьба по ступеням, произвольный IK и проверка всего тела
ещё не завершены. Игровые префабы на UHPA не переведены.

Код:
- Packages/com.uhpa.animation — переносимое ядро.
- Assets/UHPAPlayground — адаптеры, профили, сцены и тесты.

Последний полигон:
- Assets/UHPAPlayground/Scenes/JointAirClearanceLab.unity
- UHPA → Playground → Open Joint Air Clearance Lab

Unity: 6000.5.10f1; ProjectSettings/ProjectVersion.txt.
Подготовка другого устройства: docs/uhpa/DEVICE-SETUP.md.
```
