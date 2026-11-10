using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Which foot is planted, which is swinging, and how far through. Every decision delegates to
    /// LocomotionMath; this class is the state around it.
    /// </summary>
    public class FootPlanner
    {
        public struct Foot
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Vector3 SwingFrom;
            public Vector3 SwingFromNormal;
            public Vector3 SwingTo;
            public Vector3 SwingToNormal;
            public float SwingProgress;
            public float SwingDuration;
            public bool Swinging;

            /// <summary>
            /// The facing the body had when this foot was last planted (or targeted, for a swing in
            /// flight). A planted foot is fixed in the world while the hips rotate away from it, so
            /// the plant grows stale with YAW as well as with distance — and only distance fed the
            /// re-plant trigger, which is why holding a turn key dragged a planted foot past the
            /// reach limit with the leg quietly straightening. See MaxPlantYawDegrees.
            /// </summary>
            public Vector3 PlantFacing;
        }

        /// <summary>
        /// Poses a swing renders at, landing excluded. The swing must read as an arc at any
        /// cadence: at the bench's walk the whole swing is 0.135 s, which is 1.6 cells of the
        /// 12 fps pose grid — the foot teleported from lift to plant with the arc never seen.
        /// This is spec 12's recorded fallback: the swing samples on its own fixed-count grid and
        /// each new pose is published off the main grid, while everything else stays on 12 fps.
        /// </summary>
        private const int SwingPoses = 4;
        /// <summary>Live mode follows the swing curve every frame; stepped mode keeps the legacy cells.</summary>
        public bool ContinuousSwing { get; set; }

        private Foot left;
        private Foot right;
        private float strideAccum;
        private bool nextIsLeft = true;
        private bool lastStepWasLeft;
        private int stepIndex;
        private bool stepped;
        // Reset has no probe. Resolve its provisional flat contacts once ground is available.
        private bool needsGroundProbe;

        /// <summary>How long the body's ground plane has continuously sat further off the feet's
        /// plane than the contact grace. See the debounce at the stalePlant check.</summary>
        private float stalePlantSeconds;

        /// <summary>
        /// Fraction of the stride the plant lands ahead of the body; the rest is spent trailing.
        /// The default is the neutral 0.5 — the planner itself has no opinion, and every test
        /// scenario written against symmetric geometry keeps its meaning. The orchestrator sets
        /// the aesthetic value (0.4 on this rig, see ProceduralRig.plantBias): biased back, the
        /// leading leg stops reaching a quarter-metre out front on a half-metre leg.
        /// </summary>
        public float PlantBias { get; set; } = 0.5f;

        /// <summary>
        /// Metres the support must be BEHIND the torso, along the travel direction, before the
        /// trailing foot is allowed to lift. Zero — the default, and what every symmetric test
        /// scenario assumes — lifts the moment the torso crosses the support; positive holds the
        /// trailing foot planted longer still, which is the tester's ask: the foot stays back and
        /// drags. Travel-relative, so walking backwards gets the identical rule for free.
        /// </summary>
        public float CrossMargin { get; set; }

        /// <summary>Direction blend supplied by the rig: side shuffle1, forward/back0.</summary>
        public float LateralWeight { get; set; }
        private int lateralDirection;

        /// <summary>
        /// Whether the feet are currently hung from the body rather than planted in the world. A
        /// latch, and it has to be one: once <see cref="Hang"/> has moved the feet under the body
        /// they sit at exactly the offset the airborne test measures, so a test re-evaluated from
        /// scratch each frame would come back "grounded" the frame after it fired.
        ///
        /// It is also what makes the landing edge visible. Nothing else in the planner can see it:
        /// <see cref="Tick"/> re-probes a foot only through <see cref="BeginStep"/>, and
        /// <see cref="OutOfReach"/> is a reach test with a 0.4540 threshold on this rig, so the
        /// height error a touchdown leaves behind — one frame of touchdown speed, up to 0.092 m at
        /// 60 fps on <c>DebugMover</c>'s jump — never fires it and would stand the character that
        /// far above its own collider until it had walked a full step interval per foot.
        /// </summary>
        private bool hanging;

        /// <summary>Backing store for <see cref="PlantGround"/>.</summary>
        private Vector3 plantGround;

        /// <summary>The interval the last <see cref="Tick"/> triggered against — the scaled stride
        /// of whichever foot steps next, halved. Kept so <see cref="GaitPhase"/> can read the
        /// accumulator as a fraction without the caller having to guess which side is due.</summary>
        private float stepInterval;

        public Foot Left => left;
        public Foot Right => right;
        public float StrideAccum => strideAccum;
        public int StepIndex => stepIndex;
        /// <summary>Preserves actual foot identity after emergency replants repeat the same side.</summary>
        public float AuthoredGaitPhase => Mathf.Repeat(GaitPhase
            + (((stepIndex & 1) != 0) == lastStepWasLeft ? 0f : .5f), 1f);

        /// <summary>
        /// Whether the feet are hanging from the body instead of standing on the world. The
        /// orchestrator needs it for one thing only: while it is true the world foot targets move
        /// with the body every frame, so they must be re-read every frame rather than held on the
        /// pose grid — see <c>ProceduralRig.LateUpdate</c>.
        ///
        /// It is deliberately not <c>!IsGrounded</c>. A one-frame contact dropout does not hang the
        /// feet (see <see cref="Step"/>), and a rig that re-derived its held targets on the raw
        /// grounded flag would spend that frame reading targets nothing had moved.
        /// </summary>
        public bool Hanging => hanging;

        /// <summary>
        /// The plane the feet are actually standing on, reported at the body's own horizontal
        /// position. Derived from the feet at the end of every <see cref="Step"/> — see
        /// <see cref="PlantPlane"/> — so it equals the live plane on every frame the feet are on it,
        /// which is every ordinary grounded frame, and stays on the surface the feet are still
        /// holding while the body has gone somewhere they have not.
        ///
        /// <para>The pelvis needs both planes and they are not the same question.
        /// <see cref="HipsSolver.Solve"/> measures the foot offsets from a plane and returns a
        /// height above that same plane; <c>ProceduralRig.ApplyHips</c> then adds a plane back on.
        /// While the two are one number that composition is exactly right and there is nothing here
        /// to say — which is every grounded frame, and every airborne one too, because
        /// <see cref="Hang"/> rides the feet on the body.</para>
        ///
        /// <para>Inside the contact grace they come apart, and the arithmetic is the pre-fix
        /// airborne bug verbatim. The feet hold their world positions on the lip while the body
        /// falls, so <c>footY - groundY</c> grows by exactly what the body has dropped, the solved
        /// height grows with it, and adding the live plane back cancels the two:
        /// <c>hipsWorldY = footY + rest</c>, constant in world, with no dependence at all on where
        /// the capsule has got to. The pelvis — and every bone under it — hangs on the lip until
        /// the drift finally exceeds <c>contactGrace</c>, then drops the whole of it in one frame:
        /// up to <c>Scaled(0.12)</c> = 0.0623 m here, 12% of LegLength, on every ledge of
        /// E_Heights, every lip of A_GapLane and every stair tread on the way down.</para>
        ///
        /// <para>So the plant keeps this plane and the body keeps its own. The offsets are measured
        /// from here, and the difference between here and the live plane is added to the pelvis
        /// afterwards — which is design/12's "таз следует за root" row, the one marked "не
        /// квантуется".</para>
        ///
        /// <para><em>Derived from the feet, never latched to a contact state.</em> The grace has two
        /// exits and a stored snapshot only ever got one of them right. Released on
        /// <see cref="hanging"/> it is continuous at the hang edge, because <see cref="Hang"/> puts
        /// the feet back under the body in the same call. Released on <c>grounded</c> it
        /// is not: contact can come back <em>instead</em>, and on that frame nothing moves the feet
        /// — <see cref="Land"/> runs only out of a hang, and <see cref="Tick"/>'s stale-plant test is
        /// the identical comparison the grace has just guaranteed was never crossed — so snapping
        /// this to the live plane takes the pelvis term from -d to 0 with the feet still up on the
        /// lip, and the body's whole banked drop arrives in one frame. Same magnitude, same silence
        /// and same shape as the airborne bug above, relocated to the other edge, and reachable on
        /// exactly the case <c>contactGrace</c> exists for: a slope crest, or any step down shorter
        /// than the grace. Read off the feet instead and both edges are continuous by construction,
        /// including the one where the feet come back one at a time — <see cref="HipsHeight.Solve"/>
        /// hangs the pelvis off the lower foot and <see cref="NearestSurfaceDrift"/> off the nearer
        /// one, which is the same foot.</para>
        /// </summary>
        public Vector3 PlantGround => plantGround;

        /// <summary>
        /// Where the gait stands inside one stride, in [0,1) — the phase the pelvis bob and the
        /// lateral sway ride. Read it here rather than keeping a second accumulator outside: the
        /// one the pelvis moves to has to be the one the feet actually land on.
        ///
        /// A caller-side copy drifts in two directions at once. Fed the body's horizontal
        /// displacement it misses the yaw term <see cref="StridePhase.StepDistance"/> adds, so
        /// turning on the spot steps the feet round a pelvis whose phase never moves — a frozen
        /// bob and a lateral sway pinned at whatever constant it stopped on. And divided by the
        /// unscaled <see cref="StridePhase.StepInterval"/> it runs at a different cadence from the
        /// footfalls, which trigger on the per-side stride scaled by up to ±25% at wrongness 1, so
        /// the pelvis compresses when no foot is landing — the beat <c>HipsSolver</c>'s bob comment
        /// chose step frequency precisely to avoid.
        ///
        /// <see cref="StridePhase.StepsPerStride"/> footfalls make one stride, so each footfall is
        /// half a turn and the fraction of the current interval fills in between. Continuous across
        /// a footfall: <see cref="StridePhase.Advance"/> wraps the accumulator to its sub-interval
        /// remainder in the same frame <see cref="stepIndex"/> increments.
        /// </summary>
        public float GaitPhase
        {
            get
            {
                float fraction = stepInterval > 0f ? Mathf.Clamp01(strideAccum / stepInterval) : 0f;
                return Mathf.Repeat((stepIndex + fraction) / StridePhase.StepsPerStride, 1f);
            }
        }

        /// <summary>
        /// Whether the last <see cref="Tick"/> started a swing. The step trigger is distance-driven
        /// and lands in an arbitrary frame, so <see cref="PoseClock"/> has to be told about it —
        /// design/12: "триггер шага обновляет цель немедленно, вне сетки". The orchestrator reads
        /// this and passes it as <c>force</c> to <c>PoseClock.Tick(time, force)</c>; hold the new
        /// target to the next 12 fps boundary instead and it is already outside
        /// <see cref="RigMetrics.ReachLimit"/> at walking pace, which <c>TwoBoneIk</c> answers by
        /// silently straightening the leg.
        ///
        /// Also set by the two off-gait paths in <see cref="Tick"/> — the stranded-foot re-plant
        /// and the discontinuity reset — and by <see cref="Land"/>, for the same reason: all three
        /// move a world foot target outside the grid.
        ///
        /// Valid only for the frame it was set in — <see cref="Step"/> clears it on entry, whatever
        /// it then does with the feet, so the orchestrator can read it unconditionally rather than
        /// only on the frames the gait ran.
        /// </summary>
        public bool Stepped => stepped;

        /// <summary>
        /// Plants both feet flat under the hips, in the stance a walk would have them in. Called at
        /// startup and whenever the rig comes back from a full-body clip, where the stored planted
        /// positions describe a pose that no longer exists — resuming from them makes the first step
        /// after standing up kick backwards.
        ///
        /// <paramref name="stepInterval"/> is the distance between footfalls, and it is what makes
        /// the stance a gait stance rather than a square one: the foot due next stands under the
        /// hips and the other an interval ahead, so the first trigger finds the due foot exactly one
        /// interval behind. See <see cref="RestStance"/> for what a square start costs.
        /// </summary>
        public void Reset(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float stepInterval, RigMetrics metrics)
        {
            strideAccum = 0f;
            nextIsLeft = true;
            lateralDirection = 0;
            stepIndex = 0;
            lastStepWasLeft = false;
            stepped = false;
            hanging = false;
            stalePlantSeconds = 0f;
            needsGroundProbe = true;

            Vector3 leftFoot, rightFoot;
            PlaceStance(hipsGround, facing, up, stepInterval, metrics, out leftFoot, out rightFoot);

            left = new Foot { Position = leftFoot, Normal = up, PlantFacing = facing };
            right = new Foot { Position = rightFoot, Normal = up, PlantFacing = facing };

            // After the feet, like every other assignment to this field. RestStance puts them flat
            // on the body's own plane, so this is hipsGround — but stated as the one rule rather
            // than as two that happen to agree here. See PlantPlane.
            plantGround = PlantPlane(hipsGround, up, metrics);
        }

        /// <summary>Resume a settled stance at its new ground point without starting another landing.</summary>
        public void RestoreStandingPlants(Vector3 ground, Vector3 facing, float interval, RigMetrics metrics,
            Vector3 leftPosition, Vector3 rightPosition, Vector3 leftNormal, Vector3 rightNormal, Vector3 planeOffset)
        {
            Reset(ground, facing, Vector3.up, interval, metrics);
            left.Position = leftPosition;
            left.Normal = leftNormal;
            right.Position = rightPosition;
            right.Normal = rightNormal;
            plantGround = ground + planeOffset;
            needsGroundProbe = false;
        }

        /// <summary>
        /// The two rest ankles for the gait phase the planner is currently in: the foot due to step
        /// next sits <see cref="strideAccum"/> behind the hips, the other one a step interval ahead
        /// of it. That is where an ordinary walk has them at every moment, so a stance placed here
        /// costs no phase and no reach — see <see cref="RestStance"/>.
        /// </summary>
        private void PlaceStance(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float stepInterval, RigMetrics metrics,
            out Vector3 leftFoot, out Vector3 rightFoot)
        {
            float interval = Mathf.Max(stepInterval, 0f);

            // A back-biased gait rests back-shifted. Unshifted the front foot stands a full step
            // interval ahead of the body — standing still, both feet forward of the centre of
            // mass, the pose the tester called out from one frame as "he should simply fall on
            // his back". The shift puts the front foot exactly where a biased plant lands
            // (bias * stride), so standing and walking agree about what the stance looks like.
            //
            // Zero at the neutral bias by construction: 1 - 2*0.5 = 0, so every symmetric test
            // scenario keeps the layout it was written against, and only a rig that asks for a
            // back-biased gait gets the back-shifted rest.
            float shift = interval * Mathf.Clamp01(1f - 2f * Mathf.Clamp(PlantBias, 0.1f, 0.9f));
            float due = -Mathf.Clamp(strideAccum, 0f, interval) - shift;
            float other = due + interval;

            RestStance.Feet(
                hipsGround, facing, up, metrics,
                nextIsLeft ? due : other,
                nextIsLeft ? other : due,
                out leftFoot, out rightFoot);
        }

        /// <summary>
        /// One frame of the planner, ground contact included. The only per-frame entry point there
        /// is, on purpose: <see cref="Tick"/>, <see cref="Hang"/> and <see cref="Land"/> are the
        /// three things that can happen to the feet in a frame, and <em>which</em> one happens is
        /// decided by the contact state this class owns — not by an <c>if</c> in the orchestrator,
        /// where it cannot be unit-tested and has already been got wrong twice.
        ///
        /// The three cases, and what each is protecting:
        ///
        /// <list type="bullet">
        /// <item><em>Airborne.</em> <see cref="Hang"/> — the feet ride the body. Leaving the world
        /// targets on the take-off floor is not "no change", it is the whole skeleton left behind
        /// on that floor; <see cref="RestStance"/> carries the arithmetic of why.</item>
        /// <item><em>Touchdown.</em> <see cref="Land"/> — both feet are re-probed onto the surface
        /// the character actually came down on. The last airborne frame hung them off a body still
        /// a frame above the floor, and nothing else in this class would ever correct that: only
        /// <see cref="BeginStep"/> re-probes, and <see cref="OutOfReach"/> does not fire for an
        /// error of that size.</item>
        /// <item><em>Grounded.</em> <see cref="Tick"/>, the ordinary gait.</item>
        /// </list>
        ///
        /// <paramref name="contactGrace"/> is the hysteresis between the first two, in metres —
        /// see the parameter doc. <paramref name="grounded"/> is the raw flag off the mover, which
        /// is not the same question as "are the feet in the air".
        /// </summary>
        /// <param name="contactGrace">How far the body's ground plane may drift from the plane the
        /// feet are planted on, while <paramref name="grounded"/> is false, before the plant is
        /// given up and the feet are hung from the body.
        ///
        /// <c>CharacterController.isGrounded</c> drops for a single frame at step edges and slope
        /// crests — <c>DebugMover.groundStickFactor</c>'s own comment names both — and hanging on
        /// that frame teleports a stance foot that legitimately trails the hips by up to
        /// <c>StridePhase.StepInterval</c> (0.1817 m on this rig) to the rest stance directly under
        /// them, plus overwrites any swing mid-arc. Walking a flight of stairs would snap both feet
        /// under the pelvis at every edge.
        ///
        /// A distance and not a number of frames, because a flicker is one frame at whatever rate
        /// the monitor runs at, and not a wall-clock grace either: a grace long enough to cover two
        /// frames at 30 fps is 0.5 m of a real jump at this rig's 5.517 m/s take-off, i.e. it would
        /// swallow the jump it exists to distinguish from the flicker. Measured against the plant,
        /// the two separate cleanly — a flicker moves the body by millimetres, and one 60 fps frame
        /// of take-off already moves it 0.092 m.</param>
        public void Step(
            float deltaTime,
            bool grounded,
            Vector3 hipsGround,
            Vector3 facing,
            Vector3 travel,
            Vector3 up,
            float horizontalDisplacement,
            float yawRate,
            float strideLength,
            float arcHeight,
            float swingDuty,
            float swingCeiling,
            float maxSlopeDegrees,
            float probeHeightFactor,
            float maxDropFactor,
            float hipsDescentFactor,
            float contactGrace,
            RigMetrics metrics,
            WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            stepped = false;

            // The interval the stance is laid out against: the stride of whichever foot steps next,
            // halved, exactly as the trigger reads it.
            float restInterval = StridePhase.StepInterval(
                SteppingStride(strideLength, wrongness, nextIsLeft));

            // One height for every probe this frame, in metres — see ProbeHeight for what the
            // serialized factor is floored at and why a probe that starts too low does not miss but
            // answers with the wrong surface.
            float probeHeight = ProbeHeight(metrics, strideLength, probeHeightFactor);

            if (!grounded)
            {
                if (!hanging && PlantDrift(hipsGround, up, metrics) > Mathf.Max(contactGrace, 0f))
                {
                    hanging = true;
                }

                if (hanging)
                {
                    // The feet ride the body now, so the plane they are measured against becomes the
                    // body's own again — which PlantPlane below reports without being told, because
                    // Hang has just put them there.
                    Hang(hipsGround, facing, up, restInterval, metrics);
                }

                // Inside the grace: hold. Not a Tick — there is nothing under the character to
                // probe — and not a Hang either, so the planted positions survive exactly as they
                // did before the airborne branch existed.
                //
                // And the plane goes on being read off them, deliberately. The feet are still
                // standing on the surface they were planted on and the body is not, so the two are
                // no longer the same plane; leave the pelvis measuring from the body's and the
                // ground terms cancel exactly, welding it to the lip for the length of the grace
                // and then dropping the whole of it in one frame. See PlantGround.
                plantGround = PlantPlane(hipsGround, up, metrics);
                return;
            }

            bool refreshed = false;
            if (needsGroundProbe && !hanging)
            {
                Foot beforeLeft = left, beforeRight = right;
                Vector3 stance = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * .5f);
                float budget = StepDownBudget(metrics, maxDropFactor, hipsDescentFactor);
                // Preserve the reset phase and world XZ; only correct the provisional surfaces.
                Plant(ref left, left.Position - up * metrics.AnkleHeight, hipsGround - stance,
                    up, probeHeight, budget, maxSlopeDegrees, metrics, probe);
                Plant(ref right, right.Position - up * metrics.AnkleHeight, hipsGround + stance,
                    up, probeHeight, budget, maxSlopeDegrees, metrics, probe);
                needsGroundProbe = false;
                refreshed = (left.Position - beforeLeft.Position).sqrMagnitude > 1e-10f
                    || (right.Position - beforeRight.Position).sqrMagnitude > 1e-10f
                    || (left.Normal - beforeLeft.Normal).sqrMagnitude > 1e-10f
                    || (right.Normal - beforeRight.Normal).sqrMagnitude > 1e-10f;
            }

            bool landed = hanging;
            if (landed)
            {
                Land(hipsGround, facing, up, restInterval, maxSlopeDegrees, probeHeight,
                     maxDropFactor, hipsDescentFactor, metrics, probe);
                hanging = false;
            }

            Tick(
                deltaTime, hipsGround, facing, travel, up, horizontalDisplacement, yawRate,
                strideLength, arcHeight, swingDuty, swingCeiling, maxSlopeDegrees,
                probeHeight, maxDropFactor, hipsDescentFactor, contactGrace,
                metrics, wrongness, probe);

            // After the feet, never before them, and that ordering is the whole of the re-ground
            // fix. Contact returning is not the same event as the feet coming back down: Land runs
            // only out of a hang and Tick's stale-plant test is the comparison the grace has just
            // guaranteed was never crossed, so a plant held through a dropout is still up on the lip
            // on this frame. Assert the live plane here and the pelvis takes the whole banked drop
            // at once; read it off whatever the feet ended the frame on and it is exact on every
            // ordinary frame (the feet are on the body's plane, so this IS hipsGround) and
            // continuous through both ends of the grace. See PlantGround.
            plantGround = PlantPlane(hipsGround, up, metrics);

            // Re-asserted after Tick, which clears the flag on entry. A landing moves both world
            // foot targets, so the pose clock has to sample this frame rather than hold the
            // airborne pose to the next 1/12 s boundary — the same rule the step trigger follows.
            stepped |= landed || refreshed;
        }

        /// <summary>
        /// The plane the feet are standing on, as a ground point directly under the body — the
        /// backing value for <see cref="PlantGround"/>, and read off the feet rather than latched to
        /// a contact state so that it cannot disagree with them at either edge of the grace.
        ///
        /// <see cref="NearestSurfaceDrift"/> is signed and vertical, so the plane is simply the
        /// body's ground point lifted back onto it. On every frame the feet are standing on the
        /// body's own surface — which is every ordinary grounded frame, flat or ramp, since
        /// <see cref="SurfaceDrift"/> measures against each foot's own plane — the drift is exactly
        /// zero and this returns <paramref name="hipsGround"/> unchanged.
        ///
        /// Horizontally it is the live body point and not the one the plant was made at. That is
        /// what <c>ProceduralRig</c> subtracts from the held foot positions before handing them to
        /// <see cref="HipsSolver.Solve"/>, and the solver's envelope is two-dimensional: the
        /// horizontal half has to be the reach the legs are actually being asked for now.
        /// </summary>
        private Vector3 PlantPlane(Vector3 hipsGround, Vector3 up, RigMetrics metrics)
        {
            return hipsGround - up * NearestSurfaceDrift(hipsGround, up, metrics);
        }

        /// <summary>
        /// How far the body's ground plane has drifted off the nearer of the two surfaces the feet
        /// are standing on. Zero while standing, and it grows the moment the body goes somewhere
        /// the feet did not.
        ///
        /// Two things use it, and they are the same question asked in the two contact states.
        /// Airborne (<see cref="Step"/>) it separates a real take-off from a one-frame contact
        /// dropout. Grounded (<see cref="Tick"/>) it is the only test that can see a foot the body
        /// has stepped up off: a reach test cannot, because <c>HipsHeight.Solve</c> hangs the
        /// pelvis off the feet and brings the <c>UpperLeg</c> joint down with them, so a stale foot
        /// below the body stays at a distance the chain can span however far below it gets.
        ///
        /// <em>Against each foot's own surface, not against a horizontal plane.</em> Every planted
        /// foot carries the normal it was planted on, so the plane it stands on is known exactly,
        /// and on that plane the body's ground point is where it should be — a ramp reads zero
        /// drift at any angle. Measured as a bare height difference instead, an ordinary stride on
        /// a ramp reads <c>StepInterval * tan(theta)</c> of drift (0.26 m at the 55 degree limit on
        /// this rig, against a grace of 0.0623), i.e. the steeper the ground the more certain both
        /// users are to fire on a gait that is working perfectly.
        ///
        /// <em>Nearer of the two, not lower.</em> With one foot up a step and one down, the
        /// character has not left the ground as long as either is still on the body's surface —
        /// and a foot legitimately dangling into a hole is exactly that case, which is what keeps
        /// this apart from the step-down the planner deliberately commits to.
        ///
        /// The feet are ankles, so <see cref="RigMetrics.AnkleHeight"/> comes back off along the
        /// foot's own normal — the direction <see cref="FootTarget.Resolve"/> added it in. A
        /// swinging foot is judged by <see cref="Foot.SwingTo"/> for the same reason
        /// <see cref="OutOfReach"/> does it: its position is mid-arc and says nothing about where
        /// the ground is.
        /// </summary>
        private float PlantDrift(Vector3 hipsGround, Vector3 up, RigMetrics metrics)
        {
            return Mathf.Abs(NearestSurfaceDrift(hipsGround, up, metrics));
        }

        /// <summary>
        /// <see cref="PlantDrift"/> with its sign kept: positive when the body's ground plane is
        /// above the surface the nearer foot stands on, negative when it has dropped below it.
        /// <c>Abs</c> of this is <see cref="PlantDrift"/> exactly — <c>min(|a|,|b|)</c> is the
        /// magnitude of whichever of the two has the smaller one.
        ///
        /// The sign is what <see cref="PlantPlane"/> needs and what the two threshold users do not:
        /// a foot up a kerb and a foot down a hole are the same distance off the plane and the same
        /// answer to "has the body left the ground", but opposite directions to move the pelvis.
        /// </summary>
        private float NearestSurfaceDrift(Vector3 hipsGround, Vector3 up, RigMetrics metrics)
        {
            float leftDrift = SurfaceDrift(left, hipsGround, up, metrics);
            float rightDrift = SurfaceDrift(right, hipsGround, up, metrics);
            return Mathf.Abs(leftDrift) <= Mathf.Abs(rightDrift) ? leftDrift : rightDrift;
        }

        /// <summary>
        /// Signed vertical distance from <paramref name="hipsGround"/> to the plane one foot is
        /// standing on — through its contact point, with its own normal. Positive with the body
        /// above that plane. See <see cref="PlantDrift"/> and <see cref="NearestSurfaceDrift"/>.
        ///
        /// Vertical and not perpendicular, so the number means the same thing on flat ground and on
        /// a ramp and can be compared against one grace: the perpendicular distance shrinks by
        /// <c>cos(theta)</c>, which would quietly tighten the grace by 43% at the 55 degree limit.
        /// </summary>
        private static float SurfaceDrift(
            in Foot foot, Vector3 hipsGround, Vector3 up, RigMetrics metrics)
        {
            Vector3 anchor = foot.Swinging ? foot.SwingTo : foot.Position;
            Vector3 normal = foot.Swinging ? foot.SwingToNormal : foot.Normal;
            normal = normal.sqrMagnitude > 1e-8f ? normal.normalized : up;

            Vector3 contact = anchor - normal * metrics.AnkleHeight;
            float perpendicular = Vector3.Dot(hipsGround - contact, normal);
            float cosine = Vector3.Dot(normal, up);

            // A surface at or past vertical has no vertical distance to report; fall back to the
            // perpendicular one rather than dividing by nothing.
            return cosine > 1e-3f
                ? perpendicular / cosine
                : perpendicular;
        }

        /// <summary>
        /// Re-plants both feet on the surface under the body, keeping the gait state. The touchdown
        /// case, and the reason it cannot be left to the gait: the last airborne frame hung the feet
        /// off <c>ILocomotionSource.GroundPoint</c> as it was one frame before the floor — up to
        /// <c>touchdownSpeed / fps</c> above it, 0.092 m at 60 fps on <c>DebugMover</c>'s jump and
        /// 0.184 m at 30 — and that error goes straight into the pelvis, because
        /// <c>HipsHeight.Solve</c> is handed <c>footY - groundY</c> and the caller adds the ground
        /// back on. The character then stands that far above its own collider until each foot has
        /// been re-planted by an ordinary step, i.e. never while standing still.
        ///
        /// Probed rather than snapped flat, so a landing on a slope or a stair tread puts the feet
        /// on the tread rather than on the plane through the capsule's bottom.
        ///
        /// Not a <see cref="Reset"/>: the accumulator, the alternation and the step index survive,
        /// so the first step after landing carries on from the last one before take-off.
        /// </summary>
        private void Land(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float stepInterval, float maxSlopeDegrees,
            float probeHeight, float maxDropFactor, float hipsDescentFactor,
            RigMetrics metrics, FootTarget.GroundProbe probe)
        {
            Vector3 leftRest, rightRest;
            PlaceStance(hipsGround, facing, up, stepInterval, metrics, out leftRest, out rightRest);

            // RestStance hands back ankles and FootTarget.Resolve wants the spot on the floor, so
            // the ankle lift comes off here and Resolve puts it back along the surface normal.
            Vector3 lift = up * metrics.AnkleHeight;

            float budget = StepDownBudget(metrics, maxDropFactor, hipsDescentFactor);

            // Each foot retreats to its own hip, never to the body's centre line — see
            // FootTarget.Resolve's footAnchor. The stagger along the facing is deliberately not in
            // the anchor: that is the stride, and the stride is what a retreat spends.
            Vector3 stance = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f);

            Plant(ref left, leftRest - lift, hipsGround - stance, up, probeHeight, budget, maxSlopeDegrees, metrics, probe);
            Plant(ref right, rightRest - lift, hipsGround + stance, up, probeHeight, budget, maxSlopeDegrees, metrics, probe);
            left.PlantFacing = facing;
            right.PlantFacing = facing;
            needsGroundProbe = false;
        }

        private static void Plant(
            ref Foot foot, Vector3 desired, Vector3 footAnchor, Vector3 up, float probeHeight,
            float maxDrop, float maxSlopeDegrees, RigMetrics metrics, FootTarget.GroundProbe probe)
        {
            Vector3 target, normal;
            int attempts;
            if (!FootTarget.Resolve(
                    desired, footAnchor, up, probeHeight, maxDrop, maxSlopeDegrees,
                    metrics.AnkleHeight, probe, out target, out normal, out attempts))
            {
                // Resolve's miss exit collapses onto the anchor, which keeps the stance width but
                // drops the stagger along the facing — the right answer for a swing target at a
                // ledge, where giving up the stride is the whole point, and the wrong one for a
                // landing, where the stagger IS the gait phase the accumulator is about to carry on
                // from (see RestStance for what a square stance costs). Keep the whole desired spot
                // and take the body's own plane instead.
                target = desired + up * metrics.AnkleHeight;
                normal = up;
            }

            foot.Position = target;
            foot.Normal = normal;
            foot.Swinging = false;
        }

        /// <summary>How far the body has yawed since this foot was planted, degrees.</summary>
        private static float PlantYaw(in Foot foot, Vector3 facing, Vector3 up)
        {
            Vector3 was = Vector3.ProjectOnPlane(foot.PlantFacing, up);
            Vector3 now = Vector3.ProjectOnPlane(facing, up);
            if (was.sqrMagnitude < 1e-8f || now.sqrMagnitude < 1e-8f)
            {
                return 0f;
            }

            return Vector3.Angle(was, now);
        }

        /// <summary>
        /// Yaw a plant may grow stale by before it is re-planted out of turn. Derived, not typed:
        /// the arc a hip anchor sweeps at the stance radius is capped at half a step interval —
        /// the same distance budget an ordinary step spends — so the geometric error a turn can
        /// build in a planted foot is bounded by the same number everything else is. 28.9 degrees
        /// on this rig.
        ///
        /// Without this, only DISTANCE fed the re-plant trigger: at 220 deg/s the body rotated 57
        /// degrees between turn-fed steps, the hip anchor swung 0.15 m away from its planted foot,
        /// and the leg was quietly straightened past ReachLimit — read on the bench as the
        /// character starting to topple whenever a turn was held.
        /// </summary>
        private static float MaxPlantYawDegrees(RigMetrics metrics, float stepInterval)
        {
            float radius = Mathf.Max(metrics.StanceWidth * 0.5f, 1e-4f);
            float half = Mathf.Clamp(stepInterval * 0.25f / radius, 0f, 1f);
            return 2f * Mathf.Asin(half) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Hangs both feet in the rest stance under the body, leaving the gait state alone.
        ///
        /// The airborne case. <see cref="Tick"/> cannot run up there — a foot has nothing to be
        /// planted on — but the world targets the last grounded frame left behind are what the
        /// pelvis is hung off, and holding them pins the whole skeleton to the take-off floor for
        /// the length of the flight. <see cref="RestStance"/> carries the arithmetic of that
        /// cancellation; it is exact, so nothing that inspects the pelvis <em>offset</em> can see it.
        ///
        /// Deliberately not <see cref="Reset"/>, and the difference is what it leaves alone: the
        /// accumulator, the alternation and the step index all survive, so a jump does not re-phase
        /// the walk and the first step after landing carries on from the last one before take-off.
        /// A swing in progress is ended rather than continued — its target is a spot on a floor the
        /// character is no longer standing on.
        ///
        /// This is not the airborne leg shaping. design/12's <c>tuck</c> and <c>reach</c> drive the
        /// legs off the vertical speed and are a separate job; this is the neutral pose that keeps
        /// the mesh on its collider until they land.
        ///
        /// Private, and reached only through <see cref="Step"/>. Called on the raw grounded flag it
        /// destroys a plant on every one-frame contact dropout — see <see cref="Step"/>'s
        /// <c>contactGrace</c> — and leaves the touchdown error behind with nothing to correct it.
        /// </summary>
        private void Hang(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float stepInterval, RigMetrics metrics)
        {
            Vector3 leftFoot, rightFoot;
            PlaceStance(hipsGround, facing, up, stepInterval, metrics, out leftFoot, out rightFoot);

            left.Position = leftFoot;
            left.Normal = up;
            left.Swinging = false;
            left.PlantFacing = facing;
            right.Position = rightFoot;
            right.Normal = up;
            right.Swinging = false;
            right.PlantFacing = facing;
        }

        /// <param name="probeHeight">Height the ground probe starts above the desired spot, in
        /// metres — already through <see cref="ProbeHeight"/>, which is where the serialized factor
        /// and the floor the geometry imposes are reconciled.</param>
        /// <param name="maxDropFactor">Spec 12's <c>maxDrop = maxDropFactor x LegLength</c>. Bounded
        /// here by what the leg can actually span — see <see cref="StepDownBudget"/>; the factor
        /// sets the appetite, the chain sets the limit.</param>
        /// <param name="hipsDescentFactor">The descent limit the hips solver is given
        /// (<c>HipsHeight.Solve</c>'s <c>maxDrop</c>, a factor of a rig length). The planner needs
        /// it because a step down is only reachable to the extent the pelvis can follow the foot
        /// into it; pass the two different numbers and the planner commits to holes the hips refuse
        /// to descend into.</param>
        /// <remarks>
        /// The grounded frame only, and private for the same reason <see cref="Hang"/> is: run
        /// unconditionally it ticks a gait against ground that is not there, and run on the raw
        /// grounded flag it inherits whatever the last airborne frame left behind. <see cref="Step"/>
        /// is the entry point.
        /// </remarks>
        private void Tick(
            float deltaTime,
            Vector3 hipsGround,
            Vector3 facing,
            Vector3 travel,
            Vector3 up,
            float horizontalDisplacement,
            float yawRate,
            float strideLength,
            float arcHeight,
            float swingDuty,
            float swingCeiling,
            float maxSlopeDegrees,
            float probeHeight,
            float maxDropFactor,
            float hipsDescentFactor,
            float contactGrace,
            RigMetrics metrics,
            WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            stepped = false;

            Vector3 bodyRight = Vector3.Cross(up, facing).normalized;
            float sideSpeed = Vector3.Dot(travel, bodyRight);
            bool lateral = LateralWeight > .5f && Mathf.Abs(sideSpeed) > .01f;
            int direction = lateral ? (sideSpeed > 0f ? 1 : -1) : 0;
            if (direction != lateralDirection && !left.Swinging && !right.Swinging)
            {
                // Open a side step with the leading foot; never reorder a swing already in flight.
                if (direction != 0) nextIsLeft = direction < 0;
                lateralDirection = direction;
            }

            // Turning on the spot moves each foot along an arc of radius stanceWidth/2, so it feeds
            // the same accumulator and the character shuffles round instead of pivoting rigidly.
            // StridePhase.StepDistance owns that sum rather than the expression living here,
            // because the swing duration below has to be solved against the very same number: it
            // is the rate the accumulator actually fills at, not the body's linear speed.
            float stepDistance = StridePhase.StepDistance(
                horizontalDisplacement, yawRate, metrics.StanceWidth, deltaTime);

            // The rate is capped at one step interval per frame, which is exactly what
            // StridePhase.Advance is willing to believe: its modulo drops whole intervals beyond
            // the first, so no frame can ever spend more than one. Feed the raw distance through
            // instead and a single displaced frame — a hitch, a teleport, the netcode correction
            // Advance's own comment names — reports a rate of tens of metres per second, which
            // collapses SwingTiming's gap to nothing and hands StartSwing a duration on the 1 ms
            // floor: the foot then crosses its whole arc in one frame and reads as a teleport.
            float nominalInterval = StridePhase.StepInterval(strideLength);
            float rateDistance = nominalInterval > 0f
                ? Mathf.Min(stepDistance, nominalInterval)
                : stepDistance;
            float distanceRate = deltaTime > 1e-6f ? rateDistance / deltaTime : 0f;

            // A foot is only ever re-planted by the strictly-alternating trigger, so nothing in the
            // gait notices a foot that has stopped being reachable without the body having walked
            // there: a respawn, a teleport, the replicated position snapping on a netcode
            // correction, the CharacterController taking a whole step tread in one Move, or simply
            // the first stride out of a square stance, where the second foot waits two intervals for
            // its turn and spends the last of them a full stride behind the hips. Advance fires at
            // most one step per frame, so the far foot would stay stranded at the old location until
            // another interval of travel accumulated — forever if the character then stands still —
            // with TwoBoneIk straightening that leg across the whole displacement and nothing logged.
            Vector3 stance = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f);
            Vector3 leftHip = hipsGround - stance;
            Vector3 rightHip = hipsGround + stance;

            // The same horizontal budget HipsSolver reserves the envelope for: the longer side's
            // step interval with the pelvis sway folded in. It has to be the same number, because
            // the joint height predicted below is an estimate of the one that solver will produce —
            // guess low here and the test re-plants during ordinary gait, guess high and it never
            // fires.
            //
            // An estimate and not an identity, and the difference is why OutOfReach is thresholded
            // at the whole LegChain rather than at ReachLimit. HipsSolver also spends a reach margin
            // on the excursion of the UpperLeg joints its own rotation swings (0.0434 m of pelvis at
            // 25 degrees of yaw lag), rides the bob down by up to the envelope's own step headroom,
            // and carries a landing squat, none of which is modelled here. Those all move the pelvis
            // DOWN, so they cannot make a foot this test cleared unreachable; the
            // one term that used to move it the other way — reading a swinging foot from SwingTo
            // where the solver is handed Position — is gone, see CeilingFor.
            // The larger of the two stance extremes the biased plant produces: PlantBias of the
            // stride ahead at landing, the remaining fraction trailing at lift-off. Symmetric
            // (bias 0.5) both are half a stride and this reduces to the old StepInterval; biased
            // back the TRAILING side is the designed maximum, and sizing the reach estimate off
            // the plant side alone would false-strand the foot at the tail of every stance.
            float maxScale = Mathf.Max(Mathf.Max(wrongness.LeftStrideScale, wrongness.RightStrideScale), 0f);
            float bias = Mathf.Clamp(PlantBias, 0.1f, 0.9f);

            // Plus the crossing gate's own allowance. The gate defers a lift until the torso has
            // crossed the support, and the deferral is bounded by how far ahead the support can
            // still be when the trigger falls due: the plant offset minus however much of the
            // interval the swing's lead has not already consumed. While deferred, the TRAILING
            // foot keeps drifting — size the reach estimate without that allowance and OutOfReach
            // strands it mid-defer, re-planting it through the out-of-turn path that the gate
            // cannot see. That was measured, not feared: every left lift fired the strand path
            // with the support still 7-10 cm ahead.
            float gateAllowance = Mathf.Max(
                0f,
                strideLength * maxScale * bias
                + StridePhase.StepInterval(strideLength * maxScale) * (Mathf.Clamp01(swingDuty) - 1f))
                + Mathf.Max(CrossMargin, 0f);

            float designedForeAft = strideLength * maxScale * Mathf.Max(bias, 1f - bias) + gateAllowance;
            float designedSway = metrics.Scaled(Mathf.Abs(wrongness.LateralSwayFactor));
            float designedHorizontal = Mathf.Sqrt(
                designedForeAft * designedForeAft + designedSway * designedSway);
            float lowestJoint = LowestJointHeight(
                left, leftHip, right, rightHip, up, designedHorizontal,
                metrics.Scaled(Mathf.Max(hipsDescentFactor, 0f)), metrics);

            // Whether the feet are still standing on the surface the body is standing on. This is
            // the half OutOfReach structurally cannot answer, and it is not a reach question at
            // all: HipsHeight.Solve hangs the pelvis off the feet, so a foot the body has stepped
            // up off drags the UpperLeg joint down with it and stays comfortably inside the chain
            // at any depth — the pose is legal, the mesh is simply no longer on its collider, and
            // the gait re-plants on distance travelled so standing still leaves it there forever.
            // Judged as a drift off each foot's own surface plane and taken as the nearer of the
            // two, so a foot legitimately down a hole — the step-down the planner deliberately
            // commits to — does not read as one. See PlantDrift.
            // Debounced, not instantaneous. Crossing rubble the capsule rides up and down edges
            // and the body's ground plane flickers between levels; judged per frame that read as
            // "the feet left the surface" for EVERY frame of the traversal, and the Reset branch
            // below re-planted the stance under the hips each one — feet glued to a gliding body
            // for the whole obstacle, 169 consecutive frames on the bench's rubble heap. A real
            // departure (stepped up a ledge and left the feet behind) HOLDS its drift; an edge
            // flicker does not. A sixth of a second of sustained drift fires one honest Reset
            // per level change instead of a storm.
            float drift = PlantDrift(hipsGround, up, metrics);
            stalePlantSeconds = drift > Mathf.Max(contactGrace, 0f)
                ? stalePlantSeconds + deltaTime
                : 0f;
            bool stalePlant = stalePlantSeconds > 0.15f;

            // OutOfReach judges PLANTED feet only. A swinging foot's position is transient by
            // definition — mid-arc it is raised by the arc height and, in a turn, on its way to a
            // target whose anchor has rotated since the trigger; measured against the current hip
            // it reads as stranded exactly at the apex. With both feet airborne at once (a fast
            // turn replants them back to back) both then read stranded on the same frame and the
            // discontinuity branch below fires Reset mid-turn, re-phasing the gait every landing.
            // A swing's staleness is bounded by SwingTiming — it lands within its own step gap —
            // and the landing stamps a fresh PlantFacing, so the planted checks catch up there.
            // stalePlant stays unconditional: a real discontinuity strands a swing too.
            bool leftStranded = stalePlant
                || (!left.Swinging && OutOfReach(left, leftHip, up, metrics, lowestJoint));
            bool rightStranded = stalePlant
                || (!right.Swinging && OutOfReach(right, rightHip, up, metrics, lowestJoint));

            // A plant grows stale with yaw as well as with distance: the foot is fixed in the
            // world while the hip anchor rotates away from it. One foot per frame, worst first —
            // both at once would fall into the Reset branch below and re-phase the whole gait on
            // every held turn, which is the exact cost Reset's own doc warns about.
            float maxPlantYaw = MaxPlantYawDegrees(metrics, nominalInterval);
            float leftYaw = left.Swinging ? 0f : PlantYaw(left, facing, up);
            float rightYaw = right.Swinging ? 0f : PlantYaw(right, facing, up);

            // A plant also grows stale when the body STOPS short of where the step was aimed. The
            // target leads the body by a swing's worth of travel, so a wall, a rubble box or a
            // ledge that halts the capsule mid-swing leaves the landed foot the whole lead ahead
            // of a body that will never arrive — 0.35 m on the bench, photographed by the tester.
            // Nothing else can catch it: displacement is zero so no trigger ever fires again, and
            // OutOfReach stays silent because the pelvis politely sinks after the far foot.
            // Standing, a planted foot that sits outside its own designed fore-aft budget is
            // corrected; the correction step plants under the hip (travelling is false), which is
            // also just what a body that stopped does — it gathers its feet.
            bool standing = horizontalDisplacement <= 1e-5f && Mathf.Abs(yawRate) < 1e-3f;
            float leftOver = 0f, rightOver = 0f;
            if (standing)
            {
                float budget = designedForeAft + metrics.AnkleHeight;
                if (!left.Swinging)
                {
                    leftOver = Mathf.Abs(Vector3.Dot(left.Position - leftHip, facing.normalized)) - budget;
                }

                if (!right.Swinging)
                {
                    rightOver = Mathf.Abs(Vector3.Dot(right.Position - rightHip, facing.normalized)) - budget;
                }
            }

            // One correction per frame, worst first, yaw and stop-short judged together — both at
            // once would fall into the Reset branch below and re-phase the gait on every held turn.
            float leftScore = Mathf.Max(leftYaw - maxPlantYaw, leftOver > 0f ? leftOver * 100f : float.NegativeInfinity);
            float rightScore = Mathf.Max(rightYaw - maxPlantYaw, rightOver > 0f ? rightOver * 100f : float.NegativeInfinity);
            bool leftPoseStale = leftScore > 0f;
            bool rightPoseStale = rightScore > 0f;
            if (leftPoseStale && rightPoseStale)
            {
                if (leftScore >= rightScore) { rightPoseStale = false; } else { leftPoseStale = false; }
            }

            leftStranded |= leftPoseStale;
            rightStranded |= rightPoseStale;

            if (leftStranded && rightStranded)
            {
                // Both at once is not a gait failure, it is a discontinuity: the body is somewhere
                // the feet never walked to. Plant both under it rather than swinging them across
                // the gap, and drop this frame's displacement on the floor — it is the jump itself,
                // and spending it would fire a step out of the freshly planted stance.
                Reset(
                    hipsGround, facing, up,
                    StridePhase.StepInterval(SteppingStride(strideLength, wrongness, true)),
                    metrics);

                // Probed, not left on the body's own plane. Reset places the stance flat with
                // normal = up, which on a ramp buries the uphill foot in the incline — the
                // "стопа проваливается в текстуры при наклоне" the tester saw, because the
                // discontinuity branch is exactly what fires while walking a slope the gait
                // cannot hold. Land re-plants the same stance through the ground probe.
                Land(hipsGround, facing, up,
                     StridePhase.StepInterval(SteppingStride(strideLength, wrongness, true)),
                     maxSlopeDegrees, probeHeight, maxDropFactor, hipsDescentFactor,
                     metrics, probe);
                stepped = true;
                return;
            }

            if ((leftStranded && !left.Swinging) || (rightStranded && !right.Swinging))
            {
                // One foot only: re-plant it out of turn. BeginStep leaves the other foot next, so
                // the alternation resumes from the corrected stance.
                //
                // Never onto a foot that is already swinging, exactly as the ordinary trigger below
                // refuses — and the reason bites harder here. That trigger fires on distance and so
                // at most once per step interval; this one fires on a verdict that can hold for
                // every frame of the other foot's swing, and StartSwing rewinds SwingProgress to
                // zero. The foot would then never land: about fifteen frames of re-probing at 60
                // fps and walking pace, with stepIndex — and through it GaitPhase, the pelvis bob
                // and the lateral sway — incrementing once per frame, Stepped forced true so the
                // 12 fps pose grid holds nothing, and FootTarget.Resolve raycasting every frame.
                // A stale swing target costs at most the rest of that swing; this costs the gait.
                BeginStep(leftStranded && !left.Swinging,
                          hipsGround, facing, travel, horizontalDisplacement > 1e-5f,
                          up, strideLength, distanceRate, arcHeight,
                          swingDuty, swingCeiling, maxSlopeDegrees, probeHeight, maxDropFactor,
                          hipsDescentFactor, metrics, wrongness, probe);
                stepped = true;
            }

            // The trigger distance comes from the same scaled stride the placement does. Scale only
            // the placement — as this file did — and the two disagree: a foot planted at
            // +S*scale/2 still holds for one unscaled stride of travel and lifts at S*scale/2 - S,
            // so at LeftStrideScale 0.75 the left foot ends up 0.625 strides behind the hips
            // against a reach budget of half a stride, i.e. outside RigMetrics.ReachLimit with
            // TwoBoneIk quietly straightening. Scaled here as well, the excursion runs from
            // +S*sL/2 to -S*sR/2 and its peak is StepInterval(strideLength * max(sL, sR)) — which
            // is the offset the hips height has to be solved for.
            float steppingStride = SteppingStride(strideLength, wrongness, nextIsLeft);
            stepInterval = StridePhase.StepInterval(steppingStride);

            bool step;
            float advanced = StridePhase.Advance(strideAccum, stepDistance, stepInterval, out step);

            // Only the foot that is about to step matters. Refuse on either foot — as this did —
            // and any swingDuty above 1 defers every trigger until the other foot lands, which
            // stretches the cadence to duty*gap, leaves each stance foot planted for duty strides
            // of body travel (0.327 m behind the hips at duty 1.4, against a 0.1817 m budget), and
            // makes the flight phase unreachable at every setting. SwingTiming.MaxDuty is
            // GapsPerSwing * GapSafety = 1.96 precisely so both feet can be off the ground at once
            // — spec 12: "выше порога бега обе ноги могут быть в воздухе одновременно".
            bool defer = false;
            if (step && (nextIsLeft ? left.Swinging : right.Swinging))
            {
                // Should not happen: SwingTiming.Duration bounds the swing by this foot's own next
                // trigger, which is two gaps away. If it ever does, keep the distance banked rather
                // than spending it on a step that cannot be taken.
                defer = true;
            }

            if (step && !defer && travel.sqrMagnitude > 1e-6f)
            {
                // The trailing foot does not lift until the torso has CROSSED the support. The
                // distance trigger knows how far the body walked, not where it is relative to the
                // planted foot — and with the plant landing ahead of the body, the raw cadence
                // lifts the trailing foot while the support is still centimetres in front of the
                // torso, which reads as the character changing feet before it has anything to
                // stand over. Bank the distance and fire on the first frame the support's
                // fore-aft offset goes non-positive; walking steadily that is a few centimetres
                // of travel, so the cadence barely notices.
                Foot support = nextIsLeft ? right : left;
                if (support.Swinging)
                {
                    // A support still in the air cannot be stood over. Wait for it to land —
                    // SwingTiming bounds that wait to a fraction of the gap, so no deadlock.
                    defer = true;
                }
                else if (!lateral)
                {
                    float supportAhead = Vector3.Dot(
                        Vector3.ProjectOnPlane(support.Position - hipsGround, up),
                        travel.normalized);
                    // Lift only once the support is CrossMargin behind the torso, not merely
                    // level with it — the extra hold is what makes the trailing foot drag.
                    defer = supportAhead > -Mathf.Max(CrossMargin, 0f);
                }

                // The splits catch. The gate's wait is paid for by the trailing foot drifting
                // further back, and through a deceleration the support crosses slowly while the
                // trail keeps growing — the tester photographed a near-splits with the pelvis
                // sunk between the spread feet. Past the designed fore-aft budget the aesthetic
                // yields to survival: the step fires now, gate or no gate.
                if (defer)
                {
                    Foot stepping = nextIsLeft ? left : right;
                    float trail = -Vector3.Dot(
                        Vector3.ProjectOnPlane(stepping.Position - hipsGround, up),
                        travel.normalized);
                    if (!stepping.Swinging && trail > designedForeAft)
                    {
                        defer = false;
                    }
                }
            }

            if (defer)
            {
                strideAccum = Mathf.Min(advanced + stepInterval, stepInterval * 2f);
                step = false;
            }
            else
            {
                strideAccum = advanced;
            }

            if (step)
            {
                BeginStep(nextIsLeft, hipsGround, facing, travel, horizontalDisplacement > 1e-5f,
                          up, strideLength, distanceRate, arcHeight,
                          swingDuty, swingCeiling, maxSlopeDegrees, probeHeight, maxDropFactor,
                          hipsDescentFactor, metrics, wrongness, probe);
                stepped = true;
            }

            bool leftWasSwinging = left.Swinging;
            bool rightWasSwinging = right.Swinging;
            stepped |= AdvanceSwing(ref left, deltaTime, arcHeight * wrongness.LeftArcScale);
            stepped |= AdvanceSwing(ref right, deltaTime, arcHeight * wrongness.RightArcScale);

            // The plant's facing is stamped at LANDING, not at the trigger. A real foot lands
            // aligned with the body it lands under; stamped at the trigger it lands already
            // carrying every degree the body yawed during the swing — 46 at the bench's turn
            // speed — so the yaw-staleness test above fired the frame after every landing and the
            // feet churned instead of stepping round.
            if (leftWasSwinging && !left.Swinging)
            {
                left.PlantFacing = facing;
            }

            if (rightWasSwinging && !right.Swinging)
            {
                right.PlantFacing = facing;
            }
        }

        private void BeginStep(
            bool forLeft, Vector3 hipsGround, Vector3 facing, Vector3 travel, bool travelling,
            Vector3 up, float strideLength,
            float distanceRate, float arcHeight, float swingDuty, float swingCeiling,
            float maxSlopeDegrees, float probeHeight, float maxDropFactor,
            float hipsDescentFactor, RigMetrics metrics, WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            float sideSign = forLeft ? -1f : 1f;
            // One number for this step: the placement below and the trigger interval in Tick both
            // read it, so the plant offset and the distance the foot then holds for stay in step.
            float stride = SteppingStride(strideLength, wrongness, forLeft);

            // Where in the stride the foot lands, as a fraction. 0.5 is symmetric — land half a
            // stride ahead, lift half behind. A walk does not look like that: on this rig the
            // symmetric plant put the leading leg a quarter-metre out front, nearly horizontal on
            // a 0.52 m leg, and the tester called it out from one screenshot. Biased below 0.5
            // the foot lands closer under the body and spends more of its stance trailing —
            // which on a shuffling corpse is the right side to spend it on.
            float plantAhead = stride * Mathf.Clamp(PlantBias, 0.1f, 0.9f);
            Vector3 side = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f * sideSign);

            // The spot under this foot's own hip, and the anchor both the retreat and the give-up
            // exit are measured from. Only the fore-aft term is the step's to give up: hand Resolve
            // the centre line instead and a lip walks the foot sideways under the pelvis as well as
            // back, then plants it there outright — see FootTarget.Resolve's footAnchor for what
            // two consecutive misses then cost.
            Vector3 anchor = hipsGround + side;

            // The step goes where the BODY is going, not where it is looking. Placing it along
            // facing instead — as this file did — plants every foot in front while walking
            // backwards, so the feet are left further ahead each step until they leave the reach
            // envelope and drag. The stance offset above still comes from facing, because which
            // side a foot belongs on is a property of the body, not of the direction of travel.
            //
            // travel is zero when standing or turning on the spot, and facing is the right answer
            // there: a turn-in-place step should land where the body will be pointing.
            Vector3 stepDirection = travel.sqrMagnitude > 1e-6f ? travel.normalized : facing.normalized;

            // Solved against the mean of the two feet's intervals, not this foot's own. The budget
            // SwingTiming spends is GapsPerSwing gaps — the other foot's step plus this one's — and
            // with the two scaled differently that sum is 2 * mean, so the mean is the number that
            // makes the bound exact. Pass the long foot's own interval and its swing may outlast
            // its next trigger at the top of the duty range.
            float interval = StridePhase.StepInterval(MeanStride(strideLength, wrongness));
            // Jitter is not applied on top of the duration — SwingTiming.Duration reserves its room
            // inside the gap budget and returns the jittered number, because a multiplier applied
            // afterwards would breach both the budget and the ceiling.
            float duration = SwingTiming.Duration(
                interval, distanceRate, swingDuty, swingCeiling, wrongness.TimingJitter, stepIndex);

            // The target is where the foot LANDS, not where it lifts off — so it is measured from
            // where the body will be at touchdown, one swing from now, not from where it is at the
            // trigger. Anchor it to the trigger-time body — as this file did — and the body walks
            // most of plantAhead during the swing: the foot lands nearly under the hip, then holds
            // for a full stride of travel and peaks 1.5 intervals trailing instead of half — which
            // walking backwards reads as the feet parked 0.3 m in FRONT of the character.
            Vector3 lead = travel * duration;

            // The fore-aft plant offset exists to serve TRAVEL, so a step taken while not
            // travelling — a turn in place, a yaw-staleness correction — lands at the rotated rest
            // stance under its own hip, with no offset at all. Keep the offset there and every
            // turn step marches the stance plantAhead forward along the current facing: seven
            // replants of a held turn spiral both feet out of reach, and the both-stranded branch
            // answers that with Reset, re-phasing the gait mid-turn.
            //
            // Travelling is judged by the DISPLACEMENT the trigger actually accrued, not by the
            // travel vector: the vector is an optional refinement (callers that only report a
            // scalar displacement still get the fore-aft plant along facing), while a zero
            // displacement is definitive — whatever fed the accumulator was yaw.
            Vector3 desired = anchor + lead + stepDirection * (travelling ? plantAhead : 0f);
            Vector3 fallback = anchor + lead;
            float lateralBlend = travelling ? Mathf.Clamp01(LateralWeight) : 0f;
            if (lateralBlend > 0f && Mathf.Abs(Vector3.Dot(stepDirection, Vector3.Cross(up, facing))) > .01f)
            {
                Vector3 bodyRight = Vector3.Cross(up, facing).normalized;
                Foot support = forLeft ? right : left;
                bool leading = Vector3.Dot(travel, bodyRight) * sideSign > 0f;
                float supportSide = Vector3.Dot(support.Position, bodyRight);
                float gap = Mathf.Max(metrics.StanceWidth * .65f, .01f);
                // The following foot gathers behind the leading plant instead of aiming another
                // full travel lead beyond it. Only lateral placement changes; ground probes still
                // choose the surface and the same swing arc moves the foot there.
                float desiredSide = leading ? Vector3.Dot(desired, bodyRight)
                    : supportSide + sideSign * metrics.StanceWidth;
                desiredSide = sideSign < 0f ? Mathf.Min(desiredSide, supportSide - gap)
                    : Mathf.Max(desiredSide, supportSide + gap);
                float fallbackSide = Vector3.Dot(fallback, bodyRight);
                fallbackSide = sideSign < 0f ? Mathf.Min(fallbackSide, supportSide - gap)
                    : Mathf.Max(fallbackSide, supportSide + gap);
                desired += bodyRight * ((desiredSide - Vector3.Dot(desired, bodyRight)) * lateralBlend);
                fallback += bodyRight * ((fallbackSide - Vector3.Dot(fallback, bodyRight)) * lateralBlend);
            }

            Vector3 target, normal;
            int attempts;
            FootTarget.Resolve(
                desired, fallback, up,
                probeHeight,
                StepDownBudget(metrics, maxDropFactor, hipsDescentFactor),
                maxSlopeDegrees, metrics.AnkleHeight,
                probe, out target, out normal, out attempts);

            if (forLeft)
            {
                StartSwing(ref left, target, normal, duration, facing);
            }
            else
            {
                StartSwing(ref right, target, normal, duration, facing);
            }

            nextIsLeft = !forLeft;
            lastStepWasLeft = forLeft;
            stepIndex++;
        }

        /// <summary>
        /// The stride one particular foot steps at: the tuned stride skewed by that side's
        /// WrongnessProfile scale. Both the placement and the trigger interval go through here so
        /// they cannot drift apart.
        /// </summary>
        private static float SteppingStride(float strideLength, WrongnessProfile wrongness, bool forLeft)
        {
            float scale = forLeft ? wrongness.LeftStrideScale : wrongness.RightStrideScale;
            return strideLength * Mathf.Max(scale, 0f);
        }

        /// <summary>Mean of the two feet's strides — one full gait cycle is exactly twice this.</summary>
        private static float MeanStride(float strideLength, WrongnessProfile wrongness)
        {
            return 0.5f * (SteppingStride(strideLength, wrongness, true)
                           + SteppingStride(strideLength, wrongness, false));
        }

        /// <summary>
        /// Height the ground probe starts above the desired spot.
        ///
        /// <paramref name="probeHeightFactor"/> is spec 12's <c>probeHeight = 0.5 x LegLength</c>,
        /// and like <see cref="StepDownBudget"/>'s <c>maxDropFactor</c> it is an appetite: the
        /// serialized factor may ask for a taller probe than the geometry needs, never for a
        /// shorter one.
        ///
        /// <em>What it has to clear, and why a short probe does not simply miss.</em>
        /// <see cref="FootTarget.Resolve"/> starts its ray at <c>desired + up * probeHeight</c>,
        /// and <c>desired</c> sits on the plane the <em>body</em> is standing on — so the probe has
        /// to reach above anything the foot is being asked to step onto. <c>Physics.Raycast</c>
        /// does not report a collider the ray starts inside, and a stair riser is a solid box on a
        /// floor: begin inside it and the riser is not reported, the ray carries straight on
        /// through and comes back with the <em>floor the riser stands on</em>. That is a hit, at a
        /// height 0.35 m wrong, and Resolve accepts it — the foot is planted inside the step. The
        /// retreat cannot save it either, because it shortens the horizontal and never the
        /// vertical: every one of the three attempts stays on the riser's footprint whenever the
        /// body is within <c>0.5625 * StepInterval</c> = 0.1022 m of it.
        ///
        /// Spec 12's 0.5 is <c>Scaled(0.5) = 0.2596</c> m here, which is below the top of every
        /// riser on the bench — <c>Step_0.35m</c>, <c>Step_0.50m</c>, <c>Step_0.70m</c>, the tallest
        /// of them <c>1.35 x LegLength</c> — so C_Steps is unclimbable in its entirety. It is on the
        /// limit for <c>D_Slopes</c> too, and by coincidence almost exactly: a stride up the 55
        /// degree ground the planner accepts rises <c>StepInterval * tan(55) = 0.2595</c> m, i.e.
        /// the origin lands <em>on</em> the surface rather than above it. The number came out of
        /// spec 12's parameter table, where it is a human figure like the 5–8 cm of pelvic sway the
        /// same table walks back.
        ///
        /// <em>The floor.</em> The top of the reach envelope: the highest a foot target can sit
        /// above the body's ground plane and still be within <see cref="RigMetrics.ReachLimit"/> of
        /// the <c>UpperLeg</c> joint, with the joint at <see cref="RigMetrics.IkRootHeight"/> — the
        /// rest pose, and the highest the pelvis ever stands, the same ceiling
        /// <see cref="OutOfReach"/> measures against. Above it no plant could have been reached
        /// anyway; below it the probe must be able to see. 0.9382 m on this rig, which clears the
        /// tallest bench riser by 0.238 m and the steepest legal stride by 0.679 m, and it is
        /// derived rather than typed, so a rig swap carries it.
        ///
        /// Raising the origin does not lengthen the reach downwards: Resolve casts
        /// <c>probeHeight + maxDrop</c>, so the ray still ends exactly <c>maxDrop</c> below the
        /// desired spot whatever this returns. Nor can it pick up geometry the body is not already
        /// touching — the probe column stands at most
        /// <c>sqrt(StepInterval² + (StanceWidth/2)²) = 0.257</c> m off the body's own axis, about a
        /// capsule radius, so a surface whose top is inside this height and inside that radius is
        /// one the capsule is itself standing on or blocked by.
        /// </summary>
        private static float ProbeHeight(
            RigMetrics metrics, float strideLength, float probeHeightFactor)
        {
            float appetite = metrics.Scaled(Mathf.Max(probeHeightFactor, 0f));
            float envelopeTop = metrics.IkRootHeight
                                + metrics.ReachSpan(
                                    StridePhase.StepInterval(Mathf.Max(strideLength, 0f)));

            return Mathf.Max(appetite, envelopeTop);
        }

        /// <summary>
        /// Deepest a step down may be committed to, below the ground plane under the body.
        ///
        /// This is a reach bound, not a leg-length one. <see cref="FootTarget.Resolve"/> retries on
        /// a miss or on too steep a surface, never on "too far to reach", and its pull-back shortens
        /// the horizontal distance rather than the vertical — so whatever is passed as its
        /// <c>maxDrop</c> is accepted and stepped onto. <c>metrics.Scaled(1f)</c>, i.e.
        /// <see cref="RigMetrics.LegLength"/>, is the one quantity that struct singles out as
        /// neither the bone chain nor what IK can span: it is 0.5191 against a
        /// <see cref="RigMetrics.ReachLimit"/> of 0.4540, of which the flat-ground pose is already
        /// spending 0.4161 vertically.
        ///
        /// Exactly one thing pays for a drop: the pelvis descending after the foot, which
        /// <c>HipsHeight.Solve</c> does one-for-one with the lower foot up to its own limit. The
        /// serialized factor may ask for less but never for more.
        ///
        /// The leg's own headroom at the plant offset, <c>ReachLimit - span</c>, looks like spare
        /// capacity to add on top and is not: <c>span</c> is <see cref="RigMetrics.ReachSpan"/>, the
        /// most vertical the chain has AT that horizontal offset, and the flat pose already stands
        /// on all of it — <see cref="RigMetrics.HipsHeightForReach"/> is defined as exactly that
        /// height. Counting it twice gave <c>(ReachLimit - span) + Scaled(0.4) = 0.2456</c> here,
        /// and a foot committed to the full 0.2456 sits 0.4890 from its joint against a ReachLimit
        /// of 0.4540 — 7.7% over, the foot 2.6 cm off target with the knee clamped straight.
        ///
        /// The arithmetic that makes the answer exact: with the foot <c>d</c> below the plane the
        /// pelvis descends <c>min(d, maxDrop)</c>, so the chain is asked for
        /// <c>span - min(d, maxDrop) + d</c> vertically — equal to <c>span</c> while
        /// <c>d &lt;= maxDrop</c> and over it by the difference beyond. Independent of
        /// <c>plantAhead</c>, which is why it is no longer a parameter: the horizontal offset moves
        /// both the flat pose and the dropped one by the same amount and cancels.
        /// </summary>
        private static float StepDownBudget(
            RigMetrics metrics, float maxDropFactor, float hipsDescentFactor)
        {
            return Mathf.Clamp(
                metrics.Scaled(maxDropFactor),
                0f,
                metrics.Scaled(Mathf.Max(hipsDescentFactor, 0f)));
        }

        /// <summary>
        /// Whether a foot's world target has stopped being reachable from the body's current
        /// position — the test the gait never makes on its own, because the alternating trigger
        /// re-plants on distance travelled and a discontinuity travels no distance.
        ///
        /// The test is against the segment the joint can occupy, from
        /// <paramref name="lowestJointHeight"/> up to <see cref="RigMetrics.IkRootHeight"/> — the
        /// rest pose, and the highest the pelvis ever stands. A target further than the whole
        /// <see cref="RigMetrics.LegChain"/> from every point of that segment cannot be reached at
        /// any hips height in between.
        ///
        /// The floor is the half that was wrong, and it was wrong in one direction only. Clamping
        /// it to zero measures from the ground plane under the hip, where the joint can never be —
        /// <c>HipsHeight.Solve</c> floors it a whole <see cref="RigMetrics.ReachSpan"/> higher — so
        /// anything <em>below</em> the body was judged by its horizontal distance alone and never
        /// re-planted. Two cases on the bench, both silent: the CharacterController stepping up,
        /// where the capsule takes the whole 0.35 m of <c>Step_0.35m</c> in one Move while both feet
        /// stay on the floor below (measured from the plane that reads as 0.3418, inside a limit of
        /// 0.4540), and the first stride out of <see cref="Reset"/> or <see cref="Land"/>, where the
        /// stance is square and the second foot waits two whole intervals for its first trigger —
        /// 0.3634 m behind the hips, which is 0.5524 from the joint against the same limit.
        ///
        /// <c>LegChain</c> and not <c>ReachLimit</c> as the threshold. This is the emergency exit
        /// from the gait, not part of it, and the two are 0.0093 m apart on this rig: the ordinary
        /// stride is solved to sit exactly on ReachLimit at both ends of its excursion, and a step
        /// down committed to the full <see cref="StepDownBudget"/> lands exactly there too, so a
        /// test at ReachLimit is a coin toss on float noise at the two poses the gait visits most.
        /// Past the raw chain there is no pose at all, which is the claim worth acting on.
        ///
        /// A swinging foot is judged by <see cref="Foot.SwingTo"/>: its position is mid-arc and
        /// says nothing, while its destination is the commitment that may have gone stale.
        /// </summary>
        /// <param name="lowestJointHeight">Height above the body's ground plane below which the
        /// <c>UpperLeg</c> joint cannot go — see <see cref="LowestJointHeight"/>.</param>
        private static bool OutOfReach(
            in Foot foot, Vector3 hip, Vector3 up, RigMetrics metrics, float lowestJointHeight)
        {
            Vector3 anchor = foot.Swinging ? foot.SwingTo : foot.Position;
            float low = Mathf.Min(lowestJointHeight, metrics.IkRootHeight);
            float along = Mathf.Clamp(Vector3.Dot(anchor - hip, up), low, metrics.IkRootHeight);
            Vector3 nearest = hip + up * along;
            return (anchor - nearest).sqrMagnitude > metrics.LegChain * metrics.LegChain;
        }

        /// <summary>
        /// The lowest the <c>UpperLeg</c> joint can sit above the body's ground plane, which is what
        /// <see cref="OutOfReach"/> has to measure a stale foot from.
        ///
        /// Two bounds, and the binding one is whichever is higher, because they answer different
        /// questions:
        ///
        /// <list type="bullet">
        /// <item>The <em>feet</em> bound, which is <c>HipsHeight.Solve</c> run on the two ceilings
        /// and not merely the lower of them: the pelvis hangs off the lower ceiling but refuses to
        /// descend more than <paramref name="maxDrop"/> below the higher, and both halves show up
        /// here. On flat ground it is 0.4766, not 0 — miss it entirely and a foot square under the
        /// body but a full stride behind it reads as 0.4189 away instead of 0.5524. Miss only the
        /// descent limit and the same foot, one stride into a 20 degree climb, reads as 0.4622
        /// against a 0.4633 threshold while the pelvis the solver actually produces leaves it at
        /// 0.4704: 0.0164 outside ReachLimit, and never re-planted.</item>
        /// <item>The <em>body</em> bound, and it is a floor this class imposes rather than one
        /// <c>HipsHeight.Solve</c> enforces — that function's <paramref name="maxDrop"/> is measured
        /// from the higher foot's ceiling, so with both feet equally low it returns
        /// <c>footY + rest</c> and the pelvis follows them all the way down. This bound exists
        /// because a prediction that follows stale feet arbitrarily far concludes they are reachable
        /// on the strength of having already assumed the pelvis went to them, which is circular.
        /// It is a bound on the <em>prediction</em>, not a claim about the solver.
        ///
        /// It closes only the part of the blind spot past <paramref name="maxDrop"/>, and nothing
        /// about reach can close the rest: below the body a stale foot brings the joint down with
        /// it, so the pose stays geometrically legal at any depth. The ordinary tread and curb —
        /// the 0.15 to 0.22 m a <c>CharacterController</c> climbs without leaving the ground — sit
        /// entirely inside that remainder, and what sees them is <see cref="PlantDrift"/>, which
        /// asks whether the feet are on the body's surface at all rather than how far away they
        /// are.</item>
        /// </list>
        ///
        /// Each foot's own horizontal offset is what its span is measured at, and never less than
        /// the designed one: the offset sweeps the whole step interval while the foot is planted, so
        /// a ceiling read at mid-stance would be an over-estimate by the time the foot reaches the
        /// back of its stroke. Same rule, same reason, as <c>HipsSolver.RestHeightFor</c> — and it
        /// has to be the same rule, or this predicts a pelvis the solver does not produce.
        /// </summary>
        private static float LowestJointHeight(
            in Foot left, Vector3 leftHip, in Foot right, Vector3 rightHip, Vector3 up,
            float designedHorizontal, float maxDrop, RigMetrics metrics)
        {
            float bodyBound =
                metrics.AnkleHeight + metrics.ReachSpan(designedHorizontal) - Mathf.Max(maxDrop, 0f);

            // Through HipsHeight.Solve itself rather than an inlined min/max, so this prediction
            // cannot drift away from the pelvis it is predicting. The ceilings are already joint
            // heights, hence the zero rest heights.
            float feetBound = HipsHeight.Solve(
                CeilingFor(left, leftHip, up, designedHorizontal, metrics), 0f,
                CeilingFor(right, rightHip, up, designedHorizontal, metrics), 0f,
                Mathf.Max(maxDrop, 0f));

            return Mathf.Max(bodyBound, feetBound);
        }

        /// <summary>
        /// The joint height this one foot allows: its own height plus the vertical span the chain
        /// has left at its own horizontal offset.
        ///
        /// Measured from that leg's own hip and not from the body's centre line, so the half stance
        /// width both the joint and the foot target carry cancels instead of being charged as
        /// horizontal reach — 0.182 m of it on this rig, which would swallow the whole stride budget
        /// and predict a pelvis far below the one the solver produces.
        ///
        /// <em>A swinging foot is read from <see cref="Foot.Position"/>, mid-arc, and deliberately
        /// not from <see cref="Foot.SwingTo"/>.</em> This is a prediction of a pelvis, and the
        /// pelvis is produced by <c>HipsSolver.Solve</c> from <c>planner.Left.Position</c> and
        /// <c>planner.Right.Position</c> — <c>ProceduralRig.LateUpdate</c> hands it nothing else.
        /// The two only agree while the lower of the two ceilings wins, because both feet then have
        /// to be near the ground for it to bind; the moment <c>HipsHeight.Solve</c>'s descent limit
        /// binds instead, the pelvis is hung off the HIGHER ceiling and a swing target committed up
        /// a step or a ramp drags the predicted joint down by the whole difference. On a 0.25 m
        /// tread the destination reads 0.3105 above the body's plane where the foot mid-arc is at
        /// 0.29, which is 0.02 of predicted joint — enough to put a planted foot 0.4654 from it
        /// against a LegChain of 0.4633 while the solver's own pelvis leaves it at 0.4453, and the
        /// re-plant that answers it is fired on a pose nothing produces.
        ///
        /// <see cref="OutOfReach"/> keeps reading SwingTo, and that is not the same choice: it asks
        /// whether a foot's <em>commitment</em> has gone stale, where this asks where the pelvis is
        /// about to be.
        /// </summary>
        private static float CeilingFor(
            in Foot foot, Vector3 hip, Vector3 up, float designedHorizontal, RigMetrics metrics)
        {
            Vector3 offset = foot.Position - hip;
            float vertical = Vector3.Dot(offset, up);
            float horizontal = (offset - up * vertical).magnitude;
            return vertical + metrics.ReachSpan(Mathf.Max(horizontal, designedHorizontal));
        }

        private static void StartSwing(ref Foot foot, Vector3 target, Vector3 normal, float duration, Vector3 facing)
        {
            foot.SwingFrom = foot.Position;
            foot.SwingFromNormal = foot.Normal;
            foot.SwingTo = target;
            foot.SwingToNormal = normal;
            foot.SwingProgress = 0f;
            foot.SwingDuration = Mathf.Max(duration, 1e-3f);
            foot.Swinging = true;
            foot.PlantFacing = facing;
        }

        /// <summary>
        /// Returns true when the foot's rendered pose moved — a new swing cell or the landing —
        /// so Tick can publish it off the 12 fps grid the way it already does for a trigger.
        /// </summary>
        private bool AdvanceSwing(ref Foot foot, float deltaTime, float arcHeight)
        {
            if (!foot.Swinging)
            {
                return false;
            }

            float previous = foot.SwingProgress;
            foot.SwingProgress = Mathf.Clamp01(foot.SwingProgress + deltaTime / foot.SwingDuration);

            if (foot.SwingProgress >= 1f)
            {
                foot.Swinging = false;
                foot.Position = foot.SwingTo;
                foot.Normal = foot.SwingToNormal;
                return true;
            }

            // The swing renders on its own grid of SwingPoses cells, not on the pose clock's. At
            // the bench's cadence the whole swing fits in 1.6 cells of the 12 fps grid, so sampled
            // there the arc had one pose at most — the foot teleported from lift to plant. Cells
            // are a fraction of the swing, so the count survives any cadence.
            int cell = Mathf.Min((int)(foot.SwingProgress * SwingPoses), SwingPoses - 1);
            if (!ContinuousSwing && cell == (int)(previous * SwingPoses) && previous > 0f)
            {
                return false;   // still inside the cell the last published pose came from
            }

            float held = ContinuousSwing ? foot.SwingProgress : (float)cell / SwingPoses;

            // The lift axis is the surface the foot is travelling between, not world up. On a 50
            // degree ramp — the slope limit the planner itself passes to FootTarget — a world-up
            // lift gives only cos(50) = 64% of the arc as clearance perpendicular to the ground,
            // so the toe ploughs along the slope instead of clearing it.
            Vector3 liftAxis = Vector3.Slerp(foot.SwingFromNormal, foot.SwingToNormal, held);

            foot.Position = ContinuousSwing
                ? StepArc.SampleSmooth(foot.SwingFrom, foot.SwingTo, arcHeight, liftAxis, held)
                : StepArc.Sample(foot.SwingFrom, foot.SwingTo, arcHeight, liftAxis, held);
            foot.Normal = liftAxis;
            return true;
        }
    }
}
