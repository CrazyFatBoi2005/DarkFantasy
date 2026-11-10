using System.Collections;
using System.Text;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTests
{
    public class StoneScenePhysicsTests
    {
        [UnityTest]
        public IEnumerator RealStoneHeadBodyAndRepeatedRecovery()
        {
            if (!Application.isPlaying)
            {
                var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity", OpenSceneMode.Single);
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.name == "VoiceChat") root.SetActive(false);
                // Showcase props/actors are not part of the head/body-hit contract. Ragdoll
                // landings need clear floor on every run, independent of their resting direction.
                GameObject.Find("Stone_Target_Zombie").transform.position = new Vector3(200f, .02f, 200f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Stone collision test floor";
                floor.transform.position = new Vector3(200f, -.1f, 200f);
                floor.transform.localScale = new Vector3(20f, .2f, 20f);
            }
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            yield return null;
            yield return null;
            var target = GameObject.Find("Stone_Target_Zombie");
            var report = new StringBuilder();
            bool success = target != null;
            if (target != null)
            {
                var ragdoll = target.GetComponent<ZombieRagdoll>();
                var receiver = target.GetComponent<ZombieImpactReceiver>();
                var driver = target.GetComponent<PlayerZombieMover>();
                var hands = target.GetComponent<ItemHands>();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StoneItemSetupPath);
                var stoneObject = Object.Instantiate(prefab);
                var item = stoneObject.GetComponent<HeldItem>();
                stoneObject.GetComponent<Rigidbody>().useGravity = false;
                CursorLockMode originalCursor = Cursor.lockState;
                success &= driver.Autopilot && driver.enabled && !hands.enabled;
                var skeleton = target.GetComponentInChildren<Animator>();
                var trackedBones = new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
                    HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg };
                var lengths = new float[trackedBones.Length];
                for (int i = 0; i < lengths.Length; i++) lengths[i] = skeleton.GetBoneTransform(trackedBones[i]).localPosition.magnitude;
                for (int cycle = 0; cycle < 2; cycle++)
                {
                    ragdoll.GetHeadSphere(out Vector3 centre, out _);
                    // A real subsequent throw starts from a kinematic held stone. Do not
                    // carry speculative-CCD history across this fixture's teleport.
                    stoneObject.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    stoneObject.GetComponent<Rigidbody>().isKinematic = true;
                    item.Release(new ThrowLaunch(centre - Vector3.forward * 1.2f,
                        Vector3.forward * 12f, Vector3.zero, 0f, .09f));
                    float deadline = Time.time + 1f;
                    while (!ragdoll.Dead && Time.time < deadline) yield return null;
                    float knockedAt = Time.time;
                    bool knocked = ragdoll.KnockedDown && ragdoll.Dead;
                    report.AppendLine($"cycle={cycle} head collision knocked={knocked} cursorUnchanged={Cursor.lockState == originalCursor}");
                    success &= knocked && !driver.enabled && !hands.enabled
                        && Cursor.lockState == originalCursor;
                    if (!knocked) break;
                    // EditMode's test coroutine does not honour WaitForSeconds after entering
                    // Play; wait against the actual gameplay clock instead.
                    if (cycle == 0 && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                    {
                        while (Time.time < knockedAt + .5f) yield return null;
                        Capture(Camera.main, "Library/StoneValidation/head-knockdown-ascii.png");
                    }
                    float stillDownAt = knockedAt + 2.75f;
                    while (Time.time < stillDownAt) yield return null;
                    success &= ragdoll.Dead;
                    receiver.ApplyStoneHit(Vector3.forward * 12f, true);
                    deadline = Time.time + 4.5f;
                    int recoveryFrame = 0;
                    float nextCapture = Time.time;
                    float maximumLengthError = 0f;
                    while (ragdoll.Dead && Time.time < deadline)
                    {
                        if (ragdoll.Rising)
                        {
                            for (int i = 0; i < lengths.Length; i++)
                                maximumLengthError = Mathf.Max(maximumLengthError,
                                    Mathf.Abs(skeleton.GetBoneTransform(trackedBones[i]).localPosition.magnitude - lengths[i]));
                            if (cycle == 0 && Time.time >= nextCapture && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                            {
                                Camera view = Camera.main;
                                Vector3 oldPosition = view.transform.position;
                                Quaternion oldRotation = view.transform.rotation;
                                view.transform.position = target.transform.position + new Vector3(3f, 1.5f, -3f);
                                view.transform.LookAt(target.transform.position + Vector3.up * .8f);
                                Capture(view, $"Library/RecoveryValidation/external-{recoveryFrame++}.png");
                                view.transform.SetPositionAndRotation(oldPosition, oldRotation);
                                nextCapture = Time.time + .6f;
                            }
                        }
                        yield return null;
                    }
                    report.AppendLine($"recovery clip={target.GetComponent<ZombieRecovery>().LastClipName} maximumLocalBoneLengthError={maximumLengthError}");
                    success &= maximumLengthError < .0001f;
                    bool recovered = !ragdoll.Dead && !ragdoll.KnockedDown && driver.enabled
                        && driver.Autopilot && !hands.enabled && ragdoll.HeadHitCollider.enabled;
                    report.AppendLine($"cycle={cycle} recovered={recovered} position={target.transform.position} dead={ragdoll.Dead} rising={ragdoll.Rising} knocked={ragdoll.KnockedDown} driver={driver.enabled} auto={driver.Autopilot} hands={hands.enabled} headZone={ragdoll.HeadHitCollider.enabled} ragdollEnabled={ragdoll.enabled} time={Time.time} recoverAt={typeof(ZombieRagdoll).GetField("recoverAt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ragdoll)}");
                    success &= recovered && Cursor.lockState == originalCursor;
                    if (!recovered) break;
                }
                if (!ragdoll.Dead)
                {
                    Vector3 before = target.transform.position;
                    Vector3 torso = before + Vector3.up * .6f;
                    // Ragdoll landings move the target near props. Choose a genuinely clear
                    // body shot rather than accidentally testing an intervening prop collision.
                    Physics.SyncTransforms();
                    Vector3 bodyDirection = Vector3.forward;
                    bool clearBodyShot = false;
                    foreach (Vector3 direction in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
                    {
                        Vector3 start = torso - direction * 1.2f;
                        // The reused stone will be teleported to the launch point; its old
                        // resting collider cannot obstruct that future shot.
                        RaycastHit nearest = default;
                        bool found = false;
                        foreach (var hit in Physics.SphereCastAll(start, .09f, direction, 1.3f,
                            ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (hit.collider.transform.IsChildOf(stoneObject.transform)) continue;
                            if (!found || hit.distance < nearest.distance) { nearest = hit; found = true; }
                        }
                        if (!found || !nearest.collider.transform.IsChildOf(target.transform)) continue;
                        bool pushBlocked = false;
                        foreach (RaycastHit obstruction in Physics.SphereCastAll(torso, .36f, direction, .45f,
                            ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (obstruction.collider.transform.IsChildOf(target.transform)
                                || obstruction.collider.transform.IsChildOf(stoneObject.transform)) continue;
                            pushBlocked = true;
                            break;
                        }
                        if (pushBlocked) continue;
                        bodyDirection = direction;
                        clearBodyShot = true;
                        break;
                    }
                    success &= clearBodyShot;
                    var bodyProbe = stoneObject.AddComponent<CannonFlightProbe>();
                    stoneObject.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    stoneObject.GetComponent<Rigidbody>().isKinematic = true;
                    item.Release(new ThrowLaunch(torso - bodyDirection * 1.2f,
                        bodyDirection * 12f, Vector3.zero, 0f, .09f));
                    var thrownDiagnostic = stoneObject.GetComponent<ThrownStone>();
                    report.AppendLine($"body launch direction={bodyDirection} armed={thrownDiagnostic.Armed} enabled={thrownDiagnostic.enabled} held={item.IsHeld} actualVelocity={stoneObject.GetComponent<Rigidbody>().linearVelocity}");
                    float deadline = Time.time + 1f;
                    while ((target.transform.position - before).sqrMagnitude < .0025f && Time.time < deadline)
                        yield return null;
                    bool pushed = Vector3.ProjectOnPlane(target.transform.position - before, Vector3.up).magnitude > .04f;
                    report.AppendLine($"body collision pushed={pushed} displacement={target.transform.position - before} ragdoll={ragdoll.Dead} armed={stoneObject.GetComponent<ThrownStone>().Armed} push={receiver.PushVelocity} stone={stoneObject.transform.position} impactVelocity={stoneObject.GetComponent<ThrownStone>().LastImpactVelocity} firstImpact={thrownDiagnostic.LastImpactCollider} reported={thrownDiagnostic.LastImpactReported} classifiedHead={thrownDiagnostic.LastImpactWasHead} clearPath={clearBodyShot} collision={bodyProbe.Contact}");
                    success &= pushed && !ragdoll.Dead;
                    Vector3 diagnosticStart = target.transform.position;
                    receiver.ApplyStoneHit(Vector3.forward * 12f, false);
                    float pushUntil = Time.time + .4f;
                    while (Time.time < pushUntil) yield return null;
                    report.AppendLine($"direct push displacement={target.transform.position - diagnosticStart}");
                }
                var player = GameObject.Find("Player");
                var playerRagdoll = player != null ? player.GetComponent<ZombieRagdoll>() : null;
                var playerHands = player != null ? player.GetComponent<ItemHands>() : null;
                var playerDriver = player != null ? player.GetComponent<PlayerZombieMover>() : null;
                if (playerRagdoll != null && playerHands != null && playerDriver != null)
                {
                    bool hadHands = playerHands.enabled;
                    bool hadDriver = playerDriver.enabled;
                    bool began = playerRagdoll.KnockDown(Vector3.forward * 2f, 3f);
                    success &= began && !playerHands.enabled && !playerDriver.enabled;
                    float deadline = Time.time + 7.5f;
                    int eyeFrame = 0;
                    float nextEyeCapture = Time.time + 3f;
                    while (playerRagdoll.Dead && Time.time < deadline)
                    {
                        if (playerRagdoll.Rising && Time.time >= nextEyeCapture && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                        {
                            Capture(Camera.main, $"Library/RecoveryValidation/first-person-{eyeFrame++}.png");
                            nextEyeCapture = Time.time + .6f;
                        }
                        yield return null;
                    }
                    bool restored = !playerRagdoll.Dead && playerHands.enabled == hadHands
                        && playerDriver.enabled == hadDriver;
                    report.AppendLine($"local player control restored={restored}");
                    success &= restored;
                }
                Object.Destroy(stoneObject);
            }
            System.IO.File.WriteAllText("Library/stone-scene-results.txt", report.ToString());
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Assert.That(success, Is.True, report.ToString());
        }

        private static void Capture(Camera camera, string path)
        {
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var readback = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                target.Create();
                camera.targetTexture = target;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                Assert.That(UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request), Is.True);
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                readback.Apply();
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                System.IO.File.WriteAllBytes(path, readback.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(readback);
            }
        }

        private const string StoneItemSetupPath = "Assets/Game/Prefabs/Item_Stone.prefab";
    }
}
