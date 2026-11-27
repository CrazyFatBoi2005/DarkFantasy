using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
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
    public sealed partial class HintWorldText : MonoBehaviour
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
        [Tooltip("Tint for custom materials. Shared world lettering uses the red channel for brightness and alpha for opacity.")]
        [SerializeField] private Color color = new Color(.95f, .9f, .74f, 1f);
        [Tooltip("Floating text only: turn around the vertical axis only, so the text never leans.")]
        [SerializeField] private bool yawOnly = true;
        [SerializeField, Min(.05f)] private float appearSeconds = .8f;
        [SerializeField, Min(.05f)] private float disappearSeconds = .7f;
        [Tooltip("Ash while the text appears and disappears. It stays behind the letters and never covers them.")]
        [SerializeField] private bool ash = true;
        [Header("Art slots")]
        [Tooltip("Authored necromancer handwriting (TMP font asset). Empty uses the shared English and Cyrillic world lettering.")]
        [SerializeField] private TMP_FontAsset fontSlot;
        [SerializeField] private Material textMaterial;
        [Tooltip("Replaces the placeholder ash. Spawned behind the text and enabled during appear/disappear only.")]
        [SerializeField] private GameObject smokePrefab;

        private const string LetteringResource = "Hints/WorldHintLettering";
        private const string BacklightResource = "Hints/WorldHintBacklight";
        private HintWorldStyle worldStyle;
        private TextMeshPro tmp;
        private Material letteringMaterial, backlightMaterial;
        private Mesh backlightMesh;
        private TMP_FontAsset materialFont;
        private ParticleSystem ashSystem;
        private Material ashMaterial;
        private GameObject smokeInstance;
        private string shownText;
        private float alpha;
        private int lastRevision = -1;
        private double nextBindingRefresh;
        private bool built, warned;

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
            worldStyle = HintWorldStyle.Shared;
            var go = DarkFantasy.UI.UiPrefabLibrary.InstantiateObject("WorldHintText",transform);
            tmp = go.GetComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.richText = true;   // TMP tags come only from the world hint formatter.
            tmp.raycastTarget = false;
            tmp.OnPreRenderText += OnPreRenderText;
            tmp.rectTransform.sizeDelta = new Vector2(widthMeters, maxHeightMeters);
            var renderer = tmp.GetComponent<MeshRenderer>();
            if (renderer != null) { renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false; }
            ApplyText(Current());
            BuildAsh();
        }

        private void ApplyLettering()
        {
            if (textMaterial != null)
            {
                tmp.fontSharedMaterial = textMaterial;
                return;
            }

            var font = tmp.font;
            if (font == null) return;
            if (letteringMaterial == null)
            {
                var shader = Resources.Load<Shader>(LetteringResource);
                if (shader == null) return;
                letteringMaterial = new Material(shader) { name = "World hint lettering" };
                letteringMaterial.EnableKeyword("GLOW_ON");
                tmp.extraPadding = true;
                tmp.characterSpacing = worldStyle != null ? worldStyle.CharacterSpacing : HintWorldStyle.DefaultSpacing;
            }

            if (materialFont != font)
            {
                // TMP can select another face when a replicated phrase changes script.
                // The material must use that face's atlas and padding.
                letteringMaterial.mainTexture = font.atlasTexture;
                letteringMaterial.SetFloat("_GradientScale", font.atlasPadding + 1f);
                letteringMaterial.SetFloat("_TextureWidth", font.atlasWidth);
                letteringMaterial.SetFloat("_TextureHeight", font.atlasHeight);
                materialFont = font;
            }
            tmp.fontSharedMaterial = letteringMaterial;
            tmp.UpdateMeshPadding();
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
            var font = HintFontProvider.Resolve(fontSlot, KeyMarkup.Replace(SafeText(phrase), match => DarkFantasy.UI.ControlBindings.HintLabel(match.Groups[1].Value.Trim())), out var missing);
            MissingGlyphs = missing;
            if (font != null && tmp.font != font) tmp.font = font;
            ApplyLettering();
            if (!string.IsNullOrEmpty(missing) && !warned) { warned = true; Debug.LogWarning("[Hints] World text '" + id + "' has no glyphs for: " + missing, this); }
            tmp.text = Present(phrase);
            tmp.rectTransform.sizeDelta = new Vector2(widthMeters, maxHeightMeters);
            // TextMeshPro 3D: one font size unit is a tenth of a metre; a line is about 1.2 times the font size.
            float fullSize = lineHeightMeters * 10f / 1.2f;
            // Decorative fonts have less ink at the same point size. Fit a larger starting size into the authored bounds.
            if (textMaterial == null && letteringMaterial != null)
                fullSize *= worldStyle != null ? worldStyle.LetteringSize : HintWorldStyle.DefaultLetteringSize;
            float scale = 1f;
            tmp.fontSize = fullSize;
            tmp.ForceMeshUpdate(true);
            // preferredWidth/Height describe the UNWRAPPED text; the real layout inside the block is the rendered bounds.
            for (int i = 0; i < 6 && IsTooLarge() && scale > minSizeFactor; i++)
            {
                scale = Mathf.Max(minSizeFactor, scale * .85f);
                tmp.fontSize = fullSize * scale;
                tmp.ForceMeshUpdate(true);
            }
            var report = new FitReport
            {
                LineCount = tmp.textInfo != null ? tmp.textInfo.lineCount : 0,
                Height = RenderedSize().y, Width = RenderedSize().x, FontScale = scale, Missing = missing,
            };
            report.Overflows = IsTooLarge();
            UpdateKeycaps();
            if (backlightMesh != null) UpdateBacklightMesh();
            return report;
        }

        private static readonly Regex KeyMarkup = new Regex(@"\[key:([^\[\]\r\n]+)\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static string SafeText(string phrase) => phrase.Replace("<", string.Empty).Replace(">", string.Empty);

        /// <summary>Turn each authored [key:…] reference into one nonbreaking span with room for the world keycap.</summary>
        public static string Present(string phrase)
        {
            if (string.IsNullOrEmpty(phrase)) return string.Empty;
            return KeyMarkup.Replace(SafeText(phrase), match =>
                "<nobr><space=0.22em><link=\"key\"><color=#EAB86B>" + DarkFantasy.UI.ControlBindings.HintLabel(match.Groups[1].Value.Trim())
                + "</color></link><space=0.22em></nobr>");
        }

        private void EnsureBacklight()
        {
            if (backlightMesh != null || letteringMaterial == null || textMaterial != null) return;
            var shader = Resources.Load<Shader>(BacklightResource);
            if (shader == null) return;

            var halo = new GameObject("World hint backlight");
            halo.transform.SetParent(tmp.transform, false);
            // Transparent render order puts the light behind the glyphs. A small local offset also keeps it against real scene depth.
            halo.transform.localPosition = new Vector3(0f, 0f, .018f);
            backlightMesh = new Mesh { name = "Hint line glow" };
            backlightMesh.MarkDynamic();
            halo.AddComponent<MeshFilter>().sharedMesh = backlightMesh;
            var renderer = halo.AddComponent<MeshRenderer>();
            backlightMaterial = new Material(shader) { name = "World hint backlight" };
            renderer.sharedMaterial = backlightMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            tmp.ForceMeshUpdate(true);
            UpdateBacklightMesh();
        }

        private void UpdateBacklightMesh()
        {
            var info = tmp.textInfo;
            var vertices = new List<Vector3>(info.lineCount * 4);
            var uvs = new List<Vector2>(info.lineCount * 4);
            var triangles = new List<int>(info.lineCount * 6);
            for (int i = 0; i < info.lineCount; i++)
            {
                var line = info.lineInfo[i];
                if (line.visibleCharacterCount == 0) continue;
                var min = line.lineExtents.min;
                var max = line.lineExtents.max;
                float height = max.y - min.y;
                if (height <= 0f || max.x <= min.x) continue;

                float middle = (min.y + max.y) * .5f;
                float halfHeight = height * 1.12f;
                float horizontalPadding = height * .55f;
                float left = min.x - horizontalPadding, right = max.x + horizontalPadding;
                int first = vertices.Count;
                vertices.Add(new Vector3(left, middle - halfHeight));
                vertices.Add(new Vector3(right, middle - halfHeight));
                vertices.Add(new Vector3(right, middle + halfHeight));
                vertices.Add(new Vector3(left, middle + halfHeight));
                uvs.Add(Vector2.zero);
                uvs.Add(Vector2.right);
                uvs.Add(Vector2.one);
                uvs.Add(Vector2.up);
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
            }

            backlightMesh.Clear();
            backlightMesh.SetVertices(vertices);
            backlightMesh.SetUVs(0, uvs);
            backlightMesh.SetTriangles(triangles, 0);
        }

        private Vector2 RenderedSize()
        {
            var b = tmp.textBounds.size;
            return new Vector2(b.x, b.y);
        }

        private bool IsTooLarge()
        {
            var size = RenderedSize();
            return size.y > maxHeightMeters + .001f || (tmp.textInfo.linkCount > 0 && size.x > widthMeters + .01f);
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
            main.startColor = new Color(.36f, .53f, .65f, .18f); main.maxParticles = 48; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -.02f;
            var emission = ashSystem.emission; emission.rateOverTime = 0f;
            var shape = ashSystem.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(widthMeters, Mathf.Min(maxHeightMeters, lineHeightMeters * 2f), .01f);
            var fade = ashSystem.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            ashMaterial = HintMaterials.Translucent(new Color(.4f, .57f, .68f, 1f));
            renderer.sharedMaterial = ashMaterial;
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
            if (phase == HintTextPhase.Appearing) EnsureBacklight();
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
            if(wanted && (Phase==HintTextPhase.Hidden || Time.unscaledTimeAsDouble>=nextBindingRefresh))
            {
                nextBindingRefresh=Time.unscaledTimeAsDouble+.5;
                string current=Current();
                if(tmp.text!=Present(current))ApplyText(current);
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
                if (keycapMaterial != null) keycapMaterial.SetFloat("_Opacity", c.a);
                if (backlightMaterial != null) backlightMaterial.SetFloat("_Opacity", c.a);
            }
        }

        private void LateUpdate()
        {
            if (Phase == HintTextPhase.Hidden || tmp == null) return;
            if (ApplyGlyphOffsets(tmp.textInfo, Time.unscaledTime, true))
                tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);

            if (anchor != HintTextAnchor.Floating) return;
            var cam = HintView.LocalCamera;
            if (cam == null) return;
            Vector3 away = transform.position - cam.transform.position;
            if (yawOnly) away.y = 0f;
            if (away.sqrMagnitude < 1e-6f) return;
            // Readable text faces the camera with its back direction pointing at it: look away from the camera.
            transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        private void OnPreRenderText(TMP_TextInfo info)
        {
            // TMP can rebuild the label after LateUpdate when the words, font or fade change.
            ApplyGlyphOffsets(info, Time.unscaledTime, Phase != HintTextPhase.Hidden);
        }

        private bool ApplyGlyphOffsets(TMP_TextInfo info, float seconds, bool animate)
        {
            float amplitude = worldStyle != null ? worldStyle.GlyphDriftPerPoint : HintWorldStyle.DefaultGlyphDrift;
            bool moved = false;
            int keyIndex = 0;
            for (int i = 0; i < info.characterCount; i++)
            {
                ref var glyph = ref info.characterInfo[i];
                if (!glyph.isVisible) continue;

                while (keyIndex < info.linkCount && i >= info.linkInfo[keyIndex].linkTextfirstCharacterIndex + info.linkInfo[keyIndex].linkTextLength)
                    keyIndex++;
                bool isKey = keyIndex < info.linkCount && i >= info.linkInfo[keyIndex].linkTextfirstCharacterIndex;
                if (!isKey && !animate) continue;
                float speed = 1.2f + (i % 3) * .13f;
                var offset = isKey
                    ? (i < keycapOffsets.Length ? keycapOffsets[i] : Vector3.zero)
                    : Vector3.up * (amplitude * glyph.pointSize * Mathf.Sin(seconds * speed + i * 1.15f));
                var vertices = info.meshInfo[glyph.materialReferenceIndex].vertices;
                int first = glyph.vertexIndex;
                // TMP's laid-out corners stay at rest, so each glyph moves as a whole without drift accumulating.
                vertices[first] = glyph.vertex_BL.position + offset;
                vertices[first + 1] = glyph.vertex_TL.position + offset;
                vertices[first + 2] = glyph.vertex_TR.position + offset;
                vertices[first + 3] = glyph.vertex_BR.position + offset;
                moved = true;
            }
            return moved;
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

        /// <summary>Editor captures: draws the phrase fully with the same world material used in Play Mode.</summary>
        public void ShowForCapture(string phrase)
        {
            EnsureBuilt();
            ApplyText(phrase);
            tmp.gameObject.SetActive(true);
            tmp.color = color;
            EnsureBacklight();
            if (backlightMaterial != null) backlightMaterial.SetFloat("_Opacity", color.a);
            if (keycapMaterial != null) keycapMaterial.SetFloat("_Opacity", color.a);
        }

        public void Configure(string phrase, float width, float maxHeight, float lineHeight)
        {
            text = phrase; widthMeters = Mathf.Max(.2f, width); maxHeightMeters = Mathf.Max(.1f, maxHeight); lineHeightMeters = Mathf.Max(.03f, lineHeight);
            if (built) ApplyText(Current());
        }

        /// <summary>Checks the glyph coverage of the configured phrase against the font chain. Used by the editor validator.</summary>
        public bool ValidateGlyphs(out string report)
        {
            HintFontProvider.Resolve(fontSlot, KeyMarkup.Replace(SafeText(text ?? string.Empty), "$1"), out var missing);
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

        private void OnDestroy()
        {
            if (Application.isPlaying)
            {
                if (letteringMaterial != null) Destroy(letteringMaterial);
                if (ashMaterial != null) Destroy(ashMaterial);
                if (backlightMaterial != null) Destroy(backlightMaterial);
                if (backlightMesh != null) Destroy(backlightMesh);
                if (keycapMaterial != null) Destroy(keycapMaterial);
                if (keycapMesh != null) Destroy(keycapMesh);
            }
            else
            {
                if (letteringMaterial != null) DestroyImmediate(letteringMaterial);
                if (ashMaterial != null) DestroyImmediate(ashMaterial);
                if (backlightMaterial != null) DestroyImmediate(backlightMaterial);
                if (backlightMesh != null) DestroyImmediate(backlightMesh);
                if (keycapMaterial != null) DestroyImmediate(keycapMaterial);
                if (keycapMesh != null) DestroyImmediate(keycapMesh);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = anchor == HintTextAnchor.Surface ? new Color(.9f, .85f, .5f) : new Color(.5f, .85f, .9f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(widthMeters, maxHeightMeters, .02f));
        }
    }
}
