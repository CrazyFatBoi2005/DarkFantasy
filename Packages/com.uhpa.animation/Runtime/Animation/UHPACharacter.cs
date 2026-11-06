using System;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Locomotion;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace UHPA.Animation
{
    [DisallowMultipleComponent]
    public sealed class UHPACharacter : MonoBehaviour
    {
        private const float WeightTransitionSeconds = .15f;
        private static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("UHPA.Character.Update");

        [Header("Binding")]
        [SerializeField] private RigDefinition profile;
        [SerializeField] private Animator animator;
        [Tooltip("Optional allocation-free IUHPAMotionSource. Without one the baked standing pose is used.")]
        [SerializeField] private MonoBehaviour motionSourceBehaviour;
        [Header("Pose ownership")]
        [Range(0, 1)] [SerializeField] private float proceduralWeight = 1;

        private UHPARigData rig;
        private UHPABodyRuntime body;
        private UHPAAnimationGraph graph;
        private IUHPAMotionSource source;
        private IUHPAMotionSource referenceSource;
        private UHPAPoseInput input;
        private float currentWeight;
        private bool restoreAnimatorDisabled;
        private Avatar detachedHumanAvatar;

        public UHPAAnimationGraph Graph => graph;
        public UHPARigData RigData => rig;
        /// <summary>Disable when a controller calls Tick after moving the root each frame.</summary>
        public bool AutomaticUpdate { get; set; } = true;
        public UHPAJobDiagnostics Diagnostics => graph == null ? default : graph.Diagnostics;
        public float ProceduralWeight
        {
            get => proceduralWeight;
            set => proceduralWeight = math.isfinite(value) ? Mathf.Clamp01(value) : 0;
        }

        /// <summary>Configure an inactive instance before enabling it; binding always occurs in OnEnable.</summary>
        public void Initialize(RigDefinition definition) => profile = definition;
        public void SetMotionSource(IUHPAMotionSource motionSource) => source = motionSource ?? referenceSource;

        private void OnEnable()
        {
            try
            {
                if (!RigBinder.TryBind(transform, profile, out var binding, out var report))
                {
                    FailBinding("Rig binding failed: " + report);
                    return;
                }
                var measurements = HumanoidMeasurements.Capture(binding);
                rig = UHPARigDataRegistry.Acquire(measurements);
                body = new UHPABodyRuntime(rig);
                if (animator == null)
                    animator = GetComponent<Animator>();
                if (animator == null)
                {
                    animator = gameObject.AddComponent<Animator>();
                    animator.applyRootMotion = false;
                }
                // Script stream bindings target the generic hierarchy, including rigs without an Avatar/controller.
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // A disabled Animator never evaluates its graphs. Lab and legacy prefabs keep it disabled so the
                // old driver owns the pose; UHPA takes ownership here and restores the flag when released.
                restoreAnimatorDisabled = !animator.enabled;
                animator.enabled = true;
                // A humanoid Avatar makes Unity re-solve limb bones in muscle space and overwrite stream writes.
                // UHPA drives the generic hierarchy directly, so the human Avatar is detached while UHPA owns
                // the pose and restored on release (clip retargeting is a later, separate layer).
                if (animator.avatar != null && animator.avatar.isHuman)
                {
                    detachedHumanAvatar = animator.avatar;
                    animator.avatar = null;
                }
                referenceSource = new UHPAReferencePoseSource(rig);
                if (source == null)
                {
                    if (motionSourceBehaviour != null && !(motionSourceBehaviour is IUHPAMotionSource))
                    {
                        FailBinding("Motion source must implement IUHPAMotionSource.");
                        return;
                    }
                    source = motionSourceBehaviour != null ? (IUHPAMotionSource)motionSourceBehaviour : referenceSource;
                }
                currentWeight = math.isfinite(proceduralWeight) ? Mathf.Clamp01(proceduralWeight) : 0;
                graph = new UHPAAnimationGraph(animator, binding, rig);
                Tick(0);
                graph.Play();
            }
            catch (Exception exception)
            {
                FailBinding("Initialization failed: " + exception.Message);
            }
        }

        private void FailBinding(string message)
        {
            Debug.LogWarning("[UHPA] " + message, this);
            enabled = false;
            Release();
        }

        private void Update()
        {
            if (AutomaticUpdate) Tick(Time.deltaTime);
        }

        /// <summary>Main-thread input update, also used by manual deterministic graph drivers.</summary>
        public void Tick(float deltaTime)
        {
            using (UpdateMarker.Auto())
            {
                if (graph == null)
                    return;
                referenceSource.Fill(ref input, deltaTime);
                source.Fill(ref input, deltaTime);
                // Source cannot displace the character root or override ownership blending.
                input.RootPosition = transform.position;
                input.RootRotation = transform.rotation;
                float target = math.isfinite(proceduralWeight) ? Mathf.Clamp01(proceduralWeight) : 0;
                float dt = math.isfinite(deltaTime) ? Mathf.Max(0, deltaTime) : 0;
                currentWeight = Mathf.MoveTowards(currentWeight, target, dt / WeightTransitionSeconds);
                input.ProceduralWeight = currentWeight;
                graph.SetInput(input);
            }
        }

        private void OnDisable() => Release();
        private void Release()
        {
            graph?.Dispose();
            graph = null;
            if (detachedHumanAvatar != null && animator != null)
                animator.avatar = detachedHumanAvatar;
            detachedHumanAvatar = null;
            if (restoreAnimatorDisabled && animator != null)
                animator.enabled = false;
            restoreAnimatorDisabled = false;
            body?.Dispose();
            body = null;
            if (rig != null) UHPARigDataRegistry.Release(rig);
            rig = null;
            if (ReferenceEquals(source, referenceSource)) source = null;
            referenceSource = null;
        }
    }
}
