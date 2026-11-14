using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// A target signal in the world: a seal and a thin pillar of light over something the player should go to.
    /// The component is the world half of one signal record (<see cref="HintSignalData"/>); the future map mark is the other half. Both refer
    /// to the same Id and target. State (active, completed, removed, intensity) is server state replicated to clients through the director;
    /// the visual only shows what the registry says for the local client.
    ///
    /// Art slots: markerPrefab (replaces the placeholder), markerMaterial. Art hook events: <see cref="StateChanged"/> and <see cref="IntensityChanged"/>.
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
        [Tooltip("Build the placeholder pillar and seal at runtime when no art is assigned.")]
        [SerializeField] private bool buildPlaceholder = true;
        [Header("Art slots")]
        [SerializeField] private GameObject markerPrefab;
        [SerializeField] private Material markerMaterial;

        private Transform visualRoot, seal, pillar;
        private Material pillarMaterial, sealMaterial;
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
            else if (buildPlaceholder) BuildPlaceholder();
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
            HintDirector.Instance?.UnregisterSignal(id);
        }

        private void OnDestroy()
        {
            if (pillarMaterial != null) Destroy(pillarMaterial);
            if (sealMaterial != null) Destroy(sealMaterial);
        }

        private void BuildPlaceholder()
        {
            var root = new GameObject("Placeholder marker").transform;
            root.SetParent(anchor != null ? anchor : transform, false);
            visualRoot = root;
            var tint = new Color(.9f, .86f, .7f, 1f);
            pillarMaterial = markerMaterial != null ? new Material(markerMaterial) : HintMaterials.Translucent(tint);
            sealMaterial = HintMaterials.Translucent(tint);
            pillar = HintMaterials.Primitive(PrimitiveType.Cylinder, "pillar", root, new Vector3(0, 1.5f, 0), new Vector3(.12f, 1.5f, .12f), pillarMaterial).transform;
            var sealRoot = new GameObject("seal").transform; sealRoot.SetParent(root, false); sealRoot.localPosition = new Vector3(0, .04f, 0);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var tick = HintMaterials.Primitive(PrimitiveType.Cube, "tick", sealRoot, new Vector3(Mathf.Cos(a) * .55f, 0, Mathf.Sin(a) * .55f), new Vector3(.2f, .01f, .04f), sealMaterial);
                tick.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0);
            }
            var diamond = HintMaterials.Primitive(PrimitiveType.Cube, "diamond", sealRoot, new Vector3(0, .01f, 0), new Vector3(.4f, .01f, .4f), sealMaterial);
            diamond.transform.localRotation = Quaternion.Euler(0, 45f, 0);
            seal = sealRoot;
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
            if (!visible || markerPrefab != null) return;
            float pulse = .8f + .2f * Mathf.Sin(Time.unscaledTime * 2.4f);
            if (pillarMaterial != null) HintMaterials.SetColor(pillarMaterial, new Color(.9f, .86f, .7f, .28f * shown * pulse));
            if (sealMaterial != null) HintMaterials.SetColor(sealMaterial, new Color(.9f, .86f, .7f, .9f * shown));
            if (seal != null) { seal.localRotation = Quaternion.Euler(0, Time.unscaledTime * 18f, 0); seal.localScale = Vector3.one * Mathf.Lerp(.7f, 1f, shown); }
            if (pillar != null) pillar.localScale = new Vector3(.12f, 1.5f * Mathf.Lerp(.3f, 1f, shown), .12f);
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
