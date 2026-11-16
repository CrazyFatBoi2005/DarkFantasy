using System;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// Contract of one shield flash. The placeholder implements it; an artist's prefab may implement it too.
    /// A prefab without this component is simply enabled at the hit point (a ParticleSystem on awake works) and disabled again after
    /// <see cref="HintShieldPool.EffectSeconds"/>. The shield deals no damage, reflects nothing and pushes nothing: it is a picture only.
    /// </summary>
    public interface IHintShieldEffect
    {
        /// <param name="point">World point of the hit.</param>
        /// <param name="normal">Outward direction at the hit point.</param>
        /// <param name="seconds">Lifetime.</param>
        void Play(Vector3 point, Vector3 normal, float seconds);
        void Stop();
    }

    /// <summary>Placeholder shield: an expanding, fading shell and a flat ring at the hit point.</summary>
    public sealed class HintShieldEffect : MonoBehaviour, IHintShieldEffect
    {
        private Transform shell, ring;
        private Material shellMaterial, ringMaterial;
        private float age, duration;
        private bool playing;
        private static readonly Color Tint = new Color(.75f, .82f, .9f);

        public bool Playing => playing;

        private void Awake() { EnsureBuilt(); gameObject.SetActive(false); }

        private void EnsureBuilt()
        {
            if (shell != null) return;
            shellMaterial = HintMaterials.Translucent(Tint);
            ringMaterial = HintMaterials.Translucent(Tint);
            shell = HintMaterials.Primitive(PrimitiveType.Sphere, "shell", transform, Vector3.zero, Vector3.one * .2f, shellMaterial).transform;
            ring = HintMaterials.Primitive(PrimitiveType.Quad, "ring", transform, Vector3.zero, Vector3.one * .2f, ringMaterial).transform;
        }

        public void Play(Vector3 point, Vector3 normal, float seconds)
        {
            EnsureBuilt();
            transform.position = point;
            transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 1e-6f ? normal : Vector3.up);
            age = 0f; duration = Mathf.Max(.1f, seconds); playing = true;
            gameObject.SetActive(true);
            Apply();
        }

        public void Stop() { playing = false; gameObject.SetActive(false); }

        private void Update()
        {
            if (!playing) return;
            age += Time.unscaledDeltaTime;
            if (age >= duration) { Stop(); return; }
            Apply();
        }

        private void Apply()
        {
            float u = Mathf.Clamp01(age / duration);
            float grow = 1f - (1f - u) * (1f - u);
            shell.localScale = Vector3.one * Mathf.Lerp(.18f, .85f, grow);
            ring.localScale = Vector3.one * Mathf.Lerp(.12f, 1.1f, grow);
            float flash = Mathf.Clamp01(1f - u * 1.4f);
            HintMaterials.SetColor(shellMaterial, new Color(Tint.r, Tint.g, Tint.b, .35f * flash));
            HintMaterials.SetColor(ringMaterial, new Color(Tint.r, Tint.g, Tint.b, .9f * (1f - u) * (1f - u)));
        }

        private void OnDestroy()
        {
            if (shellMaterial != null) Destroy(shellMaterial);
            if (ringMaterial != null) Destroy(ringMaterial);
        }
    }

    /// <summary>
    /// Fixed-capacity pool of shield effects. Repeated hits never create more than <see cref="Capacity"/> objects: when all are alive the
    /// oldest one is restarted at the new point. No allocation happens after the pool has warmed up.
    /// </summary>
    public sealed class HintShieldPool
    {
        public const float EffectSeconds = .7f;
        private readonly GameObject prefab;
        private readonly Transform root;
        private readonly GameObject[] items;
        private readonly IHintShieldEffect[] effects;
        private readonly float[] startedAt;
        private int created;

        public int Capacity => items.Length;
        public int Created => created;
        public int TotalPlayed { get; private set; }
        public int RecycledWhileAlive { get; private set; }
        /// <summary>Live effects right now (played less than <see cref="EffectSeconds"/> ago).</summary>
        public int AliveCount
        {
            get
            {
                int n = 0; float now = Time.unscaledTime;
                for (int i = 0; i < created; i++) if (items[i] != null && items[i].activeSelf && now - startedAt[i] < EffectSeconds) n++;
                return n;
            }
        }
        /// <summary>Raised on every played effect (art hook: sound, camera shake, decal).</summary>
        public event Action<Vector3, Vector3> Played;

        public HintShieldPool(Transform parent, GameObject prefab, int capacity)
        {
            this.prefab = prefab;
            capacity = Mathf.Max(1, capacity);
            items = new GameObject[capacity]; effects = new IHintShieldEffect[capacity]; startedAt = new float[capacity];
            var rootGo = new GameObject("Hint shield effects (pooled)");
            rootGo.transform.SetParent(parent, false);
            root = rootGo.transform;
        }

        private bool Alive(int i, float now) => items[i] != null && items[i].activeSelf && now - startedAt[i] < EffectSeconds;

        public void Play(Vector3 point, Vector3 normal)
        {
            float now = Time.unscaledTime;
            int slot = -1;
            // 1) a created slot that is free, 2) a new slot while below capacity, 3) restart the oldest live one (the cap).
            for (int i = 0; i < created; i++) if (!Alive(i, now)) { slot = i; break; }
            if (slot < 0)
            {
                if (created < items.Length) { slot = created++; items[slot] = Make(); effects[slot] = FindEffect(items[slot]); }
                else
                {
                    float oldest = float.MaxValue;
                    for (int i = 0; i < created; i++) if (startedAt[i] < oldest) { oldest = startedAt[i]; slot = i; }
                    RecycledWhileAlive++;
                }
            }
            startedAt[slot] = now; TotalPlayed++;
            if (effects[slot] != null) effects[slot].Play(point, normal, EffectSeconds);
            else
            {
                items[slot].transform.SetPositionAndRotation(point, Quaternion.LookRotation(normal.sqrMagnitude > 1e-6f ? normal : Vector3.up));
                items[slot].SetActive(false); items[slot].SetActive(true);
            }
            Played?.Invoke(point, normal);
        }

        private GameObject Make()
        {
            GameObject go;
            if (prefab != null) { go = UnityEngine.Object.Instantiate(prefab, root); go.SetActive(false); }
            else { go = new GameObject("Shield effect"); go.transform.SetParent(root, false); go.AddComponent<HintShieldEffect>(); }
            return go;
        }

        private static IHintShieldEffect FindEffect(GameObject go)
        {
            foreach (var c in go.GetComponents<MonoBehaviour>()) if (c is IHintShieldEffect e) return e;
            return null;
        }

        /// <summary>Disables prefab effects that have no IHintShieldEffect after their lifetime. Call once per frame.</summary>
        public void Tick()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < created; i++)
                if (effects[i] == null && items[i] != null && items[i].activeSelf && now - startedAt[i] >= EffectSeconds) items[i].SetActive(false);
        }

        public void Dispose()
        {
            if (root != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(root.gameObject); else UnityEngine.Object.DestroyImmediate(root.gameObject); }
        }
    }
}
