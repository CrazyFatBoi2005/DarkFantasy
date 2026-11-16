using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DarkFantasy.Hints
{
    public enum HintTextAnchor : byte
    {
        /// <summary>Fixed on a wall, floor or object. Never turns.</summary>
        Surface = 0,
        /// <summary>Floats in the air and turns to the local player's camera on this machine only.</summary>
        Floating = 1,
    }

    public enum HintTextPhase : byte { Hidden = 0, Appearing = 1, Visible = 2, Disappearing = 3 }

    /// <summary>
    /// Magic text that exists inside the game world (air, wall, floor, next to an object). It is not a UI window and the player cannot skip it.
    /// It appears and disappears by script (<see cref="ServerShowFor"/> and friends) or when its linked condition is met.
    /// Who sees it is server state (replicated, late joiners included); every machine only draws it for the clients it is addressed to.
    /// Drawing is a 3D TextMeshPro text, so scene geometry hides it correctly (it is not readable through walls).
    /// Floating text turns toward the local camera in a LateUpdate on this machine; no networked Transform is ever written.
    ///
    /// Art slots: fontSlot (authored handwriting, TMP font asset), textMaterial (optional material for the face),
    /// smokePrefab (replaces the placeholder ash particles).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintWorldText : MonoBehaviour
    {
        private static readonly Dictionary<string, HintWorldText> registry = new Dictionary<string, HintWorldText>();
        public static readonly List<HintWorldText> All = new List<HintWorldText>();
        public static HintWorldText Find(string id) => id != null && registry.TryGetValue(id, out var t) && t != null ? t : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { registry.Clear(); All.Clear(); }

        [SerializeField] private string id = "text";
        [SerializeField, TextArea(1, 4)] private string text = "";
        [SerializeField] private HintTextAnchor anchor = HintTextAnchor.Surface;
        [Tooltip("Width of the text block in metres. Longer phrases wrap to more lines.")]
        [SerializeField, Min(.2f)] private float widthMeters = 3.4f;
        [Tooltip("Maximum height in metres. A phrase that does not fit is shrunk down to Min Size Factor, then reported as overflowing.")]
        [SerializeField, Min(.1f)] private float maxHeightMeters = 1.6f;
        [Tooltip("Height of one line of text in metres at full size. 0.4 m reads from 6 to 10 m.")]
        [SerializeField, Min(.03f)] private float lineHeightMeters = .4f;
        [SerializeField, Range(.3f, 1f)] private float minSizeFactor = .55f;
        [SerializeField] private Color color = new Color(.95f, .9f, .74f, 1f);
        [Tooltip("Floating text only: turn around the vertical axis only, so the text never leans.")]
        [SerializeField] private bool yawOnly = true;
        [SerializeField, Min(.05f)] private float appearSeconds = .8f;
        [SerializeField, Min(.05f)] private float disappearSeconds = .7f;
        [Tooltip("Placeholder ash while the text appears and disappears. It stays behind the letters and never covers them.")]
        [SerializeField] private bool ash = true;
        [Header("Art slots")]
        [Tooltip("Authored necromancer handwriting (TMP font asset). Empty uses the placeholder fallback chain.")]
        [SerializeField] private TMP_FontAsset fontSlot;
        [SerializeField] private Material textMaterial;
        [Tooltip("Replaces the placeholder ash. Spawned behind the text and enabled during appear/disappear only.")]
        [SerializeField] private GameObject smokePrefab;

        private TextMeshPro tmp;
        private ParticleSystem ashSystem;
        private GameObject smokeInstance;
        private string shownText;
        private float alpha;
        private int lastRevision = -1;
        private bool built, warned;
        private bool captureMode;

        public string Id => id;
        public string Text => text;
        public HintTextAnchor Anchor => anchor;
        public HintTextPhase Phase { get; private set; }
        public string MissingGlyphs { get; private set; } = string.Empty;
        public float WidthMeters => widthMeters;
        public float MaxHeightMeters => maxHeightMeters;
        public TextMeshPro Label => tmp;
        public bool IsVisibleLocally => Phase != HintTextPhase.Hidden;
        /// <summary>Raised when a phase begins (art hook: sound, shader parameter).</summary>
        public event Action<HintTextPhase> PhaseChanged;

        public struct FitReport
        {
            public int LineCount; public float Height; public float Width; public float FontScale; public bool Overflows; public string Missing;
        }

        private void Awake() { EnsureBuilt(); }

        private void EnsureBuilt()
        {
            if (built) return;
            built = true;
            BuildLabel();
            Phase = HintTextPhase.Hidden;
            tmp.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                if (registry.TryGetValue(id, out var other) && other != null && other != this) Debug.LogWarning("[Hints] Duplicate world text id '" + id + "'.", this);
                registry[id] = this;
            }
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            if (id != null && registry.TryGetValue(id, out var t) && t == this) registry.Remove(id);
            All.Remove(this);
        }

        // ------------------------------------------------------------------ public server API (spec)

        public void ServerShowFor(ulong clientId) { HintDirector.Instance?.ServerShowText(id, clientId); }
        public void ServerShowAll() { HintDirector.Instance?.ServerShowTextAll(id); }
        public void ServerHideFor(ulong clientId) { HintDirector.Instance?.ServerHideText(id, clientId); }
        public void ServerHideAll() { HintDirector.Instance?.ServerHideTextAll(id); }
        /// <summary>Replaces the words for everybody (replicated). Visibility stays as it is.</summary>
        public void ServerSetText(string value) { HintDirector.Instance?.ServerSetTextOverride(id, value); }

        // ------------------------------------------------------------------ drawing

        private void BuildLabel()
        {
            var go = new GameObject("Text");
            go.transform.SetParent(transform, false);
            tmp = go.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.richText = true;   // colour tags come only from Present(); the phrase itself is stripped of tags
            tmp.raycastTarget = false;
            tmp.rectTransform.sizeDelta = new Vector2(widthMeters, maxHeightMeters);
            var renderer = tmp.GetComponent<MeshRenderer>();
            if (renderer != null) { renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false; }
            if (textMaterial != null) tmp.fontSharedMaterial = textMaterial;
            ApplyText(Current());
            BuildAsh();
        }

        /// <summary>
        /// Legibility that does not depend on what is behind the text: a crisp dark outline and a soft dark underlay (a halo that is part of the
        /// glyph material, not a window). Skipped when art assigned its own text material. Re-applied whenever the font changes.
        /// </summary>
        private void ApplyLegibility()
        {
            // These setters make a per-text material instance. In edit mode that leaks materials into the scene, so only at runtime.
            if (tmp == null || textMaterial != null || (!Application.isPlaying && !captureMode)) return;
            // A crisp thin outline and a tight soft shadow. The old wide, blurred underlay drew a dark smudge around every phrase
            // that read as a dirty plate; this keeps the letters readable on light stone without a box behind them.
            tmp.outlineWidth = .14f;
            tmp.outlineColor = new Color32(10, 8, 6, 255);
            var material = tmp.fontMaterial;
            if (material == null) return;
            material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            if (material.HasProperty(ShaderUtilities.ID_UnderlayColor)) material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, .55f));
            if (material.HasProperty(ShaderUtilities.ID_UnderlayOffsetX)) material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, .25f);
            if (material.HasProperty(ShaderUtilities.ID_UnderlayOffsetY)) material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.25f);
            if (material.HasProperty(ShaderUtilities.ID_UnderlayDilate)) material.SetFloat(ShaderUtilities.ID_UnderlayDilate, .1f);
            if (material.HasProperty(ShaderUtilities.ID_UnderlaySoftness)) material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .2f);
        }

        private string Current()
        {
            var director = HintDirector.Instance;
            return director != null && director.Model.TryGetTextOverride(id, out var overridden) ? overridden : text;
        }

        /// <summary>Lays the phrase out and reports line count, size and overflow. Works in edit mode (tests).</summary>
        public FitReport ApplyText(string phrase)
        {
            if (!built) { built = true; BuildLabel(); return ApplyText(phrase); }
            phrase = phrase ?? string.Empty;
            shownText = phrase;
            var font = HintFontProvider.Resolve(fontSlot, phrase, out var missing);
            MissingGlyphs = missing;
            if (font != null) tmp.font = font;
            ApplyLegibility();
            if (!string.IsNullOrEmpty(missing) && !warned) { warned = true; Debug.LogWarning("[Hints] World text '" + id + "' has no glyphs for: " + missing, this); }
            tmp.text = Present(phrase);
            tmp.rectTransform.sizeDelta = new Vector2(widthMeters, maxHeightMeters);
            // TextMeshPro 3D: one font size unit is a tenth of a metre; a line is about 1.2 times the font size.
            float fullSize = lineHeightMeters * 10f / 1.2f;
            float scale = 1f;
            tmp.fontSize = fullSize;
            tmp.ForceMeshUpdate();
            // preferredWidth/Height describe the UNWRAPPED text; the real layout inside the block is the rendered bounds.
            for (int i = 0; i < 6 && RenderedSize().y > maxHeightMeters && scale > minSizeFactor; i++)
            {
                scale = Mathf.Max(minSizeFactor, scale * .85f);
                tmp.fontSize = fullSize * scale;
                tmp.ForceMeshUpdate();
            }
            var report = new FitReport
            {
                LineCount = tmp.textInfo != null ? tmp.textInfo.lineCount : 0,
                Height = RenderedSize().y, Width = RenderedSize().x, FontScale = scale, Missing = missing,
            };
            report.Overflows = report.Height > maxHeightMeters + .001f;
            PlaceRule();
            return report;
        }

        /// <summary>Muted grey for the action word of "Action: key", the warm accent of the equipment window for the key.</summary>
        public static readonly Color LabelColor = new Color(.66f, .63f, .57f), KeyColor = new Color(.92f, .72f, .42f);

        /// <summary>
        /// Presentation of a phrase. Every line of the form "Action: key" shows the action in muted grey and the key in the warm accent, so the eye
        /// finds the key first; other lines keep the text colour. Tags typed into the phrase are removed, so a phrase can never inject markup.
        /// </summary>
        public static string Present(string phrase)
        {
            if (string.IsNullOrEmpty(phrase)) return string.Empty;
            var lines = phrase.Replace("<", string.Empty).Replace(">", string.Empty).Split('\n');
            string label = ColorUtility.ToHtmlStringRGB(LabelColor), key = ColorUtility.ToHtmlStringRGB(KeyColor);
            for (int i = 0; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(": ", StringComparison.Ordinal);
                if (colon <= 0 || colon > 40) continue;
                lines[i] = "<color=#" + label + ">" + lines[i].Substring(0, colon) + "</color>  <color=#" + key + ">" + lines[i].Substring(colon + 2) + "</color>";
            }
            return string.Join("\n", lines);
        }

        private Transform rule;
        private Material ruleMaterial;

        /// <summary>A thin warm line under the phrase, in place of a backing plate: it anchors the text to the place without a box.</summary>
        private void PlaceRule()
        {
            if (tmp == null) return;
            if (rule == null)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Rule";
                var col = quad.GetComponent<Collider>();
                if (col != null) { if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); }
                quad.transform.SetParent(tmp.transform, false);
                var r = quad.GetComponent<MeshRenderer>();
                ruleMaterial = HintMaterials.Translucent(new Color(KeyColor.r, KeyColor.g, KeyColor.b, .45f));
                r.sharedMaterial = ruleMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                rule = quad.transform;
            }
            var bounds = tmp.textBounds;
            float width = Mathf.Max(.2f, bounds.size.x * .55f);
            // Under the lowest point of the last line (its descender), so the line never cuts through letters like "д" or "р".
            var info = tmp.textInfo;
            float bottom = info != null && info.lineCount > 0 ? info.lineInfo[info.lineCount - 1].descender : bounds.min.y;
            rule.localPosition = new Vector3(bounds.center.x, Mathf.Min(bottom, bounds.min.y) - lineHeightMeters * .12f, 0f);
            // TMP faces -Z; a quad faces -Z too, so it lies in the text plane with no rotation.
            rule.localRotation = Quaternion.identity;
            rule.localScale = new Vector3(width, Mathf.Max(.008f, lineHeightMeters * .03f), 1f);
            rule.gameObject.SetActive(!string.IsNullOrEmpty(shownText));
        }

        private Vector2 RenderedSize()
        {
            var b = tmp.textBounds.size;
            return new Vector2(b.x, b.y);
        }

        /// <summary>Measures a phrase, then restores the current words.</summary>
        public FitReport Measure(string phrase) { var r = ApplyText(phrase); ApplyText(Current()); return r; }

        private void BuildAsh()
        {
            if (!ash) return;
            if (smokePrefab != null)
            {
                smokeInstance = Instantiate(smokePrefab, transform);
                smokeInstance.transform.localPosition = new Vector3(0f, 0f, .05f); smokeInstance.SetActive(false);
                return;
            }
            var go = new GameObject("Ash (placeholder, behind the letters)");
            go.transform.SetParent(transform, false); go.transform.localPosition = new Vector3(0f, 0f, .06f);
            ashSystem = go.AddComponent<ParticleSystem>();
            var main = ashSystem.main;
            main.loop = true; main.playOnAwake = false; main.startLifetime = 1.1f; main.startSpeed = .06f; main.startSize = .05f;
            main.startColor = new Color(.55f, .52f, .48f, .22f); main.maxParticles = 48; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -.02f;
            var emission = ashSystem.emission; emission.rateOverTime = 0f;
            var shape = ashSystem.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(widthMeters, Mathf.Min(maxHeightMeters, lineHeightMeters * 2f), .01f);
            var fade = ashSystem.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = HintMaterials.Translucent(new Color(.6f, .57f, .52f, 1f));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void SetAsh(bool on)
        {
            if (ashSystem != null)
            {
                var emission = ashSystem.emission; emission.rateOverTime = on ? 22f : 0f;
                if (on && !ashSystem.isPlaying) ashSystem.Play();
            }
            if (smokeInstance != null) smokeInstance.SetActive(on);
        }

        // ------------------------------------------------------------------ local state machine

        private void SetPhase(HintTextPhase phase)
        {
            if (Phase == phase) return;
            Phase = phase;
            if (tmp != null) tmp.gameObject.SetActive(phase != HintTextPhase.Hidden);
            SetAsh(phase == HintTextPhase.Appearing || phase == HintTextPhase.Disappearing);
            PhaseChanged?.Invoke(phase);
        }

        private bool WantedHere()
        {
            var director = HintDirector.Instance;
            return director != null && director.Model.Text(id).Has(director.LocalClientId);
        }

        private void Update()
        {
            EnsureBuilt();
            var director = HintDirector.Instance;
            bool wanted = WantedHere();
            // Words may be replaced by the server while the text is on.
            if (director != null && director.Model.Revision != lastRevision)
            {
                lastRevision = director.Model.Revision;
                string current = Current();
                if (current != shownText) ApplyText(current);
            }
            float dt = Time.unscaledDeltaTime;
            switch (Phase)
            {
                case HintTextPhase.Hidden:
                    if (wanted) { alpha = 0f; SetPhase(HintTextPhase.Appearing); }
                    break;
                case HintTextPhase.Appearing:
                    if (!wanted) { SetPhase(HintTextPhase.Disappearing); break; }
                    alpha = Mathf.MoveTowards(alpha, 1f, dt / appearSeconds);
                    if (alpha >= 1f) SetPhase(HintTextPhase.Visible);
                    break;
                case HintTextPhase.Visible:
                    if (!wanted) SetPhase(HintTextPhase.Disappearing);
                    break;
                case HintTextPhase.Disappearing:
                    if (wanted) { SetPhase(HintTextPhase.Appearing); break; }
                    alpha = Mathf.MoveTowards(alpha, 0f, dt / disappearSeconds);
                    if (alpha <= 0f) SetPhase(HintTextPhase.Hidden);
                    break;
            }
            if (Phase != HintTextPhase.Hidden)
            {
                var c = color; c.a = color.a * alpha; tmp.color = c;
                if (ruleMaterial != null) HintMaterials.SetColor(ruleMaterial, new Color(KeyColor.r, KeyColor.g, KeyColor.b, .45f * alpha));
            }
        }

        private void LateUpdate()
        {
            if (anchor != HintTextAnchor.Floating || Phase == HintTextPhase.Hidden || tmp == null) return;
            var cam = HintView.LocalCamera;
            if (cam == null) return;
            Vector3 away = transform.position - cam.transform.position;
            if (yawOnly) away.y = 0f;
            if (away.sqrMagnitude < 1e-6f) return;
            // Readable text faces the camera with its back direction pointing at it: look away from the camera.
            transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        // ------------------------------------------------------------------ creation helper

        /// <summary>
        /// Creates a world text. Serialized fields are also settable through SerializedObject: id, text, anchor, widthMeters, maxHeightMeters,
        /// lineHeightMeters, color, fontSlot, textMaterial, smokePrefab.
        /// </summary>
        public static HintWorldText Create(string textId, string phrase, Vector3 position, Quaternion rotation, HintTextAnchor anchorMode = HintTextAnchor.Surface,
            float width = 3.4f, Transform parent = null)
        {
            var go = new GameObject("World text " + textId);
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var t = go.AddComponent<HintWorldText>();
            t.id = textId; t.text = phrase; t.anchor = anchorMode; t.widthMeters = width;
            go.SetActive(true);
            return t;
        }

        /// <summary>Editor captures: draws the phrase fully, with the runtime outline, without a hint director or Play Mode.</summary>
        public void ShowForCapture(string phrase)
        {
            EnsureBuilt();
            captureMode = true;
            ApplyText(phrase);
            tmp.gameObject.SetActive(true);
            tmp.color = color;
        }

        public void Configure(string phrase, float width, float maxHeight, float lineHeight)
        {
            text = phrase; widthMeters = Mathf.Max(.2f, width); maxHeightMeters = Mathf.Max(.1f, maxHeight); lineHeightMeters = Mathf.Max(.03f, lineHeight);
            if (built) ApplyText(Current());
        }

        /// <summary>Checks the glyph coverage of the configured phrase against the font chain. Used by the editor validator.</summary>
        public bool ValidateGlyphs(out string report)
        {
            HintFontProvider.Resolve(fontSlot, text, out var missing);
            report = string.IsNullOrEmpty(missing) ? "World text '" + id + "': all glyphs covered." : "World text '" + id + "': missing glyphs " + missing;
            return string.IsNullOrEmpty(missing);
        }

        /// <summary>
        /// Readability check against barriers: the text block must not lie inside, or in the plane of, a barrier volume (it would be drawn
        /// across the bars). Samples a grid over the text rectangle. Works in edit mode.
        /// </summary>
        public bool ValidateReadability(out string report)
        {
            var rotation = transform.rotation;
            foreach (var barrier in HintBarrier.All)
            {
                if (barrier == null || !barrier.isActiveAndEnabled) continue;
                if (!OverlapsBarrier(barrier, rotation)) continue;
                report = "World text '" + id + "' lies inside or in the plane of barrier '" + barrier.Id + "': move it beside or above the barrier.";
                return false;
            }
            report = "World text '" + id + "': clear of barriers.";
            return true;
        }

        private bool OverlapsBarrier(HintBarrier barrier, Quaternion rotation)
        {
            for (int ix = 0; ix <= 4; ix++)
                for (int iy = 0; iy <= 2; iy++)
                {
                    var local = new Vector3((ix / 4f - .5f) * widthMeters, (iy / 2f - .5f) * maxHeightMeters, 0f);
                    if (HintBarrierMath.Contains(barrier.BoxCenter, barrier.BoxRotation, barrier.HalfExtents, transform.TransformPoint(local), .3f)) return true;
                }
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = anchor == HintTextAnchor.Surface ? new Color(.9f, .85f, .5f) : new Color(.5f, .85f, .9f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(widthMeters, maxHeightMeters, .02f));
        }
    }
}
