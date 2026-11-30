using System;
using DarkFantasy.Audio;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [DisallowMultipleComponent]
    public sealed class FarmPlayerFootsteps : MonoBehaviour
    {
        private readonly RaycastHit[] hits = new RaycastHit[12];
        private PlayerBodyMover mover;
        private RemoteLocomotionSource remote;
        private ConveyorLevel level;
        private bool ownPresentation;

        internal void Configure(ConveyorLevel owner, bool local)
        {
            level = owner;
            ownPresentation = local;
            if (source) source.spatialBlend = local ? 0f : 1f;
        }
        private WatcherClipAnimation animationRig;
        private WatcherFootPlanting planting;
        private AudioSource source;
        private AudioClip previous;
        private float lastStep = -1f;
        private string previousSurface;

        private void Awake()
        {
            mover = GetComponent<PlayerBodyMover>();
            animationRig = GetComponent<WatcherClipAnimation>();
            remote = GetComponent<RemoteLocomotionSource>();
            source = FarmAudio.Source(gameObject, !ownPresentation, 22f);
        }

        private void LateUpdate()
        {
            if (!level)
            {
                Destroy(source);
                Destroy(this);
                return;
            }
            if (!animationRig) animationRig = GetComponentInChildren<WatcherClipAnimation>();
            var next = animationRig ? animationRig.FootPlanting : null;
            if (planting == next) return;
            if (planting) planting.Contact -= OnContact;
            planting = next;
            if (planting) planting.Contact += OnContact;
        }

        private void OnDisable()
        {
            if (planting) planting.Contact -= OnContact;
            planting = null;
        }

        private void OnContact(Vector3 foot)
        {
            if (!level || !level.isActiveAndEnabled || Time.time - lastStep < .11f) return;
            ILocomotionSource motion = ownPresentation ? mover : remote;
            if (motion is not Behaviour { isActiveAndEnabled: true } || !motion.IsGrounded ||
                Vector3.ProjectOnPlane(motion.WorldVelocity, Vector3.up).sqrMagnitude < .05f) return;
            int count = Physics.RaycastNonAlloc(foot + Vector3.up * .38f, Vector3.down, hits, .95f,
                ~0, QueryTriggerInteraction.Ignore);
            var closest = default(RaycastHit);
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; ++i)
            {
                var hit = hits[i];
                if (hit.distance >= distance || hit.normal.y < .45f || hit.transform.IsChildOf(transform)
                    || hit.collider is CharacterController) continue;
                closest = hit;
                distance = hit.distance;
            }
            if (!closest.collider) return;
            string surface = SurfaceAt(closest);
            if (surface != previousSurface) previous = null;
            var clip = FarmAudio.Pick("Steps/" + surface, ref previous, surface == "Dirt" ? 5 : surface == "Metal" ? 4 : 0);
            if (!clip) return;
            previousSurface = surface;
            lastStep = Time.time;
            source.PlayOneShot(clip, .48f * GameAudioSettings.FootstepGain);
        }

        internal static string SurfaceAt(RaycastHit hit)
        {
            var collider = hit.collider;
            var renderer = collider.GetComponent<Renderer>() ?? collider.GetComponentInParent<Renderer>();
            var material = renderer ? renderer.sharedMaterial : null;
            string physics = collider.sharedMaterial ? collider.sharedMaterial.name : null;
            var explicitSurface = Classify(physics);
            if (explicitSurface != null) return explicitSurface;
            if (material && material.name == "TravelledGround" && collider is MeshCollider)
                return Frank.FrankContactAudio.TerrainSurface(hit.textureCoord, hit.textureCoord2) == Frank.FrankSurface.Soil
                    ? "Dirt" : "Grass";
            return Classify(collider.name) ?? Classify(material ? material.name : null) ?? "Stone";
        }

        public static string Classify(string value)
        {
            bool Has(string word) => value?.Contains(word, StringComparison.OrdinalIgnoreCase) == true;
            if (Has("stair") || Has("tread") || Has("step riser")) return "Stairs";
            if (Has("wood") || Has("oak") || Has("pine") || Has("timber") || Has("deck board") || Has("plank")) return "Wood";
            if (Has("metal") || Has("iron") || Has("steel") || Has("grate")) return "Metal";
            if (Has("gravel") || Has("shale")) return "Gravel";
            if (Has("concrete")) return "Concrete";
            if (Has("grass") || Has("pasture") || Has("meadow")) return "Grass";
            if (Has("soil") || Has("dirt") || Has("mud") || Has("garden") || Has("forest floor") || Has("forestground")) return "Dirt";
            if (Has("stone") || Has("cobble") || Has("masonry") || Has("rock") || Has("limestone") || Has("slate")) return "Stone";
            return null;
        }
    }
}
