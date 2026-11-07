using System;
using TMPro;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Locomotion;
using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>Owns the independent actors and the small, camera-facing review surface.</summary>
    // Apply label projection after the showcase camera settles in LateUpdate.
    [DefaultExecutionOrder(100)]
    public sealed class GaitShowcaseDirector : MonoBehaviour
    {
        [SerializeField] private DamageRiskMatrix fixtures;
        [SerializeField] private UHPAGaitProfile gaitProfile;
        [SerializeField] private Font labelFont;
        private TMP_FontAsset runtimeFont;
        private Label[] labels;
        [Header("World labels")]
        [SerializeField, Tooltip("Approximate text height in screen pixels before scale clamps.")]
        private float bodyLabelPixels = 18f;
        [SerializeField] private float stationLabelPixels = 24f;
        [SerializeField] private float minimumLabelScale = .015f;
        [SerializeField] private float maximumLabelScale = 3f;
        [SerializeField, Tooltip("Names are hidden inside this camera distance, in metres.")]
        private float bodyLabelHideDistance = 1.5f;
        [SerializeField, Tooltip("Titles are hidden inside this distance from the station centre.")]
        private float stationLabelHideDistance = 4f;
        [SerializeField] private float labelFadeRange = 1f;
        private struct Label
        {
            public TextMeshPro Text;
            public GaitShowcaseLoop Body;
            public Vector3 ProximityAnchor;
            public Color Color;
        }
        private Camera view;
        private bool initialized;
        public bool ManualStepping { get; set; }
        public GaitShowcaseLoop[] Bodies { get; private set; } = Array.Empty<GaitShowcaseLoop>();
        public float StationSpacing { get; private set; }
        public Vector3 OverviewCenter => transform.position;
        private static readonly string[] Titles =
        {
            "Ходьба по кругу", "Бег по кругу", "Старт – стоп", "Разворот на месте",
            "Вперёд – назад", "Боком", "Разгон", "Покой", "Ползание"
        };
        private static readonly string[] Names = { "Watcher", "зомби", "манекен" };

        public void Configure(DamageRiskMatrix matrix, UHPAGaitProfile profile)
        {
            fixtures = matrix; gaitProfile = profile;
            StationSpacing = MeasureSpacing(matrix);
        }
        public void ConfigureFont(Font font) => labelFont = font;

        private static void Measure(DamageRiskMatrix matrix, out float height, out float reach)
        {
            height = 1; reach = .5f;
            if (matrix == null) return;
            for (int i = 0; i < matrix.Fixtures.Count; i++)
            {
                var f = matrix.Fixtures[i];
                if (f.Prefab == null || f.Profile == null) continue;
                if (!RigBinder.TryBind(f.Prefab.transform.Find("Visual"), f.Profile, out var rig, out _)) continue;
                height = Mathf.Max(height, rig.Height);
                reach = Mathf.Max(reach, HumanoidMeasurements.Capture(rig).MinimumLegReach);
            }
        }
        public static float MeasureSpacing(DamageRiskMatrix matrix)
        {
            Measure(matrix, out var h, out var l);
            float walk = Mathf.Sqrt(.2f * 9.81f * l);
            float lane = Mathf.Max(2 * h, 2.5f * walk);
            float extent = lane + Mathf.Max(6 * l, 5.5f * walk) + h;
            return Mathf.Max(8, extent * 2 + h);
        }

        // Recompute serialized configuration before camera Start, regardless of script start order.
        private void Awake() => StationSpacing = MeasureSpacing(fixtures);
        private void Start() => Initialize();
        public void Initialize()
        {
            var tuning = GetComponent<GaitShowcaseTuning>();
            if (tuning == null) tuning = gameObject.AddComponent<GaitShowcaseTuning>();
            tuning.Bind(this, gaitProfile);
            GaitShowcaseLoop.RouteSpeedScale = 1f;
            GaitShowcaseLoop.StandingTurnSeconds = 1.25f;
            GaitShowcaseLoop.CrawlTurnSeconds = 5f;
            if (initialized) return;
            initialized = true;
            if (fixtures == null || fixtures.Fixtures.Count != 3)
                throw new InvalidOperationException("Gait Showcase requires the three lab fixtures.");
            Measure(fixtures, out var h, out var l);
            StationSpacing = MeasureSpacing(fixtures);
            float lane = Mathf.Max(2 * h, 2.5f * Mathf.Sqrt(.2f * 9.81f * l));
            if (labelFont != null)
            {
                runtimeFont = TMP_FontAsset.CreateFontAsset(labelFont);
                runtimeFont.TryAddCharacters("0123456789 ·– (предмет справа)" + string.Join("", Titles) + string.Join("", Names), out _);
            }
            Bodies = new GaitShowcaseLoop[30];
            labels = new Label[39];
            int actorIndex = 0;
            for (int station = 0; station < Titles.Length; station++)
            {
                var center = OverviewCenter + new Vector3((station % 4 - 1.5f) * StationSpacing, 0, (station / 4 - .5f) * StationSpacing);
                if (station == 8) CreateCrawlFloor(center);
                labels[station] = CreateLabel((station + 1) + " · " + Titles[station], center + Vector3.up * (h * 2.5f), Color.white, null, center);
                for (int body = 0; body < (station == 8 ? 6 : 3); body++)
                {
                    int model = body % 3;
                    bool rightHandItem = body >= 3;
                    string bodyName = Names[model] + (rightHandItem ? " (предмет справа)" : "");
                    var fixture = fixtures.Fixtures[model];
                    var origin = center + Vector3.right * ((model - 1) * lane) + Vector3.up * .01f;
                    if (station == 8) origin.z += (rightHandItem ? 1 : -1) * lane;
                    // Parent at instantiation time so even additive tests own every spawned object.
                    var actor = fixture.Prefab != null ? Instantiate(fixture.Prefab, transform) : new GameObject("Missing lab fixture");
                    actor.transform.SetParent(transform, true);
                    actor.name = (station + 1) + " · " + bodyName;
                    actor.transform.SetPositionAndRotation(origin, Quaternion.identity);
                    var loop = actor.AddComponent<GaitShowcaseLoop>();
                    Bodies[actorIndex] = loop;
                    loop.Initialize(fixture, gaitProfile, station, body, Titles[station], bodyName, center, StationSpacing * .5f, origin, rightHandItem);
                    string caption = loop.IsBound ? bodyName : bodyName + "\n" + loop.Failure;
                    labels[Titles.Length + actorIndex++] = CreateLabel(caption, loop.LabelPosition, loop.IsBound ? new Color(.8f,.88f,1) : Color.red, loop, origin);
                }
            }
            for (int i = 0; i < Bodies.Length; i++)
                for (int j = 0; j < i; j++) Bodies[i].IgnoreCollisionWith(Bodies[j]);
            UnityEngine.Physics.SyncTransforms();
            view = GetComponentInChildren<Camera>();
        }
        // The saved Phase A scene has only two rows of floor; keep it usable without rewriting the asset.
        private void CreateCrawlFloor(Vector3 center)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Crawl station floor";
            floor.transform.SetParent(transform, true);
            floor.transform.position = center + Vector3.down * .25f;
            floor.transform.localScale = new Vector3(StationSpacing, .5f, StationSpacing);
            var existing = transform.Find("Flat showcase floor");
            if (existing != null && existing.TryGetComponent<Renderer>(out var renderer))
                floor.GetComponent<Renderer>().sharedMaterial = renderer.sharedMaterial;
        }

        private Label CreateLabel(string text, Vector3 position, Color color, GaitShowcaseLoop body, Vector3 proximityAnchor)
        {
            var label = new GameObject("Showcase label").AddComponent<TextMeshPro>();
            label.transform.SetParent(transform, true);
            label.transform.position = position;
            if (runtimeFont != null) label.font = runtimeFont;
            label.text = text; label.fontSize = 10;
            label.color = color; label.alignment = TextAlignmentOptions.Bottom;
            label.isOverlay = false;
            label.rectTransform.pivot = new Vector2(.5f, 0);
            label.rectTransform.sizeDelta = new Vector2(32, 2);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            // Hide until the first camera update, including when Initialize is called by tests.
            label.renderer.enabled = false;
            return new Label { Text = label, Body = body, ProximityAnchor = proximityAnchor, Color = color };
        }
        private void Update() { if (!ManualStepping) Tick(Time.deltaTime); }
        public void Tick(float dt)
        {
            if (!initialized) Initialize();
            if (dt <= 0) return;
            for (int i = 0; i < Bodies.Length; i++) Bodies[i].Tick(dt);
        }
        private void LateUpdate()
        {
            if (view == null || labels == null) return;
            var cameraTransform = view.transform;
            var rotation = cameraTransform.rotation;
            var cameraPosition = cameraTransform.position;
            float worldHeight = view.orthographic ? 2 * view.orthographicSize
                : 2 * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float pixelFraction = worldHeight / Mathf.Max(1, view.pixelHeight);
            for (int i = 0; i < labels.Length; i++)
            {
                var label = labels[i];
                bool isBody = label.Body != null;
                var target = label.Text.transform;
                if (isBody) target.position = label.Body.LabelPosition;
                target.rotation = rotation;
                float depth = Vector3.Dot(target.position - cameraPosition, cameraTransform.forward);
                var anchor = isBody ? label.Body.LabelPosition : label.ProximityAnchor;
                float alpha = ResolveLabelAlpha(Vector3.Distance(cameraPosition, anchor),
                    isBody ? bodyLabelHideDistance : stationLabelHideDistance, labelFadeRange);
                label.Text.renderer.enabled = depth > view.nearClipPlane && alpha > 0;
                float scale = ResolveLabelScale(view.orthographic ? 1 : depth, pixelFraction,
                    isBody ? bodyLabelPixels : stationLabelPixels, minimumLabelScale, maximumLabelScale);
                target.localScale = Vector3.one * scale;
                var color = label.Color;
                color.a *= alpha;
                label.Text.color = color;
            }
        }
        public static float ResolveLabelScale(float depth, float worldHeightPerPixel, float pixels, float minimum, float maximum)
            => Mathf.Clamp(Mathf.Max(0, depth) * worldHeightPerPixel * pixels, minimum, maximum);

        public static float ResolveLabelAlpha(float distance, float hideDistance, float fadeRange)
            => Mathf.SmoothStep(0, 1, Mathf.Clamp01((distance - hideDistance) / Mathf.Max(.001f, fadeRange)));

        public void RestartLoops()
        {
            for (int i = 0; i < Bodies.Length; i++) Bodies[i].RestartLoop();
            for (int i = 0; i < Bodies.Length; i++)
                for (int j = 0; j < i; j++) Bodies[i].IgnoreCollisionWith(Bodies[j]);
            UnityEngine.Physics.SyncTransforms();
        }
        private void OnDestroy()
        {
            if (runtimeFont == null) return;
            if (runtimeFont.material != null) Destroy(runtimeFont.material);
            var atlases = runtimeFont.atlasTextures;
            for (int i = 0; i < atlases.Length; i++) if (atlases[i] != null) Destroy(atlases[i]);
            Destroy(runtimeFont);
        }
    }
}
