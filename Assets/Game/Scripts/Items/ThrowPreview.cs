using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Items
{
    /// <summary>Two reused world-space lines, depth-tested before the common ASCII pass.</summary>
    public sealed class ThrowPreview : System.IDisposable
    {
        private readonly GameObject root;
        private readonly LineRenderer path;
        private readonly LineRenderer impact;
        private readonly Vector3[] marker = new Vector3[19];
        public readonly ThrowTrajectory Trajectory;
        public bool IsVisible => root != null && root.activeSelf;

        public ThrowPreview(Transform owner, int layer, ThrowTrajectory trajectory = null)
        {
            Trajectory = trajectory ?? new ThrowTrajectory();
            root = new GameObject("Throw preview") { hideFlags = HideFlags.DontSave, layer = layer };
            root.transform.SetParent(owner, false);
            Material material = Resources.Load<Material>("ThrowPreview");
            path = MakeLine("Trajectory", material, new Color(.8f, .95f, .7f), .014f);
            // Taper the nearby end so perspective does not turn it into a broad ribbon.
            path.widthCurve = new AnimationCurve(new Keyframe(0f, .4f),
                new Keyframe(.25f, 1f), new Keyframe(1f, 1f));
            impact = MakeLine("First collision", material, new Color(1f, .3f, .08f), .012f);
            root.SetActive(false);
        }

        private LineRenderer MakeLine(string name, Material material, Color color, float width)
        {
            var obj = new GameObject(name) { hideFlags = HideFlags.DontSave, layer = root.layer };
            obj.transform.SetParent(root.transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.generateLightingData = true;
            line.startColor = line.endColor = color;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.lightProbeUsage = LightProbeUsage.Off;
            line.reflectionProbeUsage = ReflectionProbeUsage.Off;
            line.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return line;
        }

        public void Show(ThrowImpact hit)
        {
            root.SetActive(true);
            path.positionCount = hit.PointCount;
            path.SetPositions(Trajectory.Points);
            impact.enabled = hit.HasHit;
            if (!hit.HasHit) return;

            Vector3 normal = hit.Normal.normalized;
            Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 bitangent = Vector3.Cross(normal, tangent);
            Vector3 centre = hit.Point + normal * .025f;
            for (int i = 0; i <= 16; i++)
            {
                float angle = i * (2f * Mathf.PI / 16f);
                marker[i] = centre + .09f * (Mathf.Cos(angle) * tangent + Mathf.Sin(angle) * bitangent);
            }
            marker[17] = centre;
            marker[18] = centre + normal * .12f;
            impact.positionCount = marker.Length;
            impact.SetPositions(marker);
        }

        public void Hide() { if (root != null) root.SetActive(false); }

        public void Dispose()
        {
            if (root == null) return;
            if (Application.isPlaying) Object.Destroy(root);
            else Object.DestroyImmediate(root);
        }
    }
}
