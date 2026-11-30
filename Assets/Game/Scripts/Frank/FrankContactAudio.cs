using System;
using DarkFantasy.Audio;
using UnityEngine;

namespace DarkFantasy.Frank
{
    public enum FrankSurface { Soil, Gravel, Wood, Stone, Litter }

    [DisallowMultipleComponent, RequireComponent(typeof(FrankCharacter), typeof(AudioSource))]
    public sealed class FrankContactAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip[] soil, gravel, wood, stone, litter;
        [SerializeField] private AudioClip heavy;
        [SerializeField, Range(0f, 1f)] private float walkVolume = .47f;
        [SerializeField, Range(0f, 1f)] private float huntVolume = .69f;
        [SerializeField, Range(0f, 1f)] private float contactVolume = .69f;
        [SerializeField, Range(0f, 1f)] private float surfaceVolume = .40f;

        private readonly RaycastHit[] probes = new RaycastHit[12];
        private FrankCharacter character;
        private AudioSource steps;
        private AudioClip previous;
        private AudioClip stoneStepOverride;

        internal void SetStoneStep(AudioClip clip) => stoneStepOverride = clip;

        private void Awake()
        {
            character = GetComponent<FrankCharacter>();
            steps = GetComponent<AudioSource>();
            GameAudioSettings.RouteSfx(steps);
        }

        private void OnEnable() => character.Stepped += PlayStep;
        private void OnDisable() => character.Stepped -= PlayStep;

        private void PlayStep(Vector3 foot, bool running)
        {
            if (!TrySurface(foot, out var surface)) return;
            var clip = surface == FrankSurface.Stone && stoneStepOverride ? stoneStepOverride : Pick(surface);
            if (!clip) return;
            steps.pitch = UnityEngine.Random.Range(.94f, 1.06f);
            steps.PlayOneShot(clip, (running ? huntVolume : walkVolume) * GameAudioSettings.FootstepGain);
        }

        public void PlayContact(Vector3 feet, Vector3 impact)
        {
            if (heavy) GameAudioSettings.PlaySfxAtPoint(heavy, impact, contactVolume);
            if (!TrySurface(feet, out var surface)) return;
            var clip = Pick(surface);
            if (clip) GameAudioSettings.PlaySfxAtPoint(clip, feet, surfaceVolume);
        }

        internal void PlayLadderContact(Vector3 boards)
        {
            var clip = Pick(FrankSurface.Wood);
            if (clip) GameAudioSettings.PlaySfxAtPoint(clip, boards, surfaceVolume * GameAudioSettings.FootstepGain);
        }

        private AudioClip Pick(FrankSurface surface)
        {
            var clips = surface switch
            {
                FrankSurface.Wood => wood, FrankSurface.Stone => stone,
                FrankSurface.Gravel => gravel, FrankSurface.Litter => litter, _ => soil
            };
            if (clips == null || clips.Length == 0) return null;
            int index = UnityEngine.Random.Range(0, clips.Length);
            if (clips.Length > 1 && clips[index] == previous) index = (index + 1) % clips.Length;
            return previous = clips[index];
        }

        public bool TrySurface(Vector3 feet, out FrankSurface surface)
        {
            surface = FrankSurface.Soil;
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * .28f, Vector3.down, probes, .85f,
                ~0, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            RaycastHit support = default;
            for (int i = 0; i < count; i++)
            {
                var hit = probes[i];
                if (hit.distance >= closest || hit.normal.y < .52f || hit.collider.transform.IsChildOf(transform) ||
                    hit.collider.GetComponentInParent<CharacterController>() || hit.collider.attachedRigidbody) continue;
                support = hit;
                closest = hit.distance;
            }
            var ground = support.collider;
            if (!ground) return false;
            var renderer = ground.GetComponent<Renderer>() ?? ground.GetComponentInParent<Renderer>();
            var material = renderer ? renderer.sharedMaterial : null;
            if (TryClassify(ground.sharedMaterial ? ground.sharedMaterial.name : null, out surface)) return true;
            if (material && material.name == "TravelledGround" && ground is MeshCollider)
            {
                surface = TerrainSurface(support.textureCoord, support.textureCoord2);
                return true;
            }
            surface = ResolveSurface(null, material ? material.name : null, ground.name);
            return true;
        }

        public static FrankSurface TerrainSurface(Vector2 roadUv, Vector2 pathUv)
        {
            // The ground shader stores road offset, path offset and the road width in these mesh channels.
            return pathUv.y > 0f && Mathf.Abs(roadUv.x) <= pathUv.y || Mathf.Abs(pathUv.x) < .75f
                ? FrankSurface.Soil : FrankSurface.Litter;
        }

        // shortcut: the farm has no acoustic surface map, replace the material-name fallback when one is authored.
        public static FrankSurface ResolveSurface(string physicsMaterial, string renderMaterial, string colliderName)
        {
            if (TryClassify(physicsMaterial, out var surface) || TryClassify(renderMaterial, out surface) ||
                TryClassify(colliderName, out surface)) return surface;
            return FrankSurface.Soil;
        }

        private static bool TryClassify(string value, out FrankSurface surface)
        {
            bool Has(string word) => value?.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
            if (Has("oak") || Has("wood") || Has("plank") || Has("timber")) surface = FrankSurface.Wood;
            else if (Has("gravel")) surface = FrankSurface.Gravel;
            else if (Has("stone") || Has("masonry") || Has("limestone") || Has("slate") || Has("cobble")) surface = FrankSurface.Stone;
            else if (Has("soil") || Has("mud") || Has("grass")) surface = FrankSurface.Soil;
            else { surface = default; return false; }
            return true;
        }
    }
}
