using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// A thin layer over the clip pose: while a foot is planted, its ball stays on the spot where it landed, on the
    /// ground, and no part of the sole goes below the ground.
    ///
    /// A recorded stride never matches the ground speed of the character exactly, and a retargeted clip does not put
    /// both feet at exactly the floor height. Without this layer a planted foot drifts a few centimetres per step and
    /// one foot hovers while the other sinks. The layer does not invent motion. It reads where the clip puts the foot
    /// this frame, decides from the clip pose alone whether the foot is planted (the ball is low and almost still in
    /// the world), and moves the foot by a small offset with the Animator's own leg IK. When the foot lifts, the
    /// offset fades out. <see cref="Weight"/> switches the layer off.
    ///
    /// It uses the Animator's humanoid IK pass (OnAnimatorIK), not an Animation Rigging constraint, because this
    /// callback is the place where the clip pose of the current frame is known before the leg is solved. A stock
    /// Animation Rigging constraint reads its target before the clip pose exists, which costs one frame; at a sprint
    /// one frame is about 11 cm of travel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatcherFootPlanting : MonoBehaviour
    {
        [Tooltip("Layer weight. 0 leaves the clip pose untouched.")]
        [Range(0f, 1f)] public float Weight = 1f;
        [Tooltip("The ball of the foot counts as low when it is at most this far above its resting height, in metres.")]
        [Min(0f)] public float PlantHeight = .07f;
        [Tooltip("A foot becomes planted when its ball moves slower than this many metres per second in the world...")]
        [Min(0f)] public float PlantSpeed = .5f;
        [Tooltip("...plus this share of the body's ground speed.")]
        [Range(0f, 1f)] public float PlantSpeedShare = .3f;
        [Tooltip("A planted foot stays planted while its ball in the clip moves slower than this many metres per second...")]
        [Min(0f)] public float KeepSpeed = 1f;
        [Tooltip("...plus this share of the body's ground speed. Looser than the plant rule, so a start or a stop does not drop the foot.")]
        [Range(0f, 1f)] public float KeepSpeedShare = .5f;
        [Tooltip("Largest horizontal correction in metres. Past it the foot takes a quick step to where the clip wants it.")]
        [Min(0f)] public float MaximumCorrection = .3f;
        [Tooltip("Largest body turn in degrees with a foot held. Past it the foot steps so the leg does not twist.")]
        [Min(0f)] public float MaximumTurn = 35f;
        [Tooltip("Seconds the correction takes to fade out after the clip lifts the foot.")]
        [Min(.01f)] public float ReleaseSeconds = .1f;
        [Tooltip("Speed in metres per second at which a planted foot that hovers is pressed down to the ground.")]
        [Min(0f)] public float SettleSpeed = 1.2f;
        [Tooltip("Height in metres of the quick step a foot takes when it cannot stay where it is planted.")]
        [Min(0f)] public float StepHeight = .05f;
        [Tooltip("Horizontal speed of that quick step in metres per second; its duration stays between 0.1 and 0.25 s.")]
        [Min(.1f)] public float StepSpeed = 1.5f;
        [Tooltip("Largest drop of the pelvis in metres, used when a planted foot is out of the leg's reach.")]
        [Min(0f)] public float MaximumPelvisDrop = .08f;
        [Tooltip("Share of the leg length a leg may stretch to. Past it the pelvis drops, so the knee never locks straight.")]
        [Range(.9f, 1f)] public float LegReach = .975f;

        /// <summary>Ground velocity of the body in metres per second, set by the owner every frame.</summary>
        [Tooltip("Largest height in metres by which the ground under a foot may differ from the ground under the body.")]
        [Min(0f)] public float TerrainReach = .45f;
        [Tooltip("Speed in metres per second at which a foot follows a change of the ground height under it.")]
        [Min(.1f)] public float TerrainSpeed = 2.5f;
        [Tooltip("Largest tilt in degrees a foot takes from the slope under it.")]
        [Range(0f, 45f)] public float MaximumFootTilt = 28f;
        /// <summary>Layers that count as ground under a foot. Nothing set: the feet use the ground height under the body.</summary>
        public LayerMask GroundMask { get; set; }
        /// <summary>The player object; its own colliders are not ground.</summary>
        public Transform Body { get; set; }

        public Vector3 BodyVelocity { get; set; }
        /// <summary>False in the air and during a landing, set by the owner every frame. The pelvis then returns to the clip height.</summary>
        public bool PelvisMayDrop { get; set; } = true;
        /// <summary>False while the body is in the air, set by the owner every frame. The feet then do not follow the ground.</summary>
        public bool Grounded { get; set; } = true;
        /// <summary>World height of the ground under the body, set by the owner every frame.</summary>
        public float GroundHeight { get; set; }

        public event System.Action<Vector3> Contact;

        public bool LeftPlanted => left.Locked;
        public bool RightPlanted => right.Locked;
        public float LeftCorrection => left.Offset.magnitude;
        public float RightCorrection => right.Offset.magnitude;
        public float LeftLift => left.Lift;
        public float RightLift => right.Lift;
        public float PelvisDrop => pelvisDrop;

        private struct Foot
        {
            public AvatarIKGoal Goal;
            public Transform Toe, Ankle, Hip;
            public float LegLength;
            public Vector3 Target;          // where the ankle was asked to be this frame
            public bool Corrected;
            public Vector3 BallOffset;      // ball of the foot in the frame of the IK goal
            public Vector3 AnkleOffset;     // ankle joint in the frame of the IK goal
            public Vector3 SideAxis;        // level axis across the foot, to its right, in the frame of the IK goal
            public float RestHeight;        // ball height above the ground in the standing pose
            public float AnkleRestHeight;   // ankle height above the ground in the standing pose
            public float Lift;              // vertical correction in metres, up is positive
            public float Terrain;           // world height of the ground under this foot, metres
            public float TerrainOffset;     // the same relative to the ground under the body; this is what moves the foot
            public Vector3 Normal;          // slope under this foot
            public bool HasTerrain;
            public float SinceStep;         // seconds since the last corrective step
            public bool Calibrated, HasGoal, HasPrevious, Locked;
            public Vector3 GoalPosition, PreviousBall, LockedBall;
            public Vector2 PreviousOffset;
            public Quaternion GoalRotation;
            public Vector2 Offset, StepFrom;
            public float LockedYaw, StepTime, StepDuration;
            public float LockedFootYaw;     // world direction of the foot when it was planted, degrees
            public float YawOffset;         // turn that keeps a planted foot from pivoting on the ground, degrees
            public bool Stepping;
        }

        private Animator animator;
        private Foot left, right;

        public void Initialize(Animator target)
        {
            animator = target;
            left = Create(AvatarIKGoal.LeftFoot, HumanBodyBones.LeftToes, HumanBodyBones.LeftFoot);
            right = Create(AvatarIKGoal.RightFoot, HumanBodyBones.RightToes, HumanBodyBones.RightFoot);
        }

        private Foot Create(AvatarIKGoal goal, HumanBodyBones toeBone, HumanBodyBones footBone)
        {
            var ankle = animator.GetBoneTransform(footBone);
            var toe = animator.GetBoneTransform(toeBone);
            if (toe == null) toe = ankle;
            var knee = ankle.parent;
            var hip = knee.parent;
            // Before the first evaluation the skeleton stands in its rest pose with flat feet.
            float floor = animator.transform.position.y;
            return new Foot
            {
                Goal = goal, Toe = toe, Ankle = ankle, Hip = hip,
                LegLength = Vector3.Distance(hip.position, knee.position) + Vector3.Distance(knee.position, ankle.position),
                RestHeight = toe.position.y - floor, AnkleRestHeight = ankle.position.y - floor
            };
        }

        /// <summary>
        /// Lets go of both feet without a jump in the pose, for a take-off or the start of a fall: the holds end and
        /// what is left of the corrections fades out as it does when a foot lifts.
        /// </summary>
        public void LetGo()
        {
            LetGo(ref left);
            LetGo(ref right);
        }

        private static void LetGo(ref Foot foot)
        {
            if (foot.Stepping) { foot.Stepping = false; foot.Offset = Vector2.zero; }
            foot.Locked = false;
        }

        /// <summary>True while the owner wants planted feet kept through a fast change of pose, such as the crouch before a jump.</summary>
        public bool KeepPlanted { get; set; }

        internal void CarryBySupport(Vector3 delta)
        {
            if (delta == Vector3.zero) return;
            CarryBySupport(ref left, delta);
            CarryBySupport(ref right, delta);
        }

        private static void CarryBySupport(ref Foot foot, Vector3 delta)
        {
            // Carry the world-space samples before IK smooths changes in terrain relative to the deck.
            if (foot.HasTerrain) foot.Terrain += delta.y;
            if (foot.HasPrevious) foot.PreviousBall += delta;
            if (foot.Locked) foot.LockedBall += delta;
        }

        /// <summary>Drops both holds at once, for a teleport or when another system takes the pose.</summary>
        public void Release()
        {
            left.Locked = right.Locked = false;
            left.Offset = right.Offset = Vector2.zero;
            left.Lift = right.Lift = 0f;
            left.Stepping = right.Stepping = false;
            left.YawOffset = right.YawOffset = 0f;
            left.HasPrevious = right.HasPrevious = false;
            left.HasTerrain = right.HasTerrain = false;
            left.Terrain = right.Terrain = 0f;
            left.TerrainOffset = right.TerrainOffset = 0f;
            pelvisDrop = 0f;
        }

        private float pelvisDrop;

        private void OnAnimatorIK(int layerIndex)
        {
            if (animator == null || layerIndex != 0) return;
            if (pelvisDrop > 1e-5f && Weight > 0f) animator.bodyPosition += Vector3.down * (pelvisDrop * Weight);
            // One foot steps at a time, so a body that turns or stops always keeps a foot on the ground.
            Solve(ref left, right.Stepping);
            Solve(ref right, left.Stepping);
        }

        private void Solve(ref Foot foot, bool otherFootSteps)
        {
            foot.GoalPosition = animator.GetIKPosition(foot.Goal);
            foot.GoalRotation = animator.GetIKRotation(foot.Goal);
            foot.HasGoal = true;
            if (!foot.Calibrated || Weight <= 0f)
            {
                animator.SetIKPositionWeight(foot.Goal, 0f);
                animator.SetIKRotationWeight(foot.Goal, 0f);
                foot.Corrected = false;
                foot.Locked = foot.Stepping = false;
                foot.Offset = Vector2.zero;
                foot.Lift = 0f;
                foot.YawOffset = 0f;
                foot.HasPrevious = false;
                foot.HasTerrain = false;
                foot.Terrain = foot.TerrainOffset = 0f;
                return;
            }
            float dt = Time.deltaTime;
            Vector3 ball = foot.GoalPosition + foot.GoalRotation * foot.BallOffset;
            Vector3 velocity = foot.HasPrevious && dt > 1e-5f ? (ball - foot.PreviousBall) / dt : Vector3.zero;
            bool measured = foot.HasPrevious;
            foot.PreviousBall = ball;
            foot.HasPrevious = true;
            float bodySpeed = new Vector2(BodyVelocity.x, BodyVelocity.z).magnitude;
            float ballSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            float ballAbove = ball.y - GroundHeight - foot.RestHeight;
            float yaw = animator.transform.eulerAngles.y;

            if (foot.Locked)
            {
                var error = new Vector2(foot.LockedBall.x - ball.x, foot.LockedBall.z - ball.z);
                // In the air nothing is planted: "low" is measured from the body's plane, which rises with the body.
                bool lifted = !Grounded || ballAbove > PlantHeight + KeepMargin
                              || (!KeepPlanted && ballSpeed > KeepSpeed + KeepSpeedShare * bodySpeed);
                // A hold that the leg cannot reach would lock the knee straight and then drag the foot. It happens when
                // the body speeds up hard while the foot is held. The foot leaves the ground a moment early instead.
                // The hip is the one of the last frame, moved on by the body's travel.
                bool legTooShort = false;
                if (!lifted && foot.Hip != null)
                {
                    // The hip is read from the last frame's pose, which already has the pelvis drop in it.
                    Vector3 hip = foot.Hip.position + BodyVelocity * dt;
                    Vector3 ankle = foot.GoalPosition + foot.GoalRotation * foot.AnkleOffset + new Vector3(error.x, foot.Lift, error.y);
                    legTooShort = Vector3.Distance(hip, ankle) > foot.LegLength * StraightLeg;
                }
                bool outOfReach = error.magnitude > MaximumCorrection
                                  || Mathf.Abs(Mathf.DeltaAngle(foot.LockedYaw, yaw)) > MaximumTurn;
                if (lifted)
                {
                    // The clip lifts the foot: let go, the remaining offset fades while the foot is in the air.
                    foot.Locked = false;
                    foot.Offset = error;
                }
                else if ((legTooShort && error.magnitude > MinimumStep && foot.SinceStep > StepCooldown) || (outOfReach && !otherFootSteps))
                {
                    foot.SinceStep = 0f;
                    foot.Locked = false;
                    foot.Stepping = true;
                    foot.StepFrom = error;
                    foot.StepTime = 0f;
                    foot.StepDuration = Mathf.Clamp(error.magnitude / StepSpeed, .1f, .25f);
                    foot.Offset = error;
                }
                else foot.Offset = error;
            }

            foot.SinceStep += dt;
            float stepLift = 0f;
            if (!foot.Locked)
            {
                if (foot.Stepping)
                {
                    foot.StepTime += dt / foot.StepDuration;
                    float t = Mathf.Clamp01(foot.StepTime);
                    foot.Offset = Vector2.Lerp(foot.StepFrom, Vector2.zero, t * t * (3f - 2f * t));
                    stepLift = Mathf.Sin(Mathf.PI * t) * StepHeight;
                    if (t >= 1f) foot.Stepping = false;
                }
                else foot.Offset = Vector2.MoveTowards(foot.Offset, Vector2.zero, MaximumCorrection * dt / ReleaseSeconds);

                bool low = ballAbove <= PlantHeight;
                float plantSpeed = PlantSpeed + PlantSpeedShare * bodySpeed;
                bool still = ballSpeed <= plantSpeed;
                // A foot that travels over the ground is in the air. A blend between two clips, or a correction that
                // fades out, can drag a foot along the floor; this keeps it clear by up to the step height while it
                // moves faster than a planted foot. The speed is that of the corrected foot, not only of the clip.
                if (!foot.Stepping)
                {
                    Vector2 fade = dt > 1e-5f ? (foot.Offset - foot.PreviousOffset) / dt : Vector2.zero;
                    float travel = (new Vector2(velocity.x, velocity.z) + fade).magnitude;
                    stepLift = Mathf.Max(0f, StepHeight * Mathf.Clamp01(Mathf.Max(travel, ballSpeed) - plantSpeed) - Mathf.Max(ballAbove, 0f));
                }
                if (low && still && measured && !foot.Stepping && Grounded)
                {
                    // Take over from wherever the fading correction left the foot, so the hold starts without a jump.
                    foot.LockedBall = ball + new Vector3(foot.Offset.x, 0f, foot.Offset.y);
                    foot.LockedYaw = yaw;
                    foot.LockedFootYaw = FootYaw(in foot) + foot.YawOffset;
                    foot.Locked = true;
                    Contact?.Invoke(foot.LockedBall);
                }
            }

            foot.PreviousOffset = foot.Offset;

            // Direction. A planted foot does not pivot on the ground when the body turns over it: it keeps the
            // direction it landed with, up to the turn at which the foot steps anyway. In the air the foot goes back
            // to the direction of the clip.
            if (foot.Locked)
                foot.YawOffset = Mathf.Clamp(Mathf.DeltaAngle(FootYaw(in foot), foot.LockedFootYaw), -MaximumTurn, MaximumTurn);
            else
                foot.YawOffset = Mathf.MoveTowards(foot.YawOffset, 0f, MaximumTurn * dt / Mathf.Max(ReleaseSeconds * 2f, .01f));
            Quaternion hold = Quaternion.AngleAxis(foot.YawOffset, Vector3.up);
            // The foot turns about its ball, not about the ankle, so the ball stays where it is held.
            Vector3 toBall = foot.GoalRotation * foot.BallOffset;
            Vector3 pivot = toBall - hold * toBall;

            // Height. A planted foot that hovers is pressed down at a limited speed; a foot that would go into the
            // ground is raised at once, planted or not, by the deeper of its ball and its heel.
            float ankleAbove = (foot.GoalPosition + foot.GoalRotation * foot.AnkleOffset).y - GroundHeight - foot.AnkleRestHeight;
            float wanted = foot.Locked ? -ballAbove : foot.Stepping ? 0f : stepLift;
            foot.Lift = Mathf.MoveTowards(foot.Lift, wanted, SettleSpeed * dt);
            float floor = Mathf.Max(-ballAbove, -ankleAbove - HeelTolerance);
            if (foot.Lift < floor) foot.Lift = floor;
            float lift = foot.Lift + (foot.Stepping ? stepLift : 0f);

            // Terrain. The clip walks on a flat floor at the height of the ground under the body. The ground under
            // each foot is found with its own ray; the foot is moved up or down by the difference and tilted to the
            // slope while it is near the ground. On a flat floor both are zero and nothing changes.
            //
            // The height under the foot is kept in world space. A foot that stands on a step keeps its height when the
            // body moves on to the next step; kept relative to the body, it would lag behind every change of the
            // body's own ground and sink into the step for a moment.
            Vector3 normal = Vector3.up;
            if (Grounded)
            {
                float ground = SampleTerrain(ball + new Vector3(foot.Offset.x, 0f, foot.Offset.y), ref normal);
                if (!foot.HasTerrain) { foot.Terrain = ground; foot.Normal = normal; foot.HasTerrain = true; }
                foot.Terrain = Mathf.MoveTowards(foot.Terrain, ground, TerrainSpeed * dt);
                foot.TerrainOffset = Mathf.Clamp(foot.Terrain - GroundHeight, -TerrainReach, TerrainReach);
            }
            else
            {
                // In the air the ground falls away under the body. A foot that followed it would start the landing
                // below the floor, so in the air the foot returns to the body's plane.
                foot.TerrainOffset = Mathf.MoveTowards(foot.TerrainOffset, 0f, TerrainSpeed * dt);
                foot.Terrain = GroundHeight + foot.TerrainOffset;
                foot.HasTerrain = true;
            }
            foot.Normal = Vector3.Slerp(foot.Normal, normal, 1f - Mathf.Exp(-dt / .08f));
            lift += foot.TerrainOffset;
            float contact = 1f - Mathf.Clamp01((ballAbove - PlantHeight) / .12f);
            Quaternion tilt = Quaternion.identity;
            if (contact > 0f && MaximumFootTilt > 0f)
            {
                float angle = Vector3.Angle(Vector3.up, foot.Normal);
                if (angle > .5f)
                    tilt = Quaternion.AngleAxis(Mathf.Min(angle, MaximumFootTilt) * contact, Vector3.Cross(Vector3.up, foot.Normal).normalized);
            }

            // While the pelvis is lowered the IK must stay on, or the foot would sink with the pelvis.
            if (foot.Offset.sqrMagnitude < 1e-10f && Mathf.Abs(lift) < 1e-5f && tilt == Quaternion.identity && pelvisDrop < 1e-4f
                && Mathf.Abs(foot.YawOffset) < .01f)
            {
                animator.SetIKPositionWeight(foot.Goal, 0f);
                animator.SetIKRotationWeight(foot.Goal, 0f);
                foot.Corrected = false;
                return;
            }
            var correction = new Vector3(foot.Offset.x, lift, foot.Offset.y) + pivot;
            foot.Target = foot.GoalPosition + foot.GoalRotation * foot.AnkleOffset + correction;
            foot.Corrected = true;
            animator.SetIKPositionWeight(foot.Goal, Weight);
            animator.SetIKPosition(foot.Goal, foot.GoalPosition + correction);
            // The foot keeps the direction the clip gave it, tilted to the slope it stands on.
            animator.SetIKRotationWeight(foot.Goal, Weight);
            animator.SetIKRotation(foot.Goal, tilt * hold * foot.GoalRotation);
        }

        // World direction of the foot in the clip pose, in degrees about the vertical. It is read from the foot's
        // side axis, which stays level when the heel lifts; the line from the ankle to the ball stands almost upright
        // at toe-off and would give a random direction there.
        private static float FootYaw(in Foot foot)
        {
            Vector3 side = foot.GoalRotation * foot.SideAxis;
            return Mathf.Atan2(-side.z, side.x) * Mathf.Rad2Deg;
        }

        private readonly RaycastHit[] terrainHits = new RaycastHit[8];

        /// <summary>
        /// True when a collider is something to stand on. The body's own colliders, other characters and loose
        /// physics objects (a thrown item, a ragdoll) are not ground: a foot must not step up onto another player.
        /// </summary>
        public static bool IsGround(Collider collider, Transform body)
        {
            if (body != null && collider.transform.IsChildOf(body)) return false;
            var rigid = collider.attachedRigidbody;
            if (rigid != null && !rigid.isKinematic) return false;
            return collider.GetComponentInParent<CharacterController>() == null;
        }

        // World height of the ground under a point, and the slope there.
        private float SampleTerrain(Vector3 point, ref Vector3 normal)
        {
            if (GroundMask.value == 0 || TerrainReach <= 0f) return GroundHeight;
            var origin = new Vector3(point.x, GroundHeight + TerrainReach, point.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, terrainHits, TerrainReach * 2f, GroundMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (!IsGround(terrainHits[i].collider, Body)) continue;
                if (terrainHits[i].point.y <= best) continue;
                best = terrainHits[i].point.y;
                normal = terrainHits[i].normal;
            }
            // No ground in reach under the foot (the edge of a drop): the foot stays on the body's plane.
            return float.IsNegativeInfinity(best) ? GroundHeight : best;
        }

        // A planted foot is kept while its ball is at most this much above the plant height, so that noise at the
        // edge of the band does not drop it.
        private const float KeepMargin = .03f;
        // A corrective step is worth taking only when the foot is really out of place, and not twice in a row.
        private const float MinimumStep = .03f, StepCooldown = .3f;
        // Share of the leg length past which a held foot is let go (a knee angle of about 170 degrees).
        private const float StraightLeg = .996f;

        // The heel is round in the model; the ankle may come this much lower than in the standing pose before the sole
        // would enter the ground.
        private const float HeelTolerance = .015f;

        // The IK goal is fixed to the foot bone, so the ball's place in the goal's frame is measured once, on a frame
        // where the leg was not corrected and the bones still show the plain clip pose.
        private void LateUpdate()
        {
            Calibrate(ref left);
            Calibrate(ref right);
            // The pelvis drops by what the more stretched leg lacks. The hips are read after this frame's pose, so the
            // drop follows one frame later; it changes at a limited speed and never shows as a step.
            float needed = Mathf.Max(Shortfall(in left), Shortfall(in right));
            // On a slope or a step the lower foot stands below the body's plane; the pelvis may follow it down.
            float limit = MaximumPelvisDrop + Mathf.Max(0f, -Mathf.Min(left.TerrainOffset, right.TerrainOffset));
            // In the air the legs reach for nothing, and a landing clip comes down on straight legs that bend within
            // a few frames. A pelvis drop there pushes the feet through the floor, so it goes back to zero instead.
            float target = PelvisMayDrop ? Mathf.Clamp(pelvisDrop + needed, 0f, limit) : 0f;
            pelvisDrop = Mathf.MoveTowards(pelvisDrop, target, PelvisSpeed * Time.deltaTime);
        }

        private const float PelvisSpeed = .6f;

        // How far the pelvis must come down for this leg to reach its target at the allowed stretch. Negative when the
        // leg has room, which lets the pelvis rise again.
        private float Shortfall(in Foot foot)
        {
            if (!foot.Calibrated || foot.Hip == null) return -MaximumPelvisDrop;
            Vector3 target = foot.Corrected ? foot.Target : foot.Ankle.position;
            Vector3 toTarget = target - foot.Hip.position;
            float reach = foot.LegLength * LegReach;
            float horizontal = new Vector2(toTarget.x, toTarget.z).magnitude;
            if (horizontal >= reach) return foot.Corrected ? MaximumPelvisDrop : -MaximumPelvisDrop;
            // Hip height above the target at which the leg is exactly at the allowed stretch.
            float allowed = Mathf.Sqrt(reach * reach - horizontal * horizontal);
            return -toTarget.y - allowed;
        }

        private static void Calibrate(ref Foot foot)
        {
            if (foot.Calibrated || !foot.HasGoal || foot.Toe == null) return;
            foot.BallOffset = Quaternion.Inverse(foot.GoalRotation) * (foot.Toe.position - foot.GoalPosition);
            foot.AnkleOffset = Quaternion.Inverse(foot.GoalRotation) * (foot.Ankle.position - foot.GoalPosition);
            Vector3 along = foot.Toe.position - foot.Ankle.position;
            along.y = 0f;
            Vector3 side = along.sqrMagnitude > 1e-8f ? Vector3.Cross(Vector3.up, along.normalized) : Vector3.right;
            foot.SideAxis = Quaternion.Inverse(foot.GoalRotation) * side;
            foot.Calibrated = true;
        }
    }
}
