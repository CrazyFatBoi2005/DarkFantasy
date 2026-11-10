using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Wardrobe;
using DarkFantasy.Teeth;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace DarkFantasy.Tests
{
    public sealed class GloomSproutTests
    {
        [Test]
        public void StandingArmsHangWithMedialPalmsAndMatchRecoveryIdle()
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath));
            try
            {
                var animator = model.GetComponent<Animator>();
                animator.Rebind(); animator.Update(0f);
                var bones = animator.GetComponentsInChildren<Transform>(true);
                using (var pose = new HybridLocomotionPose(animator,
                    GloomSproutMotionSetup.LoadClip("Walking"), GloomSproutMotionSetup.LoadClip("Running"),
                    bones, bones.Select(b => b.localPosition).ToArray(), bones.Select(b => b.localRotation).ToArray()))
                {
                    for (int frame = 0; frame < 180; frame++)
                        pose.Apply(1f / 60f, true, 0f, .7f, 0f, 1f, 3f, true, 1f);
                    foreach (bool left in new[] { true, false })
                    {
                        var hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                        var index = animator.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
                        var little = animator.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
                        var shoulder = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                        var middle = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                        Vector3 normal = model.transform.InverseTransformDirection(Vector3.Cross(
                            index.position - hand.position, little.position - hand.position).normalized);
                        Assert.That(Mathf.Abs(normal.x), Is.GreaterThan(.8f), "Palm plane must face inward/outward, not forward.");
                        // Arm hang is shoulder-to-wrist; authored wrist/finger tilt is independent.
                        Assert.That(Vector3.Dot((hand.position - shoulder.position).normalized, model.transform.up), Is.LessThan(-.85f));
                        Assert.That(Vector3.Dot((middle.position - hand.position).normalized, model.transform.up), Is.LessThan(0f),
                            "Relaxed fingers point down; authored wrist tilt must not turn the hand upside down.");
                        Quaternion standing = hand.rotation;
                        pose.Apply(0f, true, 0f, .7f, 0f, 1f, 3f, true, 1f, 0f, 0f, true);
                        Assert.That(Quaternion.Angle(standing, hand.rotation), Is.LessThan(.1f), "Recovery target must match standing idle.");
                    }
                }
            }
            finally { Object.DestroyImmediate(model); }
        }

        [Test]
        public void CarriedSphereStaysOutsideTorsoWithoutStretchOrAccumulation()
        {
            var root = new GameObject("Carry clearance fixture");
            try
            {
                var upper = new GameObject("Upper").transform; upper.SetParent(root.transform); upper.position = new Vector3(.2f, 1f, 0f);
                var elbow = new GameObject("Elbow").transform; elbow.SetParent(upper); elbow.position = new Vector3(.35f, .6f, 0f);
                var hand = new GameObject("Hand").transform; hand.SetParent(elbow); hand.position = new Vector3(.45f, .2f, 0f);
                var item = new GameObject("Carried sphere").transform; item.SetParent(hand); item.position = new Vector3(.2f, .2f, 0f);
                float upperLength = Vector3.Distance(upper.position, elbow.position);
                float forearmLength = Vector3.Distance(elbow.position, hand.position);
                var clearance = new ArmPoseClearance(upper, elbow, hand);
                Vector3 first = Vector3.zero;
                for (int frame = 0; frame < 60; frame++)
                {
                    clearance.RestoreOwnOutput();
                    clearance.Apply(Vector3.right, Vector3.up, Vector3.forward, Vector3.zero,
                        Vector3.up, .2f, 18f, 1f / 60f, false, 1f, item, Vector3.zero, .09f);
                    Assert.That(item.position.x, Is.GreaterThanOrEqualTo(.335f));
                    Assert.That(Vector3.Distance(upper.position, elbow.position), Is.EqualTo(upperLength).Within(.0001f));
                    Assert.That(Vector3.Distance(elbow.position, hand.position), Is.EqualTo(forearmLength).Within(.0001f));
                    if (frame == 0) first = item.position;
                    else Assert.That(Vector3.Distance(first, item.position), Is.LessThan(.002f));
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ArmClearanceSeparatesHandWithoutStretchOrAccumulation()
        {
            var root = new GameObject("Arm clearance regression");
            try
            {
                var upper = new GameObject("Upper").transform;
                var elbow = new GameObject("Elbow").transform;
                var hand = new GameObject("Hand").transform;
                upper.SetParent(root.transform, false); upper.localPosition = new Vector3(-.2f, 1f, 0f);
                elbow.SetParent(upper, false); elbow.localPosition = new Vector3(0f, -.3f, 0f);
                hand.SetParent(elbow, false); hand.localPosition = new Vector3(.2f, -.25f, 0f);
                float firstLength = Vector3.Distance(upper.position, elbow.position);
                float secondLength = Vector3.Distance(elbow.position, hand.position);
                var correction = new ArmPoseClearance(upper, elbow, hand);
                for (int frame = 0; frame < 240; frame++)
                {
                    correction.RestoreOwnOutput();
                    Assert.That(Quaternion.Angle(upper.localRotation, Quaternion.identity), Is.LessThan(.01f));
                    correction.Apply(Vector3.left, Vector3.up, Vector3.forward, new Vector3(0f, .5f, 0f),
                        Vector3.up, .2f, 18f, 1f / 60f, false);
                }
                Assert.That(hand.position.x, Is.LessThan(-.205f));
                Assert.That(Quaternion.Angle(upper.localRotation, Quaternion.identity), Is.LessThan(40f));
                Assert.That(Vector3.Distance(upper.position, elbow.position), Is.EqualTo(firstLength).Within(.0001f));
                Assert.That(Vector3.Distance(elbow.position, hand.position), Is.EqualTo(secondLength).Within(.0001f));
                correction.RestoreOwnOutput();
                correction.Apply(Vector3.left, Vector3.up, Vector3.forward, new Vector3(0f, .5f, 0f),
                    Vector3.up, .2f, 18f, 1f / 60f, true, .01f);
                Assert.That(Quaternion.Angle(upper.localRotation, Quaternion.identity), Is.LessThan(.4f),
                    "The entire correction, including hand avoidance, must obey a partial body mask.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void StandUpUsesSharedBindPoseAndStartsProneThenEndsUpright()
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath));
            var graph = PlayableGraph.Create("Shared bind get-up regression");
            try
            {
                var animator = model.GetComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind(); animator.Update(0f);
                var clip = GloomSproutMotionSetup.LoadClip("Stand_Up2");
                var playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetSpeed(0d);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(playable);
                graph.Play();
                Vector3 Front()
                {
                    var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                    var left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    var right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                    return Vector3.Cross(right.position - left.position, chest.position - hips.position).normalized;
                }
                playable.SetTime(0d); graph.Evaluate(0f);
                Assert.That(Front().y, Is.LessThan(-.8f), "Authored start must face the floor.");
                playable.SetTime(clip.length); graph.Evaluate(0f);
                Assert.That(Mathf.Abs(Front().y), Is.LessThan(.2f), "Authored end must stand upright.");
            }
            finally { graph.Destroy(); Object.DestroyImmediate(model); }
        }

        [Test]
        public void UnmappedAdditiveSpringCannotAccumulateRotationAtIdle()
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath));
            try
            {
                var animator = model.GetComponent<Animator>();
                var extra = new GameObject("Unmapped spring regression").transform;
                extra.SetParent(animator.transform, false);
                extra.localRotation = Quaternion.Euler(0f, 23f, 0f);
                Quaternion initial = extra.localRotation;
                var bones = animator.GetComponentsInChildren<Transform>(true);
                var positions = bones.Select(b => b.localPosition).ToArray();
                var rotations = bones.Select(b => b.localRotation).ToArray();
                var springs = new[] { new SpringChain.BoneSpring {
                    // A valid torque axis keeps this regression about additive accumulation,
                    // not the separate diagnostic for springs blind to vertical acceleration.
                    Bone = extra, SwingAxis = Vector3.right, SwingLever = new Vector3(0f, 1f, 1f).normalized, RestOffsetDegrees = 15f,
                    Stiffness = 60f, Damping = 12f, MaxDegrees = 25f } };
                var chain = new SpringChain();
                chain.Bind(springs);
                Vector3 rootPosition = model.transform.position;
                Quaternion rootRotation = model.transform.rotation;
                using (var pose = new HybridLocomotionPose(animator,
                    GloomSproutMotionSetup.LoadClip("Walking"), GloomSproutMotionSetup.LoadClip("Running"),
                    bones, positions, rotations, springs))
                {
                    for (int frame = 0; frame < 120; frame++)
                    {
                        pose.Apply(1f / 60f, frame % 5 == 0, 0f, .7f, 0f, 1f, 2f, true, 0f);
                        chain.Tick(1f / 60f, springs, Vector3.zero, 1f, true, additivePose: true);
                        Assert.That(Quaternion.Angle(initial, extra.localRotation), Is.EqualTo(15f).Within(.01f));
                    }
                }
                Assert.That(Vector3.Distance(rootPosition, model.transform.position), Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(rootRotation, model.transform.rotation), Is.LessThan(.01f));
            }
            finally { Object.DestroyImmediate(model); }
        }

        [Test]
        public void NativeBaseKeepsTopologyWeightsAndHumanoid()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath);
            Assert.That(prefab, Is.Not.Null);
            var animator = prefab.GetComponent<Animator>();
            Assert.That(animator.avatar.isValid && animator.avatar.isHuman, Is.True);
            var skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.That(skin.sharedMesh.triangles.Length / 3, Is.EqualTo(1544));
            Assert.That(skin.sharedMesh.isReadable, Is.True);
            Assert.That(skin.bones.Count(b => b.name.Contains("Hand")), Is.GreaterThan(20), "Native finger weights must not collapse to the old 19-bone rig.");
            Assert.That(skin.sharedMaterials.Length, Is.EqualTo(1));
            Assert.That(animator.runtimeAnimatorController, Is.Null);
            Assert.That(animator.applyRootMotion, Is.False);
        }

        [Test]
        public void SpawnPrefabUsesNewBaseAndSuppliedClips()
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.PlayerPath));
            try
            {
                var animator = instance.GetComponentInChildren<Animator>(true);
                var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Assert.That(animator.gameObject.name, Is.EqualTo("GloomSprout"));
                Assert.That(RigMetrics.Measure(animator, skin).IsValid, Is.True);
                var rig = new SerializedObject(instance.GetComponent<ProceduralRig>());
                Assert.That(rig.FindProperty("animator").objectReferenceValue, Is.EqualTo(animator));
                Assert.That(rig.FindProperty("walkingClip").objectReferenceValue, Is.EqualTo(GloomSproutMotionSetup.LoadClip("Walking")));
                Assert.That(rig.FindProperty("runningClip").objectReferenceValue, Is.EqualTo(GloomSproutMotionSetup.LoadClip("Running")));
                var recovery = new SerializedObject(instance.GetComponent<PlayerRecovery>());
                Assert.That(recovery.FindProperty("clips").arraySize, Is.EqualTo(2));
                Assert.That(recovery.FindProperty("clips").GetArrayElementAtIndex(0).objectReferenceValue, Is.EqualTo(GloomSproutMotionSetup.LoadClip("Stand_Up2")));
                var hands = new SerializedObject(instance.GetComponent<ItemHands>());
                var socket = hands.FindProperty("rightSocket").objectReferenceValue as Transform;
                Assert.That(socket, Is.Not.Null);
                Assert.That(socket.IsChildOf(animator.GetBoneTransform(HumanBodyBones.RightHand)), Is.True);
                Assert.That(socket.lossyScale.x, Is.EqualTo(1f).Within(.001f));
                Assert.That(instance.GetComponent<CharacterWardrobe>().ModelRoot, Is.EqualTo(animator.transform));
                Assert.That(instance.GetComponent<ToothMouth>(), Is.Not.Null);
                Assert.That(instance.GetComponentsInChildren<ToothSocket>(true).Length, Is.EqualTo(33));
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test]
        public void ReapplyingDoesNotDuplicateModelOrSocketsOrMoveHost()
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.PlayerPath));
            try
            {
                instance.transform.position = new Vector3(8f, 2f, -3f);
                var before = instance.transform.position;
                GloomSproutSetup.ApplyToHost(instance);
                GloomSproutSetup.ApplyToHost(instance);
                Assert.That(instance.GetComponentsInChildren<Animator>(true).Length, Is.EqualTo(1));
                Assert.That(instance.GetComponentsInChildren<Transform>(true).Count(t => t.name == "ItemSocket_R"), Is.EqualTo(1));
                foreach (var group in instance.GetComponentsInChildren<WardrobeSocket>(true).GroupBy(s => s.SlotId))
                    Assert.That(group.Count(), Is.EqualTo(1), group.Key);
                Assert.That(Vector3.Distance(instance.transform.position, before), Is.LessThan(.001f));
            }
            finally { Object.DestroyImmediate(instance); }
        }

        [Test]
        public void ReplacingOriginalRigPreservesUnmappedChestSpringTuning()
        {
            var host = new GameObject("Original rig replacement regression");
            try
            {
                var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Models/zombie-rigged.fbx");
                Assert.That(original, Is.Not.Null);
                var model = Object.Instantiate(original, host.transform);
                var oldAnimator = model.GetComponent<Animator>();
                Assert.That(oldAnimator.GetBoneTransform(HumanBodyBones.Chest), Is.Null,
                    "This fixture exercises a bone present in the hierarchy but missing from its humanoid mapping.");
                var oldChest = ProceduralBenchSetup.FindBone(oldAnimator, HumanBodyBones.Chest);
                Assert.That(oldChest, Is.Not.Null);
                var rig = host.AddComponent<ProceduralRig>();
                var before = new SerializedObject(rig);
                before.FindProperty("animator").objectReferenceValue = oldAnimator;
                before.FindProperty("skin").objectReferenceValue = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
                ProceduralBenchSetup.WriteSprings(before, oldAnimator);
                var springs = before.FindProperty("springs");
                int tunedRows = 0;
                for (int i = 0; i < springs.arraySize; i++)
                {
                    var entry = springs.GetArrayElementAtIndex(i);
                    if (entry.FindPropertyRelative("Bone").objectReferenceValue != oldChest) continue;
                    entry.FindPropertyRelative("Stiffness").floatValue = 173f;
                    entry.FindPropertyRelative("RestOffsetDegrees").floatValue = 7.25f;
                    tunedRows++;
                }
                Assert.That(tunedRows, Is.EqualTo(1));
                before.ApplyModifiedPropertiesWithoutUndo();

                GloomSproutSetup.ApplyToHost(host);

                var chest = host.GetComponentInChildren<Animator>(true).GetBoneTransform(HumanBodyBones.Chest);
                Assert.That(chest, Is.Not.Null);
                springs = new SerializedObject(rig).FindProperty("springs");
                int chestRows = 0;
                for (int i = 0; i < springs.arraySize; i++)
                {
                    var entry = springs.GetArrayElementAtIndex(i);
                    var bone = entry.FindPropertyRelative("Bone").objectReferenceValue;
                    Assert.That(bone, Is.Not.Null, $"Spring {i} lost its bone during replacement.");
                    if (bone != chest) continue;
                    chestRows++;
                    Assert.That(entry.FindPropertyRelative("Stiffness").floatValue, Is.EqualTo(173f));
                    Assert.That(entry.FindPropertyRelative("RestOffsetDegrees").floatValue, Is.EqualTo(7.25f));
                }
                Assert.That(chestRows, Is.EqualTo(1), "Replacement must reuse the tuned spring rather than add a default duplicate.");
            }
            finally { Object.DestroyImmediate(host); }
        }

        [TestCase("Walking")]
        [TestCase("Running")]
        [TestCase("Stand_Up2")]
        [TestCase("Stand_Up4")]
        public void NativeClipsDeformSkinWithoutMovingHost(string name)
        {
            var host = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath));
            var baked = new Mesh(); var graph = PlayableGraph.Create("Gloom pose validation");
            try
            {
                var animator = host.GetComponent<Animator>(); var skin = host.GetComponentInChildren<SkinnedMeshRenderer>();
                var origin = host.transform.position;
                var clip = GloomSproutMotionSetup.LoadClip(name);
                Assert.That(clip != null && clip.isHumanMotion, Is.True);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable = AnimationClipPlayable.Create(graph, clip); playable.SetSpeed(0);
                AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(playable); graph.Play();
                playable.SetTime(0); graph.Evaluate(0); skin.BakeMesh(baked); var first = baked.vertices;
                float largest = 0f;
                for (int sample = 1; sample <= 4; sample++)
                {
                    playable.SetTime(clip.length * sample / 5f); graph.Evaluate(0); skin.BakeMesh(baked);
                    var vertices = baked.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Assert.That(float.IsNaN(vertices[i].sqrMagnitude) || float.IsInfinity(vertices[i].sqrMagnitude), Is.False);
                        largest = Mathf.Max(largest, Vector3.Distance(first[i], vertices[i]));
                    }
                }
                Assert.That(largest, Is.GreaterThan(.001f));
                Assert.That(Vector3.Distance(host.transform.position, origin), Is.LessThan(.001f));
            }
            finally { graph.Destroy(); Object.DestroyImmediate(baked); Object.DestroyImmediate(host); }
        }
    }
}
