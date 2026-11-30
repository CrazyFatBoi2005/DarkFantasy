using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public enum CargoCreaturePose : byte
    {
        CagedIdle, CagedVariation, Inspect, ReleaseReady, Walk, Turn, PenIdle, PenVariation, Carried,
        InspectionReply, NightReveal, Trot
    }

    /// <summary>Presents the supplied cargo state on the prefab rig.</summary>
    [DisallowMultipleComponent]
    public sealed partial class ConveyorCreaturePresentation : MonoBehaviour
    {
        public const float CanineWalkClipSpeed = .576f; // 0.48 m in 20 frames at 24 fps
        public const float CanineTrotClipSpeed = .96f;  // 0.64 m in 16 frames at 24 fps
        public const float ReleaseReadySeconds = .625f;
        public const float InspectionSeconds = 1.75f;
        public const float InspectionReplySeconds = 1.75f;
        public const float NightRevealSeconds = .875f;
        public const float PenVariationSeconds = 2.75f;
        public const string WalkRateParameter = "WalkRate";

        private const float CrossfadeSeconds = .09f;
        private static readonly int WalkRate = Animator.StringToHash(WalkRateParameter);
        private static readonly string[] StateNames =
        {
            "Idle", "IdleVariation", "Inspect", "ReleaseReady", "Walk", "Turn", "PenIdle", "PenVariation",
            "Carried", "InspectionReply", "NightReveal", "Trot"
        };
        private static readonly int[] StateHashes = Array.ConvertAll(StateNames, name => Animator.StringToHash("Base Layer." + name));

        [SerializeField] private Animator animator;
        [SerializeField] private CargoCreatureSpecies species;
        [SerializeField] private NightCargoSheepEyes sheepEyes;
        [SerializeField, Min(.05f)] private float walkClipSpeed = .3f;
        [SerializeField, Min(.05f)] private float preferredWalkSpeed = .45f;

        private readonly Dictionary<string, float> clipLengths = new();
        private CargoCreaturePose current;
        private float previousAge;
        private int currentRevision;
        private bool presenting;
        private bool adjustableWalk;

        public float PreferredWalkSpeed => preferredWalkSpeed;

        public void Configure(Animator rig, float walkMetersPerSecond, float preferredMetersPerSecond, NightCargoSheepEyes eyes = null,
            CargoCreatureSpecies creatureSpecies = CargoCreatureSpecies.Owlbear)
        {
            species = creatureSpecies;
            animator = rig;
            walkClipSpeed = walkMetersPerSecond;
            preferredWalkSpeed = preferredMetersPerSecond;
            sheepEyes = eyes;
        }

        private void Awake()
        {
            if (!animator || !animator.runtimeAnimatorController) return;
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
                clipLengths[clip.name] = clip.length;
            foreach (var parameter in animator.parameters)
                if (parameter.nameHash == WalkRate && parameter.type == AnimatorControllerParameterType.Float)
                    adjustableWalk = true;
        }

        private void OnDisable() => presenting = false;

        public void Present(CargoCreaturePose pose, float elapsedSeconds = 0f, float metersPerSecond = 0f,
            Vector3? inspectorPosition = null, int revision = 0)
        {
            float age = Mathf.Max(0, elapsedSeconds);
            if (sheepEyes != null)
                sheepEyes.Present(pose, age, inspectorPosition, revision);
            PresentAnimation(pose, age, metersPerSecond, revision);
        }

        private void PresentAnimation(CargoCreaturePose pose, float age, float metersPerSecond, int revision)
        {
            int index = (int)pose;
            if (!isActiveAndEnabled || !animator || !animator.runtimeAnimatorController || index >= StateNames.Length)
                return;

            float rate = 1f;
            if (metersPerSecond > 0f && pose is CargoCreaturePose.Walk or CargoCreaturePose.Trot)
            {
                float clipSpeed = pose == CargoCreaturePose.Trot ? CanineTrotClipSpeed : walkClipSpeed;
                rate = Mathf.Clamp(metersPerSecond / Mathf.Max(.05f, clipSpeed * strideScale), .15f, 3.1f);
            }
            if (adjustableWalk)
                animator.SetFloat(WalkRate, rate);

            bool rewind = previousAge - age > .12f;
            bool change = samplingCageStride || !presenting || pose != current || revision != currentRevision || rewind;
            samplingCageStride = false;
            previousAge = age;
            if (!change) return;

            bool entering = !presenting || revision != currentRevision;
            presenting = true;
            current = pose;
            currentRevision = revision;

            int state = StateHashes[index];
            if (!animator.HasState(0, state))
            {
                index = Fallback(pose);
                state = StateHashes[index];
                if (!animator.HasState(0, state)) return;
            }

            float offset = age * rate;
            if (clipLengths.TryGetValue(StateNames[index], out float length) && length > 0f)
                offset = IsLoop((CargoCreaturePose)index) ? Mathf.Repeat(offset, length) : Mathf.Min(offset, length);
            animator.CrossFadeInFixedTime(state, entering && age > CrossfadeSeconds ? 0f : CrossfadeSeconds, 0, offset);
        }

        private static bool IsLoop(CargoCreaturePose pose) => pose is CargoCreaturePose.CagedIdle or CargoCreaturePose.Walk
            or CargoCreaturePose.Trot or CargoCreaturePose.Turn or CargoCreaturePose.PenIdle or CargoCreaturePose.Carried;

        private static int Fallback(CargoCreaturePose pose) => pose == CargoCreaturePose.Trot ? (int)CargoCreaturePose.Walk : (int)(pose is CargoCreaturePose.Inspect or
            CargoCreaturePose.InspectionReply or CargoCreaturePose.NightReveal or CargoCreaturePose.PenVariation
            ? CargoCreaturePose.CagedVariation : CargoCreaturePose.CagedIdle);
    }
}
