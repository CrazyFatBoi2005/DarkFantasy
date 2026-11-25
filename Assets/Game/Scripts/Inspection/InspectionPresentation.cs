using System;
using DarkFantasy.Rendering;
using UnityEngine;

namespace DarkFantasy.Inspection
{
    internal sealed class InspectionPresentation : IDisposable
    {
        private readonly Material material;
        private RenderTexture backdrop, item;
        internal Texture Backdrop => backdrop;
        internal bool IsAvailable => material;

        internal InspectionPresentation()
        {
            var shader = Resources.Load<Shader>("InspectionPresentation");
            if (shader && shader.isSupported)
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        internal bool CaptureCamera(Camera camera)
        {
            if (!material || !camera) return false;
            var readable = camera.GetComponent<ReadablePixelCanvas>();
            var source = readable && readable.OwnsGameplayTarget(camera.targetTexture)
                ? readable.WorldTarget : camera.targetTexture;
            if (!source || !source.IsCreated()) return false;
            Capture(source);
            return true;
        }

        internal void CaptureScreen()
        {
            if (!material || Screen.width <= 0 || Screen.height <= 0) return;
            var frame = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(frame);
                Capture(frame);
            }
            finally { RenderTexture.ReleaseTemporary(frame); }
        }

        private void Capture(RenderTexture source)
        {
            const int height = 144;
            int width = Mathf.Clamp(Mathf.RoundToInt(height * (float)source.width / source.height), 1, 768);
            var first = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var second = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                backdrop = MakeTarget(width, height, FilterMode.Bilinear);
                Blit(source, first);
                material.SetFloat("_DarkenBackdrop", 0f);
                var horizontal = new Vector4(2.3f, 0, 0, 0);
                var vertical = new Vector4(0, 2.3f, 0, 0);
                material.SetVector("_BlurDirection", horizontal);
                Blit(first, second, 0);
                material.SetVector("_BlurDirection", vertical);
                Blit(second, first, 0);
                material.SetVector("_BlurDirection", horizontal);
                Blit(first, second, 0);
                material.SetFloat("_DarkenBackdrop", 1f);
                material.SetVector("_BlurDirection", vertical);
                Blit(second, backdrop, 0);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(first);
                RenderTexture.ReleaseTemporary(second);
            }
        }

        internal Texture RenderItem(RenderTexture source)
        {
            if (!material) return source;
            if (!item) item = MakeTarget(source.width, source.height, FilterMode.Point);
            Blit(source, item, 1);
            return item;
        }

        private void Blit(Texture source, RenderTexture destination, int pass = -1)
        {
            var previousTarget = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try
            {
                if (pass < 0) Graphics.Blit(source, destination);
                else Graphics.Blit(source, destination, material, pass);
            }
            finally
            {
                RenderTexture.active = previousTarget;
                GL.sRGBWrite = previousSrgb;
            }
        }

        private static RenderTexture MakeTarget(int width, int height, FilterMode filter)
            => new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                filterMode = filter, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };

        public void Dispose()
        {
            Release(backdrop);
            Release(item);
            Release(material);
        }

        private static void Release(UnityEngine.Object value)
        {
            if (!value) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }
    }
}
