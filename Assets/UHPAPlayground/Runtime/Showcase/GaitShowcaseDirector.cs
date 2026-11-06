using System;
using TMPro;
using UHPA.Anatomy;
using UHPA.Gait;
using UHPA.Locomotion;
using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>Owns the 24 independent actors and the small, camera-facing review surface.</summary>
    public sealed class GaitShowcaseDirector : MonoBehaviour
    {
        [SerializeField] private DamageRiskMatrix fixtures;
        [SerializeField] private UHPAGaitProfile gaitProfile;
        [SerializeField] private Font labelFont;
        private TMP_FontAsset runtimeFont;
        private Transform[] labels;
        private Camera view;
        private bool initialized;
        public bool ManualStepping { get; set; }
        public GaitShowcaseLoop[] Bodies { get; private set; } = Array.Empty<GaitShowcaseLoop>();
        public float StationSpacing { get; private set; }
        public Vector3 OverviewCenter => transform.position;
        private static readonly string[] Titles =
        {
            "Ходьба по кругу", "Бег по кругу", "Старт – стоп", "Разворот на месте",
            "Вперёд – назад", "Боком", "Разгон", "Покой"
        };
        private static readonly string[] Names = { "GloomSprout", "зомби", "манекен" };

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
                runtimeFont.TryAddCharacters("0123456789 ·–" + string.Join("", Titles) + string.Join("", Names), out _);
            }
            Bodies = new GaitShowcaseLoop[24];
            labels = new Transform[32];
            for (int station = 0; station < 8; station++)
            {
                var center = OverviewCenter + new Vector3((station % 4 - 1.5f) * StationSpacing, 0, (station / 4 - .5f) * StationSpacing);
                labels[station] = CreateLabel((station + 1) + " · " + Titles[station], center + new Vector3(0, h * 2.2f, -StationSpacing * .4f), h * .7f, Color.white, null);
                for (int body = 0; body < 3; body++)
                {
                    var fixture = fixtures.Fixtures[body];
                    var origin = center + Vector3.right * ((body - 1) * lane) + Vector3.up * .01f;
                    // Parent at instantiation time so even additive tests own every spawned object.
                    var actor = fixture.Prefab != null ? Instantiate(fixture.Prefab, transform) : new GameObject("Missing lab fixture");
                    actor.transform.SetParent(transform, true);
                    actor.name = (station + 1) + " · " + Names[body];
                    actor.transform.SetPositionAndRotation(origin, Quaternion.identity);
                    var loop = actor.AddComponent<GaitShowcaseLoop>();
                    Bodies[station * 3 + body] = loop;
                    loop.Initialize(fixture, gaitProfile, station, body, Titles[station], Names[body], center, StationSpacing * .5f, origin);
                    string caption = loop.IsBound ? Names[body] : Names[body] + "\n" + loop.Failure;
                    labels[8 + station * 3 + body] = CreateLabel(caption, actor.transform.position + Vector3.up * (loop.IsBound ? loop.BodyHeight * 1.25f : h), h * .28f, loop.IsBound ? new Color(.8f,.88f,1) : Color.red, actor.transform);
                }
            }
            for (int i = 0; i < Bodies.Length; i++)
                for (int j = 0; j < i; j++) Bodies[i].IgnoreCollisionWith(Bodies[j]);
            UnityEngine.Physics.SyncTransforms();
            view = GetComponentInChildren<Camera>();
        }
        private Transform CreateLabel(string text, Vector3 position, float size, Color color, Transform parent)
        {
            var label = new GameObject("Showcase label").AddComponent<TextMeshPro>();
            label.transform.SetParent(parent == null ? transform : parent, true);
            label.transform.position = position;
            if (runtimeFont != null) label.font = runtimeFont;
            label.text = text; label.fontSize = size * 10;
            label.color = color; label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(StationSpacing * .9f, size * 5);
            label.textWrappingMode = TextWrappingModes.Normal;
            return label.transform;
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
            var rotation = view.transform.rotation;
            for (int i = 0; i < labels.Length; i++) labels[i].rotation = rotation;
        }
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
