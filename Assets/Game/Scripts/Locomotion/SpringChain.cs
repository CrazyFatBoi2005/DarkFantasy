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
    /// on somebody else's monitor. That promise holds only because <see cref="Tick"/> banks wall
    /// time on every call and lets the pose clock gate the drain alone — see the time note there,
    /// which is the whole of the guarantee this paragraph claims.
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
            /// <para>Zero falls back to the direction measured from the bone's children at
            /// <see cref="Bind"/> — measured off the rig rather than assumed, but purely along the
            /// bone, so it carries the dead-vertical case above. <see cref="Bind"/> warns once when
            /// it has to.</para>
            /// </summary>
            public Vector3 SwingLever;
        }

        private float[] angle;
        private float[] velocity;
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
        public void ResetMotion()
        {
            if (velocity == null)
            {
                return;
            }

            for (int i = 0; i < velocity.Length; i++)
            {
                velocity[i] = 0f;
                angle[i] = 0f;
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
        /// <para><b>advance.</b> False holds the current angles — the pose clock is between ticks —
        /// while still writing them, so the bones stay where the last tick put them.</para>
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
        public void Tick(float deltaTime, BoneSpring[] springs, Vector3 acceleration, float weight, bool advance)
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
                    Integrate(springs, acceleration);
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

                // The sprung pose is built from the captured base, never from the bone's current
                // rotation: with no AnimatorController driving these bones nothing resets them
                // between frames, and a relative write would integrate its own output until it
                // clamped.
                Quaternion sprung = baseRotation[i] * Quaternion.AngleAxis(angle[i], axis);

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
                    if (hasWritten && Mathf.Abs(Quaternion.Dot(incoming, lastWritten[i])) > SameRotationDot)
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

        private void Integrate(BoneSpring[] springs, Vector3 acceleration)
        {
            for (int i = 0; i < springs.Length; i++)
            {
                Transform bone = springs[i].Bone;
                if (bone == null)
                {
                    continue;
                }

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
        /// <see cref="BoneSpring.SwingLever"/> when there is one, otherwise the direction to the
        /// mean of the bone's children — measured off this rig instead of assuming the FBX laid the
        /// bone along its local +Y. Both fallbacks say so, because a lever that is merely along the
        /// bone silently costs the whole vertical response.
        /// </summary>
        private static Vector3 ResolveLever(in BoneSpring spring, Transform bone, int index)
        {
            if (spring.SwingLever.sqrMagnitude > 1e-8f)
            {
                return spring.SwingLever.normalized;
            }

            string name = bone != null ? bone.name : "<no bone>";

            if (bone != null && bone.childCount > 0)
            {
                Vector3 sum = Vector3.zero;
                for (int c = 0; c < bone.childCount; c++)
                {
                    sum += bone.GetChild(c).localPosition;
                }

                if (sum.sqrMagnitude > 1e-8f)
                {
                    Debug.LogWarning(
                        $"SpringChain: spring {index} ({name}) has no SwingLever, so the lever was " +
                        "measured from its child bones and therefore lies along the bone. A lever " +
                        "along the bone cancels the vertical component of " +
                        "ILocomotionSource.Acceleration exactly, so this bone will not react to " +
                        "take-off or landing. Set SwingLever to the offset from the joint to the " +
                        "segment's mass.");
                    return sum.normalized;
                }
            }

            Debug.LogWarning(
                $"SpringChain: spring {index} ({name}) has no SwingLever and no child bone to " +
                "measure one from. Falling back to local +Y, which is an assumption about the FBX " +
                "and not a measurement: this bone's drive direction and sign are unverified, and " +
                "it will not react to take-off or landing.");
            return Vector3.up;
        }
    }
}
