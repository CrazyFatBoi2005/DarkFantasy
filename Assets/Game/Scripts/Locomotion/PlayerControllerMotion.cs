using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>Collision-resolved motion shared by the player and focused physics checks.</summary>
    public static class PlayerControllerMotion
    {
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
