using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Angular spring-dampers on the bones that are meant to lag: arms, head, chest. This is where
    /// the jump comes from — the pelvis accelerates upward, the pendulum falls behind, and the arms
    /// drop without one line of jump-specific code.
    ///
    /// Integration runs on a fixed 120 Hz substep, not Time.deltaTime. Integrating at the display
    /// rate makes the same stiffness feel different at 60 and 144 fps, which is only ever noticed
    /// on somebody else's monitor. The fixed substep is the whole of that guarantee: banked wall
    /// time drains in 1/120 s slices whenever <c>advance</c> allows, however often that is.
    ///
    /// <c>ProceduralRig</c> — the only runtime caller — passes <c>advance: true</c> every frame:
    /// gating the drain on the 12 fps pose clock made the sprung angles jump through ~7 substeps
    /// once per cell, and the upper body twitched at 12 Hz on top of a gait pump that was already
    /// evaluated per frame. Do not "restore" the tick there when chasing spring behaviour — the
    /// per-frame drain IS the intended smooth path, and the quantised look lives in the held foot
    /// targets, not in these springs.
    /// </summary>
    public class SpringChain
    {
        private const float SubstepHz = 120f;
        private const float Substep = 1f / SubstepHz;
        private const float MaxCatchUp = 0.25f;

        /// <summary>How close two quaternions must be before one is taken to be the other. Used
        /// only to recognise this chain's own untouched output; 0.99999 on |dot| is about a
        /// quarter of a degree, far below anything a clip would coincidentally land on.</summary>
        private const float SameRotationDot = 0.99999f;

        /// <summary>Below this a spring's response to the vertical component of
        /// <see cref="ILocomotionSource.Acceleration"/> is nothing: a unit axis crossed with a unit
        /// lever gives a gain of at most 1, so 1e-3 is a thousandth of full response and only
        /// reachable by a lever that is, to floating point, along the bone. See
        /// <see cref="CheckVerticalResponse"/>.</summary>
        private const float MinVerticalGain = 1e-3f;

        [System.Serializable]
        public struct BoneSpring
        {
            public Transform Bone;
            public float Stiffness;
            public float Damping;

            /// <summary>Degrees of swing per 1 m/s^2 of drive. A factor, not a length, so it does
            /// not need rescaling with the rig.</summary>
            public float DegreesPerAcceleration;

            public float MaxDegrees;

            /// <summary>Local axis the bone swings about.</summary>
            public Vector3 SwingAxis;

            /// <summary>
            /// Degrees of swing driven by the GAIT PHASE itself, on top of the acceleration
            /// drive. The springs alone answer only acceleration, and a steady walk has almost
            /// none — the tester's verdict was that the head, torso and arms "look dead next to
            /// the legs". A walking body pumps its arms from the stride, not from acceleration;
            /// this is that pump, artist-tuned per bone in the inspector.
            /// </summary>
            public float GaitSwingDegrees;

            /// <summary>Phase offset in cycles: 0 and 0.5 put the two arms in opposite swing,
            /// exactly as arms oppose legs.</summary>
            public float GaitPhaseOffset;

            /// <summary>Cycles per STRIDE. 1 swings once per stride (arms), 2 once per step
            /// (a head nod on every footfall).</summary>
            public float GaitFrequency;

            /// <summary>
            /// Standing pose offset in degrees about <see cref="SwingAxis"/> — the held-item
            /// hook. Zero is the bind pose; -50 on an UpperArm raises the arm into a carry.
            ///
            /// Deliberately OUTSIDE the <see cref="MaxDegrees"/> clamp: MaxDegrees bounds the
            /// RESPONSE (spring plus gait pump), and a carry pose is not a response — clamped
            /// together, raising the arm 50 degrees on a 45-degree arm spring would silently
            /// eat the whole pose and all of the swing with it. The spring and the pump swing
            /// AROUND this offset, so a held torch still bobs with the walk.
            /// </summary>
            public float RestOffsetDegrees;

            /// <summary>
            /// Airborne pose while RISING, degrees about <see cref="SwingAxis"/>, scaled by how
            /// hard the body is rising (vertical speed against the rig's reference). Design/23's
            /// jump read: going UP the arms PRESS to the torso. Positive presses on both of this
            /// rig's shoulder axes. Zero everywhere but the shoulders.
            /// </summary>
            public float AirbornePressDegrees;

            /// <summary>
            /// Airborne pose while FALLING, degrees about <see cref="SwingAxis"/>, scaled by fall
            /// speed: the arms leave the torso and reach for the head — about 30 degrees short of
            /// it at terminal. Negative raises on both of this rig's shoulder axes. Runs through
            /// its own spring state (same stiffness and damping, no MaxDegrees clamp — MaxDegrees
            /// bounds the acceleration RESPONSE and these angles are a pose), so a landing —
            /// the target snapping to zero — carries real momentum: the arms overshoot through
            /// idle toward the body and settle back. The inertia the design asks for, not an
            /// animated imitation of it.
            /// </summary>
            public float AirborneRaiseDegrees;

            /// <summary>
            /// The arm the acceleration pulls on, in the bone's own local frame: the offset from
            /// this joint toward the segment's centre of mass. Deliberately not "along the bone".
            ///
            /// Two separate things ride on it.
            ///
            /// <para>It is the only statement anywhere of which local direction leads down this
            /// segment. This file used to guess — the imported bone's local +Y — and nothing in
            /// the plan, in design/12 or in the FBX ever recorded that the exporter put the bone
            /// along +Y for this rig. Guess wrong and both the lever direction and the drive's
            /// sign are arbitrary, with nothing logged.</para>
            ///
            /// <para>And it is what lets the vertical component of
            /// <see cref="ILocomotionSource.Acceleration"/> reach the swing at all. A rigid rod
            /// pinned on its own axis feels no torque from a shove along that axis, so a lever laid
            /// exactly along a bone that stands or hangs vertical annihilates the vertical
            /// component of the acceleration <em>exactly</em> — Head and Chest in any upright bind
            /// pose, an arm in a hanging pose — and the jump then does nothing to the upper body.
            /// That is the opposite of what <see cref="ILocomotionSource.Acceleration"/> is carried
            /// for ("what makes the arms throw up at take-off and settle on landing with no
            /// jump-specific code anywhere in the rig"). Real segments are not pinned that way: the
            /// head's mass sits forward of the neck joint and an arm's forward of the shoulder, and
            /// that offset is the whole of the vertical response. Tilt this off the bone line by it.
            /// </para>
            ///
            /// <para>Zero is derived rather than merely defaulted. <see cref="Bind"/> measures the
            /// bone direction off this rig's children and then tilts it 45 degrees off that line
            /// about <see cref="SwingAxis"/>, because a lever left along the bone is exactly the
            /// dead case above and a warning about it does not make the arms move. 45 degrees is
            /// not measured off anything — nothing on this rig records where a segment's mass sits
            /// — it is the one angle at which the two responses design/12 asks of these springs get
            /// equal gain: <c>sin</c> of the tilt on the along-the-segment direction (the jump) and
            /// <c>cos</c> on the across-it one (the walk's arm swing). See
            /// <see cref="DeriveLever"/>.</para>
            ///
            /// <para>Either way the resolved lever is checked against the bind pose and an
            /// <em>error</em> is logged if it still cannot feel a vertical shove — a declared lever
            /// is respected, never quietly repaired, but it is not allowed to be silent. See
            /// <see cref="CheckVerticalResponse"/>.</para>
            /// </summary>
            public Vector3 SwingLever;
        }

        private float[] angle;
        private float[] velocity;

        /// <summary>The airborne pose's own spring state, per spring: target is the press/raise
        /// angle scaled by the lift, zero the instant the body is grounded. Separate from
        /// <see cref="angle"/> so the flight pose is not eaten by MaxDegrees, and so a landing's
        /// snap-to-zero target arrives with the fall's accumulated momentum.</summary>
        private float[] airAngle;
        private float[] airVelocity;

        /// <summary>The stance-shift channel: a per-spring pose target IN DEGREES that outside
        /// systems steer — an empty hand is 0, a held item declares its own shift, a two-hander
        /// another. Sprung with the bone's own stiffness and full damping, so a grip change
        /// reads as the arm settling into the new carry, never a snap. Like the airborne pose
        /// it joins OUTSIDE the MaxDegrees clamp (a stance is a pose, not a response) and the
        /// response keeps swinging around it. The target survives <see cref="ResetMotion"/> on
        /// purpose: coming back from a full-body clip the hand still holds what it held.</summary>
        private float[] poseShiftAngle;
        private float[] poseShiftVelocity;
        private float[] poseShiftTarget;

        private Quaternion[] baseRotation;

        /// <summary>Unit lever per spring, in that bone's local frame. Resolved once, at
        /// <see cref="Bind"/>, so a bone's own swing never feeds back into its own drive
        /// direction.</summary>
        private Vector3[] lever;

        /// <summary>Last rotation this chain wrote to each bone, so a partial <c>weight</c> can
        /// tell an incoming animated pose apart from its own previous output.</summary>
        private Quaternion[] lastWritten;

        private bool hasWritten;
        private float accumulator;

        /// <summary>
        /// Captures each bone's rest rotation and resolves its lever. Call once, before anything
        /// has posed the rig — the springs are written as an offset from these, never accumulated
        /// onto the previous frame.
        /// </summary>
        public void Bind(BoneSpring[] springs)
        {
            int n = springs != null ? springs.Length : 0;
            angle = new float[n];
            velocity = new float[n];
            airAngle = new float[n];
            airVelocity = new float[n];
            poseShiftAngle = new float[n];
            poseShiftVelocity = new float[n];
            poseShiftTarget = new float[n];
            baseRotation = new Quaternion[n];
            lever = new Vector3[n];
            lastWritten = new Quaternion[n];
            hasWritten = false;

            for (int i = 0; i < n; i++)
            {
                Transform bone = springs[i].Bone;
                baseRotation[i] = bone != null ? bone.localRotation : Quaternion.identity;
                lastWritten[i] = baseRotation[i];
                lever[i] = ResolveLever(springs[i], bone, i);
            }

            accumulator = 0f;
        }

        /// <summary>Zeroes the stored motion without re-reading the rest pose. Used when the rig
        /// comes back from a full-body clip, where the accumulated velocities describe a pose that
        /// no longer exists.</summary>
        public void ResetMotion(bool settlePoseShift = false)
        {
            if (velocity == null)
            {
                return;
            }

            for (int i = 0; i < velocity.Length; i++)
            {
                velocity[i] = 0f;
                angle[i] = 0f;
                airAngle[i] = 0f;
                airVelocity[i] = 0f;
                // A sampled standing destination needs the stance, without replaying its blend.
                poseShiftAngle[i] = settlePoseShift ? poseShiftTarget[i] : 0f;
                poseShiftVelocity[i] = 0f;
                // poseShiftTarget stays: the hand did not drop its item because a clip played.
            }
        }

        /// <summary>
        /// Steers one bone's stance-shift target, in degrees about its swing axis on top of
        /// <see cref="BoneSpring.RestOffsetDegrees"/>. The held-item hook: 0 is the empty-handed
        /// stance, an item declares its one-handed shift, a two-hander its own — whoever manages
        /// the hand calls this on every grip change and the spring carries the arm over. Safe to
        /// call every frame or once; unknown bones are ignored. Before the first Tick has bound
        /// the chain there is nothing to steer yet — call again after (or just call per frame).
        /// </summary>
        public void SetPoseShiftTarget(BoneSpring[] springs, Transform bone, float degrees)
        {
            if (springs == null || poseShiftTarget == null || bone == null)
            {
                return;
            }

            for (int i = 0; i < springs.Length && i < poseShiftTarget.Length; i++)
            {
                if (springs[i].Bone == bone)
                {
                    poseShiftTarget[i] = degrees;
                }
            }
        }

        /// <summary>
        /// One frame of the chain.
        ///
        /// <para><b>Time.</b> <paramref name="deltaTime"/> is wall time since the previous
        /// <see cref="Tick"/> — plain <c>Time.deltaTime</c> from a caller that ticks every frame.
        /// Unlike <see cref="HipsSolver.Solve"/>, this class banks the time itself, so the caller
        /// must <em>not</em> accumulate on its behalf. What the caller must do is call every frame:
        /// <paramref name="advance"/> gates the drain, never the fill. Bank only on advancing
        /// frames and every non-advancing frame's time is discarded, so a second of real time buys
        /// poseFps/displayFps of simulated spring time — 0.2 s at 60 fps, 0.1 s at 120. A Stiffness
        /// of 90 (omega ~9.5 rad/s, a 0.66 s natural period) would then read as 3.3 s on one
        /// monitor and 6.6 s on the next, which is exactly the framerate dependence the fixed
        /// substep exists to remove. It is not even stable on one machine:
        /// <see cref="FootPlanner.Stepped"/> forces off-grid <see cref="PoseClock"/> ticks, so the
        /// count of advancing frames per second moves with walking speed.</para>
        ///
        /// <para><b>advance.</b> False holds the current angles while still writing them, so the
        /// bones stay where the last drain put them. The runtime caller no longer uses that:
        /// <c>ProceduralRig</c> passes <c>true</c> every frame, because draining only on pose
        /// ticks stepped the sprung angles at 12 Hz — see the class doc. False remains for
        /// suppressed stretches and for tests that need a held chain.</para>
        ///
        /// <para><b>weight.</b> A blend against whatever posed the bone before this ran, not a
        /// scale on the swing. 0 leaves the bone strictly untouched, which is what design/12's mask
        /// means by a full-body clip (<c>Death</c>, <c>Stand Up</c>, <c>Agonizing</c>, and the
        /// default for any unrecognised clip) taking the rig back: this runs in LateUpdate, after
        /// the Animator has written the clip pose, so a write of <em>any</em> kind at weight 0 is
        /// the clip being overwritten. Scaling the angle instead —
        /// <c>base * AngleAxis(angle * weight)</c> — writes the bind pose at 0 and
        /// bind-pose-times-half-swing at 0.5, i.e. a corpse whose arms, head and chest are locked
        /// in the FBX rest pose for the whole clip.</para>
        /// </summary>
        /// <param name="airborneLift">Vertical speed over the rig's reference, clamped to ±1, and
        /// exactly 0 while grounded. Positive (rising) drives each spring's
        /// <see cref="BoneSpring.AirbornePressDegrees"/>, negative (falling) its
        /// <see cref="BoneSpring.AirborneRaiseDegrees"/>; the grounded 0 is what turns a landing
        /// into a sprung snap-back.</param>
        public void Tick(
            float deltaTime, BoneSpring[] springs, Vector3 acceleration, float weight, bool advance,
            float stridePhase = 0f, float gaitAmount = 0f, float airborneLift = 0f, bool additivePose = false)
        {
            if (springs == null || springs.Length == 0)
            {
                return;
            }

            if (angle == null || angle.Length != springs.Length)
            {
                Bind(springs);
            }

            // Banked on every call, drained only on the calls that advance. Clamped as a running
            // total rather than per frame, because the fill now outlives the drain: a long stretch
            // of held or suppressed frames would otherwise bank seconds and spend them in a single
            // burst the moment the clock ticked again.
            accumulator = Mathf.Min(accumulator + Mathf.Max(deltaTime, 0f), MaxCatchUp);

            if (advance)
            {
                while (accumulator >= Substep)
                {
                    accumulator -= Substep;
                    Integrate(springs, acceleration, airborneLift);
                }
            }

            if (weight <= 0f)
            {
                // Not "write something that looks like nothing" — write nothing at all. See the
                // weight note above: at this point the Animator's clip pose is already on the
                // bones and any write here is that pose being destroyed.
                return;
            }

            for (int i = 0; i < springs.Length; i++)
            {
                Transform bone = springs[i].Bone;
                if (bone == null)
                {
                    continue;
                }

                Vector3 axis = springs[i].SwingAxis.sqrMagnitude < 1e-8f
                    ? Vector3.right
                    : springs[i].SwingAxis.normalized;

                // The gait pump: a phase-driven swing on top of the sprung angle, because a steady
                // walk carries almost no acceleration and pure springs leave the upper body dead
                // next to the stepping legs. Faded by gaitAmount so it dies out standing still,
                // and running through the same axis and clamp as the spring.
                float pumped = angle[i];
                if (springs[i].GaitSwingDegrees != 0f && gaitAmount > 0f)
                {
                    float cycles = springs[i].GaitFrequency <= 0f ? 1f : springs[i].GaitFrequency;
                    pumped += springs[i].GaitSwingDegrees * gaitAmount * Mathf.Sin(
                        (stridePhase * cycles + springs[i].GaitPhaseOffset) * 2f * Mathf.PI);
                    pumped = Mathf.Clamp(pumped, -springs[i].MaxDegrees, springs[i].MaxDegrees);
                }

                // The sprung pose is built from the captured base, never from the bone's current
                // rotation: with no AnimatorController driving these bones nothing resets them
                // between frames, and a relative write would integrate its own output until it
                // clamped. RestOffsetDegrees and the airborne pose join after the clamp on
                // purpose — see their docs: a carry pose and a flight pose are not responses,
                // and the response swings around them.
                Quaternion sprung = (additivePose ? bone.localRotation : baseRotation[i])
                    * Quaternion.AngleAxis(
                        springs[i].RestOffsetDegrees + poseShiftAngle[i] + airAngle[i] + pumped,
                        axis);

                Quaternion result;
                if (weight >= 1f)
                {
                    // Exactly the sprung pose, not a slerp that happens to land on it.
                    result = sprung;
                }
                else
                {
                    // Blend from whatever posed the bone this frame — under a partial mask that is
                    // the Animator's clip pose, and taking it as the other end of the blend is the
                    // whole point of a weight.
                    //
                    // When nothing posed it, though, that "incoming" rotation is this chain's own
                    // output from last frame, and slerping toward `sprung` from it every frame is
                    // an exponential: any weight above zero converges on full swing within a few
                    // frames, so bodyWeight would quietly behave as 1 on the bench, which has no
                    // AnimatorController and is where the numbers get tuned. Recognising our own
                    // untouched output and blending from the rest pose instead keeps a partial
                    // weight meaning the same thing with and without an Animator.
                    Quaternion incoming = bone.localRotation;
                    if (!additivePose && hasWritten && Mathf.Abs(Quaternion.Dot(incoming, lastWritten[i])) > SameRotationDot)
                    {
                        incoming = baseRotation[i];
                    }

                    result = Quaternion.Slerp(incoming, sprung, weight);
                }

                bone.localRotation = result;
                lastWritten[i] = result;
            }

            hasWritten = true;
        }

        /// <summary>Degrees-per-second of airborne-pose velocity injected per degree of a
        /// spring's press angle at a full-speed ground transition. The kick is what makes both
        /// edges READ: on take-off the body leaves before the sprung pose can follow, on
        /// touchdown the fall's momentum has to visibly carry the arms through idle into the
        /// torso — waiting for the pose spring alone, a short hop's press was arithmetic
        /// nobody could see.</summary>
        private const float AirKickRate = 12f;

        /// <summary>
        /// One impulse into the airborne-pose springs, called by the rig at a ground transition
        /// — leaving the floor and hitting it. Both edges kick toward the PRESS pose: the body
        /// jumps up and the arms lag down against it; the body stops dead and the arms keep
        /// falling. <paramref name="impact01"/> is the transition's vertical speed over the
        /// rig's reference, so a stair edge barely nudges and a full jump slams.
        /// </summary>
        public void KickAirPose(BoneSpring[] springs, float impact01)
        {
            if (springs == null || airVelocity == null)
            {
                return;
            }

            for (int i = 0; i < springs.Length && i < airVelocity.Length; i++)
            {
                airVelocity[i] += springs[i].AirbornePressDegrees * impact01 * AirKickRate;
            }
        }

        private void Integrate(BoneSpring[] springs, Vector3 acceleration, float airborneLift)
        {
            for (int i = 0; i < springs.Length; i++)
            {
                Transform bone = springs[i].Bone;
                if (bone == null)
                {
                    continue;
                }

                // The flight pose's own spring, beside the acceleration one: rising presses,
                // falling raises, grounded targets zero — and the zero arrives as a sprung
                // target, so the fall's momentum carries the arms through idle into a visible
                // press against the torso before they settle. Unclamped by MaxDegrees: that
                // clamp bounds the RESPONSE, and this is a pose (see AirborneRaiseDegrees).
                // Half the spring's damping on purpose: at the tuned 90/17 the ratio is 0.9 —
                // near-critical, landing overshoot 0.2% — and the pass-through-idle inertia the
                // design asks for would be invisible. Halved, the ratio is ~0.45 and the arms
                // land with a readable ~20% throw past idle.
                float airTarget = airborneLift >= 0f
                    ? springs[i].AirbornePressDegrees * airborneLift
                    : springs[i].AirborneRaiseDegrees * -airborneLift;
                airVelocity[i] += (-springs[i].Stiffness * (airAngle[i] - airTarget)
                                   - springs[i].Damping * 0.5f * airVelocity[i]) * Substep;
                airAngle[i] += airVelocity[i] * Substep;

                // The stance shift: same spring, FULL damping — a grip change should settle,
                // not bounce; the flight pose above keeps the underdamped throw.
                poseShiftVelocity[i] += (-springs[i].Stiffness * (poseShiftAngle[i] - poseShiftTarget[i])
                                         - springs[i].Damping * poseShiftVelocity[i]) * Substep;
                poseShiftAngle[i] += poseShiftVelocity[i] * Substep;

                Vector3 axisWorld = bone.TransformDirection(
                    springs[i].SwingAxis.sqrMagnitude < 1e-8f ? Vector3.right : springs[i].SwingAxis.normalized);

                // Torque of a linear acceleration on a lever, about the swing axis: the scalar
                // triple product [axis, lever, a], i.e. dot(a, cross(axis, lever)). Its magnitude
                // carries sin(axis, lever), which is correct and not a bug — a lever lying along
                // the rotation axis really does produce no torque.
                //
                // The lever is the declared BoneSpring.SwingLever, resolved once at Bind. Not
                // bone.up: local +Y being "along the bone" was never verified for this rig, and a
                // lever along the bone is precisely the case that cancels the vertical component of
                // `acceleration` to zero on every upright bone. See BoneSpring.SwingLever.
                Vector3 leverWorld = bone.TransformDirection(lever[i]);
                float drive = Vector3.Dot(acceleration, Vector3.Cross(axisWorld, leverWorld));
                float target = Mathf.Clamp(
                    drive * springs[i].DegreesPerAcceleration, -springs[i].MaxDegrees, springs[i].MaxDegrees);

                velocity[i] += (-springs[i].Stiffness * (angle[i] - target) - springs[i].Damping * velocity[i]) * Substep;
                angle[i] += velocity[i] * Substep;
                angle[i] = Mathf.Clamp(angle[i], -springs[i].MaxDegrees, springs[i].MaxDegrees);
            }
        }

        /// <summary>
        /// The unit lever for one spring, in that bone's local frame: the declared
        /// <see cref="BoneSpring.SwingLever"/> when there is one, otherwise one derived off this
        /// rig by <see cref="DeriveLever"/>.
        ///
        /// Whichever it came from, it is then checked against the bind pose — see
        /// <see cref="CheckVerticalResponse"/>. A lever is not merely a number that might be
        /// missing; a wrong one produces a spring that integrates, clamps and writes rotations
        /// every frame while being exactly blind to the one signal design/12 built it for.
        /// </summary>
        private static Vector3 ResolveLever(in BoneSpring spring, Transform bone, int index)
        {
            bool declared = spring.SwingLever.sqrMagnitude > 1e-8f;

            Vector3 axis = spring.SwingAxis.sqrMagnitude < 1e-8f
                ? Vector3.right
                : spring.SwingAxis.normalized;

            Vector3 lever = declared
                ? spring.SwingLever.normalized
                : DeriveLever(bone, axis, index);

            CheckVerticalResponse(bone, axis, lever, index, declared);
            return lever;
        }

        /// <summary>
        /// A lever for a spring nobody typed one for: the bone direction measured off this rig,
        /// tilted 45 degrees off that line about the swing axis.
        ///
        /// <para>The measurement half is the mean of the bone's children, so nothing here assumes
        /// the FBX laid the bone along its local +Y — that assumption was never recorded for this
        /// rig and both the drive's direction and its sign ride on it.</para>
        ///
        /// <para>The tilt half is what makes the spring live at all, and it is the whole of this
        /// method's reason to exist. <c>drive = dot(a, cross(axis, lever))</c>, so what a lever
        /// really names is the acceleration direction this bone answers to:
        /// <c>u = axis x lever</c>. Write the lever as <c>cos(t)*bone + sin(t)*(axis x bone)</c>
        /// and that direction comes out as <c>cos(t)*(axis x bone) - sin(t)*bone</c> — the
        /// across-the-segment response scaled by <c>cos</c>, the along-the-segment one by
        /// <c>sin</c>. A lever laid along the bone is <c>t = 0</c>: full response across the
        /// segment, and <em>exactly none</em> along it. On an arm that hangs or a head and chest
        /// that stand upright, "along the segment" is the vertical, which is the take-off and the
        /// landing — design/12's first item and the behaviour the whole procedural decision rests
        /// on ("руки падают сами, ноль строк кода").</para>
        ///
        /// <para>45 degrees is therefore not a measurement and is not pretending to be one: it is
        /// the only tilt that does not silently prefer one of the two behaviours the springs are
        /// there for, since <c>sin</c> and <c>cos</c> are equal exactly there. The walk's arm swing
        /// comes off the horizontal component of the pelvis acceleration and the jump off the
        /// vertical one, and this default gives them the same gain. A rig that wants a different
        /// split states <see cref="BoneSpring.SwingLever"/>.</para>
        ///
        /// <para>Which way the tilt goes — <c>+axis x bone</c> — decides whether an upward shove
        /// swings the bone positive or negative, i.e. whether the arms fall at take-off or throw
        /// up. That cannot be derived from a bone chain: it depends on how the exporter oriented
        /// the local frame, so the bench checklist is where it gets decided.</para>
        ///
        /// <para><em>And what the bench flips is the tilt, not the axis.</em> While the lever is
        /// being derived here the two are the same edit — a flipped axis rebuilds the lever as
        /// <c>(bone - axis x bone)/sqrt(2)</c> — but the moment the printed vector has been typed
        /// into <see cref="BoneSpring.SwingLever"/>, which is the whole point of printing it,
        /// flipping the axis is a bit-exact no-op: <c>drive = dot(a, cross(axisWorld, leverWorld))</c>
        /// negates with the axis and the write is <c>AngleAxis(angle, axis)</c>, so
        /// <c>AngleAxis(-angle, -axis) == AngleAxis(angle, axis)</c>. Nothing moves, and
        /// <see cref="CheckVerticalResponse"/> passes both signs, so nothing is logged either.
        /// Negate the lever's tilt component instead — that flips the along-the-bone half, which is
        /// the jump, and leaves the across-the-bone half, which is the walk's arm swing, where it
        /// was. Negating <see cref="BoneSpring.DegreesPerAcceleration"/> also flips the take-off,
        /// but it takes the walk with it.</para>
        /// </summary>
        private static Vector3 DeriveLever(Transform bone, Vector3 axis, int index)
        {
            string name = bone != null ? bone.name : "<no bone>";
            Vector3 alongBone = Vector3.zero;

            if (bone != null)
            {
                for (int c = 0; c < bone.childCount; c++)
                {
                    alongBone += bone.GetChild(c).localPosition;
                }
            }

            if (alongBone.sqrMagnitude <= 1e-8f)
            {
                Debug.LogWarning(
                    $"SpringChain: spring {index} ({name}) has no SwingLever and no child bone to " +
                    "measure one off, so the bone direction falls back to local +Y. That is an " +
                    "assumption about the FBX and not a measurement: this spring's swing direction " +
                    "and its sign are unverified. Set SwingLever.");
                alongBone = Vector3.up;
            }

            // Only the part perpendicular to the swing axis can ever produce torque about it, so
            // the tilt is built in that plane. A bone that runs along its own swing axis has no
            // such part at all — there is no plane to tilt in, and CheckVerticalResponse below is
            // what says so.
            Vector3 planar = Vector3.ProjectOnPlane(alongBone, axis);
            if (planar.sqrMagnitude <= 1e-8f)
            {
                return alongBone.normalized;
            }

            planar.Normalize();
            const float Cos45 = 0.70710678f;
            Vector3 tilt = Vector3.Cross(axis, planar);
            Vector3 lever = (planar * Cos45 + tilt * Cos45).normalized;

            Debug.LogWarning(
                $"SpringChain: spring {index} ({name}) has no SwingLever, so one was derived: the " +
                $"measured bone direction {Fmt(planar)} tilted 45 degrees about the swing axis " +
                $"{Fmt(axis)}, giving {Fmt(lever)}. Left along the bone this spring would be " +
                "exactly blind to the vertical, i.e. it would not react to take-off or landing at " +
                "all. Type the printed vector into SwingLever once the bench has confirmed the " +
                "sign. If the arms throw up at take-off instead of falling, fix it by negating the " +
                $"tilt component {Fmt(tilt)} of the printed lever — giving " +
                $"{Fmt((planar * Cos45 - tilt * Cos45).normalized)} — and NOT by flipping " +
                "SwingAxis: once a lever is declared, flipping the axis negates the drive and the " +
                "write axis together and AngleAxis(-angle, -axis) == AngleAxis(angle, axis), so the " +
                "pose is identical to the last bit and CheckVerticalResponse passes either way. " +
                "Flipping the axis only appears to work while the lever is still being derived, " +
                "because this method then rebuilds it from the flipped axis — which is the same " +
                "negation, done for you.");
            return lever;
        }

        /// <summary>
        /// Whether this spring can feel a vertical shove at all, measured in the bind pose rather
        /// than assumed from the shape of the numbers.
        ///
        /// <c>drive = dot(a, cross(axisWorld, leverWorld))</c>, so the gain on the vertical
        /// component of <see cref="ILocomotionSource.Acceleration"/> is the <c>y</c> of that cross
        /// product, and it is zero whenever the horizontal parts of the axis and the lever are
        /// parallel — a lever straight down a hanging arm or straight up a head, and also any
        /// spring whose swing axis is itself vertical, which no lever can rescue.
        ///
        /// Logged as an error and not a warning, and for a declared lever it is the only thing that
        /// happens: a typed vector is respected rather than quietly repaired. The point is that a
        /// dead spring cannot be silent. It still integrates, still clamps, still writes a rotation
        /// every frame — it merely never answers the one signal design/12 built it for — and Task
        /// 15's bench checklist asks the tester to look for exactly that behaviour, so a spring
        /// that cannot produce it has to say so before the eyes do.
        /// </summary>
        private static void CheckVerticalResponse(
            Transform bone, Vector3 axis, Vector3 lever, int index, bool declared)
        {
            if (bone == null)
            {
                return;
            }

            Vector3 axisWorld = bone.TransformDirection(axis);
            Vector3 leverWorld = bone.TransformDirection(lever);
            float gain = Mathf.Abs(Vector3.Cross(axisWorld, leverWorld).y);
            if (gain >= MinVerticalGain)
            {
                return;
            }

            Debug.LogError(
                $"SpringChain: spring {index} ({bone.name}) is dead to the vertical — in the bind " +
                $"pose its swing axis {Fmt(axisWorld)} and lever {Fmt(leverWorld)} give a gain of " +
                $"{gain:0.#####} on the vertical component of ILocomotionSource.Acceleration, so it " +
                "will not react to take-off or landing. " +
                (declared
                    ? "Tilt the declared SwingLever off the bone line, about the swing axis"
                    : "The derived lever could not do it either, which leaves two causes: a swing "
                      + "axis that is itself vertical (no lever can rescue that — give the bone a "
                      + "horizontal axis), or a bone that runs along its own swing axis (there is no "
                      + "plane to tilt in — pick an axis across the bone)")
                + ", or design/12's whole jump (\"руки падают сами\") produces nothing.");
        }

        /// <summary>Three decimals, so a logged vector can be typed straight back into the
        /// inspector.</summary>
        private static string Fmt(Vector3 v)
        {
            return $"({v.x:0.###}, {v.y:0.###}, {v.z:0.###})";
        }
    }
}
