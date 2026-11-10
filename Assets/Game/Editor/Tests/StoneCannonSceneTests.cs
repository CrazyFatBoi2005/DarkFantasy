using System.Collections;
using System.Text;
using DarkFantasy.Items;
using DarkFantasy.Feedback;
using DarkFantasy.Net;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DarkFantasy.Locomotion;
using UnityEditor.SceneManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using NUnit.Framework;

namespace DarkFantasy.EditorTests
{
    public sealed class CannonFlightProbe : MonoBehaviour
    {
        public string Contact { get; private set; } = "none";
        private void OnCollisionEnter(Collision collision)
        {
            var receiver = collision.collider.GetComponentInParent<ZombieImpactReceiver>();
            var ragdoll = receiver != null ? receiver.Ragdoll : null;
            var net = receiver != null ? receiver.GetComponent<NetPlayer>() : null;
            var attachedRagdoll = collision.collider.GetComponentInParent<ZombieRagdoll>();
            Contact = collision.collider.name + " parent=" + collision.collider.transform.root.name
                + " point=" + (collision.contactCount > 0 ? collision.GetContact(0).point.ToString("F4") : "none")
                + $" receiver={receiver != null} receiverEnabled={(receiver != null && receiver.isActiveAndEnabled)} cachedRagdoll={ragdoll != null}"
                + $" attachedRagdoll={attachedRagdoll != null} cachedMatchesAttached={ragdoll == attachedRagdoll}"
                + $" dead={(ragdoll != null && ragdoll.Dead)} canRagdoll={(ragdoll != null && ragdoll.CanRagdoll)} ragdollEnabled={(ragdoll != null && ragdoll.isActiveAndEnabled)}"
                + $" colliderBounds={collision.collider.bounds} closestStone={collision.collider.ClosestPoint(transform.position):F4}"
                + $" net={net != null} spawned={(net != null && net.IsSpawned)} server={(net != null && net.IsServer)} owner={(net != null && net.IsOwner)}";
            if (ragdoll != null && collision.contactCount > 0)
                Contact += $" headColliderMatch={collision.collider == ragdoll.HeadHitCollider} headContact={receiver.IsHeadContact(collision.GetContact(0).point, .1f)}";
        }
    }

    public sealed class StoneCannonSceneTests
    {
        [UnityTest]
        public IEnumerator CannonRealHeadProjectileAndRepeatedLocalRecovery()
        {
            if (!Application.isPlaying)
            {
                var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity", OpenSceneMode.Single);
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.name == "VoiceChat") root.SetActive(false);
                // The shared showcase now has other actors across the old firing lane.
                // Keep the real cannon/player, but give this physics contract a clear test floor.
                var scenePlayer = GameObject.Find("Player");
                var sceneCannon = Object.FindFirstObjectByType<StoneCannon>();
                Vector3 offset = new Vector3(200f, .02f, 200f) - scenePlayer.transform.position;
                scenePlayer.transform.position += offset;
                sceneCannon.transform.position += offset;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Cannon test floor";
                floor.transform.position = new Vector3(200f, -.1f, 200f);
                floor.transform.localScale = new Vector3(20f, .2f, 20f);
                var handSettings = new SerializedObject(scenePlayer.GetComponent<ItemHands>());
                handSettings.FindProperty("startingItem").objectReferenceValue = null;
                handSettings.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();
            var report = new StringBuilder();
            bool success = true;
            float settle = Time.time + .5f;
            while (Time.time < settle) yield return null;
            var cannon = Object.FindFirstObjectByType<StoneCannon>();
            var player = GameObject.Find("Player");
            var ragdoll = player != null ? player.GetComponent<ZombieRagdoll>() : null;
            success &= cannon != null && ragdoll != null;
            if (cannon != null && ragdoll != null)
            {
                var driver = player.GetComponent<PlayerZombieMover>();
                var hands = player.GetComponent<ItemHands>();
                bool hadDriver = driver.enabled, hadHands = hands.enabled;
                for (int cycle = 0; cycle < 2; cycle++)
                {
                    ragdoll.GetHeadSphere(out Vector3 initialHead, out float headRadius);
                    Vector3 initialRoot = player.transform.position;
                    if (cycle > 0)
                    {
                        // A recovered body can turn its head behind its own capsule. Pick the
                        // exposed side for this head-hit test rather than requiring a body shot.
                        Vector3 exposed = Vector3.ProjectOnPlane(initialHead - initialRoot, Vector3.up);
                        if (exposed.sqrMagnitude < .0001f) exposed = player.transform.forward;
                        cannon.transform.position = initialHead + exposed.normalized * 4f;
                    }
                    if (cycle == 0) Capture(Camera.main, "Library/HeadImpactValidation/cannon-normal.png");
                    // Regression: authoring direction must not survive a runtime target relocation.
                    if (cycle == 0) cannon.transform.Rotate(0f, 180f, 0f);
                    if (cycle == 0)
                    {
                        // Isolation must not turn into permission to shoot through actual geometry.
                        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        blocker.name = "Intentional cannon obstruction";
                        blocker.transform.position = (cannon.transform.position + initialHead) * .5f;
                        blocker.transform.localScale = Vector3.one * 1.5f;
                        Physics.SyncTransforms();
                        bool obstructionRejected = !cannon.FireAtLocalHead() && cannon.LastLaunchedStone == null;
                        report.AppendLine($"intentionalObstructionRejected={obstructionRejected}");
                        success &= obstructionRejected;
                        Object.DestroyImmediate(blocker);
                        Physics.SyncTransforms();
                    }
                    HeldItem previousShot = cannon.LastLaunchedStone;
                    bool previousStillMoving = previousShot != null
                        && previousShot.GetComponent<Rigidbody>().linearVelocity.sqrMagnitude > .16f;
                    bool previousSpent = previousShot != null && !previousShot.GetComponent<ThrownStone>().Armed;
                    bool fired = cannon.FireAtLocalHead();
                    report.AppendLine($"cycle={cycle} fired={fired} status={cannon.Status} muzzle={cannon.Muzzle.position}");
                    var aimed = cannon.LastTarget;
                    Vector3 aimedHead = Vector3.zero;
                    if (aimed != null) aimed.GetHeadSphere(out aimedHead, out _);
                    report.AppendLine($"actualTarget={(aimed != null ? aimed.name : "none")} matchesPlayer={aimed == ragdoll} targetRoot={(aimed != null ? aimed.transform.position : Vector3.zero):F4} targetHead={aimedHead:F4} cannonForward={cannon.transform.forward:F4} muzzleLocal={cannon.Muzzle.localPosition:F4}");
                    success &= fired && aimed == ragdoll;
                    if (!fired) break;
                    var item = cannon.LastLaunchedStone;
                    if (cycle > 0)
                    {
                        bool usedFreeSlot = !previousStillMoving || item != previousShot;
                        report.AppendLine($"previousSpent={previousSpent} previousStillMoving={previousStillMoving} usedFreeSlot={usedFreeSlot}");
                        success &= previousSpent && usedFreeSlot;
                    }
                    bool armed = item != null && item.GetComponent<ThrownStone>().Armed;
                    bool finiteVelocity = item != null && item.GetComponent<Rigidbody>().linearVelocity.magnitude > 1f;
                    bool repeatedBlocked = !cannon.FireAtLocalHead();
                    success &= armed && finiteVelocity && repeatedBlocked && !ragdoll.Dead;
                    var probe = item.gameObject.AddComponent<CannonFlightProbe>();
                    var body = item.GetComponent<Rigidbody>();
                    var stone = item.GetComponent<ThrownStone>();
                    report.AppendLine($"headInitial={initialHead:F4} radius={headRadius:F4} rootInitial={initialRoot:F4} stoneInitial={body.position:F4} launchVelocity={body.linearVelocity:F4}");
                    float deadline = Time.time + 1.5f;
                    float nextSample = Time.time;
                    while (!ragdoll.Dead && Time.time < deadline)
                    {
                        if (Time.time >= nextSample)
                        {
                            ragdoll.GetHeadSphere(out Vector3 currentHead, out _);
                            report.AppendLine($"flight t={Time.time:F3} stone={body.position:F4} velocity={body.linearVelocity:F4} head={currentHead:F4} armed={stone.Armed} collision={probe.Contact}");
                            nextSample = Time.time + .05f;
                        }
                        yield return null;
                    }
                    ragdoll.GetHeadSphere(out Vector3 finalHead, out _);
                    report.AppendLine($"headFinal={finalHead:F4} rootDelta={player.transform.position - initialRoot:F4} stoneFinal={body.position:F4} lastImpactVelocity={stone.LastImpactVelocity:F4} armed={stone.Armed} collision={probe.Contact}");
                    bool knocked = ragdoll.Dead && ragdoll.KnockedDown;
                    report.AppendLine($"cycle={cycle} realCollisionKnocked={knocked} armedAtLaunch={armed} repeatedBlocked={repeatedBlocked}");
                    success &= knocked;
                    if (!knocked) break;
                    var feedback = player.GetComponent<HeadImpactFeedback>();
                    report.AppendLine($"cycle={cycle} headFeedbackIntensity={(feedback != null ? feedback.VisualIntensity : -1f)}");
                    success &= feedback != null && feedback.VisualIntensity > 0f;
                    if (cycle == 0)
                    {
                        float captureAt = Time.time + .12f;
                        while (Time.time < captureAt) yield return null;
                        Capture(Camera.main, "Library/HeadImpactValidation/cannon-head-hit.png");
                    }
                    success &= !cannon.FireAtLocalHead();
                    deadline = Time.time + 8f;
                    while (ragdoll.Dead && Time.time < deadline) yield return null;
                    bool recovered = !ragdoll.Dead && driver.enabled == hadDriver && hands.enabled == hadHands;
                    report.AppendLine($"cycle={cycle} recovered={recovered} position={player.transform.position} pool={cannon.SpawnedStoneCount}");
                    bool feedbackCleared = feedback != null && feedback.VisualIntensity == 0f && !feedback.IsPlaying;
                    report.AppendLine($"cycle={cycle} feedbackCleared={feedbackCleared}");
                    success &= recovered && feedbackCleared && cannon.SpawnedStoneCount <= 4;
                    if (cycle == 0 && recovered) Capture(Camera.main, "Library/HeadImpactValidation/cannon-recovered.png");
                    if (!recovered) break;
                    settle = Time.time + .3f;
                    while (Time.time < settle) yield return null;
                }
            }
            System.IO.File.WriteAllText("Library/stone-cannon-results.txt", report.ToString());
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Assert.That(success, Is.True, report.ToString());
        }
        private static void Capture(Camera camera, string path)
        {
            if (camera == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var readback = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                target.Create();
                camera.targetTexture = target;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(camera, request)) return;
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
    }
}
