using System.Collections;
using System.Collections.Generic;
using System.Text;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEditor;
using DarkFantasy.Items;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class RecoveryLiveIdleTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void RecoveryResetCanSampleTheSettledNonzeroStance(bool settlePoseShift)
        {
            var bone = new GameObject("Recovery stance arm").transform;
            try
            {
                var springs = new[] { new SpringChain.BoneSpring {
                    Bone = bone, Stiffness = 90f, Damping = 17f, MaxDegrees = 45f,
                    SwingAxis = Vector3.forward, SwingLever = new Vector3(-.707f, -.707f, 0f),
                    RestOffsetDegrees = 7f } };
                var chain = new SpringChain();
                chain.Bind(springs);
                chain.SetPoseShiftTarget(springs, bone, 28f);
                chain.ResetMotion(settlePoseShift);
                chain.Tick(0f, springs, Vector3.zero, 1f, true);
                float angle = Vector3.SignedAngle(Vector3.up, bone.localRotation * Vector3.up, Vector3.forward);
                Assert.That(angle, Is.EqualTo(settlePoseShift ? 35f : 7f).Within(.001f),
                    "Recovery samples the declared stance immediately; ordinary reset retains its gradual return.");
            }
            finally { Object.DestroyImmediate(bone.gameObject); }
        }

        [UnityTest]
        public IEnumerator RecoverySamplerUsesStanceQueuedWhileRigWasDisabled()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            foreach (GameObject root in scene.GetRootGameObjects()) if (root.name == "VoiceChat") root.SetActive(false);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(200f, -.1f, 200f);
            floor.transform.localScale = new Vector3(20f, .2f, 20f);
            var scenePlayer = GameObject.Find("Player");
            scenePlayer.transform.position = new Vector3(200f, .02f, 200f);
            var settings = new SerializedObject(scenePlayer.GetComponent<ItemHands>());
            settings.FindProperty("startingItem").objectReferenceValue = null;
            settings.ApplyModifiedPropertiesWithoutUndo();
            yield return new EnterPlayMode();
            var player = GameObject.Find("Player");
            player.GetComponent<PlayerZombieMover>().Autopilot = true;
            float until = Time.time + 2f;
            while (Time.time < until) yield return null;
            var animator = player.GetComponentInChildren<Animator>();
            var arm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var rig = player.GetComponent<ProceduralRig>();
            rig.enabled = false;
            rig.SetPoseShift(arm, -20f);
            var bones = animator.GetComponentsInChildren<Transform>();
            bool sampled = rig.SampleRecoveryIdle(bones, new Vector3[bones.Length], new Quaternion[bones.Length]);
            Quaternion immediate = arm.localRotation;
            rig.enabled = true;
            until = Time.time + 1f;
            while (Time.time < until) yield return null;
            float difference = Quaternion.Angle(immediate, arm.localRotation);
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Assert.That(sampled, Is.True);
            Assert.That(difference, Is.LessThan(5f), "The sampled get-up destination must include the latest queued stance, without a later arm correction.");
        }

        [UnityTest]
        public IEnumerator GetUpReturnsToTheActualSettledStandingPose()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            foreach (GameObject root in scene.GetRootGameObjects()) if (root.name == "VoiceChat") root.SetActive(false);
            // Compare the same flat terrain; dungeon props legitimately change leg IK.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Idle comparison floor";
            floor.transform.position = new Vector3(200f, -.1f, 200f);
            floor.transform.localScale = new Vector3(20f, .2f, 20f);
            var scenePlayer = GameObject.Find("Player");
            scenePlayer.transform.position = new Vector3(200f, .02f, 200f);
            // This compares neutral standing, not the separate carry-pose blend after get-up.
            var handSettings = new SerializedObject(scenePlayer.GetComponent<ItemHands>());
            handSettings.FindProperty("startingItem").objectReferenceValue = null;
            handSettings.ApplyModifiedPropertiesWithoutUndo();
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            float oldCaptureDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            var player = GameObject.Find("Player");
            var driver = player.GetComponent<PlayerZombieMover>();
            driver.Autopilot = true;
            bool emptyHands = player.GetComponent<ItemHands>().Held == null;
            float until = Time.time + 2f;
            while (Time.time < until) yield return null;
            var animator = player.GetComponentInChildren<Animator>();
            var bones = new List<Transform>();
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var bone = animator.GetBoneTransform((HumanBodyBones)i);
                if (bone != null) bones.Add(bone);
            }
            var rotations = new Quaternion[bones.Count];
            for (int i = 0; i < bones.Count; i++) rotations[i] = bones[i].localRotation;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            float standingHeight = head.position.y - player.transform.position.y;
            float standingBend = MaximumKneeBend(animator);
            var ragdoll = player.GetComponent<ZombieRagdoll>();
            bool began = ragdoll.KnockDown(Vector3.forward * 1.5f, .2f);
            until = Time.time + 5f;
            while (ragdoll.Dead && Time.time < until) yield return null;
            var report = new StringBuilder();
            float endAngle = Compare(bones, rotations, report, "handoff");
            until = Time.time + .8f;
            while (Time.time < until) yield return null;
            float settledAngle = Compare(bones, rotations, report, "settled");
            float heightError = Mathf.Abs(head.position.y - player.transform.position.y - standingHeight);
            float settledBend = MaximumKneeBend(animator);
            report.AppendLine($"began={began} recovered={!ragdoll.Dead} standingHeight={standingHeight} currentHeight={head.position.y - player.transform.position.y} endAngle={endAngle} settledAngle={settledAngle} heightError={heightError} standingKneeBend={standingBend} settledKneeBend={settledBend}");
            System.IO.File.WriteAllText("Library/recovery-live-idle.txt", report.ToString());
            bool recovered = !ragdoll.Dead;
            Time.captureDeltaTime = oldCaptureDelta;
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Assert.That(emptyHands, Is.True, "Neutral idle fixture must start empty-handed.");
            Assert.That(began && recovered, Is.True, report.ToString());
            Assert.That(settledAngle, Is.LessThan(5f), report.ToString());
            Assert.That(endAngle, Is.LessThan(5f), report.ToString());
            Assert.That(heightError, Is.LessThan(.01f), report.ToString());
            Assert.That(settledBend, Is.LessThanOrEqualTo(standingBend + 5f), report.ToString());
        }

        private static float MaximumKneeBend(Animator animator)
        {
            float maximum = 0f;
            foreach (bool left in new[] { true, false })
            {
                Transform hip = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                Transform knee = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                Transform foot = animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                maximum = Mathf.Max(maximum, 180f - Vector3.Angle(hip.position - knee.position, foot.position - knee.position));
            }
            return maximum;
        }

        private static float Compare(List<Transform> bones, Quaternion[] rotations, StringBuilder report, string phase)
        {
            float maximum = 0f;
            for (int i = 0; i < bones.Count; i++)
            {
                float angle = Quaternion.Angle(rotations[i], bones[i].localRotation);
                // A different leg can lead after landing. Compare torso/head/arms orientation,
                // and separately compare standing height and physical knee flexion, not foot twist.
                if (!bones[i].name.Contains("Leg") && !bones[i].name.Contains("Foot") && !bones[i].name.Contains("Toe"))
                    maximum = Mathf.Max(maximum, angle);
                if (angle > 2f) report.AppendLine($"{phase} {bones[i].name} angle={angle:F3} before={rotations[i].eulerAngles} after={bones[i].localEulerAngles}");
            }
            return maximum;
        }
    }
}
