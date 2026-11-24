using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Feedback;
using DarkFantasy.Frank;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class FrankCharacterTests
    {
        [Test]
        public void AFootLandsOncePerStepAndOnlyWhileMoving()
        {
            var foot = new FootPlantDetector();
            int steps = 0;
            const float dt = 1f / 60f;
            // Two seconds of walking: the foot lifts 0.15 m and comes back once per second.
            for (int i = 0; i < 120; i++)
            {
                float height = .08f + Mathf.Max(0f, Mathf.Sin(i * dt * Mathf.PI * 2f)) * .15f;
                if (foot.Tick(height, dt, 1.2f)) steps++;
            }
            Assert.AreEqual(2, steps, "one landing per lift");
            var still = new FootPlantDetector();
            int idleSteps = 0;
            for (int i = 0; i < 120; i++)
                if (still.Tick(.08f + Mathf.Max(0f, Mathf.Sin(i * dt * Mathf.PI * 2f)) * .15f, dt, 0f)) idleSteps++;
            Assert.AreEqual(0, idleSteps, "a foot shuffling in place does not count as a step");
        }

        [Test]
        public void ATrembleNearTheGroundIsNotAStep()
        {
            var foot = new FootPlantDetector();
            int steps = 0;
            for (int i = 0; i < 200; i++) if (foot.Tick(.08f + (i % 2) * .02f, 1f / 60f, 1f)) steps++;
            Assert.AreEqual(0, steps);
        }

        [Test]
        public void TheShakeFadesWithDistance()
        {
            Assert.AreEqual(1f, CameraShake.Falloff(0f));
            Assert.AreEqual(1f, CameraShake.Falloff(CameraShake.Near));
            Assert.AreEqual(0f, CameraShake.Falloff(CameraShake.Far));
            float previous = 1f;
            for (float d = CameraShake.Near; d <= CameraShake.Far; d += .5f)
            {
                float f = CameraShake.Falloff(d);
                Assert.LessOrEqual(f, previous + 1e-5f, "never stronger further away");
                previous = f;
            }
        }

        [TestCase("Wood boot support", "HouseInteriorStone64", "Landing", FrankSurface.Wood)]
        [TestCase(null, "HouseInteriorOak64", "Corridor", FrankSurface.Wood)]
        [TestCase(null, "HouseInteriorStone64", "Basement slab", FrankSurface.Stone)]
        [TestCase(null, null, "Gravel road", FrankSurface.Gravel)]
        [TestCase(null, null, "Relief", FrankSurface.Soil)]
        public void FrankContactsUseTheSupportMaterial(string physics, string render, string name, FrankSurface expected)
            => Assert.AreEqual(expected, FrankContactAudio.ResolveSurface(physics, render, name));

        [Test]
        public void TheGroundMeshDistinguishesPackedRoadFromLeafLitter()
        {
            Assert.AreEqual(FrankSurface.Soil, FrankContactAudio.TerrainSurface(new Vector2(.2f, -30f), new Vector2(999f, 2.8f)));
            Assert.AreEqual(FrankSurface.Soil, FrankContactAudio.TerrainSurface(new Vector2(4f, -65f), new Vector2(.3f, 2.8f)));
            Assert.AreEqual(FrankSurface.Litter, FrankContactAudio.TerrainSurface(new Vector2(4f, -30f), new Vector2(999f, 2.8f)));
        }

        [Test]
        public void ThePunchKeepsLeftFootPlantedAndStepsThroughWithRightFoot()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FrankCharacterBuilder.PrefabPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                var animator = instance.GetComponentInChildren<Animator>();
                var poses = AssetDatabase.LoadAssetAtPath<FrankStrikePoses>(FrankGrabClipBuilder.PosePath);
                Assert.IsNotNull(poses);
                Assert.That(poses.FrameCount, Is.EqualTo(FrankCharacter.FinalStrikeFrame + 1));
                var joints = poses.Bind(animator);
                var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Vector3 lateral = animator.transform.right;
                float Width() => Vector3.Dot(left.position - right.position, lateral);
                float modelWidth = Width();
                var leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Vector3 forward = animator.transform.forward;
                float ShoulderTurn() => Vector3.Dot(rightShoulder.position - leftShoulder.position, forward);
                float Lean() => Vector3.Dot((rightShoulder.position + leftShoulder.position) * .5f - hips.position, forward);
                void Sample(int frame) => poses.Apply(joints, frame);
                Sample(0);
                Vector3 leftPlant = left.position, rightPlant = right.position;
                float standingHeight = hips.position.y;
                for (int frame = 0; frame < poses.FrameCount; frame++)
                {
                    Sample(frame);
                    Assert.That(Vector3.Distance(left.position, leftPlant), Is.LessThan(.035f), $"left foot in frame {frame}");
                    Assert.That(hips.position.y, Is.LessThanOrEqualTo(standingHeight + .045f), $"hips in frame {frame}");
                    Assert.That(Width(), Is.EqualTo(modelWidth).Within(.035f), $"model stance in frame {frame}");
                }
                Sample(4);
                Assert.That(Vector3.Dot(right.position - rightPlant, forward), Is.LessThan(-.24f));
                Assert.That(Mathf.Abs(right.position.y - rightPlant.y), Is.LessThan(.035f));
                Sample(5);
                float cockedShoulder = ShoulderTurn();
                Sample(FrankCharacter.FaceHitFrame);
                Assert.That(Vector3.Dot(right.position - rightPlant, forward), Is.GreaterThan(.17f));
                Assert.That(Mathf.Abs(right.position.y - rightPlant.y), Is.LessThan(.035f));
                Assert.That(ShoulderTurn(), Is.GreaterThan(cockedShoulder + .10f), "striking shoulder turns through the punch");
                float impactLean = Lean();
                Sample(FrankCharacter.FaceHitFrame + 1);
                Assert.That(Lean(), Is.GreaterThan(impactLean + .02f), "torso follows through after impact");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        [Test]
        public void TheAttackKeepsBothForearmsOutsideTheCoatAcrossTheAuthoredPoses()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FrankCharacterBuilder.PrefabPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                var animator = instance.GetComponentInChildren<Animator>();
                var poses = AssetDatabase.LoadAssetAtPath<FrankStrikePoses>(FrankGrabClipBuilder.PosePath);
                var joints = poses.Bind(animator);
                var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                var left = (animator.GetBoneTransform(HumanBodyBones.LeftUpperArm),
                    animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), animator.GetBoneTransform(HumanBodyBones.LeftHand));
                var right = (animator.GetBoneTransform(HumanBodyBones.RightUpperArm),
                    animator.GetBoneTransform(HumanBodyBones.RightLowerArm), animator.GetBoneTransform(HumanBodyBones.RightHand));

                for (int frame = 0; frame < poses.FrameCount; frame++)
                {
                    poses.Apply(joints, frame);
                    CheckArm(left, frame, "left");
                    CheckArm(right, frame, "right");
                }

                void CheckArm((Transform Shoulder, Transform Elbow, Transform Wrist) arm, int frame, string side)
                {
                    var (shoulder, elbow, wrist) = arm;
                    FrankCoatClearance.Aim(chest, shoulder, elbow, wrist, wrist.position);
                    float clearance = FrankCoatClearance.ForearmClearance(chest, shoulder.position, elbow.position, wrist.position);
                    Assert.That(clearance, Is.GreaterThanOrEqualTo(-.012f), $"{side} forearm in frame {frame}");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        [Test]
        public void ClearingTheCoatAdvancesThePunchWithoutChangingItsLine()
        {
            var chest = new GameObject("Coat space");
            try
            {
                var shoulder = Vector3.right * .415f;
                var chamber = new Vector3(.05f, .10f, .10f);
                var contact = new Vector3(.12f, .32f, .55f);
                var halfway = Vector3.Lerp(chamber, contact, .40f);
                var cleared = FrankCoatClearance.ClearStrikePoint(chest.transform, shoulder, chamber, contact, .40f);
                Assert.That(cleared.z, Is.GreaterThan(halfway.z));
                Assert.That(cleared.z, Is.EqualTo(.355f).Within(.001f));
                Assert.That(Vector3.Cross(cleared - chamber, contact - chamber).magnitude, Is.LessThan(.0001f));
                Assert.That(FrankCoatClearance.ClearStrikePoint(chest.transform, shoulder, chamber, contact, .85f),
                    Is.EqualTo(Vector3.Lerp(chamber, contact, .85f)));
            }
            finally { Object.DestroyImmediate(chest); }
        }

        [Test]
        public void TheFrankPrefabPlaysClipsThroughAHumanoidAvatar()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FrankCharacterBuilder.PrefabPath);
            Assert.IsNotNull(prefab);
            var animator = prefab.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator);
            Assert.IsTrue(animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman, "humanoid avatar");
            Assert.IsFalse(animator.applyRootMotion, "the farm moves Frank; clips never do");
            var controller = animator.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(controller);
            var states = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToArray();
            CollectionAssert.Contains(states, FrankCharacter.IdleState);
            CollectionAssert.Contains(states, FrankCharacter.WalkState);
            CollectionAssert.Contains(states, FrankCharacter.RunState);
            CollectionAssert.DoesNotContain(states, "Shove");
            CollectionAssert.Contains(states, FrankCharacter.StrikeState);
            Assert.IsNotNull(animator.GetComponent<FrankContactAudio>());
            var character = animator.GetComponent<FrankCharacter>();
            Assert.IsNotNull(new SerializedObject(character).FindProperty("plantedStrike").objectReferenceValue);
            Assert.IsNotNull(animator.GetComponent<FrankDialogueHead>());
        }

        [Test]
        public void FrankStandsOnTheFarmOnTheProxyEveryScriptFinds()
        {
            var scene = EditorSceneManager.OpenScene(FrankCharacterBuilder.FarmScenePath, OpenSceneMode.Single);
            var proxy = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == FrankCharacterBuilder.ProxyName);
            Assert.IsNotNull(proxy, "the proxy keeps its name");
            var character = proxy.GetComponentInChildren<FrankCharacter>(true);
            Assert.IsNotNull(character, "Frank's body is on the proxy");
            foreach (var r in proxy.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(character.transform)) Assert.IsFalse(r.enabled, "the stand-in look is hidden: " + r.name);
        }
    }
}
