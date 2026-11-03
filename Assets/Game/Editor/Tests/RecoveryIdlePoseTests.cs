using System.Collections;
using System.Reflection;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class RecoveryIdlePoseTests
    {
        private static void Set(object owner, string field, object value) => owner.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);
        private static void Tick(HeadYawLook look) => typeof(HeadYawLook)
            .GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(look, null);

        [Test]
        public void SustainedGazeDoesNotAccumulateTwistAndAcceptsNewRecoveryBase()
        {
            var player = new GameObject("Gaze regression");
            try
            {
                var mover = player.AddComponent<PlayerZombieMover>();
                var head = new GameObject("Head").transform;
                head.SetParent(player.transform, false);
                Quaternion neutral = Quaternion.Euler(8f, 3f, -4f);
                head.localRotation = neutral;
                var look = player.AddComponent<HeadYawLook>();
                Set(look, "mover", mover); Set(look, "head", head);
                Set(mover, "lookYaw", 40f); Set(mover, "pitch", 20f);
                Tick(look);
                Quaternion first = head.localRotation;
                for (int i = 0; i < 120; i++) Tick(look);
                Assert.That(Quaternion.Angle(first, head.localRotation), Is.LessThan(.05f));
                // A recovery animation supplies a new neutral pose while this writer is disabled.
                head.localRotation = neutral;
                Tick(look);
                Assert.That(Quaternion.Angle(first, head.localRotation), Is.LessThan(.05f));
            }
            finally { Object.DestroyImmediate(player); }
        }

        [UnityTest]
        public IEnumerator RecoveryDestinationUsesCurrentProceduralIdleInsteadOfIncomingClipPose()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            foreach (GameObject root in scene.GetRootGameObjects()) if (root.name == "VoiceChat") root.SetActive(false);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return null;
            var player = GameObject.Find("Player");
            var rig = player.GetComponent<ProceduralRig>();
            var animator = player.GetComponentInChildren<Animator>();
            var bones = animator.GetComponentsInChildren<Transform>(true);
            var firstPositions = new Vector3[bones.Length];
            var firstRotations = new Quaternion[bones.Length];
            var secondPositions = new Vector3[bones.Length];
            var secondRotations = new Quaternion[bones.Length];
            bool sampled = rig.SampleRecoveryIdle(bones, firstPositions, firstRotations);
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm })
            {
                Transform target = animator.GetBoneTransform(bone);
                if (target != null) target.localRotation *= Quaternion.Euler(45f, 65f, 25f);
            }
            // A disabled rig must also recover its nonserialized interface after a domain reload.
            Set(rig, "source", null);
            Set(rig, "probe", null);
            sampled &= rig.SampleRecoveryIdle(bones, secondPositions, secondRotations);
            float maximumAngle = 0f;
            for (int i = 0; i < bones.Length; i++) maximumAngle = Mathf.Max(maximumAngle,
                Quaternion.Angle(firstRotations[i], secondRotations[i]));
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Assert.That(sampled, Is.True);
            Assert.That(maximumAngle, Is.LessThan(.1f), "A prior clip/walking pose must not become the idle base");
        }
    }
}
