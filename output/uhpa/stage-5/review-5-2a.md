# UHPA 5.2a — независимая статическая ревизия

Дата: 6 ноября 2026. Прочитаны `Runtime/Contacts/SupportProbe.cs`, `SupportProbeTests.cs`, `LabPhysicsSupportQuery.cs`, `LabSupportFrameRegistry.cs`, `PhysicsSupportQueryTests.cs` и план 5.2a. Unity/MCP, тесты и редакторские команды ревизором не запускались. Изменён только этот отчёт.

## Итог повторной проверки

Прежний P2 закрыт по исправленным исходникам. Новых подтверждённых существенных дефектов в ограниченном шаге 5.2a не выявлено. Последний PlayMode прогон на момент этой записи ещё выполняется исполнителем; ревизор его результат не утверждает.

### Закрыт P2 — origin внутри внешнего solid collider

`LabPhysicsSupportQuery.cs:28–32` теперь проверяет небольшую положительную область вокруг начала луча через OverlapSphereNonAlloc в отдельный фиксированный буфер. Используются те же layer mask, Ignore triggers и self-exclusion, что и для луча. Наличие внешнего collider даёт OriginObstructed, заполнение буфера — BufferFull, поэтому неопределённое усечённое множество не используется для принятия скрытого пола. Массив создаётся один раз в constructor, Dispose очищает оба буфера и освобождает только собственный registry.

Реальный BoxCollider containing-origin regression находится в `PhysicsSupportQueryTests.cs:145–150`; отдельный случай `155–160` проверяет, что собственный collider вокруг origin по-прежнему исключается. Root воспроизвёл исходную ошибку нативным RED `cef20…`. Исправление подтверждено статическим чтением; итоговый повторный PlayMode выполняется отдельно.

Предел вывода: проверена политика overlap/line-запроса Unity Physics и клиническая box-геометрия. Это не заявление о математическом определении внутреннего объёма произвольной замкнутой triangle mesh. Ray/overlap для mesh surfaces сохраняют нативную семантику Unity. Исходная причина пропуска начала внутри collider описана в [официальной документации Physics.Raycast](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/physics/raycast).

### Разделены числовые допуски разных проверок

`SupportProbe.cs:70–80` использует rayTolerance=1e-5*min(rayDistance,maxJointDistance) для принадлежности лучу и reachTolerance=1e-5*maxJointDistance для анатомической досягаемости. Большая допустимая длина ноги больше не разрешает off-ray hit короткого запроса; длинный луч не смягчает короткую конечность. Регрессии `SupportProbeTests.cs:62–70` проверяют обе ситуации. Root сообщает RED `bd19…` и GREEN 113 EditMode `f70f…`; ревизор тесты не запускал.
## Проверено без новых замечаний

- `SupportProbeRequest` отклоняет неправильные числа, quaternion/up, границы длины и переполнение концов луча; default request невалиден. Default result fail-closed, Rejected(None) также не становится успехом.
- Validator проверяет доступность/identity/frame, принадлежность точке луча и диапазону, нормаль, наклон и досягаемость именно joint point с учётом повёрнутого contact offset. Проекция и длина в double избегают переполнения квадратов конечных float-векторов. Сначала выбирается физический hit, затем его пригодность; неподходящий видимый blocker не заменяется скрытым полом для луча, начавшегося вне colliders.
- Фиксированный буфер не расширяется в Probe; достижение capacity даёт отказ, поскольку Unity не гарантирует ближайший элемент усечённого набора. Self children, triggers и layer mask учитываются до принятия опоры.
- Registry отделяет collider identity от marker pivot; Shape содержит положение/базис collider относительно жёсткого owner frame. Микроизменения сравниваются с сохранённой геометрией текущей ревизии, поэтому не исчезают из-за скользящего baseline. Изменения геометрии без Transform требуют явного Invalidate по заявленному контракту.
- Смена owner/shape и наблюдённая недоступность инвалидируют старую ревизию. Старые записи не переиспользуют чужие ID; переполнение revision выводит запись из оборота. Отдельные registries получают различные глобальные IDs; shared registry обслуживает разные queries. Query.Dispose освобождает только собственный registry, borrowed registry сохраняется.
- Уничтожение excluded root превращает query в unavailable, а не в неограниченный world-query. Query не двигает Transform и не вызывает SyncTransforms; синхронизация остаётся явной обязанностью host.

## Доказательность и ограничения

Тесты используют реальные Physics box colliders и проверяют nearest/steep/unreachable blockers, self/trigger/layer exclusion, capacity, ID/revision lifecycle, marker pivot, независимые и shared registries. Warm allocation test использует Unity ProfilerRecorder и калибрует его как пустым регионом, так и заведомой managed allocation; поэтому нулевой счётчик не принимается без проверки работоспособности измерения.

Root сообщает 111 EditMode GREEN `326da…`, 16 PlayMode GREEN `9d5d…` и исправленный RED `ba6a…` для allocation/revision baseline. Ревизор эти прогоны не выполнял. Нулевая allocation evidence относится к стационарному прогретому набору опор; первое Register намеренно создаёт Entry и растит словари. Registry хранит identity/tombstone записи до Dispose, поэтому ограниченная память при бесконечном потоке новых colliders этим тестом не доказана; для текущей лаборатории это документированный предел вывода, а не найденный сбой.

Этот шаг ещё не интегрирует независимые контакты в locomotion, не доказывает проходимость лестниц и не закрывает весь этап 5. Дополнительно прочитаны принятый реальный slope с проверкой повёрнутого sole offset (`PhysicsSupportQueryTests.cs:165–172`) и непрерывный marker translate/yaw/reverse при трёх dt (`177–190`). Они проверяют сохранение ID/revision и мировой локальной точки настоящей Physics-опоры. Эти тесты не доказывают прохождение наклонов самим locomotion-персонажем. Новый прогон 20 PlayMode на момент записи ещё выполняется root; его успех здесь не объявлен.


