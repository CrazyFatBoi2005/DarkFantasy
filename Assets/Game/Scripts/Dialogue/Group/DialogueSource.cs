using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    public enum DialogueEndReason : byte { Completed, Cancelled }

    /// <summary>Raised on the server when a dialogue run ends. <see cref="Participants"/> are the clients that took part.</summary>
    public sealed class DialogueCompletion
    {
        public string SourceId, DialogueId, Notice;
        public DialogueMode Mode;
        /// <summary>True when a Group dialogue ran as Solo because the source allowed the one-player fallback.</summary>
        public bool RanAsSoloFallback;
        public DialogueEndReason Reason;
        public IReadOnlyList<ulong> Participants;
    }

    /// <summary>
    /// Something a player can talk to: an NPC, a sign, an orb. A plain scene component (not networked) found by id
    /// on every peer; the networked <see cref="DialogueDirector"/> runs the conversation. Place one per
    /// conversation partner and give it a scene-unique <see cref="SourceId"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DialogueSource : MonoBehaviour
    {
        private static readonly Dictionary<string, DialogueSource> registry = new Dictionary<string, DialogueSource>();

        /// <summary>
        /// Entry-rule phase used when a Group graph runs as the one-player Solo fallback (<see cref="AllowSoloFallback"/>). A rule
        /// <c>{"when":{"phase":"solo"},"node":"..."}</c> placed before the general rules picks the Solo start node.
        /// </summary>
        public const string SoloFallbackPhase = "solo";

        [Header("Identity")]
        [SerializeField, Tooltip("Scene-unique id. Peers refer to the source by this string.")] private string sourceId = "";
        [SerializeField, Tooltip("Key of the dialogue for checkpoints. Defaults to the source id.")] private string dialogueId = "";
        [SerializeField, Tooltip("JSON in the DialogueGraph format. Add \"mode\": \"group\" for a Group dialogue.")] private TextAsset graphData;
        [SerializeField] private DialogueNpc npc;
        [SerializeField] private string npcDialogue;
        [SerializeField, Tooltip("Entry-rule phase passed to the graph.")] private string entryPhase = "";

        [Header("Speaker")]
        [SerializeField] private string speakerName = "Speaker";
        [SerializeField, Tooltip("Where NPC lines are anchored. Defaults to this transform.")] private Transform speakerAnchor;
        [SerializeField, Min(0f)] private float speakerHeight = 2.1f;

        [Header("Start rules")]
        [SerializeField, Tooltip("Dialogue center. Defaults to this transform.")] private Transform center;
        [SerializeField, Min(.5f), Tooltip("Whole team must be within this distance of the center. The boundary counts as inside.")] private float startRadius = 6f;
        [SerializeField, Min(.5f), Tooltip("How close the initiating player must be to press the interact key.")] private float interactRadius = 3.5f;
        [SerializeField, Tooltip("A Group dialogue started in a one-player session runs as Solo instead of refusing (castle tutorial).")] private bool allowSoloFallback;
        [SerializeField] private string prompt = "F — talk";

        private string runtimeJson;
        private DialogueGraph graph;
        public string LastError { get; private set; }

        /// <summary>Server only: a run ended (completed or cancelled).</summary>
        public event Action<DialogueCompletion> Completed;
        /// <summary>Server only: a Group choice with an effect id was committed and its line was spoken. Fires once per node.</summary>
        public event Action<DialogueEffect> EffectApplied;

        public string SourceId => sourceId;
        public string DialogueId => string.IsNullOrEmpty(dialogueId) ? sourceId : dialogueId;
        public string EntryPhase => entryPhase ?? "";
        public string SpeakerName => speakerName;
        internal TextAsset NpcDialogue(string id) => npc ? npc.Dialogue(id) : null;
        public DialogueVoiceProfile VoiceFor(string speaker) => npc ? npc.VoiceFor(speaker) : null;
        public string Prompt => prompt;
        public string PromptFor(UnityEngine.InputSystem.Key binding)
        {
            if (string.IsNullOrEmpty(prompt)) return prompt;
            const string separator = " — ";
            int prefix = prompt.IndexOf(separator, System.StringComparison.Ordinal);
            string description = prefix > 0 && System.Enum.TryParse<UnityEngine.InputSystem.Key>(prompt.Substring(0, prefix), true, out _)
                ? prompt.Substring(prefix + separator.Length) : prompt;
            return DarkFantasy.UI.ControlBindings.Name(binding) + separator + description;
        }
        public float StartRadius => startRadius;
        public float InteractRadius => interactRadius;
        /// <summary>Explicit flag: allow a Group dialogue to run as Solo when the session has one player.</summary>
        public bool AllowSoloFallback { get => allowSoloFallback; set => allowSoloFallback = value; }
        public Vector3 CenterPosition => (center != null ? center : transform).position;
        public Vector3 SpeakerPosition => (speakerAnchor != null ? speakerAnchor : transform).position + Vector3.up * speakerHeight;
        public Transform SpeakerRoot => speakerAnchor != null ? speakerAnchor : transform;
        public static IEnumerable<DialogueSource> All => registry.Values;

        public static DialogueSource Find(string id)
            => !string.IsNullOrEmpty(id) && registry.TryGetValue(id, out var source) && source != null ? source : null;

        /// <summary>Parsed graph, or null with <see cref="LastError"/> set.</summary>
        public DialogueGraph Graph
        {
            get
            {
                if (graph != null) return graph;
                var data = npc ? npc.Dialogue(npcDialogue) : graphData;
                string json = runtimeJson ?? (data ? data.text : null);
                if (string.IsNullOrEmpty(json)) { LastError = "No dialogue graph."; return null; }
                try { graph = DialogueGraph.Parse(json); LastError = null; }
                catch (Exception e) { LastError = e.Message; Debug.LogError("[DarkFantasy] Invalid dialogue graph on " + name + ": " + e.Message, this); }
                return graph;
            }
        }

        /// <summary>Runtime setup for sources that are created by code instead of authored in a scene.</summary>
        public void Configure(string id, string graphJson, string speaker, float radius = 6f, bool soloFallback = false, string phase = "", string promptText = null)
        {
            Unregister(); sourceId = id; runtimeJson = graphJson; graph = null; speakerName = speaker; startRadius = radius;
            allowSoloFallback = soloFallback; entryPhase = phase;
            if (promptText != null) prompt = promptText;
            Register();
        }

        /// <summary>Client convenience: asks the director to start this dialogue for the local player.</summary>
        public bool RequestStart() => DialogueDirector.Instance != null && DialogueDirector.Instance.RequestStart(sourceId);

        private readonly List<Renderer> hiddenLabels = new List<Renderer>();

        /// <summary>
        /// Hides (or restores) the world text of this source (TextMesh and TextMeshPro children, for example the name over an
        /// NPC) while the local player has a dialogue panel open, so it cannot show through the panel. Only renderers that were
        /// on are touched and only those are restored.
        /// </summary>
        internal void SetWorldLabelsHidden(bool hidden)
        {
            if (hidden)
            {
                if (hiddenLabels.Count > 0) return;
                foreach (var text in GetComponentsInChildren<TextMesh>(true)) HideRenderer(text.GetComponent<Renderer>());
                foreach (var text in GetComponentsInChildren<TMPro.TMP_Text>(true)) HideRenderer(text.GetComponent<Renderer>());
                return;
            }
            foreach (var renderer in hiddenLabels) if (renderer != null) renderer.enabled = true;
            hiddenLabels.Clear();
        }

        private void HideRenderer(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled) return;
            renderer.enabled = false; hiddenLabels.Add(renderer);
        }

        internal void RaiseCompleted(DialogueCompletion completion) => Completed?.Invoke(completion);
        internal void RaiseEffect(DialogueEffect effect) => EffectApplied?.Invoke(effect);

        private void OnEnable() => Register();
        private void OnDisable() => Unregister();
        private void OnValidate() => graph = null;
        private void Register()
        {
            if (string.IsNullOrEmpty(sourceId)) return;
            if (registry.TryGetValue(sourceId, out var other) && other != null && other != this)
            { Debug.LogWarning("[DarkFantasy] Duplicate dialogue source id '" + sourceId + "'.", this); return; }
            registry[sourceId] = this;
        }
        private void Unregister()
        { if (!string.IsNullOrEmpty(sourceId) && registry.TryGetValue(sourceId, out var s) && s == this) registry.Remove(sourceId); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => registry.Clear();
    }
}
