using System;
using UHPA.Contacts.Batched;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UHPA.Playground.Performance
{
    [DefaultExecutionOrder(-100)]
    public sealed class PerformanceBenchDirector : MonoBehaviour
    {
        private static readonly ProfilerMarker FrameMarker = new ProfilerMarker("UHPA.Bench.Step");
        [SerializeField] private DamageRiskMatrix fixtures;
        [SerializeField] private UHPAGaitProfile gaitProfile;
        [SerializeField] private HumanoidGaitProfile legacyProfile;
        [SerializeField] private PerformancePipeline pipeline;
        [SerializeField, Tooltip("Comparison uses legacy lab speeds for both pipelines; Target uses Froude speeds (new only). ")]
        private PerformanceSpeedMode speedMode;
        [SerializeField, Min(3)] private int bodyCount = 54;
        [SerializeField, Tooltip("Distance between circular lanes, metres; sized from the largest fixture.")]
        private float spacing = 20;
        private UHPASurfaceQueryBatch batch;
        public PerformanceBenchBody[] Bodies { get; private set; } = Array.Empty<PerformanceBenchBody>();
        public PerformancePipeline Pipeline => pipeline;
        public PerformanceSpeedMode SpeedMode => speedMode;
        public string SessionId => pipeline + (speedMode == PerformanceSpeedMode.Comparison ? "-comparison" : "-target");
        public float Spacing => spacing;
        public void Configure(DamageRiskMatrix matrix, UHPAGaitProfile gait, HumanoidGaitProfile oldGait,
            PerformancePipeline selected, int count, float laneSpacing)
        {
            fixtures = matrix; gaitProfile = gait; legacyProfile = oldGait;
            pipeline = selected; bodyCount = count; spacing = laneSpacing;
        }
        public void SelectPipeline(PerformancePipeline value) => pipeline = value;
        public void SelectSpeedMode(PerformanceSpeedMode value) => speedMode = value;
        private void Start() => Initialize();
        public void Initialize()
        {
            if (Bodies.Length != 0) return;
            if (pipeline == PerformancePipeline.Legacy && speedMode == PerformanceSpeedMode.Target)
                throw new InvalidOperationException("Target Froude speeds are only supported by the new pipeline.");
            if (fixtures == null || fixtures.Fixtures.Count != 3 || bodyCount < 3 || bodyCount % 3 != 0)
                throw new InvalidOperationException("Performance bench needs three fixtures and a multiple of three bodies.");
            if (pipeline == PerformancePipeline.New)
                batch = new UHPASurfaceQueryBatch(gameObject.scene.GetPhysicsScene(), bodyCount * 2);
            UnityEngine.Physics.SyncTransforms();
            Bodies = new PerformanceBenchBody[bodyCount];
            int half = (bodyCount + 1) / 2;
            int walking = Mathf.RoundToInt(bodyCount * .6f), running = Mathf.RoundToInt(bodyCount * .3f);
            for (int i = 0; i < bodyCount; i++)
            {
                var fixture = fixtures.Fixtures[i % 3];
                int lane = i % half;
                bool slope = i >= half;
                var surface = slope ? Quaternion.Euler(5, 0, 0) : Quaternion.identity;
                var area = new Vector3(slope ? spacing * 11 : 0, 0, 0);
                var origin = area + surface * new Vector3((lane % 9 - 4) * spacing, 0, (lane / 9 - 1) * spacing) + Vector3.up * .01f;
                var actor = Instantiate(fixture.Prefab, transform);
                actor.name = "Bench " + i + " " + fixture.Name;
                var body = actor.AddComponent<PerformanceBenchBody>(); Bodies[i] = body;
                // Spread modes over models and both surfaces, while keeping exact rounded totals.
                int rank = i * (bodyCount == 54 ? 17 : 2) % bodyCount;
                body.Initialize(fixture, gaitProfile, legacyProfile, fixtures, pipeline, origin, surface,
                    rank < walking ? 0 : rank < walking + running ? 1 : 2, i * 2.399963f, batch, speedMode);
            }
            for (int i = 0; i < Bodies.Length; i++)
                for (int j = 0; j < i; j++) Bodies[i].IgnoreCollisionWith(Bodies[j]);
            UnityEngine.Physics.SyncTransforms();
        }
        private void Update()
        {
            if (Bodies.Length == 0 || Time.deltaTime <= 0) return;
            using (FrameMarker.Auto())
            {
                float dt = Time.deltaTime;
                for (int i = 0; i < Bodies.Length; i++) Bodies[i].Move(dt);
                UnityEngine.Physics.SyncTransforms();
                if (batch != null)
                {
                    batch.Clear();
                    for (int i = 0; i < Bodies.Length; i++) Bodies[i].Collect(batch);
                    batch.Schedule(); batch.Complete();
                }
                for (int i = 0; i < Bodies.Length; i++) Bodies[i].Feed(batch, dt);
            }
        }
        public void VerifyEvaluation()
        {
            if (Bodies.Length != bodyCount) throw new InvalidOperationException("Incomplete bench population.");
            for (int i = 0; i < Bodies.Length; i++)
            {
                var body = Bodies[i];
                if (body == null || body.EvaluationCount < 1 || body.StepsEvaluated < 1)
                    throw new InvalidOperationException("Bench body did not evaluate: " + i);
                if (body.Character != null && body.Character.Diagnostics.NonFiniteInputCount != 0)
                    throw new InvalidOperationException("Bench animation rejected input: " + i);
            }
        }
        private void OnDestroy() { batch?.Dispose(); batch = null; }
    }
}
