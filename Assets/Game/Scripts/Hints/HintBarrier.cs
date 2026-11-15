using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Hints
{
    public enum HintBarrierKind : byte
    {
        /// <summary>A wall of bars that holds player bodies until the condition is met.</summary>
        Physical = 0,
        /// <summary>A hazard sign. It only informs: it has no collider and nobody is held.</summary>
        Warning = 1,
    }

    /// <summary>How the scenario normally opens this barrier when a linked task is done.</summary>
    public enum HintAdmissionMode : byte
    {
        /// <summary>The player who did the task may pass; the others stay held.</summary>
        Personal = 0,
        /// <summary>The task opens the barrier for the whole team.</summary>
        Team = 1,
    }

    public enum HintBarrierVisual : byte { Hidden = 0, Appearing = 1, Holding = 2, Opening = 3 }

    /// <summary>
    /// A physical barrier or a passable warning sign.
    ///
    /// Per-player admission without a global collider toggle: the admission set is replicated state (who may pass). Every machine
    /// moves ITS OWN player body locally (the owner is the movement authority in this project), so every machine decides for its own
    /// player: the block collider exists and is enabled only on the machine whose player is held. Another client's collider state never
    /// depends on this client's admission. The server additionally watches every player position and puts a held player back
    /// (see HintDirector), so a modified or lagging owner cannot walk through.
    ///
    /// The barrier holds player BODIES only. Items, NPCs and detached skeleton parts (any collider with a Rigidbody) are told to ignore
    /// the block collider and pass through. This is a design assumption of the 13 November addendum, not a physical law of the project.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintBarrier : MonoBehaviour
    {
        private static readonly Dictionary<string, HintBarrier> registry = new Dictionary<string, HintBarrier>();
        public static readonly List<HintBarrier> All = new List<HintBarrier>();
        public static HintBarrier Find(string id) => id != null && registry.TryGetValue(id, out var b) && b != null ? b : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { registry.Clear(); All.Clear(); }

        [SerializeField] private string id = "barrier";
        [SerializeField] private HintBarrierKind kind = HintBarrierKind.Physical;
        [SerializeField] private HintAdmissionMode admission = HintAdmissionMode.Personal;
        [Tooltip("Width, height and thickness in metres. The transform is the centre of the bottom edge; the thin axis is local Z.")]
        [SerializeField] private Vector3 size = new Vector3(3f, 2.4f, .3f);
        [Tooltip("Distance from the barrier at which a held local player triggers the contact reaction.")]
        [SerializeField, Min(.1f)] private float contactMargin = .6f;
        [Tooltip("Server check margin around the box when it decides that a held player crossed.")]
        [SerializeField, Min(0f)] private float serverMargin = .1f;
        [SerializeField] private bool serverEnforce = true;
        [Tooltip("Build the placeholder bars or sign from primitives at runtime when no art is assigned.")]
        [SerializeField] private bool buildPlaceholder = true;
        [Header("Art slots")]
        [Tooltip("Replaces the placeholder visual. Instantiated under this object; it receives the visual state through HintBarrierVisualState events.")]
        [SerializeField] private GameObject visualPrefab;
        [Tooltip("Optional material applied to every renderer of the placeholder (shader parameter _Hint* are set when present).")]
        [SerializeField] private Material visualMaterial;

        private BoxCollider block;
        private Transform visualRoot;
        private Material edgeMaterial, barMaterial;
        private Renderer[] renderers = Array.Empty<Renderer>();
        private float alpha, flash;
        private double nextContact;
        private bool colliderWanted;
        private readonly Dictionary<Collider, bool> ignored = new Dictionary<Collider, bool>();
        private static readonly Collider[] nearBuffer = new Collider[32];
        private readonly List<Collider> pruneScratch = new List<Collider>();
        private Transform rippleObject;
        private Material rippleMaterial;
        private float rippleAge = 9f;

        public string Id => id;
        public HintBarrierKind Kind => kind;
        public HintAdmissionMode AdmissionMode => admission;
        public Vector3 Size => size;
        public bool ServerEnforce => serverEnforce && kind == HintBarrierKind.Physical;
        public float ServerMargin => serverMargin;
        public HintBarrierVisual VisualState { get; private set; } = HintBarrierVisual.Hidden;
        public bool ColliderEnabledLocally => block != null && block.enabled;
        public Collider BlockCollider => block;
        public Vector3 BoxCenter => transform.TransformPoint(new Vector3(0f, size.y * .5f, 0f));
        public Quaternion BoxRotation => transform.rotation;
        public Vector3 HalfExtents => Vector3.Scale(size, Abs(transform.lossyScale)) * .5f;
        public int ContactsReportedLocally { get; private set; }

        /// <summary>Raised on the server when a held player touched the barrier (also when the server put someone back). Use for "tried to pass".</summary>
        public event Action<ulong> ContactedOnServer;
        /// <summary>Raised on every machine when the local visual state changes (art hook).</summary>
        public event Action<HintBarrierVisual> VisualChanged;
        /// <summary>Raised on the local machine when the local player touches the barrier: world point of the contact (art hook).</summary>
        public event Action<Vector3> ContactReaction;

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ------------------------------------------------------------------ spec API

        /// <summary>Is this client allowed through? Reads the replicated state of this machine.</summary>
        public bool IsAdmitted(ulong clientId)
        {
            var director = HintDirector.Instance;
            return director != null && director.Model.Barrier(id).Has(clientId);
        }

        /// <summary>Server only. The client may pass. Idempotent: returns false when nothing changed.</summary>
        public bool ServerAdmit(ulong clientId) => HintDirector.Instance != null && HintDirector.Instance.ServerAdmitBarrier(id, clientId);
        /// <summary>Server only. Opens for the whole team (everyone connected now and later).</summary>
        public bool ServerAdmitTeam() => HintDirector.Instance != null && HintDirector.Instance.ServerAdmitBarrierTeam(id);
        /// <summary>Server only. Takes the admission of one client back (the barrier holds them again).</summary>
        public bool ServerRevoke(ulong clientId) => HintDirector.Instance != null && HintDirector.Instance.ServerRevokeBarrier(id, clientId);
        /// <summary>Server only. Closes the barrier for everybody.</summary>
        public void ServerResetAll() { HintDirector.Instance?.ServerResetBarrier(id); }

        internal void RaiseServerContact(ulong clientId) => ContactedOnServer?.Invoke(clientId);

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            EnsureBlock();
            if (visualPrefab != null) { var inst = Instantiate(visualPrefab, transform); inst.name = "Art visual"; visualRoot = inst.transform; renderers = inst.GetComponentsInChildren<Renderer>(true); }
            else if (buildPlaceholder) BuildPlaceholder();
            ApplyAlpha(0f);
            SetVisualRoot(false);
        }

        private void EnsureBlock()
        {
            if (block != null) return;
            var go = new GameObject("Block (player bodies only)");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, size.y * .5f, 0f);
            block = go.AddComponent<BoxCollider>();
            block.size = size; block.isTrigger = false; block.enabled = false;
        }

        private void OnEnable()
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                if (registry.TryGetValue(id, out var other) && other != null && other != this) Debug.LogWarning("[Hints] Duplicate barrier id '" + id + "'.", this);
                registry[id] = this;
            }
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            if (id != null && registry.TryGetValue(id, out var b) && b == this) registry.Remove(id);
            All.Remove(this);
            if (block != null) block.enabled = false;
            RestoreIgnored();
        }

        private void OnDestroy()
        {
            if (edgeMaterial != null) Destroy(edgeMaterial);
            if (barMaterial != null) Destroy(barMaterial);
            if (rippleMaterial != null) Destroy(rippleMaterial);
        }

        // ------------------------------------------------------------------ local state, evaluated each frame on every machine

        private bool HeldLocally()
        {
            var director = HintDirector.Instance;
            if (director == null) return false;
            return !director.Model.Barrier(id).Has(director.LocalClientId);
        }

        private void Update()
        {
            bool held = HeldLocally();
            float dt = Time.unscaledDeltaTime;
            switch (VisualState)
            {
                case HintBarrierVisual.Hidden: if (held) { alpha = 0f; SetVisual(HintBarrierVisual.Appearing); } break;
                case HintBarrierVisual.Appearing:
                    if (!held) { SetVisual(HintBarrierVisual.Opening); break; }
                    alpha = Mathf.MoveTowards(alpha, 1f, dt / .6f);
                    if (alpha >= 1f) SetVisual(HintBarrierVisual.Holding);
                    break;
                case HintBarrierVisual.Holding: if (!held) SetVisual(HintBarrierVisual.Opening); break;
                case HintBarrierVisual.Opening:
                    if (held) { SetVisual(HintBarrierVisual.Appearing); break; }
                    alpha = Mathf.MoveTowards(alpha, 0f, dt / .7f);
                    if (alpha <= 0f) SetVisual(HintBarrierVisual.Hidden);
                    break;
            }
            colliderWanted = kind == HintBarrierKind.Physical && held;
            UpdateCollider();
            UpdateContact(held);
            if (VisualState != HintBarrierVisual.Hidden || flash > 0f) AnimateVisual(dt);
        }

        private void SetVisual(HintBarrierVisual state)
        {
            if (VisualState == state) return;
            VisualState = state;
            SetVisualRoot(state != HintBarrierVisual.Hidden);
            VisualChanged?.Invoke(state);
        }

        private void SetVisualRoot(bool on) { if (visualRoot != null) visualRoot.gameObject.SetActive(on); }

        /// <summary>
        /// The block collider is enabled when the local player is held and is not standing inside the box (a barrier raised around a player
        /// must not shove them; they leave first, and the server treats them as exempt until they have been outside once).
        /// </summary>
        private void UpdateCollider()
        {
            if (block == null) return;
            bool want = colliderWanted;
            if (want && !block.enabled)
            {
                var local = Net.NetPlayer.Local;
                if (local != null && HintBarrierMath.Contains(BoxCenter, BoxRotation, HalfExtents, local.transform.position + Vector3.up * .9f, .55f)) want = false;
            }
            if (block.enabled != want) block.enabled = want;
        }

        private void FixedUpdate()
        {
            if (block == null || !block.enabled) return;
            // Bodies with a Rigidbody (items, NPCs, skeleton parts) pass: this barrier is for player bodies only.
            int count = Physics.OverlapBoxNonAlloc(BoxCenter, HalfExtents + Vector3.one * 1.2f, nearBuffer, BoxRotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var other = nearBuffer[i];
                if (other == null || other == block || other.attachedRigidbody == null || ignored.ContainsKey(other)) continue;
                Physics.IgnoreCollision(block, other, true);
                ignored[other] = true;
            }
            if (ignored.Count > 64) Prune();
        }

        private void Prune()
        {
            pruneScratch.Clear();
            foreach (var kv in ignored) if (kv.Key == null) pruneScratch.Add(kv.Key);
            foreach (var c in pruneScratch) ignored.Remove(c);
        }

        private void RestoreIgnored()
        {
            if (block != null) foreach (var kv in ignored) if (kv.Key != null) Physics.IgnoreCollision(block, kv.Key, false);
            ignored.Clear();
        }

        private void UpdateContact(bool held)
        {
            if (!held || Time.unscaledTimeAsDouble < nextContact) return;
            var local = Net.NetPlayer.Local;
            if (local == null) return;
            Vector3 p = local.transform.position + Vector3.up * .9f;
            if (!HintBarrierMath.Contains(BoxCenter, BoxRotation, HalfExtents, p, contactMargin)) return;
            nextContact = Time.unscaledTimeAsDouble + .8;
            ContactsReportedLocally++;
            Vector3 point = ClosestPointOnBox(p);
            flash = 1f; rippleAge = 0f;
            if (rippleObject != null) rippleObject.position = point;
            ContactReaction?.Invoke(point);
            HintDirector.Instance?.ReportBarrierContact(id);
        }

        private Vector3 ClosestPointOnBox(Vector3 world)
        {
            Vector3 l = Quaternion.Inverse(BoxRotation) * (world - BoxCenter);
            Vector3 h = HalfExtents;
            l = new Vector3(Mathf.Clamp(l.x, -h.x, h.x), Mathf.Clamp(l.y, -h.y, h.y), Mathf.Clamp(l.z, -h.z, h.z));
            return BoxCenter + BoxRotation * l;
        }

        // ------------------------------------------------------------------ placeholder visual

        // Palette note: no new colours. The lattice is near-black so it reads against bright and dark rooms alike; the only light it
        // carries is a thin, dim, warm edge (the same warm family as the torches) kept far below white.
        private static readonly Color BarColor = new Color(.045f, .04f, .036f);
        private static readonly Color EdgeColor = new Color(.5f, .37f, .19f);

        private void BuildPlaceholder()
        {
            var root = new GameObject("Placeholder visual").transform;
            root.SetParent(transform, false);
            visualRoot = root;
            barMaterial = visualMaterial != null ? new Material(visualMaterial) : HintMaterials.Opaque(BarColor, .2f);
            edgeMaterial = HintMaterials.Unlit(EdgeColor);
            var list = new List<Renderer>();
            void Add(GameObject g) { var r = g.GetComponent<Renderer>(); if (r != null) list.Add(r); }
            GameObject Bar(string n, Vector3 pos, Vector3 scale) { var g = HintMaterials.Primitive(PrimitiveType.Cube, n, root, pos, scale, barMaterial); Add(g); return g; }
            GameObject Edge(string n, Vector3 pos, Vector3 scale) { var g = HintMaterials.Primitive(PrimitiveType.Cube, n, root, pos, scale, edgeMaterial); Add(g); return g; }
            if (kind == HintBarrierKind.Physical)
            {
                // Silhouette: a CLOSED lattice. Heavy posts, three rails, dense vertical bars, a toothed top. Nothing can be seen through it as a gap.
                float w = size.x, h = size.y;
                Bar("post left", new Vector3(-w * .5f + .07f, h * .5f, 0), new Vector3(.14f, h, .14f));
                Bar("post right", new Vector3(w * .5f - .07f, h * .5f, 0), new Vector3(.14f, h, .14f));
                int bars = Mathf.Max(4, Mathf.RoundToInt(w / .2f));
                for (int i = 1; i < bars; i++)
                {
                    float x = Mathf.Lerp(-w * .5f, w * .5f, (float)i / bars);
                    Bar("bar", new Vector3(x, h * .5f, 0), new Vector3(.05f, h - .1f, .05f));
                    var tooth = Bar("tooth", new Vector3(x, h + .04f, 0), new Vector3(.07f, .07f, .05f));
                    tooth.transform.localRotation = Quaternion.Euler(0, 0, 45f);
                }
                foreach (float y in new[] { .12f, h * .5f, h - .12f }) Bar("rail", new Vector3(0, y, 0), new Vector3(w, .09f, .09f));
                // restrained edge light: a thin outline just inside the frame
                Edge("edge top", new Vector3(0, h - .045f, -.06f), new Vector3(w - .3f, .025f, .02f));
                Edge("edge bottom", new Vector3(0, .045f, -.06f), new Vector3(w - .3f, .025f, .02f));
                Edge("edge left", new Vector3(-w * .5f + .15f, h * .5f, -.06f), new Vector3(.025f, h - .1f, .02f));
                Edge("edge right", new Vector3(w * .5f - .15f, h * .5f, -.06f), new Vector3(.025f, h - .1f, .02f));
            }
            else
            {
                // Silhouette: OPEN. One post with a diamond sign and a few floor chevrons. You see the room through it, and you can walk through it.
                float h = Mathf.Min(size.y, 1.5f);
                float x0 = -size.x * .5f + .1f;
                Bar("post", new Vector3(x0, h * .5f, 0), new Vector3(.07f, h, .07f));
                var diamond = Bar("diamond", new Vector3(x0, h + .05f, 0), new Vector3(.4f, .4f, .03f));
                diamond.transform.localRotation = Quaternion.Euler(0, 0, 45f);
                var rim = Edge("diamond rim", new Vector3(x0, h + .05f, .012f), new Vector3(.47f, .47f, .01f));
                rim.transform.localRotation = Quaternion.Euler(0, 0, 45f);
                Edge("mark", new Vector3(x0, h + .08f, -.02f), new Vector3(.05f, .2f, .01f));
                Edge("mark dot", new Vector3(x0, h - .06f, -.02f), new Vector3(.06f, .06f, .01f));
                int chevrons = Mathf.Max(2, Mathf.RoundToInt(size.x / .5f));
                for (int i = 0; i < chevrons; i++)
                {
                    float x = Mathf.Lerp(-size.x * .5f + .35f, size.x * .5f - .1f, (float)i / Mathf.Max(1, chevrons - 1));
                    var chevron = Edge("chevron", new Vector3(x, .02f, 0), new Vector3(.28f, .012f, .06f));
                    chevron.transform.localRotation = Quaternion.Euler(0, 35f * ((i & 1) == 0 ? 1 : -1), 0);
                }
            }
            var ripple = HintMaterials.Primitive(PrimitiveType.Sphere, "contact ripple", null, Vector3.zero, Vector3.one * .1f, rippleMaterial = HintMaterials.Translucent(EdgeColor));
            ripple.transform.SetParent(transform, true); rippleObject = ripple.transform; ripple.SetActive(false);
            renderers = list.ToArray();
        }

        private void AnimateVisual(float dt)
        {
            // Hold = a slow, small pulse of the edge light. Contact = the edge brightens (never past a dull amber) and a dim ripple spreads from the touch point.
            float pulse = VisualState == HintBarrierVisual.Holding ? .9f + .1f * Mathf.Sin(Time.unscaledTime * 2.2f) : 1f;
            flash = Mathf.MoveTowards(flash, 0f, dt * 2.2f);
            ApplyAlpha(alpha, pulse, flash);
            if (rippleObject != null)
            {
                rippleAge += dt;
                bool on = rippleAge < .5f;
                if (rippleObject.gameObject.activeSelf != on) rippleObject.gameObject.SetActive(on);
                if (on)
                {
                    float u = rippleAge / .5f;
                    rippleObject.localScale = Vector3.one * Mathf.Lerp(.1f, .6f, u);
                    HintMaterials.SetColor(rippleMaterial, new Color(EdgeColor.r, EdgeColor.g, EdgeColor.b, .3f * (1f - u)));
                }
            }
        }

        /// <summary>
        /// Appear and open are driven by height, not by transparency: the lattice rises from the floor and sinks back, so it never depends on
        /// blending being right and never turns into a bright pane. Only the edge light changes colour.
        /// </summary>
        private void ApplyAlpha(float a, float pulse = 1f, float boost = 0f)
        {
            if (visualRoot != null && visualPrefab == null) visualRoot.localScale = new Vector3(1f, Mathf.Max(.001f, a), 1f);
            if (edgeMaterial != null)
            {
                float k = pulse * Mathf.Lerp(1f, 1.8f, Mathf.Clamp01(boost));
                HintMaterials.SetColor(edgeMaterial, new Color(Mathf.Min(.92f, EdgeColor.r * k), Mathf.Min(.7f, EdgeColor.g * k), Mathf.Min(.4f, EdgeColor.b * k), 1f));
            }
        }

        // ------------------------------------------------------------------ creation helper

        /// <summary>
        /// Creates a barrier. Serialized fields also settable through SerializedObject: id, kind, admission, size, contactMargin, serverMargin,
        /// serverEnforce, buildPlaceholder, visualPrefab, visualMaterial.
        /// </summary>
        public static HintBarrier Create(string barrierId, HintBarrierKind barrierKind, HintAdmissionMode mode, Vector3 position, Quaternion rotation, Vector3 boxSize, Transform parent = null)
        {
            var go = new GameObject((barrierKind == HintBarrierKind.Physical ? "Barrier " : "Warning ") + barrierId);
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var b = go.AddComponent<HintBarrier>();
            b.id = barrierId; b.kind = barrierKind; b.admission = mode; b.size = boxSize;
            go.SetActive(true);
            return b;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = kind == HintBarrierKind.Physical ? new Color(1f, .5f, .3f, .6f) : new Color(1f, .9f, .3f, .6f);
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(new Vector3(0, size.y * .5f, 0)), transform.rotation, transform.lossyScale);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
