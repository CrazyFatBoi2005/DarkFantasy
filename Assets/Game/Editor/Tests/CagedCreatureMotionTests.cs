using System;
using System.Collections;
using System.Linq;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class CagedCreatureMotionTests
    {
        [Test]
        public void ABarChallengeIsIncludedInTheReplicatedCargoClock()
        {
            var before = new CargoSnapshot { Index = 3, Dock = -1, DedicatedIntake = true,
                Motion = CargoMotion.Docked, Generation = 12, InspectedAt = 45 };
            var after = before;
            after.BarChallengeAt = 47.25;
            Assert.That(after.Equals(before), Is.False);

            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteNetworkSerializable(after);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out CargoSnapshot received);
            Assert.That(received.Equals(after), Is.True);
            Assert.That(received.BarChallengeAt, Is.EqualTo(47.25));
        }

        [TestCase(CargoCreatureSpecies.Owlbear, 0, .63f)]
        [TestCase(CargoCreatureSpecies.BlinkDog, 6, .66f)]
        [TestCase(CargoCreatureSpecies.HumanEyedSheep, 7, .56f)]
        public void AfterBeingHitTheAnimalRecoilsAndThenReachesTowardTheBars(
            CargoCreatureSpecies species, int slot, float peakDepth)
        {
            string path = $"Assets/Game/Art/LowerConveyorCreatures/{species}.prefab";
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            try
            {
                var rig = root.GetComponent<ConveyorCreaturePresentation>();
                var forward = Quaternion.Euler(0, 51f, 0);
                float Depth(float age)
                {
                    rig.PresentInCage(150 + age, slot, forward, Vector3.zero, null, 0, null, 2, age);
                    Assert.That(root.transform.localPosition.y, Is.Zero.Within(.0001f));
                    return Vector3.Dot(root.transform.localPosition, forward * Vector3.forward);
                }

                Assert.That(Depth(.22f), Is.LessThan(-.16f));
                Assert.That(Depth(ConveyorCreaturePresentation.FirstBarImpact + .04f), Is.GreaterThan(peakDepth));
                Assert.That(Depth(ConveyorCreaturePresentation.BarChallengeSeconds + .1f), Is.LessThan(.32f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EverySourcePrefabFacesTheWindowAndStepsOnItsOwnRig()
        {
            var scenes = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            yield return new EnterPlayMode();
            foreach (CargoCreatureSpecies species in Enum.GetValues(typeof(CargoCreatureSpecies)))
            {
                string path = $"Assets/Game/Art/LowerConveyorCreatures/{species}.prefab";
                var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try
                {
                    var presentation = root.GetComponent<ConveyorCreaturePresentation>();
                    Assert.That(new SerializedObject(presentation).FindProperty("species").enumValueIndex,
                        Is.EqualTo((int)species), path);
                    var animator = root.GetComponentInChildren<Animator>(true);
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    animator.Update(0f);
                    var feet = root.GetComponentsInChildren<Transform>(true).Where(t =>
                        t.name.EndsWith("Paw", StringComparison.Ordinal) ||
                        t.name.EndsWith("leg1", StringComparison.Ordinal)).ToArray();
                    Assert.That(feet.Length, Is.GreaterThanOrEqualTo(2), path);
                    var marker = root.transform.Find("InspectionPoint");
                    Assert.That(marker, Is.Not.Null, path);

                    // Arbitrary facing: the animal should work in a rotated cage and in the inspection lab.
                    var facing = Quaternion.Euler(0, -64f, 0);
                    var toBooth = facing * Vector3.forward;
                    var seat = new Vector3(.3f, .4f, 0);
                    float near = float.NegativeInfinity, far = float.PositiveInfinity;
                    var firstStep = new Vector3[feet.Length];
                    var footTravel = new float[feet.Length];
                    bool sampledStep = false;
                    for (int frame = 0; frame < 120; frame++)
                    {
                        presentation.PresentInCage(5000 + frame / 8.0, 3, facing, seat, null, 0, null, 12);
                        animator.Update(1f / 8f);
                        var local = root.transform.localPosition - seat;
                        float depth = Vector3.Dot(local, toBooth);
                        near = Mathf.Max(near, depth);
                        far = Mathf.Min(far, depth);
                        Assert.That(local.magnitude, Is.LessThan(.32f), path);
                        Assert.That(local.y, Is.EqualTo(0).Within(.001f), path);
                        var muzzle = Vector3.ProjectOnPlane(marker.position - root.transform.position, Vector3.up);
                        Assert.That(Vector3.Angle(muzzle, toBooth), Is.LessThan(22f), path);
                        if (!animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Walk")) continue;
                        for (int i = 0; i < feet.Length; i++)
                        {
                            // Remove the root's travel so a sliding, frozen mesh fails.
                            var foot = root.transform.InverseTransformPoint(feet[i].position);
                            if (sampledStep) footTravel[i] = Mathf.Max(footTravel[i], Vector3.Distance(firstStep[i], foot));
                            else firstStep[i] = foot;
                        }
                        sampledStep = true;
                    }
                    Assert.That(near - far, Is.GreaterThan(.20f), path);
                    Assert.That(footTravel.Count(m => m > .015f), Is.GreaterThanOrEqualTo(2), path);
                }
                finally { Object.Destroy(root); }
            }
            yield return new ExitPlayMode();
            // Batch-mode tests can start with an unsaved, untitled scene. Unity cannot
            // restore that as a saved scene setup after returning from Play mode.
            if (scenes.Any(scene => scene.isActive && scene.isLoaded && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(scenes);
        }
    }
}
