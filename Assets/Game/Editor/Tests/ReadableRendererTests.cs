using System.Linq;
using DarkFantasy.Knowledge;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTests
{
    public class ReadableRendererTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void UnknownSurfaceHidesOriginalColourAndRespectsOcclusion(bool externalLight)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Assert.That(pipeline, Is.Not.Null);
            var list = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
            int index = -1;
            for (int i = 0; i < list.arraySize; i++)
                if (AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(i).objectReferenceValue) == ReadableRendererSetup.RendererPath) index = i;
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "Build and register the readable lab renderer first.");
            var root = new GameObject("Readable rendering regression");
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var wallMaterial = new Material(material);
            var rt = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(128, 128, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var previewScene = EditorSceneManager.NewPreviewScene();
            GameObject outsideLamp = null;
            try
            {
                // Distance cannot isolate a directional light. Keep the fixture and its camera
                // in a preview scene so the test runner's default sun cannot illuminate it.
                SceneManager.MoveGameObjectToScene(root, previewScene);
                root.transform.position = new Vector3(20000, 20000, 20000);
                if (externalLight)
                {
                    outsideLamp = new GameObject("External light isolation regression", typeof(Light));
                    var outsideLight = outsideLamp.GetComponent<Light>();
                    outsideLight.type = LightType.Directional;
                    outsideLight.intensity = 10;
                    outsideLight.transform.rotation = Quaternion.Euler(0, 180, 0);
                }
                var cameraGO = new GameObject("Regression camera", typeof(Camera));
                cameraGO.transform.SetParent(root.transform, false);
                var camera = cameraGO.GetComponent<Camera>();
                camera.enabled = false;
                camera.scene = previewScene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.farClipPlane = 10;
                camera.GetUniversalAdditionalCameraData().SetRenderer(index);
                camera.targetTexture = rt;
                rt.Create();
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(root.transform, false);
                cube.transform.localPosition = Vector3.forward * 3;
                var renderer = cube.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                Color32[] Capture()
                {
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                    RenderTexture.active = rt;
                    pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                    pixels.Apply();
                    return pixels.GetPixels32();
                }
                material.SetColor("_BaseColor", Color.red);
                var red = Capture();
                material.SetColor("_BaseColor", Color.blue);
                var blue = Capture();
                Assert.That(red.SequenceEqual(blue), Is.False, "Known surfaces must preserve their colour.");
                renderer.renderingLayerMask |= UnknownMaskLayer.Bit;
                var lamp = new GameObject("Regression lamp",typeof(Light));
                lamp.transform.SetParent(root.transform,false);
                var light = lamp.GetComponent<Light>();
                light.type = LightType.Point; light.range = 8; light.intensity = 4;
                light.enabled = false;
                var unlit = Capture();
                var dark = unlit[64*128+64];
                Assert.That((int)dark.r + dark.g + dark.b, Is.LessThanOrEqualTo(3), "An unknown surface must not glow in darkness.");
                light.enabled = true;
                var concealedBlue = Capture();
                Assert.That(concealedBlue.SequenceEqual(unlit), Is.False, "Direct light must reveal the question surface.");
                material.SetColor("_BaseColor", Color.red);
                var concealedRed = Capture();
                CollectionAssert.AreEqual(concealedBlue, concealedRed, "Unknown surfaces must not leak their original colour.");
                Assert.That(concealedRed.SequenceEqual(red), Is.False, "The concealment pass must actually draw.");
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.SetParent(root.transform, false);
                wall.transform.localPosition = Vector3.forward;
                wall.transform.localScale = new Vector3(5, 5, .1f);
                wallMaterial.SetColor("_BaseColor", Color.gray);
                wall.GetComponent<Renderer>().sharedMaterial = wallMaterial;
                var occluded = Capture();
                cube.SetActive(false);
                CollectionAssert.AreEqual(occluded, Capture(), "Questions must not draw through opaque walls.");
                Assert.That(ShaderUtil.ShaderHasError(Shader.Find("DarkFantasy/Readable Unknown Surface")), Is.False);
                Assert.That(ShaderUtil.ShaderHasError(Shader.Find("Hidden/DarkFantasy/ReadableTone")), Is.False);
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(root);
                if (outsideLamp) Object.DestroyImmediate(outsideLamp);
                EditorSceneManager.ClosePreviewScene(previewScene);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(wallMaterial);
                Object.DestroyImmediate(pixels);
                rt.Release(); Object.DestroyImmediate(rt);
            }
        }
    }
}
