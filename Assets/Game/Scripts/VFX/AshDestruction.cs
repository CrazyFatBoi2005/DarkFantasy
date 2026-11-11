using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy
{
    [DisallowMultipleComponent]
    public sealed class AshDestruction : MonoBehaviour
    {
        [SerializeField] private Transform visualRoot;

        [Header("Ash")]
        [SerializeField, Range(64, 3000)] private int particleCount = 700;
        [SerializeField, Min(0.1f)] private float settleSeconds = 2f;
        [SerializeField, Min(0.001f)] private float particleSize = 0.032f;
        [SerializeField, Min(0)] private float spread = .86f;
        [SerializeField, Min(0)] private float velocityInheritance = .67f;
        [SerializeField] private Color ashColor = new(0.74f, 0.73f, 0.66f);
        [SerializeField] private Color flashColor = new(0.95f, 0.90f, 0.80f);
        [SerializeField] private LayerMask collisionLayers = ~0;

        private bool consumed;
        public float VelocityInheritance { get => velocityInheritance; set => velocityInheritance = Mathf.Max(0f, value); }
        public int ParticleCount { get => particleCount; set => particleCount = Mathf.Clamp(value, 64, 3000); }
        public float Spread { get => spread; set => spread = Mathf.Max(0, value); }
        public float SettleSeconds { get => settleSeconds; set => settleSeconds = Mathf.Max(.1f, value); }

        private readonly struct Triangle
        {
            public readonly Vector3 A, B, C;
            public readonly float EndArea;
            public Triangle(Vector3 a, Vector3 b, Vector3 c, float endArea)
            { A = a; B = b; C = c; EndArea = endArea; }
        }

        public bool TryDestroy(Vector3 worldVelocity, out GameObject effect, int seed = 1234)
        {
            effect = null;
            if (consumed || !TrySpawnEffect(worldVelocity, out effect, seed)) return false;
            consumed = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }

        /// <summary>Captures visible geometry without modifying or consuming its source.</summary>
        public bool TrySpawnEffect(Vector3 worldVelocity, out GameObject effect, int seed = 1234,
            Transform excludedPart = null, IEnumerable<Renderer> additionalRenderers = null)
        {
            effect = null;
            if (!isActiveAndEnabled) return false;
            var shader = Resources.Load<Shader>("VFX/AshParticle");
            if (!shader || !shader.isSupported) return false;

            var triangles = new List<Triangle>();
            float area = 0;
            Bounds bounds = default;
            var renderers = new HashSet<Renderer>((visualRoot ? visualRoot : transform).GetComponentsInChildren<Renderer>());
            if (additionalRenderers != null) renderers.UnionWith(additionalRenderers);
            foreach (var renderer in renderers)
            {
                if (!renderer || !renderer.enabled || (excludedPart && renderer.transform.IsChildOf(excludedPart))) continue;
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                {
                    var baked = new Mesh();
                    // BakeMesh(false) includes renderer scale, but leaves position and rotation relative.
                    skin.BakeMesh(baked, useScale: false);
                    Matrix4x4 poseToWorld = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                    AppendMesh(baked, poseToWorld, triangles, ref area, ref bounds);
                    Destroy(baked);
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter))
                {
                    if (filter.sharedMesh && !filter.sharedMesh.isReadable) return false;
                    AppendMesh(filter.sharedMesh, filter.transform.localToWorldMatrix, triangles, ref area, ref bounds);
                }
            }
            if (triangles.Count == 0) return false;

            var root = new GameObject("Ash Destruction Effect");
            root.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
            var material = new Material(shader);
            root.AddComponent<AshEffectLifetime>().Initialize(material, settleSeconds * 1.2f + 0.1f);
            var ash = CreateParticles(root.transform, "Ash", material, particleCount, true);
            CreateFlash(root.transform, triangles, material, worldVelocity);
            var random = new System.Random(seed);
            for (int i = 0; i < particleCount; i++)
            {
                float target = Unit(random) * area;
                int low = 0, high = triangles.Count - 1;
                while (low < high)
                {
                    int mid = (low + high) / 2;
                    if (triangles[mid].EndArea < target) low = mid + 1;
                    else high = mid;
                }
                Triangle triangle = triangles[low];
                float u = Unit(random), v = Unit(random);
                if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                Vector3 point = triangle.A + u * (triangle.B - triangle.A) + v * (triangle.C - triangle.A);
                Vector3 drift = (point - bounds.center).normalized * spread * Unit(random);
                drift.y += spread * (Unit(random) - .1f);
                float shade = Mathf.Lerp(.55f, 1f, Unit(random));
                // Reuse the sample index so the existing seeded burst keeps its momentum and distribution.
                bool dust = i % 5 < 2;
                var tint = new Color(ashColor.r * shade, ashColor.g * shade, ashColor.b * shade,
                    ashColor.a * (dust ? .25f : .68f));
                ash.Emit(new ParticleSystem.EmitParams {
                    position = point, velocity = worldVelocity * velocityInheritance + drift,
                    startColor = tint, startSize = particleSize * Mathf.Lerp(.65f, 1.50f, Unit(random)) * (dust ? 2.5f : 1.05f),
                    startLifetime = settleSeconds * Mathf.Lerp(.80f, 1.13f, Unit(random)), rotation = Unit(random) * 360f
                }, 1);

            }

            effect = root;
            return true;
        }

        private void CreateFlash(Transform root, List<Triangle> triangles, Material material, Vector3 velocity)
        {
            var vertices = new Vector3[triangles.Count * 3];
            var indices = new int[vertices.Length];
            for (int i = 0; i < triangles.Count; i++)
            {
                Triangle t = triangles[i];
                vertices[i * 3] = t.A - root.position;
                vertices[i * 3 + 1] = t.B - root.position;
                vertices[i * 3 + 2] = t.C - root.position;
            }
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var mesh = new Mesh { name = "Ash flash silhouette", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.triangles = indices;
            var flash = new GameObject("Surface Flash");
            flash.transform.SetParent(root, false);
            flash.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = flash.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flash.AddComponent<AshEffectLifetime>().InitializeFlash(mesh, renderer, flashColor, velocity);
        }

        private static void AppendMesh(Mesh mesh, Matrix4x4 matrix, List<Triangle> triangles, ref float area, ref Bounds bounds)
        {
            if (!mesh || !mesh.isReadable) return;
            var points = mesh.vertices;
            for (int i = 0; i < points.Length; i++) points[i] = matrix.MultiplyPoint3x4(points[i]);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                var indices = mesh.GetTriangles(s);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = points[indices[i]], b = points[indices[i + 1]], c = points[indices[i + 2]];
                    float weight = Vector3.Cross(b - a, c - a).magnitude * .5f;
                    if (weight <= 0) continue;
                    if (triangles.Count == 0) bounds = new Bounds(a, Vector3.zero);
                    bounds.Encapsulate(a);
                    bounds.Encapsulate(b);
                    bounds.Encapsulate(c);
                    area += weight;
                    triangles.Add(new Triangle(a, b, c, area));
                }
            }
        }

        private ParticleSystem CreateParticles(Transform root, string label, Material material, int count, bool isAsh)
        {
            var go = new GameObject(label);
            go.SetActive(false);
            go.transform.SetParent(root, false);
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = isAsh ? .19f : 0f;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var tint = system.colorOverLifetime;
            tint.enabled = true;
            tint.color = new ParticleSystem.MinMaxGradient(new Gradient {
                colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .62f), new GradientAlphaKey(0, 1) }
            });
            if (isAsh)
            {
                var limits = system.limitVelocityOverLifetime;
                limits.enabled = true;
                limits.limit = 100f;
                limits.drag = .65f;
                var collision = system.collision;
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.World;
                collision.mode = ParticleSystemCollisionMode.Collision3D;
                collision.quality = ParticleSystemCollisionQuality.High;
                collision.collidesWith = collisionLayers;
                collision.bounce = .04f;
                collision.dampen = .92f;
            }
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream> {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV
            });
            go.SetActive(true);
            system.Play();
            return system;
        }

        private static float Unit(System.Random random) => (float)random.NextDouble();
    }
}
