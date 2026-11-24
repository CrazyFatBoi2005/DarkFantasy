using System;
using System.Collections.Generic;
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
        private readonly Transform gripWrist, gripElbow, gripShoulder;
        private Mesh hiddenGrip;
        private readonly int channel, gripChannel;

        private FrankPunchFist(SkinnedMeshRenderer skin, Mesh openHand, Mesh closedHand, Transform gripWrist, Transform gripElbow, Transform gripShoulder)
        {
            this.skin = skin;
            this.openHand = openHand;
            this.closedHand = closedHand;
            this.gripWrist = gripWrist;
            this.gripElbow = gripElbow;
            this.gripShoulder = gripShoulder;
            channel = closedHand.GetBlendShapeIndex(Shape);
            gripChannel = closedHand.GetBlendShapeIndex(GripShape);
            skin.sharedMesh = closedHand;
        }

        public static FrankPunchFist Create(SkinnedMeshRenderer skin, Transform wrist, Transform elbow,
            Transform gripWrist, Transform gripElbow, Transform gripShoulder)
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
            return new FrankPunchFist(skin, source, mesh, gripWrist, gripElbow, gripShoulder);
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
                float skinWeight = BoneWeightFor(weight, handBone);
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

        private static float BoneWeightFor(BoneWeight weight, int bone) =>
            (weight.boneIndex0 == bone ? weight.weight0 : 0f)
            + (weight.boneIndex1 == bone ? weight.weight1 : 0f)
            + (weight.boneIndex2 == bone ? weight.weight2 : 0f)
            + (weight.boneIndex3 == bone ? weight.weight3 : 0f);

        private Mesh CreateHiddenGrip()
        {
            Transform[] bones = skin.bones;
            int elbow = Array.IndexOf(bones, gripElbow);
            int wrist = Array.IndexOf(bones, gripWrist);
            int shoulder = Array.IndexOf(bones, gripShoulder);
            if (elbow < 0 || wrist < 0 || shoulder < 0) return null;

            // Frank's gloves, sleeves and body share one renderer. Keep a separate render mesh for the grabbed player's camera.
            Mesh mesh = UnityEngine.Object.Instantiate(closedHand);
            mesh.name = closedHand.name + " (first person)";
            var weights = closedHand.boneWeights;
            var gripVertices = new bool[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight weight = weights[i];
                float armWeight = BoneWeightFor(weight, wrist) + BoneWeightFor(weight, elbow) + BoneWeightFor(weight, shoulder);
                gripVertices[i] = armWeight > .5f;
                if (armWeight > 0f && !gripVertices[i])
                    weights[i] = KeepBodyWeights(weight, wrist, elbow, shoulder);
            }
            // Vertices on the coat seam stay attached to the torso when the hidden arm lifts.
            mesh.boneWeights = weights;
            var visible = new List<int>();
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                if (mesh.GetTopology(submesh) != MeshTopology.Triangles) continue;
                int[] triangles = closedHand.GetTriangles(submesh);
                visible.Clear();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if (gripVertices[a] || gripVertices[b] || gripVertices[c]) continue;
                    visible.Add(a);
                    visible.Add(b);
                    visible.Add(c);
                }
                mesh.SetTriangles(visible, submesh, false);
            }
            return mesh;
        }

        private static BoneWeight KeepBodyWeights(BoneWeight weight, int wrist, int elbow, int shoulder)
        {
            var bodyWeight = new BoneWeight();
            int last = 0;
            float total = 0f;
            Keep(weight.boneIndex0, weight.weight0);
            Keep(weight.boneIndex1, weight.weight1);
            Keep(weight.boneIndex2, weight.weight2);
            Keep(weight.boneIndex3, weight.weight3);
            bodyWeight.weight0 /= total;
            bodyWeight.weight1 /= total;
            bodyWeight.weight2 /= total;
            bodyWeight.weight3 /= total;
            return bodyWeight;

            void Keep(int bone, float influence)
            {
                if (influence <= 0f || bone == wrist || bone == elbow || bone == shoulder) return;
                total += influence;
                switch (last++)
                {
                    case 0: bodyWeight.boneIndex0 = bone; bodyWeight.weight0 = influence; break;
                    case 1: bodyWeight.boneIndex1 = bone; bodyWeight.weight1 = influence; break;
                    case 2: bodyWeight.boneIndex2 = bone; bodyWeight.weight2 = influence; break;
                    case 3: bodyWeight.boneIndex3 = bone; bodyWeight.weight3 = influence; break;
                }
            }
        }

        public void SetGripVisible(bool visible)
        {
            if (!skin) return;
            if (!visible && !hiddenGrip) hiddenGrip = CreateHiddenGrip();
            Mesh mesh = visible ? closedHand : hiddenGrip;
            if (!mesh || skin.sharedMesh == mesh) return;

            float fist = channel >= 0 ? skin.GetBlendShapeWeight(channel) : 0f;
            float grip = gripChannel >= 0 ? skin.GetBlendShapeWeight(gripChannel) : 0f;
            skin.sharedMesh = mesh;
            Set(fist);
            SetGrip(grip);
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
            if (skin && (skin.sharedMesh == closedHand || skin.sharedMesh == hiddenGrip)) skin.sharedMesh = openHand;
            if (hiddenGrip) UnityEngine.Object.Destroy(hiddenGrip);
            UnityEngine.Object.Destroy(closedHand);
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
