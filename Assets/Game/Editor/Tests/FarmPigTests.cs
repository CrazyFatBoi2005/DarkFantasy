using System.Collections;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Net;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmPigTests
    {
        private const string Scene = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string Prefab = "Assets/Game/Art/FarmLivestock/Generated/LivestockPart02.prefab";

        [Test]
        public void BothSolidPigsShareTheSheepPastureAndOwnBathSpots()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Scene);
            try
            {
                var pigs = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FarmPig>()).ToArray();
                Assert.That(pigs, Has.Length.EqualTo(2));
                var round = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FarmSheepRound>()).Single();
                var sheepPoints = new SerializedObject(round).FindProperty("pastureWalk");
                foreach (var pig in pigs)
                {
                    Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(pig.gameObject), Is.EqualTo(Prefab));
                    Assert.That(pig.GetComponent<BoxCollider>().isTrigger, Is.False);
                    Assert.That(pig.GetComponent<Rigidbody>().isKinematic, Is.True);
                    Assert.That(pig.GetComponent<SkinnedMeshRenderer>().bones.Length, Is.EqualTo(6));
                    var points = new SerializedObject(pig).FindProperty("pasture");
                    Assert.That(points.arraySize, Is.EqualTo(sheepPoints.arraySize).And.GreaterThan(3));
                    for (int i = 0; i < points.arraySize; i++)
                        Assert.That(points.GetArrayElementAtIndex(i).objectReferenceValue,
                            Is.EqualTo(sheepPoints.GetArrayElementAtIndex(i).objectReferenceValue));
                }
                Assert.That(Vector3.Distance(new SerializedObject(pigs[0]).FindProperty("mudSpot").vector3Value,
                    new SerializedObject(pigs[1]).FindProperty("mudSpot").vector3Value), Is.GreaterThan(1f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [UnityTest]
        public IEnumerator SoloPigBlocksAPlayerRollsOnItsBackSplashesAndLeavesDirty()
        {
            EditorSceneManager.OpenScene(Scene);
            yield return new EnterPlayMode();
            yield return null;
            var boot = Object.FindAnyObjectByType<FarmSheepPlaytest>();
            Assert.That(boot.Launch(true, true), Is.True);
            var pig = Object.FindObjectsByType<FarmPig>(FindObjectsSortMode.None).Single(p => p.RightShoulder);
            var skin = pig.GetComponent<SkinnedMeshRenderer>();
            var mud = pig.GetComponent<FarmPigMud>();
            var mesh = new Mesh();
            var start = pig.transform.position;
            float distanceFromStart = 0f;
            var player = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetPlayer>();
            var controller = player.GetComponent<CharacterController>();
            var mover = player.GetComponent<PlayerBodyMover>();
            var previousFeet = player.transform.position;
            bool blocked = false, back = false, splashed = false, leftBath = false, braced = false;
            float largestKick = 0f;
            var lastKick = Quaternion.identity;
            float stop = Time.realtimeSinceStartup + 48f;
            try
            {
                while (Time.realtimeSinceStartup < stop && !leftBath)
                {
                    yield return null;
                    distanceFromStart = Mathf.Max(distanceFromStart, Vector3.Distance(start, pig.transform.position));
                    splashed |= mud.Airborne > 0;
                    if (pig.WallowAge > 2.7f && pig.WallowAge < 5.25f)
                    {
                        back |= Vector3.Dot(skin.bones[0].up, Vector3.up) < -.88f;
                        if (!braced) { lastKick = skin.bones[2].localRotation; braced = true; }
                        largestKick = Mathf.Max(largestKick, Quaternion.Angle(lastKick,skin.bones[2].localRotation));
                        skin.BakeMesh(mesh);
                        float contact = mesh.vertices.Min(v => v.y);
                        Assert.That(contact, Is.InRange(-.095f,.06f), "Back is in contact with the mud.");
                        if (!blocked)
                        {
                            Physics.SyncTransforms();
                            var hull = pig.GetComponent<BoxCollider>();
                            var side = pig.transform.right;
                            var feet = hull.bounds.center + side * 1.2f;
                            feet.y = pig.transform.position.y;
                            player.Teleport(feet, Quaternion.LookRotation(-side));
                            yield return new WaitForFixedUpdate();
                            Assert.That(hull.Raycast(new Ray(hull.bounds.center + side * 1.2f,-side),out _,2f), Is.True);
                            for (int i = 0; i < 20; i++)
                            {
                                float dt = Time.fixedDeltaTime;
                                var motion = PlayerControllerMotion.Move(controller, -side * 3.5f + Vector3.down, dt,
                                    mover.RuntimeStepHeight / player.transform.lossyScale.y, .04f, controller.isGrounded);
                                blocked |= (motion.Collisions & CollisionFlags.Sides) != 0;
                                yield return new WaitForFixedUpdate();
                            }
                            float separation = Vector3.Dot(player.transform.position - hull.bounds.center, side);
                            Assert.That(separation, Is.GreaterThan(.18f),
                                $"Player at {player.transform.position}, hull {hull.bounds}, blocked {blocked}");
                            player.Teleport(previousFeet,Quaternion.identity);
                        }
                    }
                    if (pig.IsMuddy && pig.WallowAge < 0f)
                    {
                        Assert.That(mud.Coverage, Is.GreaterThan(.98f));
                        var spot = new SerializedObject(pig).FindProperty("mudSpot").vector3Value;
                        leftBath = Vector3.Distance(pig.transform.position,spot) > .75f;
                    }
                }
                Assert.That(distanceFromStart, Is.GreaterThan(.4f));
                Assert.That(blocked && back && splashed && leftBath, Is.True,
                    $"blocked={blocked}, back={back}, splashes={splashed}, left dirty={leftBath}");
                Assert.That(largestKick, Is.GreaterThan(35f));
            }
            finally { Object.DestroyImmediate(mesh); }
            yield return new ExitPlayMode();
        }
    }
}
