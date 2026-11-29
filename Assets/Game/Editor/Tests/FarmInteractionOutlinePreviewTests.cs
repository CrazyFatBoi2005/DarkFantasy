using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.UI;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class FarmInteractionOutlinePreviewTests
    {
        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        private static readonly (int mode, string name)[] Styles =
        {
            (1, "01-outer"), (2, "02-inner"), (4, "04-double")
        };

        [UnityTest]
        public IEnumerator CompareInteractionHighlightsInFarmGameView()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("The farm comparison needs a graphics device.");

            var previousScene = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.OpenScene(ScenePath);
            yield return new EnterPlayMode();

            bool oldCursor = GameplayCursor.SimulateLocked;
            float oldTimeScale = Time.timeScale;
            var output = Environment.GetEnvironmentVariable("DF_OUTLINE_PREVIEW");
            if (!string.IsNullOrEmpty(output)) Directory.CreateDirectory(output);
            try
            {
                var bootstrap = Object.FindAnyObjectByType<FarmSheepPlaytest>();
                Assert.That(bootstrap && bootstrap.Launch(true, true), Is.True);
                NetworkObject player = null;
                var round = Object.FindAnyObjectByType<FarmSheepRound>();
                yield return WaitFor(() => (player = NetworkManager.Singleton.LocalClient?.PlayerObject) && round.IsSpawned,
                    "Solo player in the farm");

                Object.FindAnyObjectByType<AdaptiveMainMenu>()?.SetSessionMenu(false);
                GameplayCursor.SimulateLocked = true;
                var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                ((NetworkVariable<byte>)typeof(FarmSheepRound).GetField("stage", flags).GetValue(round)).Value = 3;
                var sheep = round.Animals.First(animal => !animal.IsAnomalous);
                var mover = player.GetComponent<PlayerBodyMover>();
                var camera = player.GetComponent<EventFocusPlayer>().View;
                player.GetComponent<ConveyorAimHighlight>().enabled = false;
                var hands = player.GetComponent<ItemHands>();
                var ground = (Collider)typeof(FarmSheepRound).GetField("ground", flags).GetValue(round);
                var tiePosts = (BoxCollider[])typeof(FarmSheepRound).GetField("healthyTiePosts", flags).GetValue(round);

                Vector3 Feet(float x, float z)
                {
                    Assert.That(ground.Raycast(new Ray(new Vector3(x, 30f, z), Vector3.down), out var hit, 60f), Is.True);
                    return hit.point + Vector3.up * .04f;
                }

                IEnumerator LookAt(Vector3 point, int frames = 10)
                {
                    for (int i = 0; i < frames; i++)
                    {
                        mover.SetEventFocusLook(Quaternion.LookRotation(point - camera.transform.position));
                        yield return null;
                    }
                }

                var sheepPose = Quaternion.Euler(0f, 142f, 0f);
                var sheepPosition = Feet(-22.9f, 76.8f);
                player.GetComponent<NetPlayer>().Teleport(Feet(-22.53f, 77.94f), Quaternion.identity);
                yield return WaitFor(() => hands.Held && hands.Held.GetComponent<NetworkArtifactCarry>(),
                    "Player has the farm ring lantern");
                var lantern = hands.Held.GetComponent<NetworkArtifactCarry>();
                // Keep time running very slowly so the world camera renders a stable comparison.
                for (int frame = 0; frame < 12; frame++) yield return null;
                Time.timeScale = .0001f;
                sheep.GetComponent<NetworkTransform>().Teleport(sheepPosition, sheepPose, sheep.transform.localScale);
                int moved = 0;
                foreach (var neighbor in round.Animals)
                {
                    if (neighbor == sheep) continue;
                    if ((neighbor.transform.position - sheepPosition).sqrMagnitude > 9f) continue;
                    var clearSpot = Feet(-26f, 74.3f - moved++ * .75f);
                    neighbor.GetComponent<NetworkTransform>().Teleport(clearSpot, neighbor.transform.rotation, neighbor.transform.localScale);
                }
                foreach (var animator in sheep.GetComponentsInChildren<Animator>()) animator.speed = 0f;
                Physics.SyncTransforms();

                yield return LookAt(sheepPosition + Vector3.up * .9f);
                yield return Compare(camera, sheep.GetComponentsInChildren<Renderer>(), output, "sheep");

                var post = tiePosts.OrderBy(item =>
                    (item.bounds.center - new Vector3(-23.15f, -5.4f, 89f)).sqrMagnitude).First();
                var top = post.bounds.center;
                top.y = post.bounds.max.y;
                Assert.That(lantern.ServerPlace(top + Vector3.up * .01f, Quaternion.Euler(0f, 18f, 0f)), Is.True);
                lantern.GetComponent<Rigidbody>().isKinematic = true;
                Physics.SyncTransforms();

                var lookFrom = top + Vector3.back * .76f + Vector3.right * .18f;
                player.GetComponent<NetPlayer>().Teleport(Feet(lookFrom.x, lookFrom.z), Quaternion.identity);
                yield return LookAt(top + Vector3.up * .22f);
                yield return Compare(camera, lantern.GetComponentsInChildren<Renderer>(), output, "lantern");

                lookFrom = top + Vector3.back * 1.48f + Vector3.right * .52f;
                player.GetComponent<NetPlayer>().Teleport(Feet(lookFrom.x, lookFrom.z), Quaternion.identity);
                yield return LookAt(post.bounds.center + Vector3.up * .12f);
                yield return Compare(camera, post.GetComponentsInChildren<Renderer>(), output, "post");
            }
            finally
            {
                Time.timeScale = oldTimeScale;
                GameplayCursor.SimulateLocked = oldCursor;
                if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
            }

            yield return new ExitPlayMode();
            if (previousScene.Any(scene => scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previousScene);
        }

        private static IEnumerator Compare(Camera camera, Renderer[] renderers, string output, string subject)
        {
            Assert.That(renderers.Length, Is.GreaterThan(0), subject + " has visible geometry.");
            using var preview = new OutlinePreviewPass(camera, renderers);
            foreach (var (mode, name) in Styles)
            {
                int previousCount = preview.DrawCount;
                preview.Mode = mode;
                yield return WaitFor(() => preview.DrawCount > previousCount, $"Unity rendered {subject} {name}");
                yield return Capture(output, subject + "-" + name);
            }
        }

        private static IEnumerator Capture(string output, string frame)
        {
            if (string.IsNullOrEmpty(output)) yield break;
            string file = Path.Combine(output, frame + ".png");
            File.Delete(file);
            ScreenCapture.CaptureScreenshot(file);
            yield return WaitFor(() => File.Exists(file) && new FileInfo(file).Length > 1024, "Game View capture " + frame);
        }

        private static IEnumerator WaitFor(Func<bool> check, string description)
        {
            var deadline = Time.realtimeSinceStartup + 12f;
            while (!check() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(check(), Is.True, description);
        }

        private sealed class OutlinePreviewPass : ScriptableRenderPass, IDisposable
        {
            private static readonly int MaskId = Shader.PropertyToID("_DFInteractionPreviewMask");
            private static readonly int ModeId = Shader.PropertyToID("_PreviewMode");
            private static readonly int SizeId = Shader.PropertyToID("_PreviewSize");
            private readonly Camera camera;
            private readonly (Renderer renderer, int submeshes)[] parts;
            private readonly Material material;
            private readonly MaterialPropertyBlock parameters = new();

            public int Mode { get; set; }
            public int DrawCount { get; private set; }

            public OutlinePreviewPass(Camera camera, Renderer[] renderers)
            {
                this.camera = camera;
                // The fire billboard carries a flat quad; the contour belongs to the model around it.
                parts = renderers.Where(renderer => !renderer.GetComponent<DarkFantasy.Rendering.AnimatedBillboard>())
                    .Select(renderer =>
                {
                    Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                        renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    return (renderer, mesh ? mesh.subMeshCount : 0);
                }).Where(part => part.Item2 > 0).ToArray();
                Assert.That(parts.Length, Is.GreaterThan(0), "The preview target has solid visual parts.");

                var shader = Shader.Find("Hidden/DarkFantasy/Editor Interaction Outline Preview");
                Assert.That(shader && shader.isSupported, Is.True);
                material = CoreUtils.CreateEngineMaterial(shader);
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing + 2;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
                RenderPipelineManager.beginCameraRendering += Enqueue;
            }

            private void Enqueue(ScriptableRenderContext context, Camera current)
            {
                if (current == camera && Mode != 0)
                    current.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
            }

            public void Dispose()
            {
                RenderPipelineManager.beginCameraRendering -= Enqueue;
                CoreUtils.Destroy(material);
            }

            private sealed class PassData
            {
                public OutlinePreviewPass pass;
                public TextureHandle mask;
                public Vector4 size;
                public int mode;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var color = resources.activeColorTexture;
                var depth = resources.activeDepthTexture;
                var sceneDepth = resources.cameraDepthTexture;
                if (resources.isActiveTargetBackBuffer || !depth.IsValid() || !sceneDepth.IsValid()) return;

                var desc = graph.GetTextureDesc(color);
                desc.name = "Interaction target silhouette and depth";
                desc.colorFormat = GraphicsFormat.R16G16_SFloat;
                desc.clearBuffer = true;
                desc.clearColor = Color.clear;
                var mask = graph.CreateTexture(desc);

                using (var builder = graph.AddRasterRenderPass<PassData>("Interaction preview silhouette", out var data))
                {
                    data.pass = this;
                    builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                    builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                    {
                        foreach (var (renderer, submeshes) in d.pass.parts)
                        {
                            if (!renderer || !renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy)
                                continue;
                            for (int submesh = 0; submesh < submeshes; submesh++)
                                context.cmd.DrawRenderer(renderer, d.pass.material, submesh, 0);
                        }
                    });
                }

                using (var builder = graph.AddRasterRenderPass<PassData>("Interaction preview composite", out var data))
                {
                    data.pass = this;
                    data.mask = mask;
                    data.mode = Mode;
                    data.size = new Vector4(desc.width, desc.height, 0f, 0f);
                    builder.UseTexture(mask);
                    builder.UseTexture(sceneDepth);
                    builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                    {
                        context.cmd.SetGlobalTexture(MaskId, d.mask);
                        d.pass.parameters.SetFloat(ModeId, d.mode);
                        d.pass.parameters.SetVector(SizeId, d.size);
                        context.cmd.DrawProcedural(Matrix4x4.identity, d.pass.material, 1,
                            MeshTopology.Triangles, 3, 1, d.pass.parameters);
                        d.pass.DrawCount++;
                    });
                }
            }
        }
    }
}
