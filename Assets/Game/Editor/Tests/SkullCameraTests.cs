using System.Collections;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class SkullCameraTests
    {
        [Test] public void EyeMountIsWithinSkullHeightAndBeyondItsFace()
        {
            var skull = new Bounds(new Vector3(.02f, 1.6f, -.01f), new Vector3(.18f, .2f, .22f));
            var eye = ZombieHeadCamera.ResolveSkullEye(skull, .6f, .04f);
            Assert.That(eye.y, Is.InRange(skull.min.y, skull.max.y));
            Assert.That(eye.z - skull.max.z, Is.EqualTo(.04f).Within(.00001f));
            Assert.That(eye.z, Is.GreaterThan(0f), "The camera must not sit behind the chest.");
        }

        [UnityTest] public IEnumerator RealSkeletonEyeStaysAtSkullHeightAcrossLookAndMovement()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            GameObject actor = null, floor = null;
            try
            {
                floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.position = new Vector3(600, -.5f, 600);
                floor.transform.localScale = new Vector3(30, 1, 30);
                Physics.SyncTransforms();
                actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab"),
                    new Vector3(600, .05f, 600), Quaternion.Euler(0, 70, 0));
                var mover = actor.GetComponent<PlayerZombieMover>();
                mover.Autopilot = true;
                var skull = actor.GetComponent<WatcherUhpaLocomotion>().Model.GetComponent<WatcherFloatingSkull>().SkullRenderer;
                float restBottom = skull.bounds.min.y - actor.transform.position.y;
                float restTop = skull.bounds.max.y - actor.transform.position.y;
                yield return null; yield return null;
                var eye = actor.GetComponentInChildren<Camera>();
                var camera = eye.GetComponent<ZombieHeadCamera>();
                Assert.That(eye.transform.position.y - actor.transform.position.y, Is.InRange(restBottom, restTop));
                Assert.That(actor.transform.InverseTransformPoint(eye.transform.position).z, Is.GreaterThan(.05f));
                foreach (var look in new[] { new Vector2(75, 55), new Vector2(-75, -55), Vector2.zero })
                {
                    mover.Autopilot = false;
                    var expected = Quaternion.Euler(look.x, actor.transform.eulerAngles.y + look.y, 0);
                    mover.BeginRecoveryLook(expected); mover.EndRecoveryLook(); mover.Autopilot = true;
                    for (int frame = 0; frame < 8; frame++) yield return null;
                    Assert.That(Quaternion.Angle(eye.transform.rotation, expected), Is.LessThan(.1f));
                    Assert.That(Mathf.Abs(Vector3.Dot(eye.transform.right, Vector3.up)), Is.LessThan(.001f), "No inherited skull roll.");
                    Assert.That(eye.transform.position.y - actor.transform.position.y, Is.GreaterThan(1.4f), "Looking must not drop the lens into the ribcage.");
                }
                Vector3 localEye = actor.transform.InverseTransformPoint(eye.transform.position);
                Vector3 start = actor.transform.position;
                mover.AutoMove = Vector2.up; mover.AutoSprint = true;
                for (int frame = 0; frame < 30; frame++) yield return null;
                Assert.That(Vector3.Distance(start, actor.transform.position), Is.GreaterThan(.01f));
                var movingEye = actor.transform.InverseTransformPoint(eye.transform.position);
                Assert.That(Vector2.Distance(new Vector2(localEye.x, localEye.z), new Vector2(movingEye.x, movingEye.z)), Is.LessThan(.005f), "Movement must not drag the eye behind the body.");
                Assert.That(camera.TryGetStandingEyePose(out var standing, out var rotation), Is.True);
                Assert.That(Vector3.Distance(standing, eye.transform.position), Is.LessThan(.02f));
            }
            finally
            {
                if (actor != null) Object.DestroyImmediate(actor);
                if (floor != null) Object.DestroyImmediate(floor);
            }
            yield return new ExitPlayMode();
        }
    }
}