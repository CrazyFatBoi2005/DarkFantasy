using System;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace UHPA.Playground.Performance
{
    /// <summary>Reads completed frames before the next bench Update; no measurement arrays grow during capture.</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class PerformanceBenchCapture : MonoBehaviour
    {
        public const int WarmupFrames = 120, SampleFrames = 600;
        private sealed class Channel : IDisposable
        {
            internal string Name, Unit;
            internal bool Available, Required, Animation;
            internal ProfilerRecorder Main, All;
            internal readonly double[] MainValues = new double[SampleFrames];
            internal readonly double[] OtherValues = new double[SampleFrames];
            internal int MainFrames, AllFrames;
            public void Dispose() { Main.Dispose(); All.Dispose(); }
        }
        private readonly List<Channel> channels = new List<Channel>();
        private PerformanceBenchDirector director;
        private string output;
        private int warmup, frame, previousVsync, previousTarget, ignoredEditorExceptions;
        private float previousCaptureDelta;
        private bool begun, recordersStarted, restored;
        public bool Completed { get; private set; }
        public string Failure { get; private set; }
        private void OnEnable() => Application.logMessageReceived += Log;
        private void Log(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (IsBenchStackTrace(stack)) Failure = message + "\n" + stack;
            else if (type == LogType.Exception) ignoredEditorExceptions++;

        }
        public static bool IsBenchStackTrace(string stack) => !string.IsNullOrEmpty(stack) &&
            (stack.IndexOf("UHPA.", StringComparison.Ordinal) >= 0 ||
             stack.IndexOf("PerformanceBench", StringComparison.Ordinal) >= 0);

        public void Begin(string directory)
        {
            director = GetComponent<PerformanceBenchDirector>(); output = directory;
            previousVsync = QualitySettings.vSyncCount; previousTarget = Application.targetFrameRate;
            previousCaptureDelta = Time.captureDeltaTime;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            // Both play sessions visit identical positions despite different measured frame durations.
            Time.captureDeltaTime = 1f / 60;
            begun = true;
        }
        private void Update()
        {
            if (!begun || Completed || Failure != null) return;
            try
            {
                if (!recordersStarted)
                {
                    if (++warmup <= WarmupFrames) return;
                    director.VerifyEvaluation();
                    StartRecorders(); recordersStarted = true;
                    return;
                }
                foreach (var channel in channels)
                {
                    if (!channel.Available) continue;
                    bool present = channel.Main.Count > 0;
                    long main = present ? channel.Main.LastValue : 0;
                    bool allPresent = channel.Animation && channel.All.Count > 0;
                    long all = allPresent ? channel.All.LastValue : 0;
                    double scale = channel.Unit == "TimeNanoseconds" ? 1e-6 : 1;
                    channel.MainValues[frame] = main * scale;
                    channel.OtherValues[frame] = Math.Max(0, all - main) * scale;
                    if (present) channel.MainFrames++;
                    if (allPresent) channel.AllFrames++;
                    // An absent marker next frame must mean zero, never a stale LastValue.
                    channel.Main.Reset(); channel.Main.Start();
                    if (channel.Animation) { channel.All.Reset(); channel.All.Start(); }
                }
                if (++frame < SampleFrames) return;
                director.VerifyEvaluation();
                var metrics = new List<PerformanceMetric>();
                foreach (var channel in channels)
                {
                    if (channel.Required && (!channel.Available || (channel.MainFrames != SampleFrames && channel.Name != "GC.Alloc")))
                        throw new InvalidOperationException("Required profiler marker unavailable or missing frames: " + channel.Name);
                    var mainMetric = PerformanceBenchReport.Summarize(channel.Name, "main", channel.Unit,
                        channel.Available && (channel.MainFrames > 0 || channel.Name == "GC.Alloc"), channel.MainValues);
                    mainMetric.framesWithSamples = channel.MainFrames;
                    metrics.Add(mainMetric);
                    if (channel.Animation)
                    {
                        var otherMetric = PerformanceBenchReport.Summarize(channel.Name, "non-main estimate", channel.Unit,
                            channel.Available && channel.AllFrames > 0, channel.OtherValues);
                        otherMetric.framesWithSamples = channel.AllFrames;
                        metrics.Add(otherMetric);
                    }
                }
                var result = new PerformanceSession
                {
                    pipeline = director.Pipeline.ToString(), speedMode = director.SpeedMode.ToString(), sessionId = director.SessionId,
                    ignoredEditorExceptions = ignoredEditorExceptions, legacyFailures = CollectLegacyFailures(), frames = SampleFrames, warmupFrames = WarmupFrames,
                    bodies = director.Bodies.Length, unityVersion = Application.unityVersion,
                    processor = SystemInfo.processorType, cores = SystemInfo.processorCount,
                    os = SystemInfo.operatingSystem, editor = Application.isEditor, development = Debug.isDebugBuild,
                    metrics = metrics.ToArray(), availableAnimationMarkers = availableAnimationMarkers.ToArray()
                };
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, result.sessionId + ".json"), JsonUtility.ToJson(result, true));
                Completed = true; Release();
            }
            catch (Exception e) { Failure = e.ToString(); Release(); }
        }
        private PerformanceBodyFailure[] CollectLegacyFailures()
        {
            var failures = new List<PerformanceBodyFailure>();
            for (int i = 0; i < director.Bodies.Length; i++)
            {
                var body = director.Bodies[i];
                if (body.LegacyFailureCount == 0) continue;
                failures.Add(new PerformanceBodyFailure
                {
                    bodyIndex = i, bodyName = body.name, failedSteps = body.LegacyFailureCount,
                    attemptedSteps = body.StepsEvaluated, lastReason = body.LastLegacyFailure
                });
            }
            return failures.ToArray();
        }
        private readonly List<string> availableAnimationMarkers = new List<string>();
        private void StartRecorders()
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            var descriptions = new Dictionary<string, ProfilerRecorderHandle>(StringComparer.Ordinal);
            foreach (var handle in handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(handle);
                descriptions[d.Name] = handle;
                if (d.Name.IndexOf("Animat", StringComparison.OrdinalIgnoreCase) >= 0)
                    availableAnimationMarkers.Add(d.Name);
            }
            Add("Main Thread", true, false, descriptions);
            Add("GC.Alloc", true, false, descriptions);
            Add("UHPA.Bench.Step", true, false, descriptions);
            bool modern = director.Pipeline == PerformancePipeline.New;
            Add("UHPA.Character.Update", modern, false, descriptions);
            Add("UHPA.Gait.Step", modern, false, descriptions);
            Add("UHPA.SurfaceQuery.Schedule", modern, false, descriptions);
            Add("UHPA.SurfaceQuery.Parse", modern, false, descriptions);
            Add("UHPA.Legacy.Step", !modern, false, descriptions);
            // Probe independently; these labels vary by engine version and backend.
            foreach (string name in new[] { "Animator.Update", "Animation.Update", "ProcessAnimationJobs", "AnimationScriptPlayable.ProcessAnimation" })
                Add(name, false, true, descriptions);
            foreach (string name in availableAnimationMarkers)
                if (name.IndexOf("AnimationJob", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("ProcessAnimation", StringComparison.OrdinalIgnoreCase) >= 0)
                    Add(name, false, true, descriptions);
        }
        private void Add(string name, bool required, bool animation, Dictionary<string, ProfilerRecorderHandle> handles)
        {
            foreach (var existing in channels) if (existing.Name == name) return;
            var channel = new Channel { Name = name, Required = required, Animation = animation, Unit = "TimeNanoseconds" };
            channels.Add(channel);
            if (!handles.TryGetValue(name, out var handle)) return;
            var description = ProfilerRecorderHandle.GetDescription(handle);
            channel.Unit = description.UnitType.ToString();
            var options = ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.SumAllSamplesInFrame |
                ProfilerRecorderOptions.WrapAroundWhenCapacityReached;
            channel.Main = new ProfilerRecorder(handle, 1, options | ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            if (animation) channel.All = new ProfilerRecorder(handle, 1, options);
            channel.Available = channel.Main.Valid && (!animation || channel.All.Valid);
        }
        private void Release()
        {
            foreach (var channel in channels) channel.Dispose();
            if (!begun || restored) return;
            restored = true;
            QualitySettings.vSyncCount = previousVsync; Application.targetFrameRate = previousTarget;
            Time.captureDeltaTime = previousCaptureDelta;
        }
        private void OnDisable() { Application.logMessageReceived -= Log; Release(); }
    }
}
