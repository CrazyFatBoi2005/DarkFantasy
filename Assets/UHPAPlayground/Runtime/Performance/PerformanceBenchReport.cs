using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace UHPA.Playground.Performance
{
    [Serializable]
    public sealed class PerformanceMetric
    {
        public string marker, thread, unit;
        public bool available;
        public int framesWithSamples;
        public double mean, p95, max;
    }
    [Serializable]
    public sealed class PerformanceBodyFailure
    {
        public int bodyIndex, failedSteps, attemptedSteps;
        public string bodyName, lastReason;
    }
    [Serializable]
    public sealed class PerformanceSession
    {
        public string pipeline, speedMode, sessionId, processor, os, unityVersion;
        public int cores, frames, warmupFrames, bodies, ignoredEditorExceptions;
        public PerformanceBodyFailure[] legacyFailures;
        public bool editor, development;
        public PerformanceMetric[] metrics;
        public string[] availableAnimationMarkers;
    }
    [Serializable]
    public sealed class PerformanceComparison
    {
        public PerformanceSession newPipeline, oldDriver, newTarget;
    }
    public static class PerformanceBenchReport
    {
        public static PerformanceMetric Summarize(string marker, string thread, string unit, bool available, double[] values)
        {
            var sorted = (double[])values.Clone(); Array.Sort(sorted);
            double sum = 0; foreach (double value in values) sum += value;
            return new PerformanceMetric
            {
                marker = marker, thread = thread, unit = unit == "TimeNanoseconds" ? "ms" : unit,
                available = available, mean = sum / values.Length,
                p95 = sorted[Math.Max(0, (int)Math.Ceiling(sorted.Length * .95) - 1)], max = sorted[sorted.Length - 1]
            };
        }
        private static string Number(double value) => value.ToString("F4", CultureInfo.InvariantCulture);
        public static void WriteComparison(string output)
        {
            var modern = JsonUtility.FromJson<PerformanceSession>(File.ReadAllText(Path.Combine(output, "New-comparison.json")));
            var old = JsonUtility.FromJson<PerformanceSession>(File.ReadAllText(Path.Combine(output, "Legacy-comparison.json")));
            var target = JsonUtility.FromJson<PerformanceSession>(File.ReadAllText(Path.Combine(output, "New-target.json")));
            File.WriteAllText(Path.Combine(output, "comparison.json"), JsonUtility.ToJson(new PerformanceComparison { newPipeline = modern, oldDriver = old, newTarget = target }, true));
            var report = new StringBuilder("# UHPA: стенд на 54 тела\n\n");
            report.AppendLine($"Машина: {modern.processor}; ядер/логических процессоров SystemInfo: {modern.cores}; ОС: {modern.os}; Unity: {modern.unityVersion}.");
            report.AppendLine($"\nПо {modern.bodies} тела, прогрев {modern.warmupFrames} кадров, выборка {modern.frames} кадров на проход; 60 Гц времени симуляции. Editor={modern.editor}, Debug.isDebugBuild={modern.development}.");
            foreach (var session in new[] { modern, old, target })
            {
                string title = session.speedMode == "Target" ? "new@froude-speeds" : session.pipeline == "New" ? "new@legacy-speeds" : "legacy@legacy-speeds";
                report.AppendLine("\n## " + title);
                report.AppendLine("\nСкорости: " + (session.speedMode == "Target" ? "walk Fr=0.2, run Fr=0.8" : "walk 0.6·L/с, run 1.4·L/с"));
                report.AppendLine($"\nignored editor exception: {session.ignoredEditorExceptions} (неучтённые внешние исключения без UHPA/bench в стеке).");
                report.AppendLine("\n| Маркер | Поток | Единица | Среднее | p95 | Максимум |\n|---|---|---|---:|---:|---:|");
                foreach (var m in session.metrics)
                    report.AppendLine($"| {m.marker} | {m.thread} | {m.unit} | {(m.available ? Number(m.mean) : "N/A")} | {(m.available ? Number(m.p95) : "N/A")} | {(m.available ? Number(m.max) : "N/A")} |");
            }
            report.AppendLine("\n## Ошибки старого драйвера (по телам)\n");
            int failedSteps = 0;
            foreach (var failure in old.legacyFailures) failedSteps += failure.failedSteps;
            report.AppendLine($"Тел с ошибками: {old.legacyFailures.Length}; неуспешных шагов: {failedSteps}. Счётчики включают прогрев и измерение; повторные попытки продолжаются каждый кадр.");
            if (old.legacyFailures.Length > 0)
            {
                report.AppendLine("\nВНИМАНИЕ: сравнение стоимости ограничено — старый драйвер отклонял часть запросов; его стоимость может быть занижена из-за раннего выхода.");
                report.AppendLine("\n| Индекс | Тело | Неуспешных шагов | Всего попыток | Последняя причина |\n|---|---|---:|---:|---|");
                foreach (var failure in old.legacyFailures)
                    report.AppendLine($"| {failure.bodyIndex} | {Cell(failure.bodyName)} | {failure.failedSteps} | {failure.attemptedSteps} | {Cell(failure.lastReason)} |");
            }
            report.AppendLine("\n## Отношение new/legacy (только comparison, одинаковые legacy-скорости)\n\n| Маркер | Среднее | p95 | Максимум |\n|---|---:|---:|---:|");
            foreach (var a in modern.metrics)
                foreach (var b in old.metrics)
                    if (a.marker == b.marker && a.thread == b.thread && a.available && b.available)
                        report.AppendLine($"| {a.marker} ({a.thread}) | {Ratio(a.mean,b.mean)} | {Ratio(a.p95,b.p95)} | {Ratio(a.max,b.max)} |");
            report.AppendLine("\nGC.Alloc — байты на кадр главного потока всего Editor, включая наблюдение; это не доказательство аллокаций внутри UHPA. N/A означает отсутствие маркера/сэмплов, а не нулевую стоимость.");
            report.AppendLine("\nUHPA.Bench.Step включает моторы, синхронизацию физики, запросы, ожидание batch и подготовку поз. Character.Update включает Gait.Step: вложенные маркеры не складывать. Main Thread — полный CPU-кадр главного потока, включая Editor/ожидания; это не чистое время UHPA и не GPU/frame wall time.");
            report.AppendLine("\nAnimation: non-main estimate = max(0, all threads − main thread) для того же маркера за тот же кадр. Это суммарное CPU-время вне главного потока, не wall time и не изолированная стоимость UHPA job. Разные animation-маркеры могут быть вложенными; не складывать. Нулевое значение не доказывает работу job на main thread; при недоступных маркерах нужен Timeline Profiler/Profile Analyzer.");
            report.AppendLine("\nЧисла Editor ориентировочные. Для бюджета нужна Development-сборка Player с теми же телами, разрешением, настройками качества и Burst. Гипотеза ≤ 2 мс main thread на 54 тела остаётся непроверенной: Bench.Step исключает последующую работу Animator на main thread; для общего бюджета нужна её атрибуция в Timeline. Автоматического pass/fail по бюджету нет. Результат стенда не подтверждает качество походки.");
            File.WriteAllText(Path.Combine(output, "report.md"), report.ToString());
        }
        private static string Cell(string value) => (value ?? "").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        private static string Ratio(double a, double b) => b > 0 ? Number(a / b) : "N/A";
    }
}
