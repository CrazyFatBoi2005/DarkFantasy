# UHPA Контекст для следующей сессии

Корень проекта: `.` — текущая папка клонированного репозитория. Все пути ниже относительны этому корню.

```text
Проект: DarkFantasy
Ветка: feature/uhpa-stages-1-3
Модуль: UHPA — Universal Humanoid Procedural Animation.

Основные документы:
1. AGENTS.md
2. docs/uhpa/UHPA-design-and-status.md
3. .claude/handoffs/2026-11-06-103036-uhpa-complete-current-goal-transfer.md
4. docs/game-design/uhpa/questionnaire-answers.json

Диздок содержит требования, 20 сохранённых ответов, принятые решения,
архитектуру, реализованные этапы, проверки и ограничения.

Версии для чтения:
- docs/uhpa/books/UHPA-Design-and-Status.pdf
- docs/uhpa/books/UHPA-Design-and-Status.html

Последняя завершённая цель: 5.3b2f — непрерывная проверка выбранной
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

Подтверждения:
- docs/validation/uhpa/stage-5-3b2f.md
- output/uhpa/stage-5/final-5-3b2f-summary.json

Опорные коммиты:
- 8e037845 — основа UHPA до 5.3b2e.
- 1acfe95f — завершённый 5.3b2f и полный документ.
- c823a670 — передача контекста.

Unity: 6000.5.10f1; ProjectSettings/ProjectVersion.txt.
Подготовка другого устройства: docs/uhpa/DEVICE-SETUP.md.
```
