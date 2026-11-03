using System.Collections;
using System.Collections.Generic;
using System.Text;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public class RecoveryLiveIdleTests
    {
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
            GameObject.Find("Player").transform.position = new Vector3(200f, .02f, 200f);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            float oldCaptureDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            var player = GameObject.Find("Player");
            var driver = player.GetComponent<PlayerZombieMover>();
            driver.Autopilot = true;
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
