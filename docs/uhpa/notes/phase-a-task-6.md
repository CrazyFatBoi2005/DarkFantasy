# Фаза A, задача 6 — пакетные запросы поверхности
Дата: 6 ноября 2026. Реализация добавлена только новыми файлами; лаборатории не переключены.
`UHPA.Contacts.Batched.UHPASurfaceQueryBatch` владеет постоянными native-буферами команд и попаданий.
Кадр: `Clear` → `Add(ownerToken, request)` для всех тел → `Schedule` → `Complete` → `GetResult(slot)`.
На непустой batch вызывается один `SpherecastCommand.ScheduleBatch`; `PhysicsScene` передаётся конструктору.
`RegisterOwner` сохраняет набор идентификаторов своих коллайдеров; `UnregisterOwner` освобождает регистрацию.
В Unity 6000.5 используется `EntityId/GetEntityId`: старый `GetInstanceID` запрещён компилятором.
По умолчанию на запрос выделены 4 попадания; заполненный сегмент возвращает `BufferFull`.
Разбор останавливается на первом null-collider, сортирует попадания по distance и пропускает свои коллайдеры.
Ближайшая внешняя поверхность проверяется прежним `SupportProbeValidator`, без подмены скрытой опорой.
Проверка начала луча через OverlapSphere сохранена; хост синхронизирует Transform до Schedule.
Запрос остаётся линейным: radius=0, точка восстанавливается по расстоянию вдоль луча, как в legacy.
`PhysicsSupportFrameResolver` переносит политику ID/ревизий; выбор pivot платформы задаётся callback хоста.
Общий resolver даёт одинаковые ID адаптеру и batch; независимые реестры имеют собственные ID.
`BatchedSupportQuery` — совместимость с ISupportQuery: один синхронный batch на Probe, не быстрый путь.
Маркеры: `UHPA.SurfaceQuery.Schedule`, `UHPA.SurfaceQuery.Parse`; рост ёмкости логируется один раз.
Добавлены PlayMode-тесты legacy-паритета, 3×2 запросов, платформ, lifecycle и 54×2 запросов на 100 кадров без GC.
Roslyn-компиляция runtime и тестов с DLL Unity 6000.5.10f1 успешна; редактор и тесты не запускались.
Нативные radius=0, multi-hit layout/полнота и GC.Alloc требуют проверки в Unity; нулевой GC пока не подтверждён.
