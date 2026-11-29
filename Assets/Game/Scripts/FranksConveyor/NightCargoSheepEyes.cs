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
        private const float PauseBetweenBlinks = 5.7f;
        private const float BlinkSeconds = .14f;
        private MaterialPropertyBlock properties;
        private float phase;
        private int displayedPose = -1;
        private bool visible;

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
            bool useHumanEyes = coat && nightCoat && coat.sharedMaterial == nightCoat;
            if (visible != useHumanEyes || displayedPose < 0)
            {
                visible = useHumanEyes;
                foreach (var eye in eyes) if (eye) eye.enabled = visible;
            }

            float blink = Mathf.Repeat(phase, PauseBetweenBlinks);
            float gaze = Mathf.Repeat(phase + .8f, 7.4f);
            int pose = blink < BlinkSeconds ? 3 : gaze is > 2.2f and < 3.7f ? 1 : gaze is > 5.1f and < 6.45f ? 2 : 0;
            if (displayedPose == pose) return;
            for (int i = 0; i < eyes.Length; i++)
            {
                if (!eyes[i]) continue;
                eyes[i].GetPropertyBlock(properties);
                properties.SetVector(BaseMapSt, new Vector4(EyeWidth, PoseHeight, i * EyeWidth, pose * PoseHeight));
                eyes[i].SetPropertyBlock(properties);
            }
            displayedPose = pose;
        }
    }
}
