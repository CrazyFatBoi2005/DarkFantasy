using System;
using UnityEngine;

namespace DarkFantasy.Frank
{
    /// <summary>A right-hand pose for Frank's mesh, whose skin ends at the wrist.</summary>
    internal sealed class FrankPunchFist : IDisposable
    {
        private const string Shape = "Frank closed right fist";
        private readonly SkinnedMeshRenderer skin;
        private readonly Mesh openHand, closedHand;
        private readonly int channel;

        private FrankPunchFist(SkinnedMeshRenderer skin, Mesh openHand, Mesh closedHand, int channel)
        {
            this.skin = skin;
            this.openHand = openHand;
            this.closedHand = closedHand;
            this.channel = channel;
            skin.sharedMesh = closedHand;
        }

        public static FrankPunchFist Create(SkinnedMeshRenderer skin, Transform wrist, Transform elbow)
        {
            if (!skin || !wrist || !elbow || !skin.sharedMesh || !skin.sharedMesh.isReadable) return null;
            var bones = skin.bones;
            int handBone = Array.IndexOf(bones, wrist), elbowBone = Array.IndexOf(bones, elbow);
            if (handBone < 0 || elbowBone < 0) return null;

            var source = skin.sharedMesh;
            var bind = source.bindposes;
            Vector3 pivot = bind[handBone].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 fingers = (pivot - bind[elbowBone].inverse.MultiplyPoint3x4(Vector3.zero)).normalized;
            Vector3 palm = Vector3.Cross(Vector3.forward, fingers).normalized;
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
                float width = Vector3.Dot(local, knuckles);
                // Curve the finger section as an arc. The fade at its base keeps the palm and wrist seam intact.
                const float hinge = .060f, radius = .041f, centre = .051f;
                float u = Mathf.Max(0f, length - hinge);
                float weightAtHinge = skinWeight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .023f, u));
                float angle = Mathf.Min(2.78f, u / radius);
                float thickness = Mathf.Clamp(depth - centre, -.028f, .027f);
                float curveLength = hinge + (radius - thickness) * Mathf.Sin(angle);
                float curveDepth = centre + radius - (radius - thickness) * Mathf.Cos(angle);
                Vector3 fingerCurl = fingers * (curveLength - length) + palm * (curveDepth - depth) - knuckles * (.14f * width);
                float thumb = Mathf.InverseLerp(.027f, .056f, length) * Mathf.InverseLerp(.027f, .062f, width)
                    * Mathf.InverseLerp(.069f, .112f, depth);
                Vector3 thumbTuck = fingers * .046f - knuckles * .039f - palm * .027f;
                vertexDelta[i] = fingerCurl * weightAtHinge + thumbTuck * (thumb * skinWeight);
                if (i < normals.Length)
                {
                    var bent = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, knuckles) * normals[i];
                    normalDelta[i] = (bent - normals[i]) * weightAtHinge;
                }
            }

            var mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = source.name + " (Frank fist)";
            mesh.AddBlendShapeFrame(Shape, 100f, vertexDelta, normalDelta, null);
            return new FrankPunchFist(skin, source, mesh, mesh.GetBlendShapeIndex(Shape));
        }

        public void Set(float weight)
        {
            if (skin) skin.SetBlendShapeWeight(channel, weight);
        }

        public void Dispose()
        {
            if (skin && skin.sharedMesh == closedHand) skin.sharedMesh = openHand;
            UnityEngine.Object.Destroy(closedHand);
        }

        public static Quaternion WristFacing(Vector3 direction, Vector3 up)
        {
            // The wrist's bind axes follow the open hand: the fingers run diagonally down the forearm.
            Vector3 restFingers = new(-.533f, -.845f, .030f);
            Vector3 restDorsal = Vector3.Cross(restFingers, Vector3.forward).normalized;
            return Quaternion.LookRotation(direction, up) * Quaternion.Inverse(Quaternion.LookRotation(restFingers, restDorsal));
        }
    }
}
