using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class ZombieConceptReview
    {
        public static void CaptureSource()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SourceFiles/Settings/PC_Renderer.asset");
            var states = new bool[rendererData.rendererFeatures.Count];
            var previous = RenderTexture.active;
            var target = new RenderTexture(1024, 1024, 24);
            var image = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            try
            {
                for (int i = 0; i < states.Length; i++) { states[i] = rendererData.rendererFeatures[i].isActive; rendererData.rendererFeatures[i].SetActive(false); }
                var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Models/zombie-rigged.fbx"));
                SceneManager.MoveGameObjectToScene(model, scene);
                var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                Bounds bounds = skins[0].bounds;
                foreach (var skin in skins) bounds.Encapsulate(skin.bounds);
                var cameraObject = new GameObject("Reference camera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>();
                camera.scene = scene;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.16f, 0.17f, 0.18f);
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x) * 1.2f;
                camera.farClipPlane = 1000f;
                camera.transform.position = bounds.center + new Vector3(-0.25f, 0.05f, 1f) * bounds.size.magnitude * 2f;
                camera.transform.LookAt(bounds.center);
                var lightObject = new GameObject("Reference key", typeof(Light));
                SceneManager.MoveGameObjectToScene(lightObject, scene);
                var light = lightObject.GetComponent<Light>(); light.type = LightType.Directional; light.intensity = 2f;
                light.transform.rotation = Quaternion.Euler(30f, -20f, 0f);
                target.Create(); camera.targetTexture = target; camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); image.Apply();
                Directory.CreateDirectory("output/zombie-concept");
                File.WriteAllBytes("output/zombie-concept/source-model.png", image.EncodeToPNG());
                Debug.Log("[ZombieConceptReview] Captured actual zombie-rigged.fbx, bounds " + bounds);
            }
            finally
            {
                for (int i = 0; i < states.Length; i++) rendererData.rendererFeatures[i].SetActive(states[i]);
                RenderTexture.active = previous;
                target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(image);
                EditorSceneManager.ClosePreviewScene(scene);
            }
            EditorApplication.Exit(0);
        }
    }
}
