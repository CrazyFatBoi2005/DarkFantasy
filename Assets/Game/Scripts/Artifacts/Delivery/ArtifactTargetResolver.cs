using System;
using System.Collections.Generic;
using DarkFantasy.Interaction;
using UnityEngine;

namespace DarkFantasy
{
    [Serializable]
    public sealed class ArtifactTargeting
    {
        [SerializeField] private ArtifactTargetMode mode = ArtifactTargetMode.Aim;
        [SerializeField] private ArtifactRelationship relationships = ArtifactRelationship.All;
        [SerializeField, Min(0)] private float range = 10;
        [SerializeField, Min(0)] private float radius = 3;
        [SerializeField, Min(1)] private int maximumTargets = 16;
        [SerializeField] private bool requiresTarget = true;
        [SerializeField] private bool lineOfSight = true;
        [SerializeField] private LayerMask targetMask = ~0;
        [SerializeField] private LayerMask obstacleMask = ~0;
        [SerializeField] private string capability;
        public ArtifactTargetMode Mode => mode;
        public ArtifactRelationship Relationships => relationships;
        public float Range => range;
        public float Radius => radius;
        public int MaximumTargets => maximumTargets;
        public bool RequiresTarget => requiresTarget;
        public bool LineOfSight => lineOfSight;
        public int TargetMask => targetMask;
        public int ObstacleMask => obstacleMask;
        public string Capability => capability;
        public bool Valid => float.IsFinite(range) && range >= 0 && float.IsFinite(radius) && radius >= 0 && maximumTargets > 0 && maximumTargets <= 1024;
    }

    public sealed class ArtifactTargetSelection
    {
        public readonly List<ArtifactTarget> Targets = new List<ArtifactTarget>();
        public Vector3 Point { get; internal set; }
        public string Rejection { get; internal set; }
        public bool Accepted => Rejection == null;
    }

    public static class ArtifactTargetResolver
    {
        public static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        public static bool Allowed(ArtifactTarget actor, ArtifactTarget target, ArtifactTargeting rules)
            => target && rules != null && (rules.Relationships & ArtifactTarget.Relation(actor, target)) != 0 && target.Supports(rules.Capability);
        public static bool ClearLine(Vector3 origin, Vector3 point, Transform actor, Transform target, int mask)
        {
            Vector3 delta = point - origin;
            if (delta.sqrMagnitude < 0.000001f) return true;
            foreach (var hit in Physics.RaycastAll(origin, delta.normalized, delta.magnitude, mask, QueryTriggerInteraction.Ignore))
            {
                var t = hit.collider.transform;
                if ((actor && (t == actor || t.IsChildOf(actor))) || (target && (t == target || t.IsChildOf(target)))) continue;
                return false;
            }
            return true;
        }
        public static ArtifactTargetSelection Resolve(ArtifactTarget actor, Vector3 origin, Vector3 direction, Vector3 proposedPoint, ArtifactTargeting rules)
        {
            var result = new ArtifactTargetSelection();
            if (rules == null || !rules.Valid || !Finite(origin) || !Finite(direction) || !Finite(proposedPoint)) { result.Rejection = "Invalid targeting data"; return result; }
            var mode = rules.Mode;
            if (mode == ArtifactTargetMode.Self)
            {
                result.Point = actor ? actor.Position : origin;
                if (Allowed(actor, actor, rules)) result.Targets.Add(actor);
            }
            else if (mode == ArtifactTargetMode.Aim)
            {
                if (direction.sqrMagnitude < .000001f) { result.Rejection = "Invalid aim"; return result; }
                ResolveAim(actor, new Ray(origin, direction.normalized), rules, result);
            }
            else
            {
                result.Point = mode == ArtifactTargetMode.AreaAtUser ? (actor ? actor.Position : origin) : proposedPoint;
                if(mode==ArtifactTargetMode.Point||mode==ArtifactTargetMode.AreaAtPoint)
                {
                    if(direction.sqrMagnitude<.000001f){result.Rejection="Invalid point aim";return result;}
                    bool surface=false;
                    var hits=Physics.RaycastAll(origin,direction.normalized,rules.Range,rules.TargetMask|rules.ObstacleMask,QueryTriggerInteraction.Ignore);
                    Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
                    foreach(var hit in hits)
                    {
                        if(actor&&hit.collider.transform.IsChildOf(actor.transform))continue;
                        result.Point=hit.point-direction.normalized*.002f;surface=true;break;
                    }
                    if(!surface)
                    {
                        if(rules.RequiresTarget){result.Rejection="No target surface";return result;}
                        result.Point=origin+direction.normalized*rules.Range;
                    }
                }
                if ((result.Point - origin).sqrMagnitude > rules.Range * rules.Range) { result.Rejection = "Out of range"; return result; }
                if (rules.LineOfSight && !ClearLine(origin, result.Point, actor ? actor.transform : null, null, rules.ObstacleMask)) { result.Rejection = "Obstructed"; return result; }
                if (mode != ArtifactTargetMode.Point)
                {
                    var targets = new List<ArtifactTarget>();
                    foreach (var c in Physics.OverlapSphere(result.Point, rules.Radius, rules.TargetMask, QueryTriggerInteraction.Ignore))
                    { var t = c.GetComponentInParent<ArtifactTarget>(); if (t) targets.Add(t); }
                    result.Targets.AddRange(SelectArea(actor, result.Point, targets, rules));
                }
            }
            if (rules.RequiresTarget && result.Targets.Count == 0 && mode != ArtifactTargetMode.Point) result.Rejection = "No valid target";
            return result;
        }
        private static void ResolveAim(ArtifactTarget actor, Ray aim, ArtifactTargeting rules, ArtifactTargetSelection result)
        {
            result.Point = aim.GetPoint(rules.Range);
            int queryMask = rules.TargetMask | rules.ObstacleMask | (1 << InteractionVolume.QueryLayer);
            var hits = Physics.RaycastAll(aim, rules.Range, queryMask, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
            foreach (var hit in hits)
            {
                var volume = InteractionVolume.FromHit(hit.collider);
                var surface = volume ? volume.PhysicalCollider : hit.collider;
                if (volume ? !volume.isActiveAndEnabled || !surface.enabled : surface.isTrigger) continue;
                if (actor && surface.transform.IsChildOf(actor.transform)) continue;

                int layer = 1 << surface.gameObject.layer;
                bool blocks = rules.LineOfSight && (layer & rules.ObstacleMask) != 0;
                if ((layer & (rules.TargetMask | rules.ObstacleMask)) == 0) continue;
                var target = surface.GetComponentInParent<ArtifactTarget>();
                bool eligible = (layer & rules.TargetMask) != 0 && Allowed(actor, target, rules);
                if (volume)
                {
                    if (!eligible) continue;
                    Vector3 contact = InteractionAim.ContactPoint(hit);
                    if (rules.LineOfSight && !ClearLine(aim.origin, contact, actor ? actor.transform : null,
                            target.transform, rules.ObstacleMask)) continue;
                    result.Point = contact;
                    result.Targets.Add(target);
                    return;
                }

                result.Point = hit.point;
                if (eligible)
                {
                    var dedicated = InteractionVolume.ForPhysical(surface);
                    if (!dedicated)
                    {
                        result.Targets.Add(target);
                        return;
                    }
                    // An authored volume may sit behind its own surface or be smaller than it.
                    if (dedicated.isActiveAndEnabled && dedicated.Shape.enabled
                        && dedicated.Shape.Raycast(aim, out _, rules.Range)) continue;
                }
                if (blocks) return;
            }
        }

        public static List<ArtifactTarget> SelectArea(ArtifactTarget actor, Vector3 centre, IEnumerable<ArtifactTarget> candidates, ArtifactTargeting rules)
        {
            var result = new List<ArtifactTarget>(); var seen = new HashSet<ulong>();
            foreach (var t in candidates)
                if (Allowed(actor,t,rules) && (t.Position-centre).sqrMagnitude <= rules.Radius*rules.Radius && seen.Add(t.Id)
                    && (!rules.LineOfSight || ClearLine(centre,t.Position,actor ? actor.transform : null,t.transform,rules.ObstacleMask))) result.Add(t);
            result.Sort((a,b) => { int c = (a.Position-centre).sqrMagnitude.CompareTo((b.Position-centre).sqrMagnitude); return c == 0 ? a.Id.CompareTo(b.Id) : c; });
            if (result.Count > rules.MaximumTargets) result.RemoveRange(rules.MaximumTargets,result.Count-rules.MaximumTargets);
            return result;
        }
    }
}
