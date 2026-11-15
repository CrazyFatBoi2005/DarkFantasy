using Unity.Mathematics;
using UHPA.Locomotion;
using UHPA.Anatomy;
using UnityEngine;

namespace UHPA.Baked
{
    /// <summary>Metric limb measurements; reference points use the root rotation frame, without imported scale.</summary>
    public readonly struct UHPALimbData
    {
        public readonly int UpperRole;
        public readonly int MiddleRole;
        public readonly int EndRole;
        public readonly float UpperLength;
        public readonly float LowerLength;
        public readonly float Reach;
        // Metric depth of the knee/shin material point; profile calibration wins over the reach fallback.
        public readonly float MiddleContactDepth;
        public readonly float3 UpperReference;
        public readonly float3 MiddleReference;
        public readonly float3 EndReference;
        public readonly float3 ContactReference;
        public readonly float3 SupportOffsetMetres;
        public readonly float3 UpperAxisLocal;
        public readonly float3 LowerAxisLocal;
        public readonly float3 BendDirectionInRoot;
        public readonly quaternion UpperRotationInRoot;
        public readonly quaternion MiddleRotationInRoot;
        public readonly quaternion EndRotationInRoot;
        public readonly quaternion EndRotationRelativeToMiddle;
        public readonly float2 FlexionLimitsRadians;
        // Anatomical directions measured from digit geometry (or the digitless bind-pose fallback).
        public readonly float3 PalmNormalLocal, PalmThumbAxisLocal, PalmInnerAxisLocal;
        // Calibrated wrist-to-palm-surface depth along PalmNormalLocal, metres; 0 = uncalibrated.
        public readonly float PalmContactDepth;
        // Calibrated kneeling ankle height above the floor (feet only), metres; 0 = uncalibrated.
        public readonly float KneelingAnkleHeight;

        public readonly byte SolePointsPresent;
        public readonly float3 SoleHeelOffsetInRoot, SoleToeOffsetInRoot, SoleInnerOffsetInRoot, SoleOuterOffsetInRoot;

        internal UHPALimbData(LimbAnatomy limb, HumanoidMeasurements measurements = null)
        {
            this = default;
            UpperRole = (int)limb.UpperRole;
            MiddleRole = (int)limb.MiddleRole;
            EndRole = (int)limb.EndRole;
            UpperLength = limb.UpperLength;
            LowerLength = limb.LowerLength;
            Reach = limb.Reach;
            MiddleContactDepth = .025f * limb.Reach;
            if (measurements != null)
            {
                foreach (var mapping in measurements.Rig.Definition.Bones)
                {
                    if (mapping.Role != limb.MiddleRole) continue;
                    var middleJoint = measurements.Rig[limb.MiddleRole];
                    float offsetDepth = middleJoint.TransformVector(mapping.SupportOffset).magnitude;
                    float radius = mapping.PhysicsRadius * math.cmax(math.abs((float3)middleJoint.lossyScale));
                    if (math.max(offsetDepth, radius) > 0f) MiddleContactDepth = math.max(offsetDepth, radius);
                    break;
                }
                // Mesh-calibrated front-of-shin depth wins: physics radii underestimate thick knees.
                // Stored in model-root units; scale to this binding like other metric data.
                var depths = measurements.Rig.Definition.CrawlContactDepths
                    * math.cmax(math.abs((float3)measurements.Rig.Root.lossyScale));
                float knee = limb.MiddleRole == BoneRole.LeftLowerLeg ? depths.z : limb.MiddleRole == BoneRole.RightLowerLeg ? depths.w : 0f;
                if (knee > 0f) MiddleContactDepth = knee;
                float palm = limb.EndRole == BoneRole.LeftHand ? depths.x : limb.EndRole == BoneRole.RightHand ? depths.y : 0f;
                if (palm > 0f) PalmContactDepth = palm;
                var ankles = measurements.Rig.Definition.KneelingAnkleHeights
                    * math.cmax(math.abs((float3)measurements.Rig.Root.lossyScale));
                float ankle = limb.EndRole == BoneRole.LeftFoot ? ankles.x : limb.EndRole == BoneRole.RightFoot ? ankles.y : 0f;
                if (ankle > 0f) KneelingAnkleHeight = ankle;
            }
            UpperReference = new float3(limb.UpperReference.x, limb.UpperReference.y, limb.UpperReference.z);
            MiddleReference = new float3(limb.MiddleReference.x, limb.MiddleReference.y, limb.MiddleReference.z);
            EndReference = new float3(limb.EndReference.x, limb.EndReference.y, limb.EndReference.z);
            ContactReference = new float3(limb.ContactReference.x, limb.ContactReference.y, limb.ContactReference.z);
            SupportOffsetMetres = new float3(
                limb.SupportOffsetMetres.x, limb.SupportOffsetMetres.y,
                limb.SupportOffsetMetres.z);
            UpperAxisLocal = new float3(limb.UpperAxis.x, limb.UpperAxis.y, limb.UpperAxis.z);
            LowerAxisLocal = new float3(limb.LowerAxis.x, limb.LowerAxis.y, limb.LowerAxis.z);
            BendDirectionInRoot = new float3(limb.BendDirection.x, limb.BendDirection.y, limb.BendDirection.z);
            UpperRotationInRoot = new quaternion(
                limb.UpperRotationInRoot.x, limb.UpperRotationInRoot.y,
                limb.UpperRotationInRoot.z, limb.UpperRotationInRoot.w);
            MiddleRotationInRoot = new quaternion(
                limb.MiddleRotationInRoot.x, limb.MiddleRotationInRoot.y,
                limb.MiddleRotationInRoot.z, limb.MiddleRotationInRoot.w);
            EndRotationInRoot = new quaternion(
                limb.EndRotationInRoot.x, limb.EndRotationInRoot.y,
                limb.EndRotationInRoot.z, limb.EndRotationInRoot.w);
            EndRotationRelativeToMiddle = new quaternion(
                limb.EndRotationRelativeToMiddle.x, limb.EndRotationRelativeToMiddle.y,
                limb.EndRotationRelativeToMiddle.z, limb.EndRotationRelativeToMiddle.w);
            FlexionLimitsRadians = math.radians(new float2(limb.FlexionLimits.x, limb.FlexionLimits.y));
            if (limb.EndRole == BoneRole.LeftHand || limb.EndRole == BoneRole.RightHand)
            {
                float side = limb.EndRole == BoneRole.LeftHand ? -1f : 1f;
                float3 medial = new float3(-side,0,0);
                float3 forearm = math.normalizesafe(EndReference-MiddleReference,new float3(side,0,0));
                float3 down = new float3(0,-1,0);
                float3 normal = down-forearm*math.dot(down,forearm);
                if (math.lengthsq(normal) < 1e-6f)
                    normal = medial-forearm*math.dot(medial,forearm);
                normal = math.normalizesafe(normal,new float3(0,0,1));
                // A-pose palms face down/medially; reject the opposite normal using the anatomical inner axis.
                if (math.dot(normal,medial) < -1e-5f) normal = -normal;
                quaternion inverseHand = math.inverse(EndRotationInRoot);
                PalmNormalLocal = math.rotate(inverseHand,normal);
                PalmThumbAxisLocal = math.rotate(inverseHand,side*math.normalizesafe(math.cross(normal,forearm)));
                if (measurements != null)
                {
                    var hand = measurements.Rig[limb.EndRole];
                    Vector3 primary = hand.rotation * Vector3.up;
                    foreach (var mapping in measurements.Rig.Definition.Bones)
                        if (mapping.Role == limb.EndRole) primary = hand.TransformDirection(mapping.PrimaryAxis);
                    if (TryPalmGeometry(hand, hand.position - measurements.Rig[limb.MiddleRole].position,
                        primary, side, out var palm, out var thumb))
                    {
                        PalmNormalLocal = (float3)hand.InverseTransformDirection(palm);
                        PalmThumbAxisLocal = (float3)hand.InverseTransformDirection(thumb);
                    }
                }
                PalmInnerAxisLocal = math.rotate(inverseHand,medial);
            }
            if (measurements != null && (limb.EndRole == BoneRole.LeftFoot || limb.EndRole == BoneRole.RightFoot))
            {
                foreach (var mapping in measurements.Rig.Definition.Bones)
                {
                    if (mapping.Role != limb.EndRole) continue;
                    var sole = new UHPABoneData(mapping, measurements);
                    var joint = measurements.Rig[limb.EndRole];
                    var inverseRoot = Quaternion.Inverse(measurements.Rig.Root.rotation);
                    float3 Offset(float3 local) => (float3)(inverseRoot * joint.TransformVector((Vector3)local));
                    SoleHeelOffsetInRoot = Offset(sole.SoleHeel);
                    SoleToeOffsetInRoot = Offset(sole.SoleToe);
                    SoleInnerOffsetInRoot = Offset(sole.SoleInner);
                    SoleOuterOffsetInRoot = Offset(sole.SoleOuter);
                    SolePointsPresent = 1;
                    break;
                }
            }
        }
        // Runs only during baking. Use proximal joints once per digit, never a distal joint
        // from another chain or the first child (Mixamo often puts the thumb first).
        internal static bool TryPalmGeometry(Transform hand, Vector3 forearm, Vector3 primary,
            float side, out Vector3 normal, out Vector3 thumbDirection)
        {
            normal = thumbDirection = Vector3.zero;
            Transform thumb = null, index = null;
            var fingers = new System.Collections.Generic.List<Transform>();
            var candidates = new System.Collections.Generic.List<Transform>();
            foreach (var joint in hand.GetComponentsInChildren<Transform>(true))
            {
                if (joint == hand) continue;
                string name = joint.name.ToLowerInvariant();
                string parent = joint.parent == hand ? "" : joint.parent.name.ToLowerInvariant();
                bool isThumb = name.Contains("thumb") || name.Contains("pollex");
                bool parentThumb = parent.Contains("thumb") || parent.Contains("pollex");
                bool IsFinger(string n) => n.Contains("index") || n.Contains("middle")
                    || n.Contains("ring") || n.Contains("pinky") || n.Contains("little");
                if (isThumb && !parentThumb && thumb == null) thumb = joint;
                if (IsFinger(name) && !IsFinger(parent))
                {
                    fingers.Add(joint);
                    if (name.Contains("index")) index = joint;
                }
                if (joint.parent == hand && !isThumb && !IsFinger(name)
                    && (joint.position - hand.position).sqrMagnitude > 1e-12f)
                    candidates.Add(joint);
            }
            // An unnamed thumb lies next to the index, rather than at the opposite edge
            // of the finger fan. Without a named index, use the most divergent child.
            if (thumb == null && candidates.Count > 0 && fingers.Count > 0)
            {
                Vector3 centre = Vector3.zero;
                foreach (var finger in fingers) centre += (finger.position - hand.position).normalized;
                float best = float.NegativeInfinity;
                foreach (var candidate in candidates)
                {
                    Vector3 direction = (candidate.position - hand.position).normalized;
                    float score = index != null ? Vector3.Dot(direction, (index.position - hand.position).normalized)
                        : -Vector3.Dot(direction, centre.normalized);
                    if (score > best) { best = score; thumb = candidate; }
                }
            }
            if (thumb == null && fingers.Count == 0 && candidates.Count >= 2)
            {
                Vector3 centre = Vector3.zero;
                foreach (var candidate in candidates) centre += (candidate.position - hand.position).normalized;
                float best = float.PositiveInfinity;
                foreach (var candidate in candidates)
                {
                    float score = Vector3.Dot((candidate.position - hand.position).normalized, centre.normalized);
                    if (score < best) { best = score; thumb = candidate; }
                }
            }
            if (thumb == null) return false;
            if (fingers.Count == 0)
                foreach (var candidate in candidates)
                    if (candidate != thumb) fingers.Add(candidate);
            Vector3 fingerDirection = Vector3.zero;
            foreach (var finger in fingers) fingerDirection += finger.position - hand.position;
            if (fingerDirection.sqrMagnitude < 1e-12f)
            {
                fingerDirection = primary;
                if (Vector3.Dot(fingerDirection, forearm) < 0) fingerDirection = -fingerDirection;
            }
            fingerDirection.Normalize();
            Vector3 thumbOffset = thumb.position - hand.position;
            thumbDirection = Vector3.ProjectOnPlane(thumbOffset, fingerDirection).normalized;
            normal = side * Vector3.Cross(fingerDirection, thumbDirection).normalized;
            return normal.sqrMagnitude > .99f && thumbDirection.sqrMagnitude > .99f;
        }
    }
}
