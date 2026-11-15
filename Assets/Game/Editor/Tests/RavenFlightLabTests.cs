using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using DarkFantasy.EditorTools;

namespace DarkFantasy.EditorTests
{
    public sealed class RavenFlightLabTests
    {
        private static readonly Vector3 A = new Vector3(-3, 2.18f, 0), B = new Vector3(3, 2.18f, 0);
        private static RavenFlightLabPreview.FlightSample At(float t) => RavenFlightLabPreview.Evaluate(t, A, B, 1.5f, .75f, 3.75f, 1, 3, 1.35f);
        [Test] public void EndpointContactPersistsAndTheNextLegStartsFromTheSameBranch()
        {
            Assert.That(Vector3.Distance(At(.8f).position, A), Is.LessThan(.00001f));
            Assert.That(Vector3.Distance(At(7.2f).position, B), Is.LessThan(.00001f));
            Assert.That(Vector3.Distance(At(9.99f).position, B), Is.LessThan(.00001f));
            Assert.That(Vector3.Distance(At(10.01f).position, B), Is.LessThan(.00001f));
            Assert.That(Vector3.Distance(At(17.2f).position, A), Is.LessThan(.00001f));
        }
        [Test] public void AirborneRouteClearsBothBranchesAndRemainsContinuousBetweenAnimationFrames()
        {
            for (float t = 1.51f; t < 7; t += .05f) Assert.That(At(t).position.y, Is.GreaterThan(2.18f));
            Assert.That(Vector3.Distance(At(4.001f).position, At(4.01f).position), Is.GreaterThan(.001f));
        }
        [Test] public void BranchContactHasNoVerticalVelocityDiscontinuity()
        {
            const float dt = .001f;
            Assert.That(Mathf.Abs((At(1.5f + dt).position.y - A.y) / dt), Is.LessThan(.002f));
            Assert.That(Mathf.Abs((B.y - At(7f - dt).position.y) / dt), Is.LessThan(.002f));
        }
        [Test] public void PoseCadenceIsEightAndDoesNotChangeTheGlobalClock()
        {
            float before = Time.timeScale;
            Assert.That(RavenFlightLabPreview.QuantizedPoseTime(.31f, 1.25f, true), Is.EqualTo(.25f));
            Assert.That(RavenFlightLabPreview.QuantizedPoseTime(.35f, 1.25f, true), Is.EqualTo(.25f));
            Assert.That(RavenFlightLabPreview.QuantizedPoseTime(.38f, 1.25f, true), Is.EqualTo(.375f));
            Assert.That(Time.timeScale, Is.EqualTo(before));
        }
        [Test] public void NativeImportIncludesARealSkinFoldShapeAndFourEightFpsClips()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RavenFlightLabBuilder.PrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.That(skin.bones.Length, Is.EqualTo(18)); Assert.That(skin.sharedMesh.bindposes.Length, Is.EqualTo(18));
            Assert.That(skin.sharedMesh.triangles.Length / 3, Is.EqualTo(1013));
            Assert.That(skin.sharedMesh.blendShapeCount, Is.EqualTo(1));
            foreach (string kind in new[] { "Perch", "Takeoff", "Flight", "Land" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RavenFlightLabBuilder.AssetRoot + "/Raven_" + kind + "_8fps.anim");
                Assert.That(clip, Is.Not.Null); Assert.That(clip.legacy, Is.True); Assert.That(clip.frameRate, Is.EqualTo(8));
            }
            Assert.That(skin.sharedMaterial.GetTexture("_BaseMap").filterMode, Is.EqualTo(FilterMode.Point));
        }
        [Test] public void ImportedFlightHoldsTheActualWingPoseWithinAnEightFpsFrame()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(RavenFlightLabBuilder.AssetRoot + "/Raven_FlightRig.glb");
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RavenFlightLabBuilder.AssetRoot + "/Raven_Flight_8fps.anim");
            var instance = Object.Instantiate(model);
            try
            {
                var wing = instance.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Wing_L_Upper");
                clip.SampleAnimation(instance, .31f); Quaternion first = wing.localRotation;
                clip.SampleAnimation(instance, .35f); Assert.That(Quaternion.Angle(first, wing.localRotation), Is.LessThan(.001f));
                clip.SampleAnimation(instance, .4f); Assert.That(Quaternion.Angle(first, wing.localRotation), Is.GreaterThan(1f));
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test] public void SwitchingFromFlightToPerchResetsTuckedFeetAndFoldedWings()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(RavenFlightLabBuilder.AssetRoot + "/Raven_FlightRig.glb");
            var flight = AssetDatabase.LoadAssetAtPath<AnimationClip>(RavenFlightLabBuilder.AssetRoot + "/Raven_Flight_8fps.anim");
            var perch = AssetDatabase.LoadAssetAtPath<AnimationClip>(RavenFlightLabBuilder.AssetRoot + "/Raven_Perch_8fps.anim");
            var instance = Object.Instantiate(model);
            try
            {
                var hip = instance.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Hip_L");
                flight.SampleAnimation(instance, .25f); Assert.That(Quaternion.Angle(hip.localRotation, Quaternion.identity), Is.GreaterThan(10));
                var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>();
                var baked = new Mesh(); skin.BakeMesh(baked); baked.RecalculateBounds(); float spread = baked.bounds.size.x;
                perch.SampleAnimation(instance, 0); Assert.That(Quaternion.Angle(hip.localRotation, Quaternion.identity), Is.LessThan(.001f));
                Assert.That(skin.GetBlendShapeWeight(0), Is.EqualTo(skin.sharedMesh.GetBlendShapeFrameWeight(0, 0)).Within(.001f));
                skin.BakeMesh(baked); baked.RecalculateBounds();
                Assert.That(baked.bounds.size.x, Is.LessThan(spread * .65f), "The actual folded mesh must narrow at rest.");
                Object.DestroyImmediate(baked);
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [TestCase("Perch", 0f, "Takeoff", 0f)]
        [TestCase("Takeoff", .75f, "Flight", 0f)]
        [TestCase("Flight", 1f, "Flight", 0f)]
        [TestCase("Flight", .75f, "Land", 0f)]
        [TestCase("Land", 1f, "Perch", 0f)]
        public void ImportedClipSeamsPreserveEveryBoneAndTheFold(string first, float at, string second, float next)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(RavenFlightLabBuilder.AssetRoot + "/Raven_FlightRig.glb");
            var instance = Object.Instantiate(model);
            try
            {
                AnimationClip Clip(string kind) => AssetDatabase.LoadAssetAtPath<AnimationClip>(RavenFlightLabBuilder.AssetRoot + "/Raven_" + kind + "_8fps.anim");
                var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>();
                Clip(first).SampleAnimation(instance, at);
                var rotations = skin.bones.Select(b => b.localRotation).ToArray();
                var positions = skin.bones.Select(b => b.localPosition).ToArray();
                float fold = skin.GetBlendShapeWeight(0);
                Clip(second).SampleAnimation(instance, next);
                for (int i = 0; i < skin.bones.Length; i++)
                {
                    Assert.That(Quaternion.Angle(rotations[i], skin.bones[i].localRotation), Is.LessThan(.06f), skin.bones[i].name);
                    Assert.That(Vector3.Distance(positions[i], skin.bones[i].localPosition), Is.LessThan(.00001f), skin.bones[i].name);
                }
                Assert.That(skin.GetBlendShapeWeight(0), Is.EqualTo(fold).Within(.00001f));
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test] public void OneWingbeatContainsEightDistinctPosesWithBoundedAngularSteps()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(RavenFlightLabBuilder.AssetRoot + "/Raven_FlightRig.glb");
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RavenFlightLabBuilder.AssetRoot + "/Raven_Flight_8fps.anim");
            var instance = Object.Instantiate(model);
            try
            {
                Assert.That(clip.length, Is.EqualTo(1).Within(.00001f));
                var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>();
                clip.SampleAnimation(instance, 0);
                var previous = skin.bones.Select(b => b.localRotation).ToArray();
                for (int frame = 1; frame <= 8; frame++)
                {
                    clip.SampleAnimation(instance, frame / 8f);
                    float maximum = 0;
                    for (int i = 0; i < skin.bones.Length; i++)
                    {
                        maximum = Mathf.Max(maximum, Quaternion.Angle(previous[i], skin.bones[i].localRotation));
                        previous[i] = skin.bones[i].localRotation;
                    }
                    Assert.That(maximum, Is.InRange(1f, 26f), "A sampled beat must avoid duplicate poses and large angular jumps.");
                }
            }
            finally { Object.DestroyImmediate(instance); }
        }
    }
}
