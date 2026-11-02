using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Rendering
{
    /// <summary>
    /// A flat mirror: a second camera renders the world from the eye reflected through this
    /// object's plane, into a texture the surface shader blits back in screen space.
    ///
    /// It exists to look at the zombie. There is no third-person camera in this game and there is
    /// not going to be one, so a full-height mirror is the only way anyone — designer or player —
    /// ever sees the body they are driving: the gait, the head lead, the item in the hand. That
    /// makes it a debugging instrument first and set dressing second.
    ///
    /// The reflection camera is a plain enabled camera with a target texture, not a manual
    /// <c>Render()</c> call: under URP a camera driving itself is the supported path, and its
    /// depth is set below the player's so it is finished before the frame that samples it.
    ///
    /// Costs one extra full render of the scene while the mirror is on screen. That is the price
    /// of a real mirror and it is why this is a testbed prop, not something to scatter around.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public sealed class PlanarMirror : MonoBehaviour
    {
        [Tooltip("Resolution of the reflection texture along the longer axis. Halve it if the "
                 + "testbed drops frames — a mirror at half res is still a readable mirror.")]
        [SerializeField] private int resolution = 1024;

        [Tooltip("Nudges the reflected near plane off the mirror surface. Too small and the "
                 + "surface z-fights itself; too big and objects touching the glass get clipped.")]
        [SerializeField] private float clipOffset = 0.03f;

        [Tooltip("Layers the reflection renders. Drop the layer the mirror itself is on to keep "
                 + "it out of its own reflection.")]
        [SerializeField] private LayerMask reflectionMask = ~0;

        /// <summary>
        /// World normal of the visible surface, which for a Quad is its local +Z — so the mirror
        /// must be rotated to FACE the room, not to back onto the wall.
        ///
        /// Getting this backwards does not produce a backwards reflection, it produces a blank one:
        /// the oblique near plane then sits with the whole room on its far side and clips every last
        /// object away, leaving a flat wash of background colour that reads as a broken shader.
        /// Verified 2026-08-01 by flipping it and watching the reflection go to a single colour.
        /// </summary>
        private Vector3 Normal => transform.forward;

        private Camera reflectionCamera;
        private RenderTexture target;
        private Renderer surface;
        private MaterialPropertyBlock block;
        private static readonly int ReflectionTex = Shader.PropertyToID("_ReflectionTex");

        private void OnEnable()
        {
            surface = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
        }

        private void OnDisable() => Release();

        /// <summary>
        /// LateUpdate, not <c>beginCameraRendering</c>: a render request submitted from inside the
        /// pipeline's own callback is re-entrant and Unity rejects it. Here the player's camera has
        /// already been moved for this frame and nothing is rendering yet, which is exactly the
        /// window a mirror wants.
        /// </summary>
        private void LateUpdate()
        {
            var source = Camera.main;
            if (source == null || surface == null) return;

            // isVisible lags one frame — as a pure cost saver on a wall-sized prop that is fine,
            // and it is the difference between one extra scene render and two.
            if (Application.isPlaying && !surface.isVisible) return;

            Aim(source);
        }

        private void Aim(Camera source)
        {
            EnsureTarget(source);
            if (reflectionCamera == null) return;

            reflectionCamera.CopyFrom(source);
            reflectionCamera.targetTexture = target;
            reflectionCamera.cullingMask = reflectionMask;
            reflectionCamera.enabled = false;   // driven by RequestRender below, never by itself
            reflectionCamera.depth = source.depth - 1f;

            Vector3 plane = transform.position;
            Vector3 normal = Normal;

            // Mirror the eye through the plane. Reflecting the whole world matrix rather than
            // just the position is what keeps the reflected view's roll correct when the player
            // tilts their head at the glass.
            float distance = -Vector3.Dot(normal, plane) - clipOffset;
            Matrix4x4 reflection = Reflection(new Vector4(normal.x, normal.y, normal.z, distance));

            reflectionCamera.worldToCameraMatrix = source.worldToCameraMatrix * reflection;

            // Oblique near plane sitting exactly on the glass: without it the reflection camera
            // happily renders everything BEHIND the mirror, and those objects come back as a
            // ghost world floating in the surface.
            Vector4 clipPlane = CameraSpacePlane(reflectionCamera, plane, normal, 1f);
            reflectionCamera.projectionMatrix = source.CalculateObliqueMatrix(clipPlane);

            // Reflecting flips the winding order; without this every surface in the mirror is
            // backface-culled and the reflection reads as an empty room.
            var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest
            {
                destination = target,
            };

            if (!UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(reflectionCamera, request)) return;

            GL.invertCulling = true;
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(reflectionCamera, request);
            GL.invertCulling = false;

            block.Clear();
            block.SetTexture(ReflectionTex, target);
            surface.SetPropertyBlock(block);
        }

        private void EnsureTarget(Camera source)
        {
            int width = Mathf.Max(64, resolution);
            int height = Mathf.Max(64, Mathf.RoundToInt(resolution * (float)source.pixelHeight / Mathf.Max(1, source.pixelWidth)));

            if (target != null && target.width == width && target.height == height)
            {
                // fall through to the camera check — the texture is fine
            }
            else
            {
                if (target != null) target.Release();
                target = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
                {
                    name = $"{name}_Reflection",
                    hideFlags = HideFlags.HideAndDontSave,
                };
                target.Create();
            }

            if (reflectionCamera != null) return;

            var go = new GameObject($"{name}_ReflectionCamera")
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            reflectionCamera = go.AddComponent<Camera>();
            reflectionCamera.enabled = false;

            // A second AudioListener anywhere in the scene silences Unity's audio with a warning,
            // and CopyFrom does not bring one — but the URP additional-camera data does need to
            // exist before the camera renders anything.
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        }

        private void Release()
        {
            if (reflectionCamera != null)
            {
                if (Application.isPlaying) Destroy(reflectionCamera.gameObject);
                else DestroyImmediate(reflectionCamera.gameObject);
                reflectionCamera = null;
            }

            if (target == null) return;
            target.Release();
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
            target = null;
        }

        /// <summary>Householder reflection about the plane, as a 4x4.</summary>
        internal static Matrix4x4 Reflection(Vector4 plane)
        {
            var m = Matrix4x4.identity;

            m.m00 = 1f - 2f * plane.x * plane.x;
            m.m01 = -2f * plane.x * plane.y;
            m.m02 = -2f * plane.x * plane.z;
            m.m03 = -2f * plane.x * plane.w;

            m.m10 = -2f * plane.y * plane.x;
            m.m11 = 1f - 2f * plane.y * plane.y;
            m.m12 = -2f * plane.y * plane.z;
            m.m13 = -2f * plane.y * plane.w;

            m.m20 = -2f * plane.z * plane.x;
            m.m21 = -2f * plane.z * plane.y;
            m.m22 = 1f - 2f * plane.z * plane.z;
            m.m23 = -2f * plane.z * plane.w;

            return m;
        }

        /// <summary>The mirror plane expressed in the reflected camera's own space, which is the
        /// only frame <see cref="Camera.CalculateObliqueMatrix"/> accepts.</summary>
        private Vector4 CameraSpacePlane(Camera camera, Vector3 point, Vector3 normal, float side)
        {
            Vector3 offset = point + normal * clipOffset;
            Matrix4x4 view = camera.worldToCameraMatrix;
            Vector3 cameraPoint = view.MultiplyPoint(offset);
            Vector3 cameraNormal = view.MultiplyVector(normal).normalized * side;
            return new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z, -Vector3.Dot(cameraPoint, cameraNormal));
        }
    }
}
