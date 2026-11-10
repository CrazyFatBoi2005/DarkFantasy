# Инвентаризация диалогов и старого рабочего

2026-11-08. Read-only аудит; единственная запись — этот отчёт. Реализация, перенос, сцены и редактор не изменялись.

## Вывод

**Готовый dialogue graph / выбор ответов / NPC talk controller не найден в зарегистрированных Herdr checkout.** Найденная ветка `codex/event-focus` содержит последовательности событий с адаптером завершения диалогового шага, но не диалоговую систему. Основной проект уже получил эту механику. Прежде реализации нужно уточнить у владельца, какой конкретно путь/ветку он имел в виду; не выдавать найденный JSON за готовый runtime.

Проверено: `herdr worktree list --cwd /Users/1nternetdirector/Unity/DarkFantasy`, имена C# в Scripts/Editor и содержимое C# внутри Assets всех доступных зарегистрированных checkout по Dialogue/Conversation-классам, DialogueGraph/Node/Choice. В локальных/известных remote ref нет ветки с dialog/npc/conversation в имени. Это не доказательство отсутствия системы на другом компьютере, в незарегистрированном checkout, не загруженном remote или под полностью иным названием. `.codegraph` в main, farm и event-focus отсутствует.

Обозначения корней:
- MAIN: `/Users/1nternetdirector/Unity/DarkFantasy` (`procedural-locomotion`).
- FARM: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-franks-farm-blockout`.
- FOCUS: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-event-focus`.

## Реальные компоненты и контракты

| Место | Что есть | Что это не делает |
|---|---|---|
| MAIN/FOCUS `Assets/Game/Scripts/EventFocus/EventFocusSequence.cs` | `BeginFor(ulong)`, `CompleteStep(string token)`, `Cancel()`, `StepToken`, `StepIndex`; шаги Duration/Signal, OnEnter(token), OnExit, звук | Нет графа веток, текста, выбора ответов или репликации UI/звука |
| MAIN/FOCUS `Assets/Game/Scripts/EventFocus/EventFocusSource.cs` | `Begin(ulong initiator)`, `Complete()`, `Ended`, `ActiveEventId`; аудитории All/Radius/Initiator | Не NPC interaction или quest state |
| MAIN/FOCUS `Assets/Game/Scripts/EventFocus/PlayerActionLocks.cs` | `Acquire()` возвращает IDisposable lease; `Blocks(Component)` и `IsBlocked`; независимые владельцы | Сам по себе не останавливает input-код, который его не проверяет |
| MAIN `Assets/Game/Scripts/EventFocus/EventFocusPlayer.cs` | Camera focus, захват/освобождение собственного lease, взаимодействие с mover/ragdoll/skeleton | Не окно разговора |
| FARM `Assets/Game/Scripts/FranksConveyor/ConveyorPlayerInteraction.cs` | F, raycast 3.5 м, `Focus`; поиск `ConveyorInteraction`; OnGUI подсказка | Нет actor ID, сетевого ownership, input-lock/cursor guard, talk интерфейса |
| FARM `Assets/Game/Scripts/FranksConveyor/ConveyorInteraction.cs` | `Configure(FarmAction, string, ConveyorLevel, RuneFreightLift)`, `Use()` | enum не содержит Talk; Use без инициатора; расширение требует согласованного владельца |
| FARM `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.cs` | `Phase`, единичный `player`, `Interact(FarmAction)`, private Say и OnGUI | Это однопользовательский прототип смены, не сетевой сервис диалогов |

`ConveyorPhase`: Arrival, DayDelivery, Rest, NightDelivery, Escape, Chase, Hub, Complete. Предлагаемый адаптер сценария: Arrival/DayDelivery → first_shift; Rest → rest; NightDelivery → night. Поведение в Escape/Chase ещё не решено; не назначать безусловно night и не прерывать побег навязанной беседой.

## Dirty state и опасности интеграции

В MAIN и FOCUS папка EventFocus и guide `docs/game-design/event-focus.md` — **untracked**. В FARM FranksConveyor runtime и JSON сценария тоже untracked. Cherry-pick существующего коммита эти изменения не заберёт. Не выполнять merge/reset/массовое копирование.

Sequence, Source, Locks, Lab в MAIN и FOCUS совпадают по SHA256. EventFocusPlayer отличается: MAIN дополнительно вызывает `DarkFantasy.Skeleton.SkeletonBody.SetEventFocusLook(rotation)`; использовать main как актуальный источник, но учитывать отсутствующие зависимости FARM.

В FARM нет `Assets/Game/Scripts/EventFocus` и вообще обращений к EventFocus/PlayerActionLocks в runtime Scripts. Простое добавление lease **не блокирует текущих персонажей**. MAIN уже проверяет locks в FirstPersonController, PlayerZombieMover, ZombieRagdoll, ItemHands, inspection, equipment, artifacts и skeleton. Их нельзя заменить целиком: FARM имеет собственные изменения. Нужны минимальные согласованные патчи конкретных input-путей и тесты. Полный импорт EventFocusPlayer потянет main skeleton API, которого может не быть в FARM.

Найден отдельный конфликт канона: FARM ConveyorLevel `FarmAction.Lore` всё ещё выдаёт письмо об уходе жены; пользователь заменил это убийством. Факт зафиксирован, код не изменён. Не воспроизводить это письмо в новых диалогах.

## Данные рабочего

FARM `docs/game-design/Конвеер Фрэнка/old-worker-dialogue.json` и `Конвеер Фрэнка — старый рабочий и диалоги.md` прямо помечены **proposal_not_unity_implementation**. JSON не существующий формат импорта. Принято: старый рабочий внизу, разговор с предлагаемыми ответами. Не принято: вид, имя, биография, все конкретные реплики и сетевой UX.

Повторно проверено скриптом в этом аудите: 22 уникальных узла, 73 уникальных ответа, все переходы существуют, все узлы достижимы от входов, из каждого достижим END. Данные пригодны как авторский источник, но не как доказательство работы Unity.

Предложенные данные: ordered first-match entry по phase и личным flags; `on_enter_set_flags`; 2–4 choices на узел; личное сохранение по устойчивому ID (не временному client ID). Нет наград, выдачи предметов или quest gates. Не раскрывают убийство, дочь-поросёнка, целевую овцу, ключ; не предлагают спасение дочери.

## Безопасный минимальный модуль — предложение реализации

Цель опыта: добровольный короткий контакт с коллегой и возможность переспросить рабочие правила. Выбор темы → понятный ответ → возврат к делу, без паузы мира и без принудительного урока для всей команды.

1. Сначала получить конкретный путь заявленной существующей системы. Если она отсутствует, зафиксировать это и сделать один небольшой модуль, а не ещё одну конкурирующую систему.
2. Изолировать данные/валидатор/runner от Unity UI: узел, стабильный choice ID, текущая revision/session ID, фаза, personal flags. Никаких ссылок на станцию, палитру, камеру в графе.
3. View → Presenter → session service по принятой uGUI архитектуре. Одна реплика, 2–4 ответа, постоянный выход. UI адаптировать к пиксельному миру; гладкий overlay отвергнут пользователем. Метод пикселизации пока не выбран, не объявлять его каноном. Не переделывать меню или общий рендер.
4. NPC — отдельный prefab/модуль со spatial anchor и interaction adapter. Минимальный запрос содержит инициатора; не слушать глобальную F независимо от текущего raycast и не вызывать одновременно pickup/talk. Исправление/расширение общего interactor принадлежит одному интегратору.
5. Предложение для 2–4: один инициатор выбирает, остальные свободны; опциональное добровольное прослушивание позже. Server проверяет ownership, дистанцию, доступность NPC, session revision и choice membership. Busy-состояние освобождается на disconnect/cancel/уход/смену фазы/потерю NPC. Ни временной остановки мира, ни блокировки команды.
6. Текстовый разговор не требует EventFocus. При modal UI — только lease инициатора, с гарантированным Dispose, отдельным владением cursor/UI focus; сначала импортировать совместимые lock checks. Не использовать Time.timeScale=0 или принудительное enabled=true всех контроллеров. Принудительный поворот камеры — отдельное принятое решение, не побочный эффект беседы.
7. Если позже нужен sequence adapter, запоминать token из OnEnter, завершать именно `CompleteStep(token)`, закрывать UI и на OnCancelled. Sequence server-side, звук локален: сетевой UI/аудио не появятся автоматически. Таймаут Source охватывает всё событие; старый callback не должен завершать новый шаг.
8. Фазовый adapter читает ConveyorLevel.Phase; пока это local prototype, явно маркировать local-only. Нельзя назвать NPC готовым для 2–4, пока не проверены host/client и снятие блокировок.

Области будущего владения: автор диалогов — только data/assets; runtime автор — Dialogue domain/presenter/view/network adapter; интегратор — минимальные input/ConveyorPlayerInteraction изменения и установка prefab; сценограф — внешний вид/позиция. Общую сцену сохраняет один владелец. Существующие Scripts/Items, locomotion, palette и shared player prefab без согласованного владельца не переписывать.

## Проверки перед приёмкой

- Валидатор графа: missing/duplicate IDs, unreachable nodes, END, entry fallback; устаревшие/повторные choice запросы.
- Lease cleanup при close, disable, destroy, phase change; чужой lease остаётся активен. F/throw/pickup не протекают через окно.
- Одновременно два запроса к NPC: один владелец; disconnect освобождает NPC; reconnect не теряет личные флаги. Остальные 1–3 игрока продолжают смену.
- UI кириллица/переносы/длинные ответы после реальной пикселизации; клавиатура/мышь и выход из любой ветки.
- NPC не перекрывает мост и станцию, не делает побег/смену зависимыми от разговора.

Исторические 120/120 в main и 33/33 focus/sequence из guide — не результаты этого аудита. Сейчас Unity/PlayMode/клиенты не запускались. Реальные tests main: `Assets/Game/Editor/Tests/EventFocusTests.cs`, `EventFocusGameplayTests.cs`, `EventFocusSequenceTests.cs`.

## Вопросы владельцу существующей ветки

- Точный checkout/ref и C# путь системы, которая уже реализует выбор ответов? Есть ли untracked файлы и импортируемые assets?
- Какие current tests и host/client доказательства есть? Как управляются input/cursor locks, personal flags, authoritative session?
- Кто владеет общим interactor/player prefab при интеграции?

Дизайн-вопросы для последующего плейтеста, не причина останавливать инвентаризацию: вид/имя NPC; точное место и доступность при тревоге; слушатели видят ответы или только реплику; временные или сохраняемые между запусками флаги. Не вводить биографию и сетевые правила как уже принятые.

## Прочитанные источники

MAIN `.agents/skills/scene-studio/references/ui-ux-context.md`, `event-focus-context.md`, `docs/game-design/event-focus.md`, `docs/game-design/README.md`, `.claude/handoffs/2026-11-07-165633-event-focus-main-integration.md` (через релевантные найденные выдержки), `docs/team/README.md`, game-design-theory и session-handoff routing; runtime источники выше. RTK.md по пути MAIN отсутствует. Старый handoff не заменяет проверенный текущий код.
