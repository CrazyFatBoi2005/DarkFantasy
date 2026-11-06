using UnityEngine;
namespace UHPA.Diagnostics
{
    [CreateAssetMenu(menuName = "UHPA/Quality Limits")]
    public sealed class RigQualityLimits : ScriptableObject
    {
        [SerializeField] private int version = 1;
        [SerializeField, Tooltip("Fraction of segment length; frozen before acceptance runs.")] private float relativeSegmentError = .001f;
        [SerializeField, Tooltip("Fraction of body height.")] private float relativeContactError = .015f;
        [SerializeField, Tooltip("Fraction of body height.")] private float relativePenetration = .01f;
        [SerializeField, Tooltip("Maximum root discontinuity as fraction of body height.")] private float relativeRootJump = .025f;
        [SerializeField, Tooltip("Maximum view discontinuity as fraction of body height.")] private float relativeCameraJump = .025f;
        public int Version => version;
        public float RelativeSegmentError => relativeSegmentError;
        public float RelativeContactError => relativeContactError;
        public float RelativePenetration => relativePenetration;
        public float RelativeRootJump => relativeRootJump;
        public float RelativeCameraJump => relativeCameraJump;
        public string Signature => Hash128.Compute(JsonUtility.ToJson(this)).ToString();
        public RigQualitySnapshot Capture() => new RigQualitySnapshot(this);
    }

    public readonly struct RigQualitySnapshot
    {
        public int Version
        {
            get;
        }
        public string Signature
        {
            get;
        }
        public float RelativeSegmentError
        {
            get;
        }
        public float RelativeContactError
        {
            get;
        }
        public float RelativePenetration
        {
            get;
        }
        public float RelativeRootJump
        {
            get;
        }
        public float RelativeCameraJump
        {
            get;
        }
        public RigQualitySnapshot(RigQualityLimits source)
        {
            Version = source.Version;
            Signature = source.Signature;
            RelativeSegmentError = source.RelativeSegmentError;
            RelativeContactError = source.RelativeContactError;
            RelativePenetration = source.RelativePenetration;
            RelativeRootJump = source.RelativeRootJump;
            RelativeCameraJump = source.RelativeCameraJump;
        }
        public static RigQualitySnapshot Default
        {
            get
            {
                var temporary = ScriptableObject.CreateInstance<RigQualityLimits>();
                try
                {
                    return temporary.Capture();
                }
                finally
                {
                    if (Application.isPlaying)
                        Object.Destroy(temporary);
                    else
                        Object.DestroyImmediate(temporary);
                }
            }
        }
    }
}
