using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.FranksConveyor
{
    internal sealed class RavenPortalTransition : IDisposable
    {
        internal const float Preparation = .23f;
        internal const float FirstLineDelay = .32f;
        internal const float Lifetime = 1.75f;

        private const float SmokeLifetime = .8f;
        private const int FeatherCount = 3;
        private static readonly int Age = Shader.PropertyToID("_Age");
        private static readonly int Departing = Shader.PropertyToID("_Departing");

        private readonly GameObject root;
        private readonly GameObject smoke;
        private readonly Transform[] feathers = new Transform[FeatherCount];
        private readonly Material smokeMaterial;
        private readonly Material featherMaterial;
        private readonly Mesh cardMesh;
        private readonly Mesh featherMesh;
        private readonly AudioSource audio;
        private readonly AudioClip poof;
        private bool soundPlayed;
        private bool warmingUp = true;

        public RavenPortalTransition(Transform owner, Vector3 center)
        {
            root = new GameObject("Raven portal transition") { layer = owner.gameObject.layer };
            root.transform.SetParent(owner, false);
            root.transform.position = center;

            var shader = Resources.Load<Shader>("FarmRavenTransition/PortalSmoke");
            smokeMaterial = new Material(shader);
            featherMaterial = new Material(shader);
            featherMaterial.SetFloat("_Feather", 1);
            featherMaterial.SetFloat("_SrcBlend", (float)BlendMode.One);
            featherMaterial.SetFloat("_DstBlend", (float)BlendMode.Zero);
            // Draw the feathers first while testing both layers against the opaque scene.
            featherMaterial.renderQueue = (int)RenderQueue.Transparent - 1;

            cardMesh = MakeCard();
            featherMesh = MakeFeather();
            smoke = CreateMeshObject("Smoke and sparks", cardMesh, smokeMaterial);
            for (int i = 0; i < feathers.Length; i++)
            {
                var feather = CreateMeshObject("Feather " + (i + 1), featherMesh, featherMaterial);
                feather.SetActive(false);
                feathers[i] = feather.transform;
            }

            audio = root.AddComponent<AudioSource>();
            DarkFantasy.Audio.GameAudioSettings.RouteSfx(audio);
            audio.playOnAwake = false;
            audio.spatialBlend = 1;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 2;
            audio.maxDistance = 12;
            audio.dopplerLevel = 0;
            poof = Resources.Load<AudioClip>("FarmRavenTransition/Poof");
            if (poof) poof.LoadAudioData();
            // Draw the fully transparent cloud before the client reports that its camera is ready.
            smokeMaterial.SetFloat(Age, -Preparation);
        }

        internal void FinishWarmup()
        {
            if (!warmingUp) return;
            warmingUp = false;
            root.SetActive(false);
        }

        internal void Sample(float age, bool departing)
        {
            if (age < -Preparation || age >= Lifetime)
            {
                root.SetActive(false);
                soundPlayed = false;
                return;
            }

            root.SetActive(true);
            smoke.SetActive(age < SmokeLifetime);
            if (smoke.activeSelf)
            {
                smokeMaterial.SetFloat(Age, age);
                smokeMaterial.SetFloat(Departing, departing ? 1 : 0);
            }

            for (int i = 0; i < feathers.Length; i++)
                SampleFeather(i, age - .023f - .025f * i, departing);

            if (age < 0 || soundPlayed) return;
            soundPlayed = true;
            // A slow first frame can still play the cue while the visible cloud is active.
            if (age < SmokeLifetime && poof)
                audio.PlayOneShot(poof, departing ? .708f : 1);
        }

        private void SampleFeather(int index, float age, bool departing)
        {
            var feather = feathers[index];
            float lifetime = 1.18f + .105f * index;
            feather.gameObject.SetActive(age >= 0 && age < lifetime);
            if (!feather.gameObject.activeSelf) return;

            float sideways = index == 1 ? 1.15f : -.9f + .19f * index;
            float facing = departing ? -1 : 1;
            float drift = 1 - Mathf.Exp(-3 * age);
            feather.localPosition = new Vector3(
                facing * (.12f * (index - 1) + sideways * .49f * drift + .045f * age * Mathf.Sin(8 * age + index)),
                .045f * index + .24f * drift - .39f * age * age,
                .07f * (index - 1) + .14f * drift * (1 - index));
            feather.localRotation = Quaternion.Euler(104 * age + 13 * index, 87 * age + 34 * index,
                20 + 103 * age * sideways + 18 * Mathf.Sin(6 * age + index));
            // Keep the vanes legible through the game's low-resolution world render.
            feather.localScale = new Vector3(1.22f, 1.85f, 1.22f) *
                Mathf.Lerp(1, 0, Mathf.InverseLerp(lifetime - .12f, lifetime, age));
        }

        private GameObject CreateMeshObject(string label, Mesh mesh, Material material)
        {
            var child = new GameObject(label);
            child.layer = root.layer;
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return child;
        }

        private static Mesh MakeCard()
        {
            var mesh = new Mesh { name = "Raven smoke billboard" };
            mesh.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            // The vertex shader rotates the card to face the view.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);
            return mesh;
        }

        private static Mesh MakeFeather()
        {
            var mesh = new Mesh { name = "Raven feather" };
            mesh.vertices = new[]
            {
                new Vector3(-.085f, 0, 0), new Vector3(-.036f, -.010f, 0),
                new Vector3(.017f, -.022f, -.003f), new Vector3(.054f, -.016f, -.004f),
                new Vector3(.080f, -.005f, -.009f), new Vector3(.047f, .013f, -.006f),
                new Vector3(.018f, .017f, -.004f), new Vector3(-.039f, .008f, 0),
                new Vector3(.006f, -.002f, .006f),
            };
            mesh.colors = new[]
            {
                new Color(.055f,.047f,.054f), new Color(.025f,.023f,.032f),
                new Color(.018f,.017f,.025f), new Color(.020f,.018f,.026f),
                new Color(.045f,.039f,.047f), new Color(.046f,.041f,.051f),
                new Color(.080f,.067f,.084f), new Color(.030f,.027f,.035f),
                new Color(.16f,.139f,.16f),
            };
            mesh.triangles = new[] { 0,1,8, 1,2,8, 2,3,8, 3,4,8, 4,5,8, 5,6,8, 6,7,8, 7,0,8 };
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(smokeMaterial);
            UnityEngine.Object.Destroy(featherMaterial);
            UnityEngine.Object.Destroy(cardMesh);
            UnityEngine.Object.Destroy(featherMesh);
        }
    }
}
