using System;

namespace DarkFantasy.Castle
{
    /// <summary>What the player body can really do. Measured from the player prefab by the builder, never guessed.</summary>
    [Serializable]
    public struct PlayerCapabilities
    {
        public float StandingHeight, Radius, EyeHeight;
        /// <summary>Crouch capsule height as a fraction of the standing one (CrawlCapsule).</summary>
        public float CrawlRatio;
        public float WalkSpeed, SprintSpeed;
        /// <summary>Vertical takeoff speed of a jump, m/s.</summary>
        public float TakeoffSpeed;
        /// <summary>Gravity magnitude used by the mover, m/s².</summary>
        public float Gravity;
        /// <summary>Highest ledge the mover steps onto without a jump.</summary>
        public float StepHeight;
        /// <summary>Maximum throw speed (ItemHands.MaximumThrowSpeed) and the elevation the throw adds, degrees.</summary>
        public float ThrowSpeed, ThrowElevationDegrees;
        /// <summary>World gravity magnitude acting on a thrown stone.</summary>
        public float WorldGravity;

        /// <summary>Fallback used when no prefab can be read; values come from the current zombie/Watcher rigs and are only a safety net.</summary>
        public static PlayerCapabilities Fallback => new PlayerCapabilities
        {
            StandingHeight = 1.8f, Radius = .3f, EyeHeight = 1.6f, CrawlRatio = DarkFantasy.Stealth.CrawlCapsule.DefaultCrouchHeightRatio,
            WalkSpeed = 1.8f, SprintSpeed = 3.2f, TakeoffSpeed = 5.5f, Gravity = 14f, StepHeight = .35f,
            ThrowSpeed = 12f, ThrowElevationDegrees = 15f, WorldGravity = 9.81f,
        };

        public bool IsSane =>
            StandingHeight > .5f && Radius > .05f && Radius * 2f < StandingHeight && CrawlRatio > .2f && CrawlRatio < .95f &&
            WalkSpeed > .2f && SprintSpeed >= WalkSpeed && TakeoffSpeed > .5f && Gravity > 1f && ThrowSpeed > 1f && WorldGravity > 1f;
    }

    /// <summary>
    /// Sizes of the teaching obstacles as functions of <see cref="PlayerCapabilities"/>. Pure maths so the rules
    /// ("the gap cannot be walked, can be jumped; the beam blocks standing, lets a crouch pass; the target needs a
    /// real charged throw") are unit-tested against the same numbers the builder uses.
    /// </summary>
    public static class CastleDimensions
    {
        public static float JumpApex(PlayerCapabilities c) => c.TakeoffSpeed * c.TakeoffSpeed / (2f * c.Gravity);
        public static float AirTime(PlayerCapabilities c) => 2f * c.TakeoffSpeed / c.Gravity;
        public static float JumpRangeWalk(PlayerCapabilities c) => c.WalkSpeed * AirTime(c);
        public static float JumpRangeSprint(PlayerCapabilities c) => c.SprintSpeed * AirTime(c);

        /// <summary>
        /// Gap width: wider than anything a capsule can shuffle across (four radii), narrower than a comfortable
        /// walking jump (70 percent of the walking range, rounded to a tenth). It also has to be a real challenge for a
        /// standing start, which the 4-radii floor guarantees on a capsule of this size.
        /// </summary>
        public static float GapWidth(PlayerCapabilities c)
        {
            float floor = 4f * c.Radius;
            float comfortable = .7f * JumpRangeWalk(c);
            float width = Math.Max(Math.Max(floor + .2f, comfortable), RunAcross(c) + .3f);
            // A walking jump clears it when the run-across limit allows; otherwise a sprint jump does, never a bare run.
            width = Math.Min(width, Math.Max(.9f * JumpRangeWalk(c), Math.Min(RunAcross(c) + .3f, .85f * JumpRangeSprint(c))));
            return (float)Math.Ceiling(width * 10f) / 10f;
        }

        /// <summary>
        /// The widest gap a body can cross by running straight over it at sprint speed, without a jump: while it is over the gap it falls
        /// for as long as it takes to sink below the automatic step, and then it lands on the far edge only if it got there first. The
        /// capsule's own width counts on both sides. Found by an automated playthrough on 16 November 2026: the first rule (four radii)
        /// let a sprint carry the shared player straight across the jump lesson.
        /// </summary>
        public static float RunAcross(PlayerCapabilities c)
        {
            float sinkTime = (float)Math.Sqrt(2f * Math.Max(.05f, c.StepHeight) / c.Gravity);
            return c.SprintSpeed * sinkTime + 2f * c.Radius;
        }

        /// <summary>
        /// Height of the secret niche's ledge: clearly above the automatic step (so it cannot be walked onto), clearly below the
        /// apex of a jump (so it can be jumped onto).
        /// </summary>
        public static float SecretLedgeHeight(PlayerCapabilities c)
        {
            float apex = JumpApex(c);
            float height = Math.Max(1.4f * c.StepHeight, .5f * apex);
            return Math.Min(height, .8f * apex);
        }

        public static float PitDepth(PlayerCapabilities c) => Math.Max(3f, 3f * JumpApex(c));
        public static float RunUp(PlayerCapabilities c) => Math.Max(3f, c.SprintSpeed * 1.2f);
        /// <summary>Height of the far landing edge relative to the take-off edge: equal, so no climb is needed after the jump.</summary>
        public const float LandingStep = 0f;

        public static float CrouchedHeight(PlayerCapabilities c) => Math.Min(c.StandingHeight, Math.Max(c.StandingHeight * c.CrawlRatio, c.Radius * 2f));

        /// <summary>Free height under the beam: above the crouched capsule with a margin, clearly below the standing one.</summary>
        public static float CrouchClearance(PlayerCapabilities c)
        {
            float crouched = CrouchedHeight(c);
            return crouched + .3f * (c.StandingHeight - crouched);
        }

        public static float CrouchPassageLength(PlayerCapabilities c) => Math.Max(3f, 3f * c.Radius * 2f + 1.2f);

        /// <summary>Distance a thrown stone travels at the given power fraction before it falls to <paramref name="targetHeight"/>.</summary>
        public static float ThrowRange(PlayerCapabilities c, float power, float targetHeight)
        {
            power = Math.Max(0f, Math.Min(1f, power));
            double speed = c.ThrowSpeed * power, angle = c.ThrowElevationDegrees * Math.PI / 180.0;
            double vx = speed * Math.Cos(angle), vy = speed * Math.Sin(angle), g = c.WorldGravity;
            double h0 = c.EyeHeight - targetHeight;
            double t = (vy + Math.Sqrt(Math.Max(0.0, vy * vy + 2.0 * g * h0))) / g;
            return (float)(vx * t);
        }

        public const float TargetHeight = 1.1f;

        /// <summary>
        /// Target distance: 55 percent of the full-power range. A tap (30 percent minimum power) falls short, a charged
        /// throw reaches it, a full one passes over the target's catch volume only if it is not aimed.
        /// </summary>
        public static float TargetDistance(PlayerCapabilities c)
        {
            float full = ThrowRange(c, 1f, TargetHeight);
            // At least twice what the weakest throw reaches (a charge is needed), at most 85 percent of the full range (it stays reachable).
            float wanted = Math.Max(.55f * full, 2f * ThrowRange(c, MinimumThrowPower, TargetHeight));
            return (float)Math.Round(Math.Min(wanted, .85f * full) * 2f) / 2f;
        }

        public const float MinimumThrowPower = .3f;
        public static float PedestalDistance(PlayerCapabilities c) => Math.Max(2.5f, c.StandingHeight * 1.5f);
    }
}
