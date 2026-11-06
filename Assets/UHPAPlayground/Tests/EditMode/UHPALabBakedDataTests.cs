using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Locomotion;
using UnityEditor;
using UnityEngine;

namespace UHPA.Playground.Tests
{
    internal sealed class UHPALabBakedDataTests
    {
        [TestCase("GloomSprout")]
        [TestCase("zombie-rigged")]
        [TestCase("IndependentMannequin")]
        public void LabCandidateBakePreservesAllMeasurements(string body)
        {
            string prefabPath = "Assets/UHPAPlayground/Fixtures/LabBodies/" + body + "-lab.prefab";
            string profilePath = "Assets/UHPAPlayground/Data/Profiles/" + body + "-candidate.asset";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var profile = AssetDatabase.LoadAssetAtPath<RigDefinition>(profilePath);
            Assert.That(prefab, Is.Not.Null, prefabPath);
            Assert.That(profile, Is.Not.Null, profilePath);
            var actor = Object.Instantiate(prefab, new Vector3(50, 0, 0), Quaternion.Euler(0, 37, 0));
            try
            {
                foreach (var animator in actor.GetComponentsInChildren<Animator>(true))
                    animator.enabled = false;
                var visual = actor.transform.Find("Visual");
                Assert.That(visual, Is.Not.Null, body + " must use the same visual root as the lab.");
                Assert.That(RigBinder.TryBind(visual, profile, out var binding, out var validation),
                    Is.True, body + " binding must succeed.");
                var measurements = HumanoidMeasurements.Capture(binding);
                using (var baked = UHPARigData.Bake(measurements))
                    BakedMeasurementAssertions.Body(baked.Body, measurements);
            }
            finally
            {
                Object.DestroyImmediate(actor);
            }
        }
    }
}
