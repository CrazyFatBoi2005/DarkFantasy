# Конвейер Playables + Burst (фаза A, задача 3)

Граф: AnimationScriptPlayable<UHPAAnimationJob> → AnimationPlayableOutput → Animator.
Контроллер необязателен; Animator временно включается владельцем позы, прежний enabled восстанавливается на release.
Physics/Recovery позже подключаются через mixer перед UHPA; тогда потребуется явная upstream-база вместо bind-кэша.
UHPACharacter связывает профиль и захватывает HumanoidMeasurements при OnEnable.
Реестр выдаёт общий UHPARigData; UHPABodyRuntime хранит отдельное состояние экземпляра.
Update/Tick заполняет reference packet, затем вызывает IUHPAMotionSource.Fill без коллекций.
RootPosition/RootRotation берутся из Transform после Fill: корнем продолжает владеть контроллер.
ProceduralWeight линейно достигает заданного веса за 0,15 с полного перехода.
Весь UHPAPoseInput передаётся через SetJobData; размер пакета около 236 байт.
Job проверяет конечность ввода до расчёта; при NaN пишет последний сохранённый выход и увеличивает счётчик.
При весе ноль job явно пишет bind-позу: unwritten stream может вернуть Avatar defaults; ProcessRootMotion пустой.
Полная UHPA-поза считается от baked rest независимо от веса, затем один раз смешивается с bind-позой.
Поправка таза переводится из системы поворота корня в систему родителя Hips.
Масштаб родителя Hips фиксируется при связывании; изменение масштаба требует пересоздания графа.
Цели задают начало конечной кости, в метрах системы поворота корня, без масштаба корня.
Reference source переводит ContactReference в цель кости через SupportOffsetMetres; руки имеют вес ноль.
Solver использует world stream и радианные пределы; вырожденная bend-ветка делит чистые Vector3-примитивы с managed solver.
Вес конечности действует внутри полной позы; ProceduralWeight один раз смешивает локальный результат с bind-базой.
NonFiniteInputCount накопительный; UnreachableCount/MaxLimbError сбрасываются в начале каждой оценки, даже при весе ноль/NaN.
EvaluationCount накопительный; главный поток читает результат предыдущей оценки; Evaluate поддерживает ручные тесты.
Граф владеет handles/present/diagnostics и bind/last pose; bind снимается до Rebind, handles связываются после.
OnDisable сначала уничтожает граф, затем освобождает body runtime и lease реестра; Dispose идемпотентен.
Походка, планировщик стоп, поверхность и перенос опор остаются задачей 4 и последующими задачами.
Существующие locomotion-классы и TwoSegmentSolver не изменены; это отдельный конвейер.
Добавлены EditMode сравнения solver и PlayMode проверки трёх lab-тел, дрейфа, GC, веса и NaN.
Лид: PlayMode 14/15, EditMode 206/208 до этих исправлений; Avatar у GloomSprout/zombie допустим; новых запусков нет.
Case 4 дополнен Burst IJob-проверкой и тестами порогов; GC.Alloc использует CollectOnlyOnCurrentThread; допуски прежние.
Solver не имеет Burst entry-point атрибутов (BC1064); компилируется внутри job; новые правки требуют проверки лидом.
