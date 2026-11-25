using System;
using DarkFantasy.Rendering;
using UnityEngine;

namespace DarkFantasy.Inspection
{
    internal sealed class InspectionPresentation : IDisposable
    {
        private readonly Material material;
        private RenderTexture blurredBackdrop, backdrop, item;
        private Vector2 backdropFocus = new Vector2(-1f, -1f);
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
                blurredBackdrop = MakeTarget(width, height, FilterMode.Bilinear);
                backdrop = MakeTarget(width, height, FilterMode.Bilinear);
                Blit(source, first);
                var horizontal = new Vector4(2.3f, 0, 0, 0);
                var vertical = new Vector4(0, 2.3f, 0, 0);
                material.SetVector("_BlurDirection", horizontal);
                Blit(first, second, 0);
                material.SetVector("_BlurDirection", vertical);
                Blit(second, first, 0);
                material.SetVector("_BlurDirection", horizontal);
                Blit(first, second, 0);
                material.SetVector("_BlurDirection", vertical);
                Blit(second, blurredBackdrop, 0);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(first);
                RenderTexture.ReleaseTemporary(second);
            }
        }

        internal Texture RenderBackdrop(Rect preview)
        {
            if (!blurredBackdrop || Screen.width <= 0 || Screen.height <= 0) return null;
            var crop = InspectionWindowView.Crop(blurredBackdrop, (float)Screen.width / Screen.height);
            var focus = new Vector2(
                crop.x + preview.center.x / Screen.width * crop.width,
                crop.y + (1f - preview.center.y / Screen.height) * crop.height);
            if (focus != backdropFocus)
            {
                backdropFocus = focus;
                material.SetVector("_SubjectCenter", new Vector4(focus.x, focus.y, 0f, 0f));
                Blit(blurredBackdrop, backdrop, 2);
            }
            return backdrop;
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
            Release(blurredBackdrop);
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
