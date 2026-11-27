using System;
using UnityEngine;

namespace DarkFantasy.Frank
{
    /// <summary>Strike and grip blend shapes for Frank's mesh, whose skin ends at the wrists.</summary>
    internal sealed class FrankPunchFist : IDisposable
    {
        private const string Shape = "Frank closed right fist";
        private const string GripShape = "Frank left clavicle grip";
        private readonly SkinnedMeshRenderer skin;
        private readonly Mesh openHand, closedHand;
        private readonly int channel, gripChannel;

        private FrankPunchFist(SkinnedMeshRenderer skin, Mesh openHand, Mesh closedHand)
        {
            this.skin = skin;
            this.openHand = openHand;
            this.closedHand = closedHand;
            channel = closedHand.GetBlendShapeIndex(Shape);
            gripChannel = closedHand.GetBlendShapeIndex(GripShape);
            skin.sharedMesh = closedHand;
        }

        public static FrankPunchFist Create(SkinnedMeshRenderer skin, Transform wrist, Transform elbow,
            Transform gripWrist, Transform gripElbow)
        {
            if (!skin || !skin.sharedMesh || !skin.sharedMesh.isReadable) return null;
            Mesh source = skin.sharedMesh;
            Mesh mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = source.name + " (Frank hand poses)";
            AddCurl(skin, source, mesh, wrist, elbow, false);
            AddCurl(skin, source, mesh, gripWrist, gripElbow, true);
            if (mesh.blendShapeCount == source.blendShapeCount)
            {
                UnityEngine.Object.Destroy(mesh);
                return null;
            }
            return new FrankPunchFist(skin, source, mesh);
        }

        private static void AddCurl(SkinnedMeshRenderer skin, Mesh source, Mesh mesh,
            Transform wrist, Transform elbow, bool left)
        {
            if (!wrist || !elbow) return;
            var bones = skin.bones;
            int handBone = Array.IndexOf(bones, wrist), elbowBone = Array.IndexOf(bones, elbow);
            if (handBone < 0 || elbowBone < 0) return;
            var bind = source.bindposes;
            Vector3 pivot = bind[handBone].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 fingers = (pivot - bind[elbowBone].inverse.MultiplyPoint3x4(Vector3.zero)).normalized;
            Vector3 palm = Vector3.Cross(Vector3.forward, fingers).normalized * (left ? -1f : 1f);
            Vector3 knuckles = Vector3.Cross(fingers, palm).normalized;
            var positions = source.vertices;
            var normals = source.normals;
            var boneWeights = source.boneWeights;
            var vertexDelta = new Vector3[positions.Length];
            var normalDelta = new Vector3[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                var weight = boneWeights[i];
                float skinWeight = (weight.boneIndex0 == handBone ? weight.weight0 : 0f)
                    + (weight.boneIndex1 == handBone ? weight.weight1 : 0f)
                    + (weight.boneIndex2 == handBone ? weight.weight2 : 0f)
                    + (weight.boneIndex3 == handBone ? weight.weight3 : 0f);
                if (skinWeight < .01f) continue;
                Vector3 local = positions[i] - pivot;
                float length = Vector3.Dot(local, fingers);
                float depth = Vector3.Dot(local, palm);
                Vector3 thumbSide = left ? -knuckles : knuckles;
                float width = Vector3.Dot(local, thumbSide);
                // Curve the finger section as an arc. The fade at its base keeps the palm and wrist seam intact.
                const float hinge = .060f, radius = .041f, centre = .051f;
                float u = Mathf.Max(0f, length - hinge);
                float weightAtHinge = skinWeight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .023f, u));
                float angle = Mathf.Min(2.78f, u / radius);
                float thickness = Mathf.Clamp(depth - centre, -.028f, .027f);
                float curveLength = hinge + (radius - thickness) * Mathf.Sin(angle);
                float curveDepth = centre + radius - (radius - thickness) * Mathf.Cos(angle);
                Vector3 fingerCurl = fingers * (curveLength - length) + palm * (curveDepth - depth) - thumbSide * (.14f * width);
                float thumb = Mathf.InverseLerp(.027f, .056f, length) * Mathf.InverseLerp(.027f, .062f, width)
                    * Mathf.InverseLerp(.069f, .112f, depth);
                Vector3 thumbTuck = fingers * .046f - thumbSide * .039f - palm * .027f;
                vertexDelta[i] = fingerCurl * weightAtHinge + thumbTuck * (thumb * skinWeight);
                if (i < normals.Length)
                {
                    var bent = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, knuckles) * normals[i];
                    normalDelta[i] = (bent - normals[i]) * weightAtHinge;
                }
            }

            mesh.AddBlendShapeFrame(left ? GripShape : Shape, 100f, vertexDelta, normalDelta, null);
        }

        public void Set(float weight)
        {
            if (skin && channel >= 0) skin.SetBlendShapeWeight(channel, weight);
        }

        public void SetGrip(float weight)
        {
            if (skin && gripChannel >= 0) skin.SetBlendShapeWeight(gripChannel, weight);
        }

        public void Dispose()
        {
            if (skin && skin.sharedMesh == closedHand) skin.sharedMesh = openHand;
            UnityEngine.Object.Destroy(closedHand);
        }

        internal static Quaternion WristBindRotation(SkinnedMeshRenderer skin, Transform forearm, Transform wrist)
        {
            if (skin && skin.sharedMesh)
            {
                Transform[] bones = skin.bones;
                var poses = skin.sharedMesh.bindposes;
                int forearmIndex = Array.IndexOf(bones, forearm);
                int wristIndex = Array.IndexOf(bones, wrist);
                if (forearmIndex >= 0 && forearmIndex < poses.Length && wristIndex >= 0 && wristIndex < poses.Length)
                    return (poses[forearmIndex] * poses[wristIndex].inverse).rotation;
            }
            return Quaternion.Inverse(forearm.rotation) * wrist.rotation;
        }

        public static Quaternion WristFacing(Vector3 direction, Vector3 up, bool left = false)
        {
            // The wrist's bind axes follow the open hand: the fingers run diagonally down the forearm.
            Vector3 restFingers = new(left ? .533f : -.533f, -.845f, .030f);
            Vector3 restDorsal = Vector3.Cross(restFingers, Vector3.forward).normalized * (left ? -1f : 1f);
            return Quaternion.LookRotation(direction, up) * Quaternion.Inverse(Quaternion.LookRotation(restFingers, restDorsal));
        }
    }
}
