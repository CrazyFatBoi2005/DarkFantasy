using UnityEngine;
namespace UHPA.Locomotion
{
    [CreateAssetMenu(menuName = "UHPA/Humanoid Gait Profile")]
    public sealed class HumanoidGaitProfile : ScriptableObject
    {
        [SerializeField, Range(.001f, .5f), Tooltip("Swing clearance as fraction of this leg's full reach.")] private float footLiftFraction = .08f;
        [SerializeField, Range(.01f, .5f)] private float stepTriggerFraction = .16f;
        [SerializeField, Range(.01f, .75f)] private float stepLeadFraction = .24f;
        [SerializeField, Range(.05f, 1)] private float walkSwingSeconds = .24f;
        [SerializeField, Range(.05f, 1)] private float runSwingSeconds = .16f;
        [SerializeField, Range(0, .4f)] private float pelvisRestLowerFraction = .04f;
        [SerializeField, Range(0, .4f)] private float maxPelvisDropFraction = .2f;
        [SerializeField, Range(0, 25)] private float torsoLeanDegrees = 6;
        [SerializeField, Range(0, .5f)] private float armSwingFraction = .16f;
        [SerializeField, Range(1, 90)] private float turnStepDegrees = 25;
        [SerializeField, Range(.001f, .1f)] private float settleFraction = .015f;
        [SerializeField, Range(.5f, 1)] private float runFlightStartPhase = .65f;
        [SerializeField, Range(.01f, 1)] private float speedResponseSeconds = .12f;
        public GaitSettings Capture() => new GaitSettings(footLiftFraction, stepTriggerFraction, stepLeadFraction, walkSwingSeconds, runSwingSeconds, pelvisRestLowerFraction, maxPelvisDropFraction, torsoLeanDegrees, armSwingFraction, turnStepDegrees, settleFraction, runFlightStartPhase, speedResponseSeconds);
    }
    public readonly struct GaitSettings
    {
        public float FootLiftFraction { get; }
        public float StepTriggerFraction { get; }
        public float StepLeadFraction { get; }
        public float WalkSwingSeconds { get; }
        public float RunSwingSeconds { get; }
        public float PelvisRestLowerFraction { get; }
        public float MaxPelvisDropFraction { get; }
        public float TorsoLeanDegrees { get; }
        public float ArmSwingFraction { get; }
        public float TurnStepDegrees { get; }
        public float SettleFraction { get; }
        public float RunFlightStartPhase { get; }
        public float SpeedResponseSeconds { get; }
        public static GaitSettings Neutral => new GaitSettings(.08f, .16f, .24f, .24f, .16f, .04f, .2f, 6, .16f, 25, .015f, .65f, .12f);
        internal GaitSettings(float lift, float trigger, float lead, float walkSeconds, float runSeconds, float lower, float maxDrop, float lean, float arms, float turn, float settle, float flight, float response)
        {
            FootLiftFraction = GaitMath.Range(lift, .001f, .5f, nameof(lift));
            StepTriggerFraction = GaitMath.Range(trigger, .01f, .5f, nameof(trigger));
            StepLeadFraction = GaitMath.Range(lead, .01f, .75f, nameof(lead));
            WalkSwingSeconds = GaitMath.Range(walkSeconds, .05f, 1, nameof(walkSeconds));
            RunSwingSeconds = GaitMath.Range(runSeconds, .05f, 1, nameof(runSeconds));
            MaxPelvisDropFraction = GaitMath.Range(maxDrop, 0, .4f, nameof(maxDrop));
            PelvisRestLowerFraction = GaitMath.Range(lower, 0, maxDrop, nameof(lower));
            TorsoLeanDegrees = GaitMath.Range(lean, 0, 25, nameof(lean));
            ArmSwingFraction = GaitMath.Range(arms, 0, .5f, nameof(arms));
            TurnStepDegrees = GaitMath.Range(turn, 1, 90, nameof(turn));
            SettleFraction = GaitMath.Range(settle, .001f, trigger, nameof(settle));
            RunFlightStartPhase = GaitMath.Range(flight, .5f, 1, nameof(flight));
            SpeedResponseSeconds = GaitMath.Range(response, .01f, 1, nameof(response));
        }
    }
}
