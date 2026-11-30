using DarkFantasy.Cadence;
using DarkFantasy.Tests;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(120)]
    public sealed class NightCargoSheepEyes : MonoBehaviour
    {
        [SerializeField] private Renderer coat;
        [SerializeField] private Material nightCoat;
        [SerializeField] private Renderer[] eyes;
        [SerializeField] private Animator animator;
        [SerializeField] private SheepWanderAgent wander;

        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");
        private const float EyeWidth = .5f;
        private const float PoseHeight = .25f;
        private const float Texel = 1f / 64f;
        private const float PauseBetweenBlinks = 5.7f;
        private const float BlinkSeconds = .14f;
        private MaterialPropertyBlock properties;
        private float phase;
        private int displayedPose = -1;
        private bool visible;
        private bool visibilityInitialized;
        private int previousTick;
        private bool revealed;
        private bool inspecting;
        private bool revealBlink;
        private Vector3? inspector;
        private int currentRevision;

        public void Present(CargoCreaturePose pose, float age, Vector3? inspectorPosition, int revision)
        {
            bool inCage = pose is CargoCreaturePose.CagedIdle or CargoCreaturePose.CagedVariation;
            if (inCage && currentRevision != revision) revealed = false;
            currentRevision = revision;
            inspecting = pose == CargoCreaturePose.Inspect;
            revealBlink = inspecting && !revealed && age >= .25f && age < .5f;
            if (inspecting && age >= .5f || pose == CargoCreaturePose.Carried) revealed = true;
            inspector = inspecting ? inspectorPosition : null;
        }

        public void Configure(Renderer body, Material bodyMaterial, Renderer[] eyeSurfaces, Animator motion, SheepWanderAgent agent)
        {
            coat = body;
            nightCoat = bodyMaterial;
            eyes = eyeSurfaces;
            animator = motion;
            wander = agent;
        }

        private void OnEnable()
        {
            phase = Mathf.Repeat(Time.time * .137f + 1.4f, PauseBetweenBlinks);
            displayedPose = -1;
            visibilityInitialized = false;
            previousTick = int.MinValue;
            revealed = inspecting = revealBlink = false;
            inspector = null;
            properties ??= new MaterialPropertyBlock();
            // Wander's Awake can freeze the Animator even on a disabled instance.
            if (animator && wander && !wander.enabled) animator.speed = 1;
            RefreshEyes();
        }

        private void LateUpdate()
        {
            // This cargo is posed by sorting, not by the surface habitat's walk/rest timer.
            if (animator && wander && !wander.enabled && animator.speed == 0) animator.speed = 1;
            phase += Time.deltaTime;
            RefreshEyes();
        }

        private void RefreshEyes()
        {
            if (eyes == null) return;
            // The existing extraction path calls SheepWanderAgent.SetEyes with the ordinary coat.
            // In that case disappear completely; do not put the special material back.
            bool useHumanEyes = (revealed || revealBlink) && coat && nightCoat && coat.sharedMaterial == nightCoat;
            if (!visibilityInitialized || visible != useHumanEyes)
            {
                visibilityInitialized = true;
                visible = useHumanEyes;
                previousTick = int.MinValue;
                foreach (var eye in eyes) if (eye) eye.enabled = visible;
            }

            if (!useHumanEyes) return;

            int tick = Mathf.FloorToInt(phase * CharacterPoseCadence.Fps);
            if (tick == previousTick) return;
            previousTick = tick;
            float poseTime = (float)tick / CharacterPoseCadence.Fps;
            float blink = Mathf.Repeat(poseTime, PauseBetweenBlinks);
            int pose = revealBlink || !inspecting && blink < BlinkSeconds ? 3 : 0;
            if (pose == 0 && inspector.HasValue)
            {
                var toInspector = transform.InverseTransformDirection(inspector.Value - transform.position).normalized;
                // The original eye surfaces' U axes run opposite to the Unity root's right axis.
                if (toInspector.x > .19f) pose = 2;
                else if (toInspector.x < -.19f) pose = 1;
            }
            if (displayedPose == pose) return;
            for (int i = 0; i < eyes.Length; i++)
            {
                if (!eyes[i]) continue;
                eyes[i].GetPropertyBlock(properties);
                properties.SetVector(BaseMapSt, new Vector4(EyeWidth - Texel, PoseHeight - Texel,
                    i * EyeWidth + .5f * Texel, pose * PoseHeight + .5f * Texel));
                eyes[i].SetPropertyBlock(properties);
            }
            displayedPose = pose;
        }
    }
}
