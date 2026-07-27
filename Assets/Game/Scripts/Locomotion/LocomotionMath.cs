using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Step timing. The accumulator is fed distance, never time — that is what removes the
    /// blend tree: walk slowly and steps are rare, sprint and they are frequent, slide on ice
    /// and the feet do not cycle at all because no distance was covered.
    ///
    /// A <em>stride</em> and a <em>step</em> are not the same distance and mixing them up
    /// breaks the leg geometry rather than just the naming. The planner plants a foot half a
    /// stride ahead of the hips (spec 12, "Куда ставится нога"), so for the foot to come back
    /// to half a stride <em>behind</em> the hips by the time it lifts — which is what the reach
    /// budget in <see cref="RigMetrics.HipsHeightForReach"/> is solved for — it must stay
    /// planted for exactly one stride of body travel. Two feet alternating means a step falls
    /// due every half stride: see <see cref="StepInterval"/>.
    /// </summary>
    public static class StridePhase
    {
        /// <summary>
        /// Steps in one stride. A stride is the full cycle, the same foot planting twice; a
        /// step is one foot planting. Two feet, so two steps — this is the ordinary gait
        /// definition and not a tunable.
        /// </summary>
        public const int StepsPerStride = 2;

        /// <summary>
        /// Distance the body covers between consecutive footfalls, which is what
        /// <see cref="Advance"/> wants — never the stride itself.
        ///
        /// Feed <see cref="Advance"/> the stride instead and each individual foot re-plants
        /// only every second stride, so a foot planted at +stride/2 sits at -1.5 strides by
        /// lift-off: 0.545 m of fore-aft excursion on this rig against a reach limit of
        /// 0.454 m. <c>TwoBoneIk</c> answers an out-of-range target by straightening rather
        /// than failing, so the trailing foot would silently come off its world target and
        /// slide through the last third of every stance — exactly the failure the
        /// distance-driven trigger exists to prevent.
        /// </summary>
        public static float StepInterval(float strideLength)
        {
            return strideLength / StepsPerStride;
        }

        /// <summary>
        /// Adds <paramref name="displacement"/> to the accumulator and reports whether a step
        /// falls due. The remainder is carried, not dropped, so fast movement stays in phase.
        ///
        /// <paramref name="stepInterval"/> is the distance between two footfalls, not the
        /// stride — pass <see cref="StepInterval"/> of the stride, never the stride itself.
        /// </summary>
        public static float Advance(float accum, float displacement, float stepInterval, out bool step)
        {
            step = false;
            if (stepInterval <= 0f)
            {
                return accum;
            }

            accum += Mathf.Abs(displacement);
            if (accum >= stepInterval)
            {
                // Modulo, not a single subtraction. Only one foot can be planted per frame, so
                // whole intervals beyond the first are dropped rather than banked. Subtracting
                // one interval leaves a carry that is itself >= one interval whenever a single
                // frame covers more than two of them, and the planner then fires a footfall
                // every frame until the backlog drains — a visible stutter with the body barely
                // moving. That is not hypothetical: a hitch at sprint speed feeds a metre in one
                // frame, and a replicated position snapping on a netcode correction feeds several.
                // The sub-interval remainder is kept, so the gait still stays in phase.
                accum %= stepInterval;
                step = true;
            }

            return accum;
        }
    }

    /// <summary>
    /// Analytic two-bone IK. No iterations: the triangle is closed with the law of cosines,
    /// which is exact and cheap enough to run twice per frame per character.
    /// </summary>
    public static class TwoBoneIk
    {
        /// <summary>
        /// Places the middle and end joints so the chain reaches <paramref name="target"/>.
        /// If the target is out of range the chain straightens toward it instead of stretching.
        /// <paramref name="bendDirection"/> is the pole: the side the knee points toward.
        ///
        /// "Out of range" has two ends. Past <c>upper + lower</c> the chain is straight and can
        /// go no further; closer than <c>|upper - lower|</c> it is folded flat back on itself and
        /// can come no nearer. Both are clamped here. The near end is easy to forget because on a
        /// human rig thigh and shin are nearly equal, so the folded length is almost zero and the
        /// dead zone never comes up — on this zombie the thigh is 2.33x the shin (spec 12, "рабочий
        /// диапазон TwoBoneIk несимметричен"), which puts the floor at 0.185 m, 40% of the whole
        /// chain. Leave the near end unclamped and any target inside it returns a triangle whose
        /// sides do not match the bones: the shin comes out over-length and the knee ends up
        /// below the ankle, i.e. the leg folded inside out.
        /// </summary>
        public static void Solve(
            Vector3 root,
            float upperLength,
            float lowerLength,
            Vector3 target,
            Vector3 bendDirection,
            out Vector3 mid,
            out Vector3 end)
        {
            Vector3 toTarget = target - root;
            float distance = toTarget.magnitude;
            float chain = upperLength + lowerLength;
            float minimum = Mathf.Abs(upperLength - lowerLength);

            Vector3 direction = distance > 1e-6f ? toTarget / distance : Vector3.down;

            // Pull the working distance inside the legal band so the cosine stays defined.
            float clamped = Mathf.Clamp(distance, minimum + 1e-5f, chain - 1e-5f);

            float cosine = (upperLength * upperLength + clamped * clamped - lowerLength * lowerLength)
                           / (2f * upperLength * clamped);
            float angle = Mathf.Acos(Mathf.Clamp(cosine, -1f, 1f)) * Mathf.Rad2Deg;

            Vector3 axis = Vector3.Cross(direction, bendDirection);
            if (axis.sqrMagnitude < 1e-8f)
            {
                // Pole parallel to the limb: pick any perpendicular rather than emit NaN.
                axis = Vector3.Cross(direction, Vector3.forward);
            }

            if (axis.sqrMagnitude < 1e-8f)
            {
                axis = Vector3.Cross(direction, Vector3.right);
            }

            axis.Normalize();

            Vector3 upperDirection = Quaternion.AngleAxis(angle, axis) * direction;
            mid = root + upperDirection * upperLength;

            // The end joint has to agree with the triangle the angle above was solved for, so it
            // follows the same clamp: full chain when the target is too far, folded length when it
            // is too near, the target itself in between.
            if (distance >= chain)
            {
                end = root + direction * chain;
            }
            else if (distance <= minimum)
            {
                end = root + direction * minimum;
            }
            else
            {
                end = target;
            }
        }
    }

    /// <summary>
    /// Chooses where a swinging foot is allowed to land. Stateless: the ground query arrives
    /// as a delegate so the whole decision can be tested against a fake surface with no scene.
    /// </summary>
    public static class FootTarget
    {
        /// <summary>Ground query. In game this wraps Physics.Raycast; in tests it is a fake.</summary>
        public delegate bool GroundProbe(Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal);

        private const int MaxAttempts = 3;
        private const float PullBackPerAttempt = 0.25f;

        /// <summary>
        /// Probes downward at the desired spot; on a miss or too steep a surface it pulls the
        /// spot a quarter of the way back toward the body and tries again, at most three times.
        /// Three, not "until it works": one frame spent over a pit would otherwise eat the frame.
        /// On total failure the target is placed under the hips and false is returned, which is
        /// what makes the character mince at the edge of a platform instead of stepping into air.
        ///
        /// Both exits return an <em>ankle</em> position, never a sole position:
        /// <paramref name="hipsGround"/> is the sole plane under the body, so the fallback lifts
        /// by <paramref name="ankleHeight"/> exactly as the success path does. Return it bare and
        /// the caller — which uses the target whether or not the bool came back true — plants the
        /// ankle on the floor and buries the foot by the full ankle height, and it does so
        /// precisely at ledges and pits, where the fallback is the only thing running.
        /// </summary>
        public static bool Resolve(
            Vector3 desired,
            Vector3 hipsGround,
            Vector3 up,
            float probeHeight,
            float maxDrop,
            float maxSlopeDegrees,
            float ankleHeight,
            GroundProbe probe,
            out Vector3 target,
            out Vector3 normal,
            out int attempts)
        {
            Vector3 candidate = desired;
            float cosLimit = Mathf.Cos(maxSlopeDegrees * Mathf.Deg2Rad);

            for (attempts = 1; attempts <= MaxAttempts; attempts++)
            {
                Vector3 from = candidate + up * probeHeight;
                Vector3 point, hitNormal;
                if (probe(from, probeHeight + maxDrop, out point, out hitNormal)
                    && Vector3.Dot(hitNormal.normalized, up) >= cosLimit)
                {
                    normal = hitNormal.normalized;
                    // Offset along the surface normal, not world up: the foot rotates to the
                    // normal, so the ankle rises perpendicular to the ground. On a 50 degree
                    // slope that is the only version that does not bury the heel.
                    target = point + normal * ankleHeight;
                    return true;
                }

                candidate = Vector3.Lerp(candidate, hipsGround, PullBackPerAttempt);
            }

            attempts = MaxAttempts;
            normal = up;
            // Same frame as the success exit: an ankle, not a sole. hipsGround is the ground
            // plane under the body, so the lift is along up here — that is the surface normal
            // being assumed for the fallback anyway.
            target = hipsGround + up * ankleHeight;
            return false;
        }
    }

    /// <summary>Path a swinging foot travels between two plants.</summary>
    public static class StepArc
    {
        /// <summary>
        /// Smoothstep along the ground plus a half-sine lift. Progress 0 and 1 land exactly on
        /// the endpoints, so the foot never pops at plant or lift-off.
        /// </summary>
        public static Vector3 Sample(Vector3 from, Vector3 to, float arcHeight, Vector3 up, float progress)
        {
            float p = Mathf.Clamp01(progress);
            float eased = p * p * (3f - 2f * p);
            return Vector3.Lerp(from, to, eased) + up * (arcHeight * Mathf.Sin(Mathf.PI * p));
        }
    }

    /// <summary>Vertical placement of the pelvis.</summary>
    public static class HipsHeight
    {
        /// <summary>
        /// Hangs the hips off the lower of the two feet so the other leg can still reach,
        /// then refuses to descend further than <paramref name="maxDrop"/> — otherwise one
        /// foot dangling into a hole drags the whole body down after it.
        ///
        /// <em>Which plane the heights are measured against.</em> The two foot heights,
        /// <paramref name="restHeight"/> and the returned hips height are all read in one
        /// vertical frame, and this function does not care which — only that it is the same one
        /// for all three. Two frames exist on this rig and they differ by
        /// <see cref="RigMetrics.AnkleHeight"/>, so the choice has to be stated rather than
        /// assumed:
        ///
        /// <em>Sole frame</em> — the foot heights are the ground under each sole (0 on flat
        /// ground) and <paramref name="restHeight"/> is <see cref="RigMetrics.LegLength"/>,
        /// which is measured Hips-to-sole. This is the frame the unit tests use.
        ///
        /// <em>Ankle frame</em> — the foot heights are ankle positions, which is what every foot
        /// in this system actually is: <see cref="FootTarget.Resolve"/> returns
        /// <c>point + normal * ankleHeight</c>, and <c>FootPlanner</c> carries that straight
        /// through. In this frame <paramref name="restHeight"/> is the hips above the
        /// <em>ankle</em> — <c>LegLength - AnkleHeight</c>, or better
        /// <see cref="RigMetrics.HipsHeightForReach"/> minus <see cref="RigMetrics.AnkleHeight"/>
        /// — and never LegLength.
        ///
        /// Pass ankle heights together with <c>restHeight = LegLength</c> and the ankle offset is
        /// counted twice: on flat ground the pelvis stands at <c>AnkleHeight + LegLength</c> =
        /// 0.5796 instead of 0.5191, high by 11.6% of LegLength. The chain then has to span
        /// 0.5221 against a <see cref="RigMetrics.ReachLimit"/> of 0.4540 — 15% past it, where
        /// <see cref="RigMetrics.RestLegSpan"/> already documents 1.7% as too much — and
        /// <see cref="TwoBoneIk"/> answers an out-of-range target by straightening rather than
        /// failing. The visible result is permanently locked knees with both feet silently off
        /// their world targets, which is the exact failure the rest of this file exists to avoid.
        /// </summary>
        public static float Solve(float leftFootY, float rightFootY, float restHeight, float maxDrop)
        {
            float lower = Mathf.Min(leftFootY, rightFootY);
            float higher = Mathf.Max(leftFootY, rightFootY);
            return Mathf.Max(lower + restHeight, higher + restHeight - maxDrop);
        }
    }

    /// <summary>
    /// How the gait is skewed away from a correct human walk. Every field is dimensionless:
    /// the four <c>...Scale</c> members multiply a tuned length, <see cref="TimingJitter"/> is a
    /// fraction of a step duration, and <see cref="LateralSwayFactor"/> is a factor of a rig
    /// length like every other tunable in this system (spec 12: "в инспекторе редактируются
    /// только факторы"). Nothing here is metres.
    /// </summary>
    public struct WrongnessProfile
    {
        public float LeftStrideScale;
        public float RightStrideScale;
        public float LeftArcScale;
        public float RightArcScale;

        /// <summary>Fraction of a step's duration the timing may wander by — spec 12's
        /// "джиттер stepDuration до 20%".</summary>
        public float TimingJitter;

        /// <summary>
        /// Sideways travel of the pelvis, as a factor of <see cref="RigMetrics.LegLength"/>:
        /// the amplitude in metres is <c>metrics.Scaled(LateralSwayFactor)</c>, so consumers
        /// must go through <see cref="RigMetrics.Scaled"/> and never treat this as a length.
        ///
        /// The name carries the unit on purpose. Spec 11 asks for 5–8 cm of pelvic sway, and
        /// spec 12 walks that straight back: it is a human figure, and on this rig
        /// (LegLength 0.5191 against a human ~0.9) the same read wants ≈3–4.6 cm — "ещё одна
        /// причина держать множители, а не сантиметры". Read the 0.08 here as metres and it is
        /// the human number verbatim, i.e. about twice too much and hardcoded to one character;
        /// read it as a factor and <c>0.08 * 0.5191 = 0.0415</c> m lands inside the band the
        /// spec computed for this rig.
        /// </summary>
        public float LateralSwayFactor;
    }

    /// <summary>
    /// One float, four effects. This is the whole reason the locomotion is procedural: the
    /// concept needs a character that moves correctly while watched and wrongly when not, and
    /// on clips that is two animation sets and a blend. Here it is a slider.
    /// </summary>
    public static class Wrongness
    {
        public static WrongnessProfile Evaluate(float wrongness)
        {
            float w = Mathf.Clamp01(wrongness);
            return new WrongnessProfile
            {
                LeftStrideScale = 1f - 0.25f * w,
                RightStrideScale = 1f + 0.10f * w,
                LeftArcScale = 1f - 0.9f * w,   // the dragging foot
                RightArcScale = 1f - 0.1f * w,
                TimingJitter = 0.2f * w,
                // A factor of LegLength, not centimetres: 0.08 * 0.5191 = 0.0415 m on this rig.
                LateralSwayFactor = 0.08f * w,
            };
        }
    }

    /// <summary>
    /// How long one swing lasts. Derived from the step interval, never from speed alone: the
    /// trigger is distance-driven, so the gap between footfalls is <c>interval / speed</c>, and a
    /// swing that outlasts it means triggers arrive while a foot is still in the air. Those
    /// triggers cannot be honoured and the accumulator has already spent them, so they are lost —
    /// the feet then skate because the body keeps moving while no foot re-plants.
    /// </summary>
    public static class SwingTiming
    {
        /// <summary>
        /// <paramref name="duty"/> is the fraction of the gap the foot spends in the air; below 1
        /// the swing always lands before the next trigger. <paramref name="ceiling"/> caps the
        /// duration as speed approaches zero, where the gap goes to infinity.
        /// </summary>
        public static float Duration(float stepInterval, float speed, float duty, float ceiling)
        {
            if (stepInterval <= 0f || speed <= 1e-4f)
            {
                return ceiling;
            }

            float secondsPerStep = stepInterval / speed;
            return Mathf.Min(secondsPerStep * Mathf.Clamp01(duty), ceiling);
        }

        /// <summary>
        /// Deterministic per-step timing jitter, the <c>TimingJitter</c> half of the wrongness
        /// profile. A hash of the step index rather than Random: the gait must replay identically
        /// on every client and in every bug report.
        /// </summary>
        public static float Jitter(float duration, float jitterAmount, int stepIndex)
        {
            if (jitterAmount <= 0f)
            {
                return duration;
            }

            uint h = (uint)stepIndex * 2654435761u;
            h ^= h >> 15;
            float unit = (h & 0xFFFFu) / 65535f * 2f - 1f;    // -1..1
            return duration * (1f + unit * Mathf.Clamp01(jitterAmount));
        }
    }
}
