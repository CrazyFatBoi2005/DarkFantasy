using System;
using System.Linq;
using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Locomotion
{
    /// <summary>Reference-pose measurements in world metres, expressed in the visual root's rotation frame, never its imported scale.</summary>
    public sealed class HumanoidMeasurements
    {
        public RigBinding Rig { get; }
        public LimbAnatomy LeftLeg { get; }
        public LimbAnatomy RightLeg { get; }
        public LimbAnatomy LeftArm { get; }
        public LimbAnatomy RightArm { get; }
        public Pose RootPoseAtBind { get; }
        public Vector3 RootScaleAtBind { get; }
        public Vector3 HipsReference { get; }
        public Vector3 HeadReference { get; }
        public Quaternion HipsRotationInRoot { get; }
        public Quaternion SpineRotationInRoot { get; }
        public Quaternion HeadRotationInRoot { get; }
        public float Height { get; }
        public float MinimumLegReach => Mathf.Min(LeftLeg.Reach, RightLeg.Reach);
        public static HumanoidMeasurements Capture(RigBinding rig) => new HumanoidMeasurements(rig);
        private HumanoidMeasurements(RigBinding rig)
        {
            if (rig == null || rig.Root == null || rig.Definition == null) throw new ArgumentNullException(nameof(rig));
            foreach (var role in RigDefinition.RequiredRoles)
                if (rig[role] == null || !GaitMath.Finite(rig[role].position)) throw new ArgumentException("A complete finite humanoid binding is required: " + role);
            if (!GaitMath.Finite(rig.Height) || rig.Height <= 0) throw new ArgumentException("Measured body height must be positive.");
            Rig = rig;
            RootPoseAtBind = new Pose(rig.Root.position, rig.Root.rotation);
            RootScaleAtBind = rig.Root.lossyScale;
            Height = rig.Height;
            var inverse = Quaternion.Inverse(rig.Root.rotation);
            Vector3 Point(Transform t) => inverse * (t.position - rig.Root.position);
            HipsReference = Point(rig[BoneRole.Hips]);
            HeadReference = Point(rig[BoneRole.Head]);
            HipsRotationInRoot = inverse * rig[BoneRole.Hips].rotation;
            SpineRotationInRoot = inverse * rig[BoneRole.Spine].rotation;
            HeadRotationInRoot = inverse * rig[BoneRole.Head].rotation;
            LeftLeg = new LimbAnatomy(rig, BoneRole.LeftUpperLeg, BoneRole.LeftLowerLeg, BoneRole.LeftFoot);
            RightLeg = new LimbAnatomy(rig, BoneRole.RightUpperLeg, BoneRole.RightLowerLeg, BoneRole.RightFoot);
            LeftArm = new LimbAnatomy(rig, BoneRole.LeftUpperArm, BoneRole.LeftLowerArm, BoneRole.LeftHand);
            RightArm = new LimbAnatomy(rig, BoneRole.RightUpperArm, BoneRole.RightLowerArm, BoneRole.RightHand);
        }
    }
    public readonly struct LimbAnatomy
    {
        public BoneRole UpperRole { get; }
        public BoneRole MiddleRole { get; }
        public BoneRole EndRole { get; }
        public float UpperLength { get; }
        public float LowerLength { get; }
        public float Reach => UpperLength + LowerLength;
        public Vector3 UpperReference { get; }
        public Vector3 MiddleReference { get; }
        public Vector3 EndReference { get; }
        public Vector3 ContactReference { get; }
        public Vector3 UpperAxis { get; }
        public Vector3 LowerAxis { get; }
        public Vector3 BendDirection { get; }
        public Vector3 SupportOffsetMetres { get; }
        public Quaternion UpperRotationInRoot { get; }
        public Quaternion MiddleRotationInRoot { get; }
        public Quaternion EndRotationInRoot { get; }
        public Quaternion EndRotationRelativeToMiddle { get; }
        public Vector2 FlexionLimits { get; }
        internal LimbAnatomy(RigBinding rig, BoneRole upperRole, BoneRole middleRole, BoneRole endRole)
        {
            UpperRole = upperRole; MiddleRole = middleRole; EndRole = endRole;
            var upper = rig[upperRole]; var middle = rig[middleRole]; var end = rig[endRole];
            var inverse = Quaternion.Inverse(rig.Root.rotation);
            UpperLength = Vector3.Distance(upper.position, middle.position);
            LowerLength = Vector3.Distance(middle.position, end.position);
            if (!GaitMath.Finite(UpperLength) || !GaitMath.Finite(LowerLength) || UpperLength <= 0 || LowerLength <= 0) throw new ArgumentException("Limb segments must have positive metric length.");
            UpperReference = inverse * (upper.position - rig.Root.position);
            MiddleReference = inverse * (middle.position - rig.Root.position);
            EndReference = inverse * (end.position - rig.Root.position);
            var upperMapping = rig.Definition.Bones.First(b => b.Role == upperRole);
            var endMapping = rig.Definition.Bones.First(b => b.Role == endRole);
            SupportOffsetMetres = Quaternion.Inverse(end.rotation) * end.TransformVector(endMapping.SupportOffset);
            ContactReference = inverse * (end.TransformPoint(endMapping.SupportOffset) - rig.Root.position);
            UpperAxis = upper.InverseTransformDirection(middle.position - upper.position).normalized;
            LowerAxis = middle.InverseTransformDirection(end.position - middle.position).normalized;
            BendDirection = inverse * (upper.rotation * upperMapping.BendAxis);
            UpperRotationInRoot=inverse*upper.rotation;MiddleRotationInRoot=inverse*middle.rotation;
            EndRotationInRoot = inverse * end.rotation;
            EndRotationRelativeToMiddle = Quaternion.Inverse(middle.rotation) * end.rotation;
            FlexionLimits = upperMapping.FlexionLimits;
        }
    }
}
