using System;
using UHPA.Gait;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    // Transport value shared by the inspector, browser draft and runtime. Never contains scene references.
    [Serializable]
    public struct WatcherGaitStyle
    {
        [Range(.65f, 1.25f)] public float stride;
        [Range(.015f, .18f)] public float lift;
        [Range(.5f, .8f)] public float contact;
        [Range(.01f,.4f)] public float heelRollEnd;
        [Range(.5f,.99f)] public float toeRollStart;
        [Range(120,720)] public float kneeExtensionSpeed;
        [Range(0, .06f)] public float bob;
        [Range(0, .4f)] public float sway;
        [Range(0, 12)] public float twist;
        [Range(0, 15)] public float lean;
        [Range(0, 45)] public float arms;
        [Range(5, 65)] public float elbow;
        [Range(-.3f, .3f)] public float asymmetry;
        [Range(-8, 8)] public float shoulderTilt;
        [Range(.04f, .4f)] public float headLag;
        [Range(0, .15f)] public float headTravel;

        public static WatcherGaitStyle Default => new WatcherGaitStyle {
            stride=.85f, lift=.055f, contact=.66f, heelRollEnd=.35f, toeRollStart=.55f, kneeExtensionSpeed=300, bob=.015f, sway=.12f, twist=5f,
            lean=5f, arms=12f, elbow=22f, asymmetry=.12f, shoulderTilt=2f, headLag=.18f, headTravel=.08f };

        public static WatcherGaitStyle Sanitize(WatcherGaitStyle v)
        {
            var d=Default;
            v.stride=Safe(v.stride,.65f,1.25f,d.stride); v.lift=Safe(v.lift,.015f,.18f,d.lift);
            v.contact=Safe(v.contact,.5f,.8f,d.contact);
            v.kneeExtensionSpeed=v.kneeExtensionSpeed<=0?d.kneeExtensionSpeed:Safe(v.kneeExtensionSpeed,120,720,d.kneeExtensionSpeed);
            v.heelRollEnd=v.heelRollEnd<=0?d.heelRollEnd:Safe(v.heelRollEnd,.01f,.4f,d.heelRollEnd);
            v.toeRollStart=v.toeRollStart<=0?d.toeRollStart:Safe(v.toeRollStart,.5f,.99f,d.toeRollStart); v.bob=Safe(v.bob,0,.06f,d.bob);
            v.sway=Safe(v.sway,0,.4f,d.sway); v.twist=Safe(v.twist,0,12,d.twist);
            v.lean=Safe(v.lean,0,15,d.lean); v.arms=Safe(v.arms,0,45,d.arms);
            v.elbow=Safe(v.elbow,5,65,d.elbow); v.asymmetry=Safe(v.asymmetry,-.3f,.3f,d.asymmetry);
            v.shoulderTilt=Safe(v.shoulderTilt,-8,8,d.shoulderTilt);
            v.headLag=Safe(v.headLag,.04f,.4f,d.headLag); v.headTravel=Safe(v.headTravel,0,.15f,d.headTravel);
            return v;
        }
        private static float Safe(float v,float min,float max,float fallback)
            => float.IsNaN(v)||float.IsInfinity(v)?fallback:Mathf.Clamp(v,min,max);

        public UHPAGaitSettings ToSettings()
        {
            var v=Sanitize(this); var s=UHPAGaitSettings.Default;
            s.StrideCoefficient*=v.stride;
            s.WalkFrequencyMax=1.8f; s.RunFrequencyMax=3f;
            s.HeelRollEnd=v.heelRollEnd; s.ToeRollStart=v.toeRollStart;
            s.FootLiftFraction=v.lift; s.WalkDutySlow=v.contact; s.WalkDutyFast=Mathf.Max(.5f,v.contact-.08f);
            s.WalkBobFraction=v.bob; s.RunBobFraction=v.bob*1.5f;
            s.LateralSwayWidthFraction=v.sway; s.PelvisYawDegrees=v.twist;
            s.WalkLeanDegrees=v.lean; s.RunLeanMinDegrees=v.lean+3; s.RunLeanMaxDegrees=v.lean+6;
            s.WalkArmDegrees=v.arms; s.RunArmDegrees=v.arms*1.5f;
            s.WalkElbowDegrees=v.elbow; s.RunElbowDegrees=Mathf.Min(110,v.elbow+30);
            // Keep the clip and the capsule on the same short takeoff window.
            s.JumpTakeoffSeconds=1f/30f;
            UHPAGaitValidation.Validate(ref s);
            return s;
        }
    }

    [CreateAssetMenu(menuName="Dark Fantasy/Watcher gait profile")]
    public sealed class WatcherGaitProfile : ScriptableObject
    {
        [SerializeField] private WatcherGaitStyle style=WatcherGaitStyle.Default;
        public WatcherGaitStyle Style => WatcherGaitStyle.Sanitize(style);
        public int Revision { get; private set; }
        public void SetStyle(WatcherGaitStyle value) { style=WatcherGaitStyle.Sanitize(value); Revision++; }
        private void OnValidate() { style=WatcherGaitStyle.Sanitize(style); Revision++; }
    }
}
