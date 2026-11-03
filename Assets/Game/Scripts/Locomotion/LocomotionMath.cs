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
        /// The distance <see cref="Advance"/> has to be fed for one frame: the body's own
        /// horizontal travel plus the arc each foot sweeps while the body yaws. Spec 12,
        /// "Планировщик шага": <c>strideAccum += |YawRate| * stanceWidth/2</c>. Half the stance is
        /// the lever arm the foot rides on when the character pivots, which is why turning on the
        /// spot makes the feet shuffle round instead of the body sliding rigidly.
        ///
        /// It is a function rather than an expression inlined in the planner because two consumers
        /// must agree on it exactly: <see cref="Advance"/>, which spends the distance, and
        /// <see cref="SwingTiming.Duration"/>, which has to fit a swing inside the gap that
        /// spending produces. Hand the second one the body's linear speed instead — the obvious
        /// thing, since a source reports a velocity — and it solves for a gap longer than the one
        /// actually delivered by the whole yaw term. On this rig that goes wrong at ordinary mouse
        /// input: standing still and turning at 1.7 rad/s already makes footfalls fall due every
        /// 0.6 s while a duration solved against speed 0 returns the ceiling.
        /// </summary>
        public static float StepDistance(
            float horizontalDisplacement, float yawRate, float stanceWidth, float deltaTime)
        {
            return Mathf.Abs(horizontalDisplacement)
                   + Mathf.Abs(yawRate) * Mathf.Abs(stanceWidth) * 0.5f * Mathf.Max(deltaTime, 0f);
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
        /// spot a quarter of the way back toward <paramref name="footAnchor"/> and tries again, at
        /// most three times. Three, not "until it works": one frame spent over a pit would
        /// otherwise eat the frame. On total failure the target is placed on the anchor and false
        /// is returned, which is what makes the character mince at the edge of a platform instead
        /// of stepping into air.
        ///
        /// Both exits return an <em>ankle</em> position, never a sole position:
        /// <paramref name="footAnchor"/> is on the sole plane under the body, so the fallback lifts
        /// by <paramref name="ankleHeight"/> exactly as the success path does. Return it bare and
        /// the caller — which uses the target whether or not the bool came back true — plants the
        /// ankle on the floor and buries the foot by the full ankle height, and it does so
        /// precisely at ledges and pits, where the fallback is the only thing running.
        /// </summary>
        /// <param name="footAnchor">
        /// The spot on the body's ground plane this foot retreats to: <em>under its own hip</em>,
        /// not on the body's centre line. Both the retreat and the give-up exit are measured from
        /// it, so it decides what a step gives up when the ground runs out — and the answer has to
        /// be the stride, never the stance.
        ///
        /// Handed the centre line instead, the retreat walks the foot sideways as well as back and
        /// the give-up exit drops the lateral offset outright. Two consecutive failures then stack
        /// both ankles on one point: stance width zero, feet interpenetrating, and each of them
        /// <c>ReachSpan(StanceWidth/2)</c> below and <c>StanceWidth/2</c> across from its own
        /// <c>UpperLeg</c> joint — which is <see cref="RigMetrics.ReachLimit"/> exactly, by the
        /// definition of <see cref="RigMetrics.ReachSpan"/>, so both knees lock bar-straight. That
        /// is the state at every ledge lip and every gap lip, i.e. on <c>A_GapLane</c> and
        /// <c>E_Heights</c>, two of the six bench lanes and one of the two spec 12 names as first
        /// to break.
        /// </param>
        public static bool Resolve(
            Vector3 desired,
            Vector3 footAnchor,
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

                candidate = Vector3.Lerp(candidate, footAnchor, PullBackPerAttempt);
            }

            attempts = MaxAttempts;
            normal = up;
            // Same frame as the success exit: an ankle, not a sole. footAnchor is on the ground
            // plane under the body, so the lift is along up here — that is the surface normal
            // being assumed for the fallback anyway.
            target = footAnchor + up * ankleHeight;
            return false;
        }
    }

    /// <summary>Path a swinging foot travels between two plants.</summary>
    public static class StepArc
    {
        /// <summary>Continuous curve with zero velocity and acceleration at both contacts.</summary>
        public static Vector3 SampleSmooth(Vector3 from, Vector3 to, float arcHeight, Vector3 up, float progress)
        {
            float p = Mathf.Clamp01(progress);
            float eased = p * p * p * (10f + p * (-15f + 6f * p));
            float bell = p * (1f - p);
            return Vector3.Lerp(from, to, eased) + up * (arcHeight * 64f * bell * bell * bell);
        }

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

    /// <summary>
    /// What the ground's steepness costs the leg, and therefore how steep the ground is allowed to
    /// get. Two numbers, one derivation, because they are the same inequality read from either end.
    ///
    /// Walking a ramp puts the two planted feet one <see cref="StridePhase.StepInterval"/> apart
    /// horizontally and <c>StepInterval * tan(theta)</c> apart vertically, and the pelvis has to sit
    /// inside <em>both</em> feet's annuli at once: below the low foot's
    /// <see cref="RigMetrics.ReachSpan"/> ceiling and above the high foot's
    /// <see cref="RigMetrics.FoldSpan"/> floor. The steeper the ramp the further apart those two
    /// demands pull, and past some angle they cross and no legal pelvis height exists at all.
    ///
    /// Both numbers were literals before. <c>maxSlopeDegrees 55</c> and <c>hipsDescentFactor 0.4</c>
    /// were typed into the same component with nothing relating them, and on this rig they
    /// contradict each other: see <see cref="MaxDegrees"/> and <see cref="DescentFactor"/> for the
    /// arithmetic.
    /// </summary>
    public static class SlopeBudget
    {
        /// <summary>Granularity of <see cref="MaxDegrees"/>. A whole degree, and the answer is
        /// always rounded down onto it, so "every angle up to what this returns is serviceable" is
        /// exact rather than true to within a rounding error.</summary>
        private const int DegreeStep = 1;

        /// <summary>Steepest ground worth scanning. Past vertical there is no surface to plant
        /// on.</summary>
        private const int MaxScanDegrees = 89;

        /// <summary>
        /// Steepest ground a foot may be planted on. <paramref name="appetiteDegrees"/> is the
        /// designer's number and is only ever lowered by this, never raised.
        ///
        /// <em>Which fold floor the high foot is held to.</em> <c>FoldSpan(0)</c>, not
        /// <c>FoldSpan(AnkleHeight*sin(theta))</c>. The tilted ankle offset does push the high foot
        /// a few centimetres out from its own hip at the footfall, but that is one instant: the foot
        /// then holds its world position while the body walks on, and its offset runs down through
        /// zero at mid-stance. The floor has to hold for the narrowest the offset gets, which is
        /// zero — the same reading <c>HipsSolver.FoldHeightFor</c> is solved at, and the same
        /// inequality <see cref="DescentFactor"/> is capped by, so the three cannot disagree.
        ///
        /// <em>The arithmetic, on the measured rig at strideFactor 0.7.</em> The annulus is
        /// 0.1888 (<see cref="RigMetrics.FoldLimit"/>) to 0.4540
        /// (<see cref="RigMetrics.ReachLimit"/>), the step interval is 0.1817 and the ankle offset
        /// is 0.0605. At 48 degrees the low foot sits 0.2018 below and 0.2266 out, leaving the joint
        /// a ceiling of 0.3934 - 0.2018 = 0.1916 above the high foot, against a fold floor of
        /// 0.1888 — 0.0028 m of room. At 49 the ceiling is 0.1840 and the two have crossed: there is
        /// no pelvis height that serves both feet, so one leg locks straight or the other folds
        /// inside out whatever the solver does, and <see cref="TwoBoneIk"/> is silent about either.
        ///
        /// So the shipped <c>maxSlopeDegrees 55</c> was 7 degrees past anything this leg can stand
        /// on. Ground steeper than the derived limit is refused by <see cref="FootTarget.Resolve"/>,
        /// which is design/12's own answer to it — "Наклон круче maxSlope → то же укорачивание": the
        /// step shortens toward the body and, failing that, plants under the hip. The character
        /// minces up the ramp instead of standing on it with a broken knee.
        ///
        /// Scanned rather than solved in closed form because the inequality mixes two square roots
        /// and a tangent, and it is evaluated once per planner frame against a fixed 89-step budget
        /// — cheaper than the ground probe it gates. The scan stops at the first infeasible degree,
        /// so what comes back is the largest angle for which every whole degree below it is
        /// serviceable too, whether or not the inequality is monotone.
        /// </summary>
        public static float MaxDegrees(RigMetrics metrics, float strideLength, float appetiteDegrees)
        {
            float appetite = Mathf.Clamp(appetiteDegrees, 0f, MaxScanDegrees);
            float interval = StridePhase.StepInterval(Mathf.Max(strideLength, 0f));
            float serviceable = 0f;

            for (int degrees = DegreeStep; degrees <= MaxScanDegrees; degrees += DegreeStep)
            {
                float theta = degrees * Mathf.Deg2Rad;
                float lift = metrics.AnkleHeight * Mathf.Sin(theta);

                // Joint heights above the high foot, which is the one under its own hip: the low
                // foot's reach ceiling has to stay above the high foot's fold floor — and that
                // floor is read at a horizontal offset of zero, because the high foot's offset
                // sweeps down through zero inside the stance. See the remarks.
                float ceiling = metrics.ReachSpan(interval + lift) - interval * Mathf.Tan(theta);
                if (ceiling < metrics.FoldSpan(0f))
                {
                    break;
                }

                serviceable = degrees;
                if (serviceable >= appetite)
                {
                    break;
                }
            }

            return Mathf.Min(appetite, serviceable);
        }

        /// <summary>
        /// How far the pelvis must be able to follow the lower foot down, as a factor of a rig
        /// length, to service <paramref name="slopeDegrees"/>. <paramref name="appetiteFactor"/> is
        /// the designer's number and is only ever raised by this, never lowered.
        ///
        /// <see cref="HipsHeight.Solve"/> hangs the pelvis off the lower of the two feet's ceilings
        /// but refuses to descend more than this below the higher one. A ramp pulls those two
        /// ceilings apart by the height the stride climbs plus what the tilted ankle offset costs
        /// the downhill foot in horizontal reach:
        /// <c>StepInterval*tan(theta) + ReachSpan(StepInterval) - ReachSpan(StepInterval + AnkleHeight*sin(theta))</c>.
        /// Any budget short of that holds the pelvis <em>above</em> the trailing foot's own envelope
        /// — over-reach manufactured by the limit that exists to prevent it.
        ///
        /// <em>And it is bounded above by the fold end, which is not the same ramp's problem.</em>
        /// The budget is one scalar spent on every kind of ground: <c>ProceduralRig</c> evaluates
        /// this once at the slope <see cref="MaxDegrees"/> derived and hands the answer to
        /// <c>HipsSolver</c> and to <c>FootPlanner.StepDownBudget</c> on every frame, flat ground
        /// included. Spend the whole of it where the standing foot is directly under its own hip —
        /// a footfall, or a ledge deeper than the budget — and the joint sits
        /// <c>ReachSpan(interval) - budget</c> above that foot with no horizontal to help, so the
        /// budget may never exceed <c>ReachSpan(interval) - FoldSpan(0)</c>: 0.2273 m here, factor
        /// 0.4379. Uncapped it returned 0.4471, which put that pose 0.1840 from the joint —
        /// inside <see cref="TwoBoneIk"/>'s own clamp of 0.1851, the shin laid flat back along the
        /// thigh with nothing logged.
        ///
        /// That bound is <see cref="MaxDegrees"/>'s own break condition rearranged, so the cap can
        /// only bind for a slope <see cref="MaxDegrees"/> would already have refused — the two are
        /// the same inequality read from either end and cannot come apart.
        ///
        /// On this rig the spread passes the shipped <c>hipsDescentFactor 0.4</c>
        /// (<c>Scaled(0.4) = 0.2076</c>) at 46 degrees and reaches 0.2245 — factor 0.4324 — at the
        /// 48 degrees <see cref="MaxDegrees"/> allows. At the old 55 it was 0.2848, which is why the
        /// trailing foot came out 0.0680 outside ReachLimit there, past the whole
        /// <see cref="RigMetrics.LegChain"/>, with the knee locked.
        ///
        /// Derived from the slope rather than the slope being cut to fit the budget, because the
        /// budget is free up to that cap — <c>FootPlanner.StepDownBudget</c> spends the same number
        /// and a deeper step-down is one the pelvis can now follow — while the slope is not: cutting
        /// it further costs ground the character can walk on.
        /// </summary>
        public static float DescentFactor(
            RigMetrics metrics, float strideLength, float slopeDegrees, float appetiteFactor)
        {
            if (metrics.LegLength <= 0f)
            {
                return appetiteFactor;
            }

            float theta = Mathf.Clamp(slopeDegrees, 0f, MaxScanDegrees) * Mathf.Deg2Rad;
            float interval = StridePhase.StepInterval(Mathf.Max(strideLength, 0f));
            float lift = metrics.AnkleHeight * Mathf.Sin(theta);

            float spread = interval * Mathf.Tan(theta)
                           + metrics.ReachSpan(interval)
                           - metrics.ReachSpan(interval + lift);

            // Capped, not clamped: the appetite is still only ever raised by this. A serialized
            // factor already past the fold end is a different defect from this one and belongs to
            // whoever typed it, not to the derivation.
            float foldCeiling = Mathf.Max(
                metrics.ReachSpan(interval) - metrics.FoldSpan(0f), 0f);

            return Mathf.Max(appetiteFactor, Mathf.Min(spread, foldCeiling) / metrics.LegLength);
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
            return Solve(leftFootY, restHeight, rightFootY, restHeight, maxDrop);
        }

        /// <summary>
        /// As <see cref="Solve(float,float,float,float)"/>, but with a rest height <em>per foot</em>.
        ///
        /// One shared rest height is only correct while the two feet are the same distance from the
        /// hips horizontally, because the rest height is <c>sqrt(reach² - horizontal²)</c> — it is
        /// the vertical half of the reach envelope and it shrinks as the horizontal half grows. On
        /// flat ground the two feet swap places symmetrically and the worst case covers both. On a
        /// slope they do not: <see cref="FootTarget.Resolve"/> offsets the ankle along the
        /// <em>surface normal</em>, which on a ramp is tilted by the slope angle and therefore adds
        /// <c>AnkleHeight * sin(theta)</c> of horizontal offset to the downhill foot — 0.0463 m at
        /// 50 degrees on this rig, on top of a stride budget of 0.1817 m that was solved with zero
        /// margin. The chain is then asked for 0.4744 against a <see cref="RigMetrics.ReachLimit"/>
        /// of 0.4540 and <see cref="TwoBoneIk"/> answers by straightening: a locked knee and the
        /// stance foot sliding off its world target, with nothing logged.
        ///
        /// <c>footY + rest</c> is that foot's own ceiling — the highest the hips may stand while it
        /// is still inside the envelope — so the pair is combined exactly as before: take the lower
        /// ceiling, then refuse to descend more than <paramref name="maxDrop"/> below the higher
        /// one. With equal rest heights this is bit-for-bit the two-argument form.
        /// </summary>
        public static float Solve(
            float leftFootY, float leftRest, float rightFootY, float rightRest, float maxDrop)
        {
            float left = leftFootY + leftRest;
            float right = rightFootY + rightRest;
            return Mathf.Max(Mathf.Min(left, right), Mathf.Max(left, right) - maxDrop);
        }

        /// <summary>
        /// The other end of the annulus: the lowest the hips may stand with both feet still outside
        /// <see cref="RigMetrics.FoldLimit"/>. <paramref name="leftFold"/> and
        /// <paramref name="rightFold"/> are each foot's own <see cref="RigMetrics.FoldSpan"/>
        /// converted into the same frame the rest heights of <see cref="Solve"/> are in.
        ///
        /// The higher of the two, where <see cref="Solve"/> takes the lower: the ceiling is set by
        /// whichever foot the hips can least afford to be far from, the floor by whichever they can
        /// least afford to be near. On a ramp those are different feet, which is exactly why
        /// enforcing only one of them looks fine on flat ground and folds a knee on the bench.
        /// </summary>
        public static float Floor(
            float leftFootY, float leftFold, float rightFootY, float rightFold)
        {
            return Mathf.Max(leftFootY + leftFold, rightFootY + rightFold);
        }
    }

    /// <summary>
    /// The last word on whether a foot target is reachable: the sphere of radius
    /// <see cref="RigMetrics.ReachLimit"/> about the <em>actual</em> <c>UpperLeg</c> joint, after
    /// the pelvis has been placed and rotated.
    ///
    /// Everything upstream of this is a prediction. <see cref="HipsHeight.Solve"/> reserves the
    /// envelope from the feet it is handed, but it is handed last pose tick's feet while the body
    /// keeps moving (design/12 makes that frame of lag explicit), the pelvis it returns is then
    /// rotated by the lean and the yaw lag, and its descent limit can legitimately refuse to follow
    /// a foot all the way down — <see cref="HipsHeight.Solve"/>'s <c>maxDrop</c> exists precisely so
    /// one foot in a hole does not drag the body after it. Each of those leaves a residue, and
    /// <see cref="TwoBoneIk"/> answers a residue by straightening the leg rather than by failing: no
    /// exception, no log, just a locked knee and a foot off its world target.
    ///
    /// So the target is pulled onto the envelope before the IK ever sees it. What that buys is not
    /// accuracy — the foot still misses its target by whatever the residue was — but that the miss
    /// is bounded, in the leg's own plane, and that <see cref="TwoBoneIk"/> is never handed a target
    /// it has to invent an answer for. Measure it from the joint transform, never from the hips
    /// bone: <see cref="RigMetrics.HipToJointDrop"/> is the only thing that converts between the two
    /// and on this rig it is -0.0030, i.e. the pelvis buys the leg no reach at all.
    ///
    /// The near end is deliberately not clamped here. <see cref="TwoBoneIk"/> already folds at
    /// <c>|upper - lower|</c> and is tested for it, and pushing a too-close target back out would
    /// move the foot away from where the planner asked for it rather than toward it.
    /// </summary>
    public static class ReachEnvelope
    {
        public static Vector3 Clamp(Vector3 joint, Vector3 target, float reachLimit)
        {
            Vector3 toTarget = target - joint;
            float distance = toTarget.magnitude;
            if (distance <= Mathf.Max(reachLimit, 0f) || distance < 1e-6f)
            {
                return target;
            }

            return joint + toTarget * (Mathf.Max(reachLimit, 0f) / distance);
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
    /// How long one swing lasts. Derived from the step interval and from the rate the step
    /// accumulator actually fills at, never from speed alone: the trigger is distance-driven, so
    /// footfalls fall due every <c>stepInterval / distanceRate</c> seconds, and a swing that
    /// outlasts the swinging foot's <em>own</em> next trigger means that trigger arrives while
    /// the foot is still in the air. It cannot be honoured, and <see cref="StridePhase.Advance"/>
    /// has already spent the distance on it, so it is lost — the feet then skate because the body
    /// keeps moving while no foot re-plants.
    ///
    /// Two things about that sentence are load-bearing and were wrong before.
    ///
    /// <em>Which rate.</em> Not the body's linear speed: <see cref="StridePhase.StepDistance"/>
    /// is what the accumulator eats, and it carries the yaw term as well. Pass a planar velocity
    /// magnitude and the duration is solved for a gap longer than the one being delivered, which
    /// breaks at ordinary mouse input rather than at some extreme — see StepDistance.
    ///
    /// <em>Which trigger.</em> The next footfall belongs to the <em>other</em> foot, which is
    /// standing; this foot is not asked to step until the one after that. The budget is therefore
    /// <see cref="GapsPerSwing"/> gaps, not one, and the difference is the whole flight phase.
    /// </summary>
    public static class SwingTiming
    {
        /// <summary>
        /// Footfall gaps one swing is allowed to span. A swing has to be over before the foot
        /// doing it is asked to step again — its own next plant, one full stride away, i.e.
        /// <see cref="StridePhase.StepsPerStride"/> footfalls, because the feet alternate.
        ///
        /// Bounding it at one gap instead forbids the flight phase outright. Spec 12, "Проводка
        /// стопы": "выше порога бега обе ноги могут быть в воздухе одновременно — фаза полёта
        /// появляется сама, отдельного состояния «бег» нет". Both feet are airborne together
        /// exactly when a swing outlasts one gap, so a one-gap bound pins double support at or
        /// above zero at every speed and the character can never leave the ground — F_SprintLane,
        /// the bench lane built to exercise that phase, would read as very fast walking.
        /// </summary>
        public const int GapsPerSwing = StridePhase.StepsPerStride;

        /// <summary>
        /// Share of the <see cref="GapsPerSwing"/> budget a swing may actually use. The reserve
        /// keeps the landing strictly ahead of the trigger instead of in the same frame as it —
        /// the same 2% standoff <see cref="RigMetrics.ReachLimit"/> keeps off the IK singularity.
        /// </summary>
        private const float GapSafety = 0.98f;

        /// <summary>
        /// Largest <c>duty</c> that means anything, in footfall gaps. Anything past it is treated
        /// as this. A compile-time constant so an inspector field can carry
        /// <c>[Range(0f, SwingTiming.MaxDuty)]</c> rather than being a bare float that a designer
        /// nudging "make the swing feel longer" can push into the discarded-trigger regime.
        /// </summary>
        public const float MaxDuty = GapsPerSwing * GapSafety;

        /// <summary>Below this the accumulator is not filling and the gap is infinite.</summary>
        private const float MinDistanceRate = 1e-4f;

        /// <summary>
        /// Seconds between two consecutive footfalls at this accumulator rate — the gap
        /// <see cref="StridePhase.Advance"/> actually produces. Infinite when nothing is filling
        /// the accumulator, which is the standing-still case <c>ceiling</c> covers.
        /// </summary>
        public static float Gap(float stepInterval, float distanceRate)
        {
            if (stepInterval <= 0f || distanceRate <= MinDistanceRate)
            {
                return float.PositiveInfinity;
            }

            return stepInterval / distanceRate;
        }

        /// <summary>
        /// One swing's duration, jitter included. There is deliberately no unjittered entry
        /// point: the bound has to hold for the number the planner actually uses, and jitter
        /// applied on top of an already-bounded duration multiplies it by up to
        /// <c>1 + TimingJitter</c> and breaches both the gap budget and the ceiling.
        ///
        /// <paramref name="distanceRate"/> is metres per second <em>of accumulator travel</em>:
        /// <c>StridePhase.StepDistance(...) / deltaTime</c>, horizontal displacement plus the yaw
        /// term. It is not the body's linear speed — see the class remarks.
        ///
        /// <paramref name="duty"/> is how many footfall gaps the swing spends in the air. Below 1
        /// there is double support for part of every cycle; above 1 both feet leave the ground
        /// together and the flight phase appears on its own, which is what spec 12 asks for; the
        /// usable end of the range is <see cref="MaxDuty"/>.
        ///
        /// <paramref name="ceiling"/> caps the duration as the rate approaches zero, where the
        /// gap goes to infinity.
        /// </summary>
        public static float Duration(
            float stepInterval,
            float distanceRate,
            float duty,
            float ceiling,
            float jitterAmount,
            int stepIndex)
        {
            float jitter = Mathf.Clamp01(jitterAmount);
            float headroom = 1f + jitter;

            // The jitter's own room is taken out of the budget here rather than clamped off the
            // result. A clamp would make the jitter one-sided wherever the budget binds — and it
            // binds hardest at the ceiling, i.e. at the low speeds where the gait is most exposed.
            // Reserving instead keeps the jitter symmetric about the nominal and the bound exact,
            // so swing <= budget is arithmetic rather than a numerical coincidence between two
            // tunables that live in different inspectors.
            float budget = Mathf.Max(ceiling, 0f) / headroom;
            float nominal = budget;

            float gap = Gap(stepInterval, distanceRate);
            if (!float.IsPositiveInfinity(gap))
            {
                budget = Mathf.Min(budget, gap * MaxDuty / headroom);
                nominal = Mathf.Min(gap * Mathf.Max(duty, 0f), budget);
            }

            return nominal * JitterFactor(jitter, stepIndex);
        }

        /// <summary>
        /// Deterministic per-step multiplier in <c>[1 - amount, 1 + amount]</c>, the
        /// <c>TimingJitter</c> half of the wrongness profile. A hash of the step index rather than
        /// Random: the gait must replay identically on every client and in every bug report.
        ///
        /// Private on purpose. The only place it can be applied correctly is inside
        /// <see cref="Duration"/>, where the budget it has to fit inside is known.
        /// </summary>
        private static float JitterFactor(float amount, int stepIndex)
        {
            if (amount <= 0f)
            {
                return 1f;
            }

            uint h = (uint)stepIndex * 2654435761u;
            h ^= h >> 15;
            float unit = (h & 0xFFFFu) / 65535f * 2f - 1f;    // -1..1
            return 1f + unit * amount;
        }
    }

    /// <summary>
    /// The 1/12-second grid the pose steps on. Sample-and-hold, not rounding: callers ask
    /// <see cref="Tick(float)"/> once per frame and only recompute the quantised quantities when it
    /// returns true, holding the previous values in between. That is what produces a held pose
    /// rather than a smoothly-rounded one.
    ///
    /// What goes through here is decided in design/12: world foot targets, the hips' local offsets
    /// and the spring angles. NOT the hips following the capsule (freeze that and the mesh detaches
    /// from the collider) and NOT the IK solve, which runs every frame against the held targets so
    /// the planted foot stays nailed to the world while the body slides past it.
    ///
    /// <b>The step trigger runs off the grid.</b> The foot-target row of that decision is not
    /// unconditional — design/12 writes it as "цели стоп и нормали | мировое | да, но см. оговорку
    /// про триггер", and the caveat it points at is itself decided: "Тактовая сетка: решено
    /// (2026-07-27) — триггер шага обновляет цель немедленно, вне сетки. На сетку кладётся только
    /// сэмплирование дуги маха." The trigger fires on distance (<c>strideAccum &gt;= strideLength</c>)
    /// in an arbitrary frame, not on a tick, so a new target must be taken the frame it is decided;
    /// only the sampling of the swing arc between triggers belongs on the grid.
    ///
    /// Skip that and the failure is silent. On the measured rig at <c>strideFactor 0.7</c>:
    /// strideLength 0.3634, StepInterval 0.1817, hips at <c>HipsHeightForReach(0.1817) = 0.4736</c>,
    /// which puts the UpperLeg joint 0.4161 above the target and leaves a horizontal budget of
    /// <c>sqrt(ReachLimit² - 0.4161²) = 0.1817</c>. One 12 fps cell is 0.0833 s, in which the body
    /// travels 0.233 m at <c>walkSpeed 2.8</c> and 0.417 m at <c>sprintSpeed 5</c> — both past the
    /// whole budget, so a target held to the next tick is already outside ReachLimit at walking
    /// pace. At sprint the footfall gap is 0.0363 s, so whole steps would never be seen at all.
    /// <c>TwoBoneIk</c> straightens instead of failing: no exception, no red test, just a locked
    /// knee and the foot sliding off its world target and popping back.
    ///
    /// So a caller that holds a world foot target across ticks MUST use
    /// <see cref="Tick(float, bool)"/> and pass <c>force: true</c> on the frame a step fired. The
    /// forced sample spends the current cell rather than shifting the grid, so the 12 fps phase of
    /// the arc sampling is unchanged.
    /// </summary>
    public class PoseClock
    {
        private readonly int fps;
        private long lastStep = long.MinValue;

        public PoseClock(int fps)
        {
            this.fps = fps;
        }

        /// <summary>
        /// The ordinary per-frame ask: true only when <paramref name="time"/> has crossed into a
        /// new cell of the grid. Use the <see cref="Tick(float, bool)"/> overload on any frame a
        /// step trigger fired — see the class remarks for why holding that target is not an option.
        /// </summary>
        public bool Tick(float time)
        {
            return Tick(time, false);
        }

        /// <summary>
        /// As <see cref="Tick(float)"/>, but <paramref name="force"/> makes this frame a sample
        /// regardless of the grid — the off-grid step trigger. The cell containing
        /// <paramref name="time"/> is marked spent, so the grid keeps its absolute phase and the
        /// next natural tick lands on the boundary it always would have.
        /// </summary>
        public bool Tick(float time, bool force)
        {
            if (fps <= 0)
            {
                return true;
            }

            long step = (long)Mathf.Floor(time * fps);
            if (step == lastStep && !force)
            {
                return false;
            }

            lastStep = step;
            return true;
        }
    }

    /// <summary>
    /// The two foot positions directly under the body: the stance <see cref="FootPlanner.Reset"/>
    /// plants, and the stance the legs hang in while the character is off the ground.
    ///
    /// One function for both, because they are the same pose and the airborne one fails silently if
    /// it drifts. <c>ProceduralRig</c> ticks the planner only while
    /// <see cref="ILocomotionSource.IsGrounded"/> — there is nothing up there to plant on — but the
    /// world targets it leaves behind are what the pelvis is then hung off:
    /// <see cref="HipsHeight.Solve"/> is handed foot heights measured against the ground plane and
    /// returns a height above that same plane, and the caller adds the plane back. With the feet
    /// frozen the two ground terms cancel exactly —
    /// <c>hipsWorldY = (footWorldY - groundY) + restHeight + groundY = footWorldY + restHeight</c> —
    /// a constant in world space with no dependence on where the body has got to. Every bone is a
    /// child of <c>Hips</c>, so that is the entire mesh left standing on the take-off floor while
    /// the capsule rises the whole jump (1.087 m on this rig at <see cref="DebugMover"/>'s
    /// defaults) and falls back down through it. Nothing throws and no test of the returned offset
    /// can see it, because the offset is not what is wrong.
    ///
    /// Hanging the feet from the body makes <c>footWorldY - groundY</c> the constant
    /// <see cref="RigMetrics.AnkleHeight"/>, so the pelvis tracks the capsule one for one. This is
    /// deliberately not the airborne leg shaping — design/12's <c>tuck</c> and <c>reach</c> off the
    /// vertical speed are a separate job — it is the neutral pose that keeps the rig on its
    /// collider until those land.
    /// </summary>
    public static class RestStance
    {
        /// <summary>
        /// Both ankles for a body whose ground plane is at <paramref name="groundPoint"/>: half a
        /// <see cref="RigMetrics.StanceWidth"/> either side of it across the facing, one
        /// <see cref="RigMetrics.AnkleHeight"/> up. Ankles and not soles, the frame every foot in
        /// this system is in.
        /// </summary>
        public static void Feet(
            Vector3 groundPoint,
            Vector3 facing,
            Vector3 up,
            RigMetrics metrics,
            out Vector3 left,
            out Vector3 right)
        {
            Feet(groundPoint, facing, up, metrics, 0f, 0f, out left, out right);
        }

        /// <summary>
        /// As <see cref="Feet(Vector3,Vector3,Vector3,RigMetrics,out Vector3,out Vector3)"/>, with
        /// each foot moved <paramref name="leftAhead"/> / <paramref name="rightAhead"/> along the
        /// facing.
        ///
        /// A square stance is not a stance the gait ever produces, and starting from one costs a
        /// whole stride of over-reach. The trigger alternates and fires once per step interval, so
        /// out of a square stance the first foot re-plants after one interval of travel and the
        /// second waits for two — by which time it is a full stride behind the hips, 0.3634 m on
        /// this rig against a horizontal budget of 0.1817, i.e. 0.5524 from its joint against a
        /// <see cref="RigMetrics.ReachLimit"/> of 0.4540. Twenty-one per cent over, for a full
        /// stride, every time the rig resets or lands, with <see cref="TwoBoneIk"/> straightening
        /// the leg and nothing logged.
        ///
        /// The offsets the caller wants are the ones the running gait has: the foot due to step next
        /// sits <c>strideAccum</c> behind the hips and the other one a step interval ahead of it,
        /// which is exactly where the two are at every moment of an ordinary walk. Placed there, the
        /// first trigger after a reset finds the due foot at one interval behind — the same extreme
        /// the envelope is solved for — instead of at two.
        /// </summary>
        public static void Feet(
            Vector3 groundPoint,
            Vector3 facing,
            Vector3 up,
            RigMetrics metrics,
            float leftAhead,
            float rightAhead,
            out Vector3 left,
            out Vector3 right)
        {
            Vector3 forward = facing.sqrMagnitude > 1e-8f ? facing.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(up, forward);
            side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.right;
            side *= metrics.StanceWidth * 0.5f;

            Vector3 ankle = groundPoint + up * metrics.AnkleHeight;
            left = ankle - side + forward * leftAhead;
            right = ankle + side + forward * rightAhead;
        }
    }

    /// <summary>
    /// The plane a <c>CharacterController</c> stands on, derived from the capsule.
    ///
    /// The rig cannot get this from the model. <c>animator.transform.position</c> minus
    /// <see cref="RigMetrics.RootToSole"/> is the plane the character stands on only if somebody
    /// parked the model child at exactly the right local height, and nothing anywhere checks that:
    /// this model's pivot is at the waist, 0.9264 m above its own soles, so a child dropped in at
    /// local zero reports a plane nearly a metre below the capsule and takes every foot target,
    /// every ground probe and the pelvis height down with it. What actually decides where the
    /// character stands is the collider, so the mover reports it —
    /// <see cref="ILocomotionSource.GroundPoint"/> — and <see cref="RigMetrics.RootToSole"/> goes
    /// back to being what it always was, a placement value for dropping the mesh onto the capsule.
    ///
    /// <paramref name="skinWidth"/> is the penetration allowance rather than a gap, so it comes back
    /// off the capsule's own bottom: the collider settles that far into the floor, which puts the
    /// surface at <c>centre - height/2 + skinWidth</c>.
    ///
    /// The height is floored at the diameter because Unity floors it itself — a controller shorter
    /// than 2 x radius behaves as a sphere — and trusting the typed number instead reports a plane
    /// inside the collider with nothing logged.
    /// </summary>
    public static class CapsuleGround
    {
        public static Vector3 Point(
            Vector3 position, Vector3 center, float height, float radius, float skinWidth)
        {
            float half = Mathf.Max(height * 0.5f, Mathf.Abs(radius));
            return position + center - Vector3.up * (half - Mathf.Max(skinWidth, 0f));
        }
    }

    /// <summary>
    /// What a zone weight means — one meaning, in one place.
    ///
    /// design/12 masks the procedural rig by zone rather than switching it off, and partial weight
    /// is a designed case and not an edge: the legs and pelvis keep walking at weight 1 underneath
    /// an upper-body clip, and the whole rig hands back to a full-body clip at weight 0. The rebase
    /// guards in <c>ProceduralRig</c> and <see cref="SpringChain"/> exist solely to make the values
    /// in between behave.
    ///
    /// It used to mean two different things inside one component: a blend weight on the pelvis — a
    /// Lerp on the height, a scale on pitch, roll, yaw lag and the sway — and a boolean on the legs,
    /// where anything above the threshold ran the IK at full strength with no blend against the
    /// incoming pose at all. At weight 0.5 that is a half-placed pelvis with the legs solved 100%
    /// against it, which is not a pose anything asked for.
    /// </summary>
    public static class ZoneWeight
    {
        /// <summary>At or below this a zone writes nothing at all, rather than writing something
        /// that looks like nothing. This all runs in LateUpdate, after the Animator has laid the
        /// clip pose down, so a write of any kind at zero is that pose being destroyed.</summary>
        public const float Silent = 0.001f;

        /// <summary>How close two rotations must be before one is taken to be the other. 0.99999 on
        /// |dot| is about a quarter of a degree, far below anything a clip lands on by
        /// coincidence.</summary>
        public const float SameRotationDot = 0.99999f;

        /// <summary>Squared distance under which two positions are taken to be the same. A
        /// hundredth of a millimetre: the only value this ever has to recognise is one the caller
        /// wrote itself, which comes back bit-exact.</summary>
        public const float SamePositionSqr = 1e-10f;

        /// <summary>Written so a NaN silences rather than writes.</summary>
        public static bool Silences(float weight)
        {
            return !(weight > Silent);
        }

        /// <summary>Whether a bone still carries what the caller wrote last time, i.e. nothing
        /// posed it in between.</summary>
        public static bool IsOwnOutput(Quaternion current, Quaternion lastWritten)
        {
            return Mathf.Abs(Quaternion.Dot(current, lastWritten)) > SameRotationDot;
        }

        /// <summary>As the rotation overload, for a bone's local position.</summary>
        public static bool IsOwnOutput(Vector3 current, Vector3 lastWritten)
        {
            return (current - lastWritten).sqrMagnitude < SamePositionSqr;
        }

        /// <summary>
        /// The blend itself: <paramref name="incoming"/> is whatever posed the bone before this
        /// zone ran — under a partial mask that is the Animator's clip pose, and taking it as the
        /// other end of the blend is the whole point of a weight.
        /// </summary>
        public static Quaternion Blend(Quaternion incoming, Quaternion solved, float weight)
        {
            if (weight >= 1f)
            {
                // Exactly the solved pose, not a Slerp that happens to land on it — the same reason
                // SpringChain short-circuits its own full-weight case.
                return solved;
            }

            if (weight <= 0f)
            {
                return incoming;
            }

            return Quaternion.Slerp(incoming, solved, weight);
        }
    }

    /// <summary>
    /// The airborne leg shaping from design/12's jump section: rising, the knees tuck; falling,
    /// the legs extend back toward the ground. Both are fractions of the flight's own speed
    /// range, so the same jump reads the same at any jump height.
    ///
    /// The sign convention is the trap the spec spends a paragraph on, because it shipped wrong
    /// once: <paramref name="terminalSpeed"/> is NEGATIVE (falling speed), and falling
    /// verticalSpeed is negative too, so <see cref="Reach"/> divides two negatives WITHOUT a
    /// minus — add one and clamp01 returns zero forever and the legs never extend.
    /// </summary>
    public static class AirPose
    {
        /// <summary>0..1, how tucked the legs are. Full at take-off speed, gone at the apex.</summary>
        public static float Tuck(float verticalSpeed, float takeoffSpeed)
        {
            if (takeoffSpeed <= 1e-4f)
            {
                return 0f;
            }

            return Mathf.Clamp01(verticalSpeed / takeoffSpeed);
        }

        /// <summary>0..1, how extended toward the ground. Zero at the apex, full at terminal.</summary>
        public static float Reach(float verticalSpeed, float terminalSpeed)
        {
            if (terminalSpeed >= -1e-4f)
            {
                return 0f;
            }

            return Mathf.Clamp01(verticalSpeed / terminalSpeed);
        }

        /// <summary>
        /// How far the airborne foot targets rise toward the pelvis, in metres. The tuck bends
        /// the knees by raising the targets; the reach cancels it back to the hanging rest pose —
        /// extension beyond rest is the reach envelope's to refuse, not this function's to ask for.
        /// </summary>
        public static float FootLift(float verticalSpeed, float takeoffSpeed, float terminalSpeed, float fullLift)
        {
            float tuck = Tuck(verticalSpeed, takeoffSpeed);
            float reach = Reach(verticalSpeed, terminalSpeed);
            return Mathf.Max(fullLift * (tuck - reach), 0f);
        }

        /// <summary>
        /// The acceleration the springs are allowed to feel: the horizontal part, always.
        /// Vertical acceleration is never a drive any more, in either regime. Airborne it is a
        /// constant gravity that held the arms pressed for the whole arc (the seventeenth play
        /// test); grounded its one loud moment is the landing spike, which THREW the arms up
        /// exactly when the design wants them slammed down — the eighteenth play test's "руки
        /// взлетают вверх". The whole vertical story belongs to the springs' airborne pose now
        /// (AirbornePress/RaiseDegrees, keyed to vertical velocity) plus the ground-transition
        /// kick in <c>SpringChain.KickAirPose</c>, which presses on take-off and on touchdown —
        /// the inertia read, in the direction the design asks for. Starts, stops and turns stay:
        /// they are horizontal.
        /// </summary>
        public static Vector3 SpringDrive(Vector3 acceleration)
        {
            return Vector3.ProjectOnPlane(acceleration, Vector3.up);
        }
    }
}
