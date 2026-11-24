using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// A world-space thread drawing that marks a target.
    /// The component is the world half of one signal record (<see cref="HintSignalData"/>); the future map mark is the other half. Both refer
    /// to the same Id and target. State (active, completed, removed, intensity) is server state replicated to clients through the director;
    /// the visual only shows what the registry says for the local client.
    ///
    /// Art slots: markerPrefab (replaces the default drawing), markerMaterial. Art hook events: <see cref="StateChanged"/> and <see cref="IntensityChanged"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintSignal : MonoBehaviour
    {
        private static readonly Dictionary<string, HintSignal> registry = new Dictionary<string, HintSignal>();
        public static readonly List<HintSignal> All = new List<HintSignal>();
        public static HintSignal Find(string id) => id != null && registry.TryGetValue(id, out var s) && s != null ? s : null;
        /// <summary>Raised when a signal component is enabled, so a director that is already running can register its data.</summary>
        public static event Action<HintSignal> Enabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { registry.Clear(); All.Clear(); Enabled = null; }

        [SerializeField] private string id = "signal";
        [Tooltip("Stable id of the thing this signal points at. The map uses the same id.")]
        [SerializeField] private string targetId = "";
        [Tooltip("World anchor of the target. Empty uses this object.")]
        [SerializeField] private Transform anchor;
        [SerializeField] private HintSignalCondition completion;
        [SerializeField] private bool removeOnCompletion = true;
        [Tooltip("Build the world-space thread drawing when no marker prefab is assigned.")]
        [SerializeField] private bool buildPlaceholder = true;
        [Header("Art slots")]
        [SerializeField] private GameObject markerPrefab;
        [SerializeField] private Material markerMaterial;

        private const string ThreadsResource = "Hints/WorldHintThreads";
        private Transform visualRoot;
        private LineRenderer targetRing, pointer;
        private Material threadMaterial;
        private float shown;
        private HintSignalState lastState = HintSignalState.Removed;
        private float lastIntensity = -1f;

        public string Id => id;
        public string TargetId => string.IsNullOrEmpty(targetId) ? id : targetId;
        public Vector3 Anchor => (anchor != null ? anchor : transform).position;
        public HintSignalCondition Completion => completion;
        public bool RemoveOnCompletion => removeOnCompletion;
        public HintSignalState LocalState { get; private set; } = HintSignalState.Inactive;
        public float LocalIntensity { get; private set; }
        public event Action<HintSignalState> StateChanged;
        public event Action<float> IntensityChanged;

        /// <summary>The engine-free data record this component stands for. Recipients is everybody; narrow it per player through the server API.</summary>
        public HintSignalData ToData() => new HintSignalData
        {
            Id = id, TargetId = TargetId, Anchor = Anchor, Recipients = null, Completion = completion, RemoveOnCompletion = removeOnCompletion,
        };

        // ------------------------------------------------------------------ spec API

        public void ServerSetActiveFor(ulong clientId, bool active) { HintDirector.Instance?.ServerSetSignalActive(id, clientId, active); }
        public void ServerSetActiveAll(bool active) { HintDirector.Instance?.ServerSetSignalActiveAll(id, active); }
        public void ServerSetIntensity(float intensity) { HintDirector.Instance?.ServerSetSignalIntensity(id, intensity); }
        /// <summary>Marks the signal completed for the client by hand (a script instead of a configured condition).</summary>
        public void ServerComplete(ulong clientId) { HintDirector.Instance?.ServerCompleteSignal(id, clientId); }

        private void Awake()
        {
            if (markerPrefab != null) { var inst = Instantiate(markerPrefab, transform); inst.name = "Art marker"; visualRoot = inst.transform; }
            else if (buildPlaceholder) BuildThreads();
            if (visualRoot != null) visualRoot.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                if (registry.TryGetValue(id, out var other) && other != null && other != this) Debug.LogWarning("[Hints] Duplicate signal id '" + id + "'.", this);
                registry[id] = this;
            }
            if (!All.Contains(this)) All.Add(this);
            Enabled?.Invoke(this);
        }

        private void OnDisable()
        {
            if (id != null && registry.TryGetValue(id, out var s) && s == this) registry.Remove(id);
            All.Remove(this);
            if (visualRoot != null) visualRoot.gameObject.SetActive(false);
            shown = 0f;
            HintDirector.Instance?.UnregisterSignal(id);
        }

        private void OnDestroy()
        {
            if (Application.isPlaying)
            {
                if (threadMaterial != null) Destroy(threadMaterial);
                if (visualRoot != null) Destroy(visualRoot.gameObject);
            }
            else
            {
                if (threadMaterial != null) DestroyImmediate(threadMaterial);
                if (visualRoot != null) DestroyImmediate(visualRoot.gameObject);
            }
        }

        private void BuildThreads()
        {
            var shader = Resources.Load<Shader>(ThreadsResource);
            if (shader == null) return;

            threadMaterial = new Material(shader) { name = "Hint signal threads" };
            visualRoot = new GameObject("Objective drawing").transform;
            visualRoot.SetParent(anchor != null ? anchor : transform, false);

            const int segments = 40;
            var circle = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * 2f * Mathf.PI / segments;
                circle[i] = new Vector3(Mathf.Cos(angle) * .55f, .07f, Mathf.Sin(angle) * .55f);
            }
            var style = HintWorldStyle.Shared;
            float width = style != null ? style.SignalThreadWidth : HintWorldStyle.DefaultThreadWidth;
            targetRing = DrawThread("Target ring", circle, width, true, threadMaterial);
            pointer = DrawThread("Downward mark", new[]
            {
                new Vector3(-.31f, 1.48f, 0f),
                new Vector3(0f, 1.17f, 0f),
                new Vector3(.31f, 1.48f, 0f),
            }, width, false, markerMaterial != null ? markerMaterial : threadMaterial);
        }

        private LineRenderer DrawThread(string name, Vector3[] points, float width, bool loop, Material material)
        {
            var thread = new GameObject(name).AddComponent<LineRenderer>();
            thread.transform.SetParent(visualRoot, false);
            thread.useWorldSpace = false;
            thread.loop = loop;
            thread.positionCount = points.Length;
            thread.SetPositions(points);
            thread.widthMultiplier = width;
            thread.numCornerVertices = 3;
            thread.numCapVertices = 3;
            thread.sharedMaterial = material;
            thread.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            thread.receiveShadows = false;
            return thread;
        }

        private void Update()
        {
            var director = HintDirector.Instance;
            var state = HintSignalState.Inactive; float intensity = 0f;
            if (director != null && director.Model.Signals.Contains(id))
            {
                state = director.Model.Signals.GetState(id, director.LocalClientId);
                intensity = director.Model.Signals.GetIntensity(id);
            }
            LocalState = state; LocalIntensity = intensity;
            if (state != lastState) { lastState = state; StateChanged?.Invoke(state); }
            if (!Mathf.Approximately(intensity, lastIntensity)) { lastIntensity = intensity; IntensityChanged?.Invoke(intensity); }
            float target = state == HintSignalState.Active ? intensity : 0f;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 2f);
            bool visible = shown > .005f;
            if (visualRoot != null && visualRoot.gameObject.activeSelf != visible) visualRoot.gameObject.SetActive(visible);
            if (!visible || targetRing == null) return;
            var opacity = new Color(1f, 1f, 1f, Mathf.Clamp01(shown));
            targetRing.startColor = targetRing.endColor = opacity;
            pointer.startColor = pointer.endColor = opacity;
            var camera = HintView.LocalCamera;
            if (camera != null)
            {
                var direction = camera.transform.position - pointer.transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > .001f)
                    pointer.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            }
        }

        /// <summary>Creates a signal. Serialized fields also settable through SerializedObject: id, targetId, anchor, completion (Kind, RefId), removeOnCompletion, markerPrefab, markerMaterial.</summary>
        public static HintSignal Create(string signalId, string target, Vector3 position, HintSignalCondition condition = default, Transform parent = null)
        {
            var go = new GameObject("Signal " + signalId);
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            var s = go.AddComponent<HintSignal>();
            s.id = signalId; s.targetId = target; s.completion = condition;
            go.SetActive(true);
            return s;
        }
    }
}
