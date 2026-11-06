# UHPA 5.3b2e — аналитические границы программы суставов

Область: declared fixed-translation quaternion program и его подынтервалы. Это не arbitrary IK, collision certificate или CharacterController stairs. Kernel не пишет Transform; native host применяет программу только к owned экземплярам.

## Математика и reference

JointRotationTree хранит parent-first дерево с постоянными локальными смещениями, положительными скалярными масштабами и кратчайшими quaternion-дугами. На [a,b] изменение local rotation ограничено полной дугой×(b−a). Для относительного вращения суммируются углы двух ветвей до LCA; движение общего предка сокращается. Отклонение вектора длины L ограничено `2L sin(min(pi,sumAngles)/2)`.

Translation между bone/foot разложен на постоянные отрезки иерархии, повернутые относительно foot frame. Для ancestor bone отдельно используется re-centered ankle anchor: residual в reference + изменения внутренних отрезков bone→foot. Поворот самой стопы не создаёт ложного большого смещения calf anchor. Origin correction отдельно ограничивает world displacement+world orientation foot.

Каждый подынтервал захватывает собственную reference-модель при a. Неверная текущая begin-поза отклоняется. Source geometry, weights и bindposes не меняются; меняются лишь неизменяемые координаты cached point/anchor с сохранением conditioning исходных bind/world terms.

## Fixed near-uniform import scales

Exact-uniform preflight первоначально отверг реальные FBX: исходные xyz отличались до2.1e-5. Native RED `af4fe9c101314022ae3c60e38ad4f5a0` показал UnsupportedStructure. Источники не исправлялись.

Adapter допускает фиксированные положительные max/min≤1.0001, хранит точный Vector3 scale и строит nominal tree по min(xyz). Это ограничение технического домена, не контактный или игровой допуск. Отклонение матрицы учитывается явно:

`deltaLinear_i = deltaParent*maxScale_i + nominalParentScale*(maxScale_i-minScale_i)`;
`errorPosition_i = errorParent + deltaParent*|localPosition_i|`.

External fixed matrix residual ограничен Frobenius norm. В relative columns добавлены2deltaBone, в translation2(errorBone+errorFoot+deltaBone*|anchor|), в origin2errorFoot. Это запас за оба конца интервала. Существенные nonuniform/negative/singular scales остаются неподдерживаемыми. Static scales не нормализуются в Unity.

## Самоисправления

- `b8167978ba874fb0b71e22e605b5bfbe`: при масштабе0.01 и ненулевом world origin запас, заданный только долей размера тела, не покрывал float FK. Добавлен явный автоматический численный запас по глубине, scale и world position radius; значения показываются отдельно от геометрической границы.
- `e0ab72dbb0264797b0ee11c1bca810fa`: прежний calf reference имел T≈0.3м при простом повороте стопы. Re-centering к голеностопу устраняет ложный перенос; regression1/1 GREEN `b60f50858d92480faa9da8c30a782040`.
- `49f5ce27b0824874ab72c8666c5b60b1`: Quaternion(0,1,0,0)+scale(−1,1,−1) внешнего parent сохраняли точную матрицу, а старый matrix-only guard возвращал None. Теперь фиксируются точные local position/scale/quaternion/parent всей внешней ancestor chain, bounded256depth. Final6/6 GREEN `0c6eb36aa33c4b7ebdbc75ab1fe40060`.
- Fixture meshes клонируются перед проверкой source mutation; source-asset geometry не меняется. Catch в отчёте явно сбрасывает passed=false, чтобы поздняя assert не могла сохранить положительный результат строки.

## Проверки

- **193/193 EditMode**, прежние183+10 случаев дерева:3scale whole-interval, common-root/anchor, subinterval/origin, invalids,3independent Matrix4x4 FK, quaternion sign.
- **6/6 ContinuousJointNativeTests**: 30строк=3тела×2стопы×(whole+4quarters),21временная точка на строку, **630 BakeMesh snapshots**, maxoutside0. Отдельно structure/scale/external/pose/source/reference/range/negativealias,100warm current witnesses0 calibrated GC.Alloc.
- **1/1 RecenteredSkinTests**, **5/5 прежней деформации** с24реальными позами; новый отчёт `runs/foot-deformation-real-bodies-5-3b2e-regression.json`. Исторический fixed-path JSON5.3b2d восстановлен byte-exact по прежнему SHA; архив `archive-5-3b2d/`.
- **99 исходников** независимо компилируются без DarkFantasy/MCP/URP, exit0 после последнего guard.
- Остальные старые native регрессии, final Edit job, точные архивы и SHA фиксирует `output/uhpa/stage-5/final-5-3b2e-summary.json`.

## Сохранность, иллюстрация и пределы

Baseline538ownedfiles, sole planned old edit `SkinnedFootDeformation.cs`; новый code/tests изолирован. Source14/unrelated11 и onboarding защищены хешами. Полный source audit отдельно allocating; current witness не перечитывает весь mutable mesh.

Native exporter `continuous-joint-native-bounds.json`: три левые стопы в фазе0.5, independent BakeMesh faces+whole/quarter box corners. Temporary additive scene закрывается, previous scene/dirty-state сохраняются. Figure `continuous-joint-bounds.png` inspected. Whole→quarter deformation reserve: Gloom15.6→4.0см,zombie5.6→1.4см,mannequin16.8→4.2см. Эти цифры — демонстрация программы, не игровой баланс.

Непрерывность обоснована формулами объявленной программы;630снимков — проверка реализации. Source must satisfy frozen structure/program; audit detects source edits when invoked. World obstacles/IK/controller ещё не входят в сертификат. Следующий этап — continuous AIR collision query для заданной программы с analytic world-motion cover и subdivision, без исключения пола ради зелёного результата. [Понятное объяснение](../../uhpa/continuous-joint-bounds.md).
