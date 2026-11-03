using System;
using System.IO;
using System.Linq;
using AsciiRenderer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    public static class AsciiDensityReview
    {
        public static void Run()
        {
            var output = Path.GetFullPath("output/ascii-density");
            Directory.CreateDirectory(output);
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Game/PortalFloor.unity");
            var camera = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c => c.CompareTag("MainCamera"));
            if (camera == null) camera = new GameObject("Review Camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(8f, 1.7f, 0f);
            camera.transform.rotation = Quaternion.LookRotation(Vector3.left);
            camera.fieldOfView = 70;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 200;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var controller = UnityEngine.Object.FindFirstObjectByType<AsciiRuntimeController>();
            if (controller == null) controller = AsciiRendererPrefab.EnsureInScene().GetComponent<AsciiRuntimeController>();
            controller.Apply();
            var settings = controller.Settings;
            settings.styleStrength = 1f;
            settings.fixedCanvas = false;
            var original = new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
            var ascii = new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
            var mixed = new RenderTexture(1920,1080,0,RenderTextureFormat.ARGB32);
            var blend = new Material(Shader.Find("Hidden/DarkFantasy/AsciiReviewBlend"));
            try
            {
                settings.enabled = false; controller.Apply();
                camera.targetTexture = original; camera.Render(); Save(original,Path.Combine(output,"source.png"));
                settings.enabled = true;
                foreach (var columns in new[]{160,240,320,640})
                {
                    settings.columns = columns; controller.Apply();
                    camera.targetTexture = ascii; camera.Render();
                    Save(ascii,Path.Combine(output,$"pure-{columns}.png"));
                    if(columns == 640) continue;
                    blend.SetTexture("_Original",original);
                    blend.SetFloat("_Strength",.45f);
                    Graphics.Blit(ascii,mixed,blend);
                    Save(mixed,Path.Combine(output,$"moderate-{columns}.png"));
                }
                Debug.Log("ASCII_DENSITY_REVIEW_OK " + output);
            }
            finally
            {
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(blend);
                original.Release(); ascii.Release(); mixed.Release();
            }
        }
        static void Save(RenderTexture target,string path)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try { pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0); pixels.Apply(); File.WriteAllBytes(path,pixels.EncodeToPNG()); }
            finally { RenderTexture.active=previous; UnityEngine.Object.DestroyImmediate(pixels); }
        }
    }
}
