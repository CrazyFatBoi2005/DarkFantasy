using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>Collision-resolved motion shared by the player and focused physics checks.</summary>
    public static class PlayerControllerMotion
    {
        private static readonly HashSet<Collider> walkAroundBodies = new();

        public static void RegisterWalkAroundBody(Collider body) => walkAroundBodies.Add(body);
        public static void UnregisterWalkAroundBody(Collider body) => walkAroundBodies.Remove(body);

        // Keep automatic stair climbing off when walking into an animal. A jump can still clear it.
        private static bool ApproachingBody(CharacterController controller, Vector3 travel)
        {
            if (walkAroundBodies.Count == 0) return false;
            travel.y = 0f;
            if (travel.sqrMagnitude < .00000001f) return false;
            var bounds = controller.bounds;
            float reach = bounds.extents.x + controller.skinWidth + .025f;
            var next = bounds.center + travel;
            foreach (var body in walkAroundBodies)
            {
                if (!body || !body.enabled) continue;
                var hull = body.bounds;
                if (bounds.min.y >= hull.max.y - .04f || bounds.max.y <= hull.min.y) continue;
                next.y = Mathf.Clamp(bounds.min.y + .2f, hull.min.y, hull.max.y);
                if (hull.SqrDistance(next) > reach * reach) continue;
                var towardsHull = body.ClosestPoint(next) - next;
                if (towardsHull.sqrMagnitude <= reach * reach && Vector3.Dot(towardsHull, travel) >= 0f) return true;
            }
            return false;
        }

        public struct Result
        {
            public Vector3 Velocity;
            public bool Grounded;
            public CollisionFlags Collisions;
        }

        public static float StepHeight(float legLength, float factor, float capsuleHeight)
            => Mathf.Clamp(legLength * Mathf.Max(0f, factor), 0f, Mathf.Max(0f, capsuleHeight * .45f));

        public static Result Move(CharacterController controller, Vector3 velocity, float dt,
            float stepHeight, float snapDistance, bool wasGrounded)
        {
            if (controller == null || !controller.enabled || dt <= 0f) return default;
            float step = wasGrounded && velocity.y <= 0f ? stepHeight : 0f;
            step = Mathf.Clamp(step, 0f, controller.height);
            if (step > 0f && ApproachingBody(controller, velocity * dt)) step = 0f;
            // Setting native capsule properties can rebuild its collision shape.
            if (!Mathf.Approximately(controller.stepOffset, step)) controller.stepOffset = step;
            Vector3 before = controller.transform.position;
            CollisionFlags flags = controller.Move(velocity * dt);
            bool grounded = controller.isGrounded;
            if (!grounded && wasGrounded && velocity.y <= 0f && snapDistance > 0f)
            {
                Vector3 centre = controller.transform.TransformPoint(controller.center);
                float half = controller.height * Mathf.Abs(controller.transform.lossyScale.y) * .5f;
                float skin = controller.skinWidth * Mathf.Abs(controller.transform.lossyScale.y);
                if (Physics.Raycast(centre, Vector3.down, out RaycastHit hit,
                    half + snapDistance + skin, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && Vector3.Dot(hit.normal, Vector3.up) >= Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad))
                {
                    float gap = centre.y - half - hit.point.y;
                    if (gap >= -skin && gap <= snapDistance + skin)
                    {
                        // Descend onto nearby support only; never teleport upward or extend a jump.
                        if (gap > skin) flags |= controller.Move(Vector3.down * gap);
                        grounded = true;
                    }
                }
            }
            return new Result { Velocity = (controller.transform.position - before) / dt,
                Grounded = grounded, Collisions = flags };
        }
    }
}
