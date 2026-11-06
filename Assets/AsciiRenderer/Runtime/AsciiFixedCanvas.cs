using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace AsciiRenderer
{
    /// <summary>Implemented by a camera component that presents its own world target to the player.</summary>
    public interface IGameplayWorldTarget
    {
        bool OwnsGameplayTarget(RenderTexture target);
    }

    /// <summary>Owns only the active main world camera's target. Offscreen portraits are untouched.</summary>
    [DisallowMultipleComponent]
    public sealed class AsciiFixedCanvas : MonoBehaviour
    {
        private static readonly Dictionary<Camera, RenderTexture> worldTargets = new();

        /// <summary>A world view remains a gameplay camera when the fixed canvas presents it.</summary>
        public static bool IsGameplayView(Camera camera)
        {
            if (camera == null || !camera.isActiveAndEnabled || camera.cameraType != CameraType.Game) return false;
            var current = camera.targetTexture;
            return current == null || (worldTargets.TryGetValue(camera, out var target) && current == target)
                || (camera.TryGetComponent<IGameplayWorldTarget>(out var presenter) && presenter.OwnsGameplayTarget(current));
        }

        AsciiRuntimeController controller;
        Camera world;
        Camera presentation;
        GameObject surface;
        RawImage image;
        RenderTexture texture;
        bool previousDynamicResolution;
        public RenderTexture Texture => texture;
        public Camera WorldCamera => world;
        public bool IsWorld(Camera camera) => camera == world && texture != null;
        public bool IsPresentation(Camera camera) => camera == presentation;
        public void Configure(AsciiRuntimeController owner) => controller = owner;

        public static Vector2Int CalculateSize(int height, int displayWidth, int displayHeight)
        {
            height = Mathf.Clamp(height, 360, 2160);
            float aspect = Mathf.Max(1, displayWidth) / (float)Mathf.Max(1, displayHeight);
            return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(height * aspect), 256, 8192), height);
        }

        public void Tick()
        {
            if (controller == null || !controller.isActiveAndEnabled || !controller.Settings.fixedCanvas)
            { Release(); return; }
            var candidate = Camera.main;
            if (candidate == null || !candidate.isActiveAndEnabled || candidate.cameraType != CameraType.Game
                || candidate.targetDisplay != 0
                || (candidate.targetTexture != null && candidate.targetTexture != texture)
                || candidate.GetUniversalAdditionalCameraData().renderType != CameraRenderType.Base)
            { Release(); return; }
            var size = CalculateSize(controller.Settings.canvasHeight, Screen.width, Screen.height);
            if (world != candidate || texture == null || texture.width != size.x || texture.height != size.y)
            {
                Release();
                world = candidate;
                previousDynamicResolution = world.allowDynamicResolution;
                texture = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32)
                {
                    name = "ASCII Fixed World Canvas", filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp, antiAliasing = 1,
                    useDynamicScale = false, hideFlags = HideFlags.DontSave
                };
                if (!texture.Create()) { Release(); return; }
                world.allowDynamicResolution = false;
                world.targetTexture = texture;
                worldTargets[world] = texture;

                var presenterObject = new GameObject("ASCII Display Camera") { hideFlags = HideFlags.DontSave };
                presenterObject.transform.SetParent(transform, false);
                presentation = presenterObject.AddComponent<Camera>();
                presentation.cullingMask = 0;
                presentation.clearFlags = CameraClearFlags.SolidColor;
                presentation.backgroundColor = Color.black;
                presentation.allowHDR = false;
                presentation.allowMSAA = false;
                presentation.GetUniversalAdditionalCameraData().renderPostProcessing = false;

                surface = new GameObject("ASCII Display Surface", typeof(RectTransform), typeof(Canvas))
                { hideFlags = HideFlags.DontSave };
                surface.transform.SetParent(transform, false);
                var canvas = surface.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = short.MinValue;
                var imageObject = new GameObject("World", typeof(RectTransform), typeof(RawImage));
                imageObject.transform.SetParent(surface.transform, false);
                image = imageObject.GetComponent<RawImage>();
                image.texture = texture;
                image.raycastTarget = false;
                var rect = image.rectTransform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            presentation.depth = world.depth + 100;
        }

        public void Release()
        {
            if (!ReferenceEquals(world, null)) worldTargets.Remove(world);
            if (world != null)
            {
                if (world.targetTexture == texture) world.targetTexture = null;
                world.allowDynamicResolution = previousDynamicResolution;
            }
            world = null;
            if (image != null) image.texture = null;
            if (presentation != null) { presentation.enabled = false; DestroyOwned(presentation.gameObject); }
            if (surface != null) { surface.SetActive(false); DestroyOwned(surface); }
            if (texture != null) { texture.Release(); DestroyOwned(texture); }
            texture = null; presentation = null; surface = null; image = null;
        }
        static void DestroyOwned(Object value)
        {
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
        void OnDisable() => Release();
        void OnDestroy() => Release();
    }
}
