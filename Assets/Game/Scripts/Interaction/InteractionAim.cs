using System;
using UnityEngine;

namespace DarkFantasy.Interaction
{
    public static class InteractionAim
    {
        private static RaycastHit[] hits = new RaycastHit[32];

        public static Collider PhysicalSurface(Collider collider) =>
            InteractionVolume.FromHit(collider) is { } volume ? volume.PhysicalCollider : collider;

        public static Vector3 ContactPoint(RaycastHit hit)
        {
            var surface = PhysicalSurface(hit.collider);
            if (surface == hit.collider) return hit.point;
            return surface is BoxCollider or SphereCollider or CapsuleCollider || surface is MeshCollider { convex: true }
                ? surface.ClosestPoint(hit.point) : surface.bounds.ClosestPoint(hit.point);
        }

        /// <summary>Resolve the nearest target while preserving solid occlusion and ignoring unrelated triggers.</summary>
        public static bool TryHit(Ray ray, float reach, Transform playerRoot, Func<Collider, bool> isTarget,
            out RaycastHit hit, Func<Collider, bool> ignore = null)
        {
            int count;
            while ((count = Physics.RaycastNonAlloc(ray, hits, reach, ~0, QueryTriggerInteraction.Collide)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            hit = default;
            var nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = hits[i];
                var collider = candidate.collider;
                if (candidate.distance >= nearest || IsOwn(collider, playerRoot)) continue;
                var volume = InteractionVolume.FromHit(collider);
                if (!volume && InteractionVolume.ForPhysical(collider)) continue;
                var physical = volume ? volume.PhysicalCollider : collider;
                if (ignore?.Invoke(physical) == true || !isTarget(physical)) continue;
                hit = candidate;
                nearest = candidate.distance;
            }

            if (!hit.collider) return false;
            var selected = InteractionVolume.FromHit(hit.collider);
            var surface = selected ? selected.PhysicalCollider : hit.collider;
            for (int i = 0; i < count; i++)
            {
                var obstacle = hits[i];
                var collider = obstacle.collider;
                if (obstacle.distance >= nearest || collider.isTrigger || collider == surface || IsOwn(collider, playerRoot)) continue;
                if (ignore?.Invoke(collider) == true) continue;
                if (selected && selected.Target && collider.transform.IsChildOf(selected.Target.transform)) continue;
                hit = default;
                return false;
            }
            return true;
        }

        private static bool IsOwn(Collider hit, Transform playerRoot) => playerRoot && hit.transform.IsChildOf(playerRoot);
    }
}
