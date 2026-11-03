# Procedural Locomotion Implementation Plan — Part 2 (components)

> **For agentic workers:** Steps use checkbox (`- [ ]`) syntax for tracking. Tasks are sequential
> and share files; do not run them in parallel. There is exactly one Unity editor.

**Supersedes Tasks 7–12 of `2026-07-27-procedural-locomotion.md`.** Tasks 0–6 of that plan are done
and committed (13 commits, 33 green tests). Its Tasks 7–12 must NOT be implemented as written: an
audit found three blockers and eight majors in them, and the code they show is written against a
`RigMetrics` and a `WrongnessProfile` that no longer exist. This document replaces them.

**Goal:** Turn the finished maths core into a working procedural rig on the test bench.

**Spec:** `C:\unity\darkFantasy\design\12-procedural-locomotion.wip.md`

---

## The shipped API you are coding against

Read these two files before writing anything. The old plan's code does not compile against them.

`DarkFantasy.Locomotion.RigMetrics` — fields `Height, LegLength, Thigh, Shin, StanceWidth,
AnkleHeight, RootToSole, ArmLength, HeadSize, TorsoLength, HipToJointDrop`; properties
`LegChain, ReachLimit, IkRootHeight, RestLegSpan, IsValid`; methods `HipsHeightForReach(float
horizontalOffset)`, `Scaled(float factor)`, `static Measure(Animator, SkinnedMeshRenderer)`.

`DarkFantasy.Locomotion.StridePhase` — `const int StepsPerStride = 2`, `StepInterval(float
strideLength)`, `Advance(float accum, float displacement, float stepInterval, out bool step)`.

`TwoBoneIk.Solve(Vector3 root, float upperLength, float lowerLength, Vector3 target,
Vector3 bendDirection, out Vector3 mid, out Vector3 end)`

`FootTarget.GroundProbe` delegate + `FootTarget.Resolve(desired, hipsGround, up, probeHeight,
maxDrop, maxSlopeDegrees, ankleHeight, probe, out target, out normal, out attempts)`

`StepArc.Sample(from, to, arcHeight, up, progress)` — `up` is the **lift axis**, pass the surface
normal, not `Vector3.up`.

`HipsHeight.Solve(leftFootY, rightFootY, restHeight, maxDrop)`

`WrongnessProfile` — `LeftStrideScale, RightStrideScale, LeftArcScale, RightArcScale, TimingJitter,
LateralSwayFactor` (note: **`LateralSwayFactor`**, not `LateralSway`). `Wrongness.Evaluate(float)`.

## Measured rig constants (2026-07-27, verified after enabling Read/Write)

```
Height 1.8115   LegLength 0.5191   Thigh 0.3242   Shin 0.1391   LegChain 0.4633
ReachLimit 0.4540   HipToJointDrop -0.0030   IkRootHeight 0.5221   RestLegSpan 0.4616
StanceWidth 0.3640   AnkleHeight 0.0605   RootToSole 0.9264   ArmLength 0.5009   HeadSize 0.6910
```

Arms are longer than legs. Thigh is 2.33x shin. `RestLegSpan > ReachLimit`, so **standing the
pelvis at `LegLength` is already past what the leg can span.** Human intuitions are wrong here.

## Ground rules

- Repo root `C:/unity/darkFantasy/DarkFantasy`. `AGENTS.md` and `design/` are one level above it and
  are not versioned — never `git add` them.
- Branch `procedural-locomotion`. `Assets/Game/Scenes/Tests/DarkFantasy_Test.unity` currently carries an
  **uncommitted change made by the user** (ZombieRigged yawed to 75°). Leave it alone; do not
  stage it, do not revert it, until Task 11 which edits that scene deliberately.
- unityMCP tools are deferred: `select:mcp__unityMCP__run_tests,mcp__unityMCP__get_test_job,mcp__unityMCP__read_console,mcp__unityMCP__refresh_unity,mcp__unityMCP__execute_code`
- After any `.cs` change: `refresh_unity` (scope scripts, compile request) → `read_console`
  (types error) → `run_tests` mode EditMode filtered to `DarkFantasy.EditorTests.ProceduralLocomotionTests`.
- **Test baseline:** 33 tests in `ProceduralLocomotionTests`, all green. Elsewhere in the project two
  `AsciiRenderer.Tests.AsciiRuntimeControllerTests` cases fail on float epsilon; they are
  pre-existing and **not yours** — never try to fix them.
- Do not enter play mode. Do not touch `Assets/Game/Art` or any `.fbx`.
- Commit per task, imperative English, ending with
  `Co-Authored-By: Claude Opus 5 <noreply@anthropic.com>`.

---

### Task 7: ILocomotionSource

**Files:** Create `Assets/Game/Scripts/Locomotion/ILocomotionSource.cs`

The interface carries `Facing` and `YawRate` rather than letting the rig read the transform, and it
owns the landing-impact latch. The old plan cleared that latch by downcasting to `DebugMover`, which
breaks the moment the real controller replaces the bench — the whole point of the interface.

- [ ] **Step 1: Write the file**

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Everything the procedural rig is allowed to know about whatever is moving the character.
    ///
    /// Facing and YawRate live here rather than being read off the transform so the test bench and
    /// the real player controller stay interchangeable — the rig never learns which one it has.
    /// </summary>
    public interface ILocomotionSource
    {
        Vector3 WorldVelocity { get; }
        Vector3 Acceleration { get; }
        float VerticalSpeed { get; }
        bool IsGrounded { get; }
        Vector3 GroundNormal { get; }

        /// <summary>Downward speed at the last touchdown, positive, latched until consumed.</summary>
        float LandingImpact { get; }

        /// <summary>
        /// Clears the latch. On the interface, not on the implementation: the rig must be able to
        /// acknowledge a landing without knowing who produced it, or the squat accumulates every
        /// frame forever the first time the bench is swapped out.
        /// </summary>
        void ConsumeLandingImpact();

        Vector3 Facing { get; }

        /// <summary>Yaw change in radians per second. Feeds the stride accumulator so turning on
        /// the spot still steps.</summary>
        float YawRate { get; }

        /// <summary>0 is a correct human walk, 1 is a dead thing. See design/12.</summary>
        float Wrongness { get; }
    }
}
```

- [ ] **Step 2:** `refresh_unity`, `read_console` — 0 errors.
- [ ] **Step 3: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/ILocomotionSource.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: source interface with an acknowledgeable landing latch"
```

---

### Task 8: SwingTiming — couple the swing to the trigger

**Files:** Modify `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`, `Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs`

The single worst defect in the old plan: `stepDuration` was derived from speed alone and never from
the interval the distance-driven trigger actually produces. At the planned defaults a step fell due
every 0.065 s while a swing took 0.22 s, so roughly two of every three triggers were silently
discarded by the `!Swinging` gate — and the accumulator had already subtracted the interval, so they
were lost, not deferred. Deriving the duration *from* the interval makes that structurally impossible.

- [ ] **Step 1: Write the failing tests**

```csharp
        [Test]
        public void SwingTiming_SwingAlwaysFinishesBeforeTheNextStepFallsDue()
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));

            foreach (float speed in new[] { 0.3f, 1f, 2.8f, 5f, 12f })
            {
                float secondsPerStep = interval / speed;
                float duration = SwingTiming.Duration(interval, speed, 0.7f, 0.6f);

                Assert.That(
                    duration, Is.LessThanOrEqualTo(secondsPerStep + 1e-5f),
                    "At " + speed + " m/s the swing outlasts the gap between triggers, so the "
                    + "planner would throw steps away and the feet would skate.");
            }
        }

        [Test]
        public void SwingTiming_StandingStillClampsInsteadOfDividingByZero()
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));

            float duration = SwingTiming.Duration(interval, 0f, 0.7f, 0.6f);

            Assert.That(float.IsInfinity(duration) || float.IsNaN(duration), Is.False);
            Assert.That(duration, Is.EqualTo(0.6f).Within(1e-5f), "Clamps to the ceiling, not to zero.");
        }

        [Test]
        public void SwingTiming_JitterIsSymmetricAndBounded()
        {
            float baseline = 0.2f;

            float none = SwingTiming.Jitter(baseline, 0f, 0);
            Assert.That(none, Is.EqualTo(baseline).Within(1e-6f), "Zero wrongness must not jitter.");

            for (int step = 0; step < 32; step++)
            {
                float jittered = SwingTiming.Jitter(baseline, 0.2f, step);
                Assert.That(jittered, Is.InRange(baseline * 0.8f - 1e-5f, baseline * 1.2f + 1e-5f));
            }

            Assert.That(
                SwingTiming.Jitter(baseline, 0.2f, 7),
                Is.EqualTo(SwingTiming.Jitter(baseline, 0.2f, 7)).Within(1e-6f),
                "Must be a pure function of the step index — a Random call here would desync "
                + "every client's gait and make the bug unreproducible.");
        }
```

- [ ] **Step 2: Run — expect `error CS0103: The name 'SwingTiming' does not exist`.**

- [ ] **Step 3: Implement.** Append inside the namespace in `LocomotionMath.cs`:

```csharp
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
```

- [ ] **Step 4: Run — 36 tests, all green.**
- [ ] **Step 5: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/LocomotionMath.cs Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: derive swing duration from the step interval so no trigger is dropped"
```

---

### Task 9: PoseClock — real temporal quantisation

**Files:** Modify `LocomotionMath.cs`, `ProceduralLocomotionTests.cs`

The old plan's `Quantise()` computed a stepped clock, never used it, and instead rounded the hip
height to a 0.83 mm spatial grid. Nothing was held in time, so the 12-versus-15 fps question the
whole design turns on could not even be posed.

- [ ] **Step 1: Write the failing tests**

```csharp
        [Test]
        public void PoseClock_HoldsWithinAStepAndAdvancesAcrossOne()
        {
            var clock = new PoseClock(12);

            Assert.That(clock.Tick(0.000f), Is.True, "First sample must always tick.");
            Assert.That(clock.Tick(0.040f), Is.False, "Still inside the first 1/12 second.");
            Assert.That(clock.Tick(0.083f), Is.False, "1/12 = 0.08333, so 0.083 is still inside.");
            Assert.That(clock.Tick(0.084f), Is.True, "Crossed into the next step.");
            Assert.That(clock.Tick(0.090f), Is.False);
        }

        [Test]
        public void PoseClock_ZeroFpsTicksEveryFrame()
        {
            var clock = new PoseClock(0);

            Assert.That(clock.Tick(0f), Is.True);
            Assert.That(clock.Tick(0.0001f), Is.True, "Quantisation off means the pose is live.");
            Assert.That(clock.Tick(0.0002f), Is.True);
        }

        [Test]
        public void PoseClock_SkippingSeveralStepsStillTicksExactlyOnce()
        {
            var clock = new PoseClock(12);
            clock.Tick(0f);

            Assert.That(clock.Tick(5f), Is.True, "A hitch must resync, not queue up ticks.");
            Assert.That(clock.Tick(5.001f), Is.False);
        }
```

- [ ] **Step 2: Run — expect `error CS0246: The type or namespace name 'PoseClock' could not be found`.**

- [ ] **Step 3: Implement.** Append inside the namespace in `LocomotionMath.cs`:

```csharp
    /// <summary>
    /// The 1/12-second grid the pose steps on. Sample-and-hold, not rounding: callers ask
    /// <see cref="Tick"/> once per frame and only recompute the quantised quantities when it
    /// returns true, holding the previous values in between. That is what produces a held pose
    /// rather than a smoothly-rounded one.
    ///
    /// What goes through here is decided in design/12: world foot targets, the hips' local offsets
    /// and the spring angles. NOT the hips following the capsule (freeze that and the mesh detaches
    /// from the collider) and NOT the IK solve, which runs every frame against the held targets so
    /// the planted foot stays nailed to the world while the body slides past it.
    /// </summary>
    public class PoseClock
    {
        private readonly int fps;
        private long lastStep = long.MinValue;

        public PoseClock(int fps)
        {
            this.fps = fps;
        }

        public bool Tick(float time)
        {
            if (fps <= 0)
            {
                return true;
            }

            long step = (long)Mathf.Floor(time * fps);
            if (step == lastStep)
            {
                return false;
            }

            lastStep = step;
            return true;
        }
    }
```

- [ ] **Step 4: Run — 39 tests, all green.**
- [ ] **Step 5: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/LocomotionMath.cs Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: sample-and-hold pose clock for the 12 fps grid"
```

---

### Task 10: FootPlanner

**Files:** Create `Assets/Game/Scripts/Locomotion/FootPlanner.cs`

A plain class, not a MonoBehaviour. Four corrections against the old plan: the swing lift axis is the
surface normal (world up ploughs the foot through a ramp); the swing duration comes from
`SwingTiming`; `TimingJitter` is consumed; and a trigger arriving while both feet are somehow busy
re-banks the distance instead of dropping it.

- [ ] **Step 1: Write the file**

```csharp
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
        }

        private Foot left;
        private Foot right;
        private float strideAccum;
        private bool nextIsLeft = true;
        private int stepIndex;

        public Foot Left => left;
        public Foot Right => right;
        public float StrideAccum => strideAccum;
        public int StepIndex => stepIndex;

        /// <summary>
        /// Plants both feet flat under the hips. Called at startup and whenever the rig comes back
        /// from a full-body clip, where the stored planted positions describe a pose that no longer
        /// exists — resuming from them makes the first step after standing up kick backwards.
        /// </summary>
        public void Reset(Vector3 hipsGround, Vector3 facing, Vector3 up, RigMetrics metrics)
        {
            Vector3 side = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f);
            left = new Foot { Position = hipsGround - side + up * metrics.AnkleHeight, Normal = up };
            right = new Foot { Position = hipsGround + side + up * metrics.AnkleHeight, Normal = up };
            strideAccum = 0f;
            nextIsLeft = true;
            stepIndex = 0;
        }

        public void Tick(
            float deltaTime,
            Vector3 hipsGround,
            Vector3 facing,
            Vector3 up,
            float horizontalDisplacement,
            float yawRate,
            float speed,
            float strideLength,
            float arcHeight,
            float swingDuty,
            float swingCeiling,
            float maxSlopeDegrees,
            RigMetrics metrics,
            WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            float stepInterval = StridePhase.StepInterval(strideLength);

            // Turning on the spot moves each foot along an arc of radius stanceWidth/2, so it feeds
            // the same accumulator and the character shuffles round instead of pivoting rigidly.
            float turn = Mathf.Abs(yawRate) * (metrics.StanceWidth * 0.5f) * deltaTime;

            bool step;
            float advanced = StridePhase.Advance(strideAccum, horizontalDisplacement + turn, stepInterval, out step);

            if (step && (left.Swinging || right.Swinging))
            {
                // Should not happen once SwingTiming.Duration is used, since the swing is a
                // fraction of the gap between triggers. If it ever does, keep the distance banked
                // rather than spending it on a step that cannot be taken.
                strideAccum = Mathf.Min(advanced + stepInterval, stepInterval * 2f);
                step = false;
            }
            else
            {
                strideAccum = advanced;
            }

            if (step)
            {
                BeginStep(hipsGround, facing, up, strideLength, speed, arcHeight,
                          swingDuty, swingCeiling, maxSlopeDegrees, metrics, wrongness, probe);
            }

            AdvanceSwing(ref left, deltaTime, arcHeight * wrongness.LeftArcScale);
            AdvanceSwing(ref right, deltaTime, arcHeight * wrongness.RightArcScale);
        }

        private void BeginStep(
            Vector3 hipsGround, Vector3 facing, Vector3 up, float strideLength, float speed,
            float arcHeight, float swingDuty, float swingCeiling, float maxSlopeDegrees,
            RigMetrics metrics, WrongnessProfile wrongness, FootTarget.GroundProbe probe)
        {
            float sideSign = nextIsLeft ? -1f : 1f;
            float strideScale = nextIsLeft ? wrongness.LeftStrideScale : wrongness.RightStrideScale;
            Vector3 side = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f * sideSign);
            Vector3 desired = hipsGround + facing.normalized * (strideLength * 0.5f * strideScale) + side;

            Vector3 target, normal;
            int attempts;
            FootTarget.Resolve(
                desired, hipsGround, up,
                metrics.Scaled(0.5f), metrics.Scaled(1f), maxSlopeDegrees, metrics.AnkleHeight,
                probe, out target, out normal, out attempts);

            float interval = StridePhase.StepInterval(strideLength);
            float duration = SwingTiming.Jitter(
                SwingTiming.Duration(interval, speed, swingDuty, swingCeiling),
                wrongness.TimingJitter,
                stepIndex);

            if (nextIsLeft)
            {
                StartSwing(ref left, target, normal, duration);
            }
            else
            {
                StartSwing(ref right, target, normal, duration);
            }

            nextIsLeft = !nextIsLeft;
            stepIndex++;
        }

        private static void StartSwing(ref Foot foot, Vector3 target, Vector3 normal, float duration)
        {
            foot.SwingFrom = foot.Position;
            foot.SwingFromNormal = foot.Normal;
            foot.SwingTo = target;
            foot.SwingToNormal = normal;
            foot.SwingProgress = 0f;
            foot.SwingDuration = Mathf.Max(duration, 1e-3f);
            foot.Swinging = true;
        }

        private static void AdvanceSwing(ref Foot foot, float deltaTime, float arcHeight)
        {
            if (!foot.Swinging)
            {
                return;
            }

            foot.SwingProgress = Mathf.Clamp01(foot.SwingProgress + deltaTime / foot.SwingDuration);

            // The lift axis is the surface the foot is travelling between, not world up. On a 50
            // degree ramp — the slope limit the planner itself passes to FootTarget — a world-up
            // lift gives only cos(50) = 64% of the arc as clearance perpendicular to the ground,
            // so the toe ploughs along the slope instead of clearing it.
            Vector3 liftAxis = Vector3.Slerp(foot.SwingFromNormal, foot.SwingToNormal, foot.SwingProgress);

            foot.Position = StepArc.Sample(foot.SwingFrom, foot.SwingTo, arcHeight, liftAxis, foot.SwingProgress);
            foot.Normal = liftAxis;

            if (foot.SwingProgress >= 1f)
            {
                foot.Swinging = false;
                foot.Position = foot.SwingTo;
                foot.Normal = foot.SwingToNormal;
            }
        }
    }
}
```

- [ ] **Step 2:** `refresh_unity`, `read_console` — 0 errors. Run the tests — still 39 green.
- [ ] **Step 3: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/FootPlanner.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: foot planner with normal-aligned swing and coupled timing"
```

---

### Task 11: HipsSolver

**Files:** Create `Assets/Game/Scripts/Locomotion/HipsSolver.cs`

Three corrections. `restHeight` comes from `HipsHeightForReach`, never `LegLength` — the old plan's
version stood the pelvis 22% too high and double-counted the ankle offset. The bob runs at step
frequency, twice per stride, because both footfalls compress the stance. `LateralSwayFactor` is
consumed, and the landing squat is a factor of a rig length rather than absolute metres.

- [ ] **Step 1: Write the file**

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Where the pelvis sits and how it is tilted. Everything this returns is an offset in the
    /// character's own frame — the caller adds it to the capsule, which is the part that must never
    /// be quantised.
    /// </summary>
    public class HipsSolver
    {
        public struct Result
        {
            /// <summary>Height above the ground plane, already including the ankle offset.</summary>
            public float Height;

            /// <summary>Sideways offset along the character's right vector.</summary>
            public float LateralOffset;

            /// <summary>Degrees about the character's own right (pitch) and forward (roll).</summary>
            public float Pitch;
            public float Roll;

            /// <summary>Degrees the torso trails the intended facing.</summary>
            public float YawLag;
        }

        private float squat;
        private float yawLag;

        public void Reset()
        {
            squat = 0f;
            yawLag = 0f;
        }

        public Result Solve(
            float deltaTime,
            float leftFootHeight,
            float rightFootHeight,
            Vector3 acceleration,
            Vector3 facing,
            float landingImpact,
            float stepPhase,
            float strideLength,
            RigMetrics metrics,
            float bobFactor,
            float leanPerAccel,
            float maxLeanDegrees,
            float yawLagTime,
            float squatFactorPerImpact,
            float squatRecoveryTime)
        {
            // The foot targets sit one AnkleHeight above the ground and the reach envelope is rooted
            // at the UpperLeg joint, not the Hips bone. HipsHeightForReach folds both in. LegLength
            // is NOT this number: on this rig RestLegSpan is 0.4616 against a ReachLimit of 0.4540,
            // so standing at LegLength is already 1.7% beyond what the chain can span, before any
            // stride is added — and TwoBoneIk answers an out-of-range target by straightening, so
            // the feet would slide off their world targets with nothing logged.
            float horizontalReach = StridePhase.StepInterval(strideLength) * 0.5f;
            float restHeight = metrics.HipsHeightForReach(horizontalReach);

            float solved = HipsHeight.Solve(
                leftFootHeight, rightFootHeight, restHeight, metrics.Scaled(0.4f));

            // Two footfalls per stride, so two compressions: the bob runs at step frequency.
            // Running it once per stride puts it at exactly the period of the left/right stride
            // asymmetry from WrongnessProfile, and the two would beat against each other.
            float bob = Mathf.Sin(stepPhase * Mathf.PI * 2f * StridePhase.StepsPerStride)
                        * metrics.Scaled(bobFactor);

            squat += landingImpact * metrics.Scaled(squatFactorPerImpact);
            squat = Mathf.MoveTowards(
                squat, 0f, deltaTime / Mathf.Max(squatRecoveryTime, 1e-3f) * metrics.Scaled(0.3f));

            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;
            Vector3 planar = Vector3.ProjectOnPlane(acceleration, Vector3.up);

            // Returned as angles about the character's own axes. The caller must apply them in the
            // character's frame — applying them about world axes only looks right when the
            // character happens to face +Z, and inverts at 180 degrees of yaw.
            float pitch = Mathf.Clamp(Vector3.Dot(planar, facing.normalized) * leanPerAccel,
                                      -maxLeanDegrees, maxLeanDegrees);
            float roll = Mathf.Clamp(Vector3.Dot(planar, right) * leanPerAccel,
                                     -maxLeanDegrees, maxLeanDegrees);

            float targetYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            yawLag = Mathf.LerpAngle(yawLag, targetYaw, 1f - Mathf.Exp(-deltaTime / Mathf.Max(yawLagTime, 1e-3f)));

            return new Result
            {
                Height = solved + bob - squat,
                LateralOffset = 0f,
                Pitch = pitch,
                Roll = -roll,
                YawLag = Mathf.DeltaAngle(targetYaw, yawLag),
            };
        }

        /// <summary>
        /// Sideways wander of the pelvis, the LateralSwayFactor half of the wrongness profile.
        /// Separated from Solve so the sway rides the same step phase as the bob without Solve
        /// needing the whole profile.
        /// </summary>
        public static float LateralSway(float stepPhase, RigMetrics metrics, WrongnessProfile wrongness)
        {
            return Mathf.Sin(stepPhase * Mathf.PI * 2f) * metrics.Scaled(wrongness.LateralSwayFactor);
        }
    }
}
```

- [ ] **Step 2:** `refresh_unity`, `read_console` — 0 errors.
- [ ] **Step 3: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/HipsSolver.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: hips solver rooted at the reach envelope, bob at step frequency"
```

---

### Task 12: SpringChain

**Files:** Create `Assets/Game/Scripts/Locomotion/SpringChain.cs`

One correction, and it is the kind that only shows up at runtime: the old plan wrote
`bone.localRotation = bone.localRotation * delta`, which is only stable if something resets the bone
to a clean base every frame — an Animator with a running controller. The bench has no controller, so
the offset would integrate and the arms would wind up until they clamp. Capturing the bind pose at
construction and writing `base * delta` is correct with or without an Animator.

- [ ] **Step 1: Write the file**

```csharp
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
    /// on somebody else's monitor.
    /// </summary>
    public class SpringChain
    {
        private const float SubstepHz = 120f;
        private const float Substep = 1f / SubstepHz;
        private const float MaxCatchUp = 0.25f;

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
        }

        private float[] angle;
        private float[] velocity;
        private Quaternion[] baseRotation;
        private float accumulator;

        /// <summary>
        /// Captures each bone's rest rotation. Call once, before anything has posed the rig — the
        /// springs are written as an offset from these, never accumulated onto the previous frame.
        /// </summary>
        public void Bind(BoneSpring[] springs)
        {
            int n = springs != null ? springs.Length : 0;
            angle = new float[n];
            velocity = new float[n];
            baseRotation = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                baseRotation[i] = springs[i].Bone != null ? springs[i].Bone.localRotation : Quaternion.identity;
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
        /// <paramref name="advance"/> false holds the current angles — the pose clock is between
        /// ticks — while still writing them, so the bones stay where the last tick put them.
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

            if (advance)
            {
                accumulator += Mathf.Min(deltaTime, MaxCatchUp);
                while (accumulator >= Substep)
                {
                    accumulator -= Substep;
                    Integrate(springs, acceleration);
                }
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

                // From the captured base, never from the bone's current rotation: with no
                // AnimatorController driving these bones nothing resets them between frames, and a
                // relative write would integrate its own output until it clamped.
                bone.localRotation = baseRotation[i] * Quaternion.AngleAxis(angle[i] * weight, axis);
            }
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
                float drive = Vector3.Dot(acceleration, Vector3.Cross(axisWorld, bone.up));
                float target = Mathf.Clamp(
                    drive * springs[i].DegreesPerAcceleration, -springs[i].MaxDegrees, springs[i].MaxDegrees);

                velocity[i] += (-springs[i].Stiffness * (angle[i] - target) - springs[i].Damping * velocity[i]) * Substep;
                angle[i] += velocity[i] * Substep;
                angle[i] = Mathf.Clamp(angle[i], -springs[i].MaxDegrees, springs[i].MaxDegrees);
            }
        }
    }
}
```

- [ ] **Step 2:** `refresh_unity`, `read_console` — 0 errors.
- [ ] **Step 3: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/SpringChain.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: spring chain writing from a captured base pose"
```

---

### Task 13: DebugMover

**Files:** Create `Assets/Game/Scripts/Locomotion/DebugMover.cs`

Speeds are derived from the rig, not typed in metres per second. The old plan's `walkSpeed = 2.8`
and `sprintSpeed = 5` are human numbers: this rig's usable fore-aft reach is about 0.18 m per half
stride, so 2.8 m/s needs roughly 15 footfalls a second and 5 m/s needs 28. It cannot do either at
any swing duration — the feet would simply skate.

- [ ] **Step 1: Write the file**

```csharp
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Test-bench driver, so the rig can be tuned without touching FirstPersonController or the
    /// camera. Delete once the rig moves to the real player.
    ///
    /// Speeds are strides per second times the rig's own stride length, not absolute m/s: this
    /// character's legs are 0.5191 m long and its usable fore-aft reach is about 0.18 m per half
    /// stride, so a human's 2.8 m/s would need roughly fifteen footfalls a second.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DebugMover : MonoBehaviour, ILocomotionSource
    {
        [Header("Rig source")]
        [Tooltip("Same model the ProceduralRig drives. Used to size speed off the rig.")]
        [SerializeField] private Animator rigAnimator;
        [SerializeField] private SkinnedMeshRenderer rigSkin;

        [Header("Gait")]
        [SerializeField] private float strideFactor = 0.7f;
        [SerializeField] private float walkStridesPerSecond = 1.1f;
        [SerializeField] private float sprintStridesPerSecond = 1.9f;
        [SerializeField] private float accelerationFactor = 6f;
        [SerializeField] private float turnSpeed = 220f;

        [Header("Jump")]
        [Tooltip("Jump apex as a multiple of the character's own height.")]
        [SerializeField] private float jumpHeightFactor = 0.6f;
        [SerializeField] private float gravity = -14f;
        [SerializeField] private float terminalVelocityFactor = -13f;

        [Header("Feel")]
        [Range(0f, 1f)]
        [SerializeField] private float wrongness;

        private CharacterController controller;
        private RigMetrics metrics;
        private Vector3 horizontal;
        private float vertical;
        private Vector3 previousVelocity;
        private Vector3 smoothedAcceleration;
        private float previousYaw;
        private float yawRate;
        private bool wasGrounded = true;
        private float landingImpact;

        public Vector3 WorldVelocity => horizontal + Vector3.up * vertical;
        public Vector3 Acceleration => smoothedAcceleration;
        public float VerticalSpeed => vertical;
        public bool IsGrounded => controller != null && controller.isGrounded;
        public Vector3 GroundNormal => Vector3.up;
        public float LandingImpact => landingImpact;
        public Vector3 Facing => transform.forward;
        public float YawRate => yawRate;
        public float Wrongness => wrongness;

        public void ConsumeLandingImpact()
        {
            landingImpact = 0f;
        }

        public float StrideLength => metrics.IsValid ? metrics.Scaled(strideFactor) : 0.36f;
        public float WalkSpeed => StrideLength * walkStridesPerSecond;
        public float SprintSpeed => StrideLength * sprintStridesPerSecond;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (rigAnimator == null) rigAnimator = GetComponentInChildren<Animator>();
            if (rigSkin == null) rigSkin = GetComponentInChildren<SkinnedMeshRenderer>();
            metrics = RigMetrics.Measure(rigAnimator, rigSkin);
            previousYaw = transform.eulerAngles.y;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            float forward = 0f;
            float turn = 0f;
            bool sprinting = false;
            bool jumpPressed = false;

            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) forward += 1f;
                if (keyboard.sKey.isPressed) forward -= 1f;
                if (keyboard.dKey.isPressed) turn += 1f;
                if (keyboard.aKey.isPressed) turn -= 1f;
                sprinting = keyboard.leftShiftKey.isPressed;
                jumpPressed = keyboard.spaceKey.wasPressedThisFrame;
            }

            transform.Rotate(0f, turn * turnSpeed * dt, 0f);

            Vector3 wanted = transform.forward * (forward * (sprinting ? SprintSpeed : WalkSpeed));
            horizontal = Vector3.MoveTowards(horizontal, wanted, StrideLength * accelerationFactor * dt);

            bool groundedBefore = controller.isGrounded;
            if (groundedBefore && vertical < 0f)
            {
                vertical = -2f;
            }

            if (jumpPressed && groundedBefore)
            {
                float apex = metrics.IsValid ? metrics.Height * jumpHeightFactor : 1.1f;
                vertical = Mathf.Sqrt(apex * -2f * gravity);
            }

            float terminal = StrideLength * terminalVelocityFactor;
            vertical = Mathf.Max(vertical + gravity * dt, terminal);

            Vector3 velocity = horizontal + Vector3.up * vertical;
            float verticalBeforeMove = vertical;
            controller.Move(velocity * dt);

            // Smoothed, because a raw per-frame difference of a CharacterController velocity spikes
            // hard on every step and ledge and would slam the springs.
            Vector3 raw = (velocity - previousVelocity) / dt;
            smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, raw, 1f - Mathf.Exp(-dt / 0.05f));
            previousVelocity = velocity;

            float yaw = transform.eulerAngles.y;
            yawRate = Mathf.DeltaAngle(previousYaw, yaw) * Mathf.Deg2Rad / dt;
            previousYaw = yaw;

            bool groundedNow = controller.isGrounded;
            if (groundedNow && !wasGrounded)
            {
                landingImpact = Mathf.Abs(verticalBeforeMove);
            }

            wasGrounded = groundedNow;
        }
    }
}
```

- [ ] **Step 2:** `refresh_unity`, `read_console` — 0 errors.
- [ ] **Step 3: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/DebugMover.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: bench mover with rig-derived speeds"
```

---

### Task 14: ProceduralRig

**Files:** Create `Assets/Game/Scripts/Locomotion/ProceduralRig.cs`

Corrections against the old plan: the ground plane is derived from the same transform `Measure` used
(`animator.transform`, not the orchestrator's), quantisation goes through `PoseClock` in the spaces
design/12 names, lean is applied about the character's own axes, and the landing latch is cleared
through the interface.

> **Three parts of the listing below were wrong and have been corrected in the shipped file.** Read
> `Assets/Game/Scripts/Locomotion/ProceduralRig.cs`, not this block, if the two disagree.
>
> 1. **`GroundPlane()` is gone.** Deriving the plane from `animator.transform.position - up *
>    RootToSole` is the model's sole plane *as parked*, and nothing relates that to the capsule that
>    actually decides where the character stands. The plane now arrives through
>    `ILocomotionSource.GroundPoint`, which `DebugMover` reports off its `CharacterController` via
>    `CapsuleGround.Point`. `RootToSole` is a placement value again — see Task 15.
> 2. **Only `planner.Tick` was gated on `IsGrounded`, not `hips.Solve`/`ApplyHips`.** Airborne, the
>    world foot targets froze at the take-off floor and the two `ground.y` terms cancelled exactly,
>    so `hipsBone.y = footWorldY + restHeight` — a constant in world space. Every bone is a child of
>    Hips, so the whole mesh stayed on that floor while the capsule flew the full 1.087 m. The rig
>    now calls `FootPlanner.Hang` while airborne and re-derives the world targets every frame.
> 3. **`legWeight` meant two things.** A blend weight in `ApplyHips`, a boolean in `ApplyLeg`. It is
>    one meaning now, `ZoneWeight`, and the legs blend against the incoming pose like the pelvis and
>    the springs already did.

- [ ] **Step 1: Write the file**

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// The one place bones are written. Order is fixed here rather than spread across several
    /// components' Update methods: a drifting write order produces every-other-frame jitter that
    /// reads as a physics bug and takes hours to find.
    ///
    /// Runs in LateUpdate so the Animator has already laid down whatever action clip is playing,
    /// and this writes over a finished pose.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class ProceduralRig : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private Animator animator;
        [SerializeField] private SkinnedMeshRenderer skin;
        [SerializeField] private MonoBehaviour sourceBehaviour;   // must implement ILocomotionSource
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Factors, never lengths")]
        [SerializeField] private float strideFactor = 0.7f;
        [SerializeField] private float arcFactor = 0.12f;
        [SerializeField] private float bobFactor = 0.1f;
        [SerializeField] private float swingDuty = 0.7f;
        [SerializeField] private float swingCeiling = 0.6f;
        [SerializeField] private float maxSlopeDegrees = 55f;

        [Header("Hips")]
        [SerializeField] private float leanPerAcceleration = 1.2f;
        [SerializeField] private float maxLeanDegrees = 14f;
        [SerializeField] private float yawLagTime = 0.12f;
        [SerializeField] private float squatFactorPerImpact = 0.02f;
        [SerializeField] private float squatRecoveryTime = 0.25f;

        [Header("Springs")]
        [SerializeField] private SpringChain.BoneSpring[] springs;

        [Header("Zone weights")]
        [Range(0f, 1f)][SerializeField] private float legWeight = 1f;
        [Range(0f, 1f)][SerializeField] private float bodyWeight = 1f;

        [Header("Pose frequency")]
        [Tooltip("0 runs the pose live. See design/12 for what steps and what does not.")]
        [SerializeField] private int poseFps = 12;

        [Header("Debug")]
        [SerializeField] private bool drawGizmos = true;

        private ILocomotionSource source;
        private RigMetrics metrics;
        private readonly FootPlanner planner = new FootPlanner();
        private readonly HipsSolver hips = new HipsSolver();
        private readonly SpringChain chain = new SpringChain();
        private PoseClock clock;
        private FootTarget.GroundProbe probe;

        private Transform hipsBone;
        private Transform leftUpperLeg, leftLowerLeg, leftFoot;
        private Transform rightUpperLeg, rightLowerLeg, rightFoot;

        private Vector3 previousGround;
        private float stepPhase;
        private bool wasSuppressed;

        private HipsSolver.Result heldHips;
        private float heldSway;
        private Vector3 heldLeftFoot, heldLeftNormal, heldRightFoot, heldRightNormal;

        public RigMetrics Metrics => metrics;

        private void Awake()
        {
            source = sourceBehaviour as ILocomotionSource;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (skin == null) skin = GetComponentInChildren<SkinnedMeshRenderer>();

            metrics = RigMetrics.Measure(animator, skin);
            clock = new PoseClock(poseFps);

            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            probe = ProbeGround;
            chain.Bind(springs);

            previousGround = GroundPlane();
            planner.Reset(previousGround, transform.forward, Vector3.up, metrics);
            heldLeftFoot = planner.Left.Position;
            heldRightFoot = planner.Right.Position;
            heldLeftNormal = Vector3.up;
            heldRightNormal = Vector3.up;
        }

        /// <summary>
        /// The ground plane under the character, in the same frame RigMetrics measured RootToSole:
        /// from <c>animator.transform</c>, not from this component's transform. The rig sits on a
        /// child of the mover, and this model's pivot is at the waist — 0.9264 m above the sole —
        /// so mixing the two frames buries the character by nearly a metre.
        /// </summary>
        private Vector3 GroundPlane()
        {
            Transform root = animator != null ? animator.transform : transform;
            return root.position - Vector3.up * metrics.RootToSole;
        }

        private bool ProbeGround(Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal)
        {
            RaycastHit hit;
            if (Physics.Raycast(from, Vector3.down, out hit, maxDistance, groundMask, QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
                normal = hit.normal;
                return true;
            }

            point = Vector3.zero;
            normal = Vector3.up;
            return false;
        }

        private void LateUpdate()
        {
            if (source == null || !metrics.IsValid || hipsBone == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            Vector3 ground = GroundPlane();
            Vector3 facing = source.Facing.sqrMagnitude > 1e-6f ? source.Facing.normalized : transform.forward;

            bool suppressed = legWeight <= 0.001f;
            if (wasSuppressed && !suppressed)
            {
                // Coming back from a full-body clip. The planted positions and the spring
                // velocities describe a pose that no longer exists; resuming from them makes the
                // first step after standing up kick backwards.
                planner.Reset(ground, facing, Vector3.up, metrics);
                hips.Reset();
                chain.ResetMotion();
                heldLeftFoot = planner.Left.Position;
                heldRightFoot = planner.Right.Position;
            }

            wasSuppressed = suppressed;

            float horizontalDisplacement = Vector3.ProjectOnPlane(ground - previousGround, Vector3.up).magnitude;
            previousGround = ground;

            float speed = Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up).magnitude;
            WrongnessProfile wrongness = Wrongness.Evaluate(source.Wrongness);
            float strideLength = metrics.Scaled(strideFactor);
            float stepInterval = StridePhase.StepInterval(strideLength);

            if (stepInterval > 0f)
            {
                stepPhase = Mathf.Repeat(stepPhase + horizontalDisplacement / stepInterval, 1f);
            }

            if (source.IsGrounded && !suppressed)
            {
                planner.Tick(
                    dt, ground, facing, Vector3.up,
                    horizontalDisplacement, source.YawRate, speed,
                    strideLength, metrics.Scaled(arcFactor),
                    swingDuty, swingCeiling, maxSlopeDegrees,
                    metrics, wrongness, probe);
            }

            // World foot targets and the hips' local offsets step on the pose grid; the IK solve and
            // the hips' tracking of the capsule do not. See design/12.
            bool tick = clock.Tick(Time.time);
            if (tick)
            {
                heldLeftFoot = planner.Left.Position;
                heldLeftNormal = planner.Left.Normal;
                heldRightFoot = planner.Right.Position;
                heldRightNormal = planner.Right.Normal;

                heldHips = hips.Solve(
                    dt,
                    heldLeftFoot.y - ground.y,
                    heldRightFoot.y - ground.y,
                    source.Acceleration, facing, source.LandingImpact,
                    stepPhase, strideLength, metrics,
                    bobFactor, leanPerAcceleration, maxLeanDegrees, yawLagTime,
                    squatFactorPerImpact, squatRecoveryTime);

                heldSway = HipsSolver.LateralSway(stepPhase, metrics, wrongness);
            }

            source.ConsumeLandingImpact();

            ApplyHips(ground, facing);
            ApplyLeg(leftUpperLeg, leftLowerLeg, leftFoot, heldLeftFoot, heldLeftNormal, facing);
            ApplyLeg(rightUpperLeg, rightLowerLeg, rightFoot, heldRightFoot, heldRightNormal, facing);

            chain.Tick(dt, springs, source.Acceleration, bodyWeight, tick);
        }

        private void ApplyHips(Vector3 ground, Vector3 facing)
        {
            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;

            Vector3 target = hipsBone.position;
            target.y = Mathf.Lerp(hipsBone.position.y, ground.y + heldHips.Height, legWeight);
            target += right * (heldSway * legWeight);
            hipsBone.position = target;

            // About the character's own right and forward, not world X and Z. Applied about world
            // axes the lean is only correct when the character faces +Z: at 90 degrees of yaw a
            // forward acceleration leans it sideways, and at 180 it leans backwards.
            Quaternion lean = Quaternion.AngleAxis(heldHips.Pitch * legWeight, right)
                              * Quaternion.AngleAxis(heldHips.Roll * legWeight, facing)
                              * Quaternion.AngleAxis(heldHips.YawLag * legWeight, Vector3.up);
            hipsBone.rotation = lean * hipsBone.rotation;
        }

        private void ApplyLeg(
            Transform upper, Transform lower, Transform foot,
            Vector3 footTarget, Vector3 footNormal, Vector3 facing)
        {
            if (upper == null || lower == null || foot == null || legWeight <= 0.001f)
            {
                return;
            }

            Vector3 mid, end;
            TwoBoneIk.Solve(upper.position, metrics.Thigh, metrics.Shin, footTarget, facing, out mid, out end);

            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, mid - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, end - mid) * lower.rotation;
            foot.rotation = Quaternion.FromToRotation(foot.up, footNormal) * foot.rotation;
        }

        private void OnDrawGizmos()
        {
            if (!drawGizmos || !Application.isPlaying || !metrics.IsValid)
            {
                return;
            }

            Gizmos.color = planner.Left.Swinging ? Color.yellow : Color.green;
            Gizmos.DrawWireSphere(planner.Left.Position, metrics.Scaled(0.08f));
            Gizmos.color = planner.Right.Swinging ? Color.yellow : Color.green;
            Gizmos.DrawWireSphere(planner.Right.Position, metrics.Scaled(0.08f));

            Vector3 ground = GroundPlane();
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(ground, ground + Vector3.up * heldHips.Height);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(ground, metrics.Scaled(0.04f));
        }
    }
}
```

- [ ] **Step 2:** `refresh_unity`, `read_console` — 0 errors.
- [ ] **Step 3: Run the whole EditMode suite.** `ProceduralLocomotionTests` all green; elsewhere only
  the two known `AsciiRuntimeControllerTests` failures.
- [ ] **Step 4: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/ProceduralRig.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: orchestrator with pose clock, character-frame lean and one ground frame"
```

---

### Task 15: Bench in the scene — human step, do not automate

**Files:** `Assets/Game/Scenes/Tests/DarkFantasy_Test.unity`

Left for a human to do with the editor open, because it needs play mode and eyes. The scene also
carries an uncommitted user change (ZombieRigged yawed to 75°) that must not be clobbered.

Bench object at the start of `F_SprintLane`, world `(-13, 1.2, -13)` — that world Y is the **sole
plane**, i.e. the top of the lane, not the centre of anything.

| Component | Setting | Why this number |
|---|---|---|
| `CharacterController` | height `RigMetrics.Height` = **1.8115**, radius **0.25**, skin width **0.025** | Skin width is Unity's own guidance of 10% of the radius, and it is not cosmetic here — it enters the ground plane below. |
| | centre **(0, 0.8808, 0)** = `(0, height/2 - skinWidth, 0)` | `DebugMover.GroundPoint` reports `position + centre - up * (height/2 - skinWidth)`, so this centre puts the capsule's ground plane exactly on the bench object's own origin: `transform.position` **is** the plane the character stands on, and the world Y above can be read off the lane directly. The first edition said `(0, 0.9, 0)`, which is neither `height/2` nor `height/2 - skinWidth` and leaves the plane 0.019 m off. |
| `DebugMover`, `ProceduralRig` | — | On the same object as the controller. |
| child `zombie-rigged.fbx` | local **(0, 0.9264, 0)** = `(0, RigMetrics.RootToSole, 0)` | **Not local zero.** This model's pivot is at the waist, `RootToSole` = 0.9264 m above its own soles, so a child at local zero drops the mesh that far through the capsule's ground plane — the first edition asked for local zero and a 1.81-high capsule centred at 0.9 in the same breath, which cannot both be right. |

`RootToSole` is a **placement value only**: it is what puts the mesh on the capsule and nothing in
the runtime reads it. The rig takes the plane it stands on from `ILocomotionSource.GroundPoint`,
which comes off the collider (`CapsuleGround.Point`), so getting the child's local Y wrong now
misaligns the mesh against the capsule and nothing else — it no longer drags the foot targets, the
ground probes and the pelvis height along with it.

Springs — head softest, it is 38% of this character's height and its lag is the most visible thing
in the system:

| Bone | Stiffness | Damping | Deg/accel | MaxDeg | Axis | SwingLever |
|---|---|---|---|---|---|---|
| `LeftUpperArm` | 90 | 14 | 1.6 | 45 | (1,0,0) | (0, 0.707, 0.707) |
| `RightUpperArm` | 90 | 14 | 1.6 | 45 | (1,0,0) | (0, 0.707, 0.707) |
| `Head` | 55 | 9 | 2.4 | 25 | (1,0,0) | (0, 0.707, 0.707) |
| `Chest` | 120 | 18 | 0.8 | 12 | (1,0,0) | (0, 0.707, 0.707) |

**The lever column is not optional and the first edition of this table did not have it.** Left at
zero, `SpringChain.ResolveLever` measured the lever off the bone's children — i.e. straight down the
bone — and `drive = dot(a, cross(axisWorld, leverWorld))` then annihilates the vertical component of
the acceleration *exactly*: lever (0,−1,0) crossed with axis (1,0,0) is (0,0,−1), whose dot with a
purely vertical take-off is zero. Every one of these four springs would integrate, clamp and write a
rotation every frame while being blind to the jump — the one behaviour design/12 puts first in
«Почему развернули решение» and the one this checklist asks the tester to look for.

The vectors above are the bone direction tilted **45°** about the swing axis, which is the split
`SpringChain.DeriveLever` derives when nothing is typed: `cos` of the tilt lands on the across-the-
segment response (the walk's arm swing off horizontal acceleration) and `sin` on the along-it one
(the jump off vertical acceleration), so 45° is the one angle that does not silently prefer one of
the two. They are written here for a bone whose local +Y runs down the segment — **which nothing on
this rig has ever recorded.** `Bind` logs the vector it measured and derived, in the bone's own local
frame, at three decimals; read it off the console on the first play and type *that* in.

The tilt direction (`+axis × bone`) is the one thing a bone chain cannot tell you, so it is decided
here, on the bench. **If the arms throw *up* at take-off instead of falling, negate the lever's tilt
component — `(0, 0.707, -0.707)` for the table above — and do *not* touch `SwingAxis`.** With a lever
typed in, flipping the axis is a bit-exact no-op: `drive = dot(a, cross(axisWorld, leverWorld))`
negates with the axis and the write is `AngleAxis(angle, axis)`, so
`AngleAxis(-angle, -axis) == AngleAxis(angle, axis)` and the pose is identical to the last bit.
`CheckVerticalResponse` passes for both signs — the gain is 0.707 either way — so the console says
nothing, and the natural reading of "I flipped it and the arms still throw up" is that the spring is
dead or that `SpringChain` is ignoring the field. Neither is true. Flipping `SwingAxis` only works
while the lever is being *derived*, because `DeriveLever` then rebuilds it from the flipped axis as
`(bone − axis × bone)/√2` — the same negation, done for you. Negating `DegreesPerAcceleration` also
flips the take-off, but it reverses the walk's arm swing with it; negating the tilt component flips
the along-the-bone half (the jump) and leaves the across-the-bone half (the walk) alone.

Any spring that still cannot feel a vertical shove logs an **error** naming the bone and the measured
gain (`SpringChain.CheckVerticalResponse`). A declared lever is respected rather than repaired, but
it is never silent.

What to look for, in order: feet stay on `C_Steps` and `D_Slopes` without sinking or floating;
at the lip of `A_GapLane` the target pulls back instead of stepping into the gap; walking off any
ledge, the pelvis starts down with the capsule instead of hanging on the lip and then dropping 6 cm
at once — and the same at the *other* end of the contact grace, over a `D_Slopes` crest or any step
down shorter than 6 cm, where contact comes back rather than staying away: the pelvis must carry on
with the capsule instead of popping back up by the drop; on jump the arms fall at take-off and
overshoot up on landing with no jump clip anywhere;
the landing squat is the same depth every time rather than a different one per landing; `poseFps` 12
versus 15 with the ASCII pass on.

Verify the metrics on the live bench before tuning anything — `Height 1.8115`, `LegLength 0.5191`,
`AnkleHeight 0.0605`, `RootToSole 0.9264`. A mismatch means the rig changed and the factors are
being tuned against the wrong numbers.

---

## Known gap

Airborne `tuck` and `reach` from the spec's jump section are still unimplemented. They need the
planner disabled and the legs driven directly, which is a different path from the planted-foot IK.
Deliberately deferred until the grounded case is confirmed on the bench: the sign trap in
`reach = clamp01(verticalSpeed / terminalVelocity)` is only checkable against a real fall.

What is **not** deferred any more is the rig staying on its collider up there. `FootPlanner.Hang`
holds both feet in the rest stance under the body every airborne frame, so the pelvis rides the
capsule one for one and the legs stay inside the chain — see `RestStance` for why leaving the
targets on the take-off floor detached the entire mesh rather than merely over-reaching the legs.
Until `tuck`/`reach` land, expect the bench jump to read as the character floating up and down in a
standing pose: wrong-looking, but bounded and attached.

---

## Reach budget rebalance (2026-07-28)

The pelvis was solved against the far end of the leg's annulus only, with three separate demands
walking it down from that ceiling and nothing underneath. Rebalanced, all three derived off the rig:

| Was | Now | Why |
|---|---|---|
| `bobFactor 0.1` → `Scaled(0.1) = 0.0519` m, free-running sine | `bobScale` 0..1 on a derived amplitude `HipsHeightForReach(0) - HipsHeightForReach(StepInterval) = 0.0379` m, crest at the footfall | the tuned metre was 37% more travel than the envelope has; the free phase put 0.0260 m of it at the footfall, the one moment the annulus is tight at **both** ends |
| reach ceiling only | ceiling **and** fold floor — `RigMetrics.FoldLimit`, `FoldSpan`, `HipsHeightForFold`, `HipsHeight.Floor` | `TwoBoneIk` folds the shin flat back along the thigh inside `|Thigh-Shin|`, as silently as it straightens past the chain. On this rig that radius is 0.1888, **40% of the whole chain** |
| `maxSlopeDegrees 55` typed in | appetite, capped by `SlopeBudget.MaxDegrees` → **48°** here | past 48° the low foot's reach ceiling has crossed below the high foot's fold floor: no pelvis height serves both, whatever the solver does |
| `hipsDescentFactor 0.4` typed in | appetite, raised by `SlopeBudget.DescentFactor` → **0.4324** here, capped at the fold end | 0.4 started binding at 46° and held the pelvis above the trailing foot's own envelope — over-reach produced by the limit that exists to prevent it (+0.0680 at 55°, past `LegChain`) |
| joint excursion as a scalar reserve, three chords summed, handed to both feet | `HipsSolver.JointShift` — the actual per-joint displacement, applied to the geometry | a roll drops one joint and raises the other, a yaw lag swings one forward and one back, so each leg paid for the other's swing. 14° roll + 25° yaw lag cost 0.1396 m of crouch for a pose that geometrically costs 0.0434 |

`RigMetrics.HipsHeightForReach(float,float)` and `ReachSpan(float,float)` — the `reachMargin`
overloads — are deleted with the reserve they existed for.

### Open, found while measuring and **not** fixed here

`FootPlanner` cannot walk a ramp steeper than about 40°. `Reset` and `Hang` place both feet through
`RestStance`, which never probes, so they land on a horizontal plane with `Normal = up`; `PlantDrift`
then measures the body climbing off that plane and exceeds `contactGrace` (0.0623 m) in ~10 frames at
45°, while a footfall — the only thing that re-probes — is ~27 frames away. Both feet read stale,
`Tick` takes the both-stranded branch and `Reset`s, and the loop sustains itself: the character walks
`D_Slopes` in a flat rest stance with the gait re-phased every few frames. Measured at 45° and 48°;
20° is fine because the footfalls keep ahead of the drift. This is why
`HipsSolver_WalkingASlopeKeepsEveryFootOutsideTheFoldLimit` places the ramp stance by hand instead of
walking into it.

---

## Fold end, second pass (2026-07-28)

The fold floor added above was solved at the wrong horizontal offset, in three places, for one
reason. Every one of them read the near end of the annulus where the foot *is* rather than where it
*gets to*, and the near end is the one the stroke walks into.

A planted foot lands at `+StepInterval` from its own hip and leaves stance at `-StepInterval`, so
its offset from that hip runs **down through zero** over the first half of its stance. The reach
ceiling already had `designedHorizontal` as a floor against exactly this — solve the far end for the
widest the foot gets — and the near end had nothing but the instantaneous reading, which
`ProceduralRig` then holds for a whole 12 fps pose cell while `ApplyHips` keeps the pelvis's
horizontal on the capsule every frame (it overwrites only `.y`). One cell is 0.0333 m of walk.

| Where | Was | Now |
|---|---|---|
| `HipsSolver.FoldHeightFor` | `FoldSpan(‖footFromHip − jointShift‖)`, the instantaneous offset | `FoldSpan(0)` — the narrowest the offset ever gets, the mirror of `designedHorizontal` on the reach side |
| `SlopeBudget.MaxDegrees` | high foot held to `FoldSpan(AnkleHeight·sin θ)` | `FoldSpan(0)`, same reason: the tilted ankle offset is one instant, the sweep through zero is not. Cap **49° → 48°** |
| `SlopeBudget.DescentFactor` | `max(appetite, spread/LegLength)`, unbounded above | capped at `ReachSpan(interval) − FoldSpan(0)` = 0.2273 m, factor 0.4379. **0.4471 → 0.4324** |

The `MaxDegrees` break condition and the `DescentFactor` cap are the *same inequality* rearranged —
`ReachSpan(h+lift) − h·tan θ ≥ FoldLimit` ⟺ `spread ≤ ReachSpan(h) − FoldLimit` — so the cap can
only bind for a slope `MaxDegrees` would already have refused. The two cannot come apart.

### What each one cost, measured

- **Fold floor.** Replaying the placed ramp stance with the pose cell held: 0.1795 from the joint at
  the derived cap, against `TwoBoneIk`'s own clamp of `|Thigh − Shin|` = 0.1851. With a landing
  squat, 0.1700. The shin laid flat back along the thigh and the foot left up to 1.2 cm short of its
  world target, silently — `ReachEnvelope.Clamp` deliberately does not clamp the near end.
- **Descent budget.** `DescentFactor` is evaluated once at the derived cap and spent on *every* kind
  of ground, flat included, so 0.4471 authorised step-downs 2.4 cm deeper everywhere.
  `FootPlanner.StepDownBudget` commits to exactly that drop. Walk off a ledge deeper than
  `Scaled(0.4471) = 0.2321` and the standing foot sits 0.1840 from its own joint — inside the raw
  clamp. The fold floor could not catch it: `floor = Min(floorRaw, solved)` and `floorRaw` (0.2463)
  was above `solved` (0.2415), so the Min took the breach by design.

Both fixed, the invariant is held **exactly** at `FoldLimit` 0.18880 across the whole placed sweep —
flat, ±20°, ±40°, ±45°, ±cap — with the pose cell held and the bob on, and the ledge case sits at
0.19164.

### Tests

- `HipsSolver_FoldFloorSurvivesThePoseCellTheSolveIsHeldFor` — the placed ramp stance of
  `…KeepsEveryFootOutsideTheFoldLimit`, but measured one pose cell *after* the solve, with the
  pelvis's horizontal having followed the capsule and the height and foot targets still the tick's.
- `SlopeBudget_DescentBudgetStaysInsideTheFoldEndItIsSpentAgainst` — the budget against
  `ReachSpan(interval) − FoldSpan(0)`, then the same thing through `HipsSolver`: step off a ledge
  deeper than the budget and check the standing leg.

74 EditMode tests in `ProceduralLocomotionTests`, all green. Whole suite 140, the only 2 failures
the documented `AsciiRuntimeControllerTests` float-epsilon pair.

### Still open

`hipsDescentFactor` is only ever *raised* by `DescentFactor`; a serialized appetite already past the
fold end would still be returned as typed. That is a different defect from this one and belongs to
whoever types it, but nothing currently checks it.

`DescentFactor` and `MaxDegrees` both take the plain `strideLength`, not the wrongness-skewed
stepping stride `HipsSolver` solves its own envelope against. A profile that stretches one side's
stride widens `horizontalReach`, shrinks `ReachSpan(hz)` and therefore shrinks the real fold
headroom — so both budgets are optimistic by that much at wrongness > 0. The signatures do not carry
the profile; deferred rather than smuggled in.

---

## Landing, contact grace and the springs that make the jump read (2026-07-28)

Three things stood between the rig and design/12's jump — «отброс рук на отрыве и выброс вверх на
приземлении выпадают **сами**, из инерции». Each of them produced **exactly zero** of the intended
response, and each was silent.

| Was | Now | Why |
|---|---|---|
| Task 15's spring table had no `SwingLever` column, so all four springs bound with the field at its default zero and `ResolveLever` fell back to the direction of the bone's children | the column is stated, and `SpringChain.DeriveLever` tilts the measured bone direction 45° about the swing axis when nothing is typed; `CheckVerticalResponse` logs an **error** for any lever that still cannot feel a vertical shove | a lever along an upright or hanging bone annihilates the vertical component of the acceleration exactly — lever (0,−1,0) × axis (1,0,0) = (0,0,−1), dotted with a vertical take-off = 0. Measured: **0.000° of swing** under 10 m/s² straight up |
| `HipsSolver.Solve` added the landing impulse and then `MoveTowards`'d it to zero over the *whole* `secondsSinceLastSolve` | recovery first, impulse second; and the recovery is an exponential with `squatRecoveryTime` as an actual time constant, the same integrator as the yaw lag above it | the impulse was charged the time that elapsed **before it existed**, up to a 1/12 s pose cell. One cell of the old rate is `Scaled(0.3)/0.25/12` = **0.0519 m**, larger than the deepest squat this mover can produce (terminal 4.7238 × `Scaled(0.02)` = **0.0490 m**), so the rendered depth was a function of where in the cell the touchdown fell. Measured: **0.000 m** |
| `FootPlanner.Step` held the plant through a contact dropout and left `Hanging` false, so `ProceduralRig` measured the feet from the live plane and placed the pelvis on it | `FootPlanner.PlantGround` holds the plane the plant was measured against; `ProceduralRig` solves against it and adds `ground.y − PlantGround.y` to the pelvis afterwards | measured from the live plane, `footY − groundY` grows by exactly what the body has dropped and the two ground terms cancel: `hipsWorldY = footY + rest`, constant in world. The pre-fix airborne bug verbatim, ending in a pop of up to `contactGrace` = `Scaled(0.12)` = 0.0623 m, **12% of LegLength**, on every ledge of `E_Heights`, every lip of `A_GapLane` and every stair tread. Measured: **0.000 m** of pelvis against the body's first free-fall frame of 0.00194 m |

### Why 45° is a derivation and not a tuned number

`drive = dot(a, cross(axis, lever))`, so what a lever really names is the acceleration direction the
bone answers to: `u = axis × lever`. Write the lever as `cos(t)·bone + sin(t)·(axis × bone)` and that
direction comes out `cos(t)·(axis × bone) − sin(t)·bone` — the across-the-segment response scaled by
`cos`, the along-it one by `sin`. A lever along the bone is `t = 0`: full response across the
segment, **exactly none** along it, and on a hanging arm or an upright head "along the segment" *is*
the vertical.

Nothing on this rig records where a segment's mass sits — `RigMetrics` measures no such offset, the
mesh ships with Read/Write disabled, and design/12 records none — so the tilt cannot be measured. It
can be *reasoned*: `sin` and `cos` are equal at 45° and nowhere else, so that is the one tilt which
does not silently prefer the jump over the walk's arm swing or the other way round. The test asserts
both responses come out within 0.5° of each other.

The *sign* of the tilt is the one thing that stays a bench call: it decides whether an upward shove
swings the bone positive or negative, and that depends on how the exporter oriented the local frame.
Flip `SwingAxis` if the arms throw up at take-off instead of falling.

### Why the pelvis needed a second plane

`HipsSolver.Solve` measures the foot offsets from a plane and returns a height above that same plane;
`ApplyHips` adds a plane back on. On every grounded frame those are one number and the composition is
exact — that is what `heldGround` was added for, and it stays. Airborne they are one number too,
because `Hang` rides the feet on the body.

Inside the contact grace they come apart, and that is the whole defect: the feet are still on the lip
and the capsule is not. So the plant keeps its plane (`FootPlanner.PlantGround`, held for exactly the
frames `Step` holds the plant) and the body keeps its own, and the difference is added to the pelvis
afterwards — design/12's «таз следует за root» row, the one marked «не квантуется».

The two agree on the frame the grace opens and on the frame it closes: `Hang` puts the feet back
under the body and sets `plantGround` to the live plane in the same call, so the give-up frame is one
more frame of falling rather than the banked drift arriving at once. The test asserts both ends.

### Tests

- `SpringChain_TheTakeOffSwingsTheArmEvenThoughNobodyTypedALever` — Task 15's arm row built by hand
  on a real `Transform` chain, no lever typed, 0.5 s of 10 m/s² straight up. Red at **0.0°**. Also
  asserts the horizontal response matches the vertical one, i.e. the walk was not sold to buy the
  jump.
- `SpringChain_ALeverAlongTheBoneIsReportedRatherThanQuietlyAccepted` — a *declared* along-the-bone
  lever is respected, produces `< 1e-3` degrees, and logs an error (`LogAssert.Expect`).
- `HipsSolver_ALandingSquatSurvivesThePoseCellItLandedIn` — the deepest landing the bench can show,
  measured at the tick it lands in. Red at **0.0 m** against 0.04904. Then one `squatRecoveryTime`
  later it is at `1/e` of the peak.
- `FootPlanner_APlantHeldThroughADropoutStillLetsThePelvisFollowTheBody` — walk, then five 60 fps
  frames of real free fall (gravity −14), all inside the grace, composing the pelvis exactly as
  `ApplyHips` does. Red at **0.0 m** of pelvis on the first frame. Then one more frame past the
  grace, asserting the give-up is not a step.

78 EditMode tests in `ProceduralLocomotionTests`, all green. Whole suite 144, the only 2 failures the
documented `AsciiRuntimeControllerTests` float-epsilon pair.

### Still open after this group

`squatFactorPerImpact` is still a tuned factor with nothing to be right against: the deepest squat
it can produce (0.0490 m) is not derived from anything, it is whatever `0.02 × LegLength × terminal`
happens to be. Now that `squatRecoveryTime` is a real time constant the depth is the only part of the
landing left untethered, and the natural derivation — a fraction of the reach envelope's own
headroom, the way `BobAmplitude` is — was not attempted here.

A gait with `swingDuty > 1` opens a flight phase in which *both* feet are mid-arc above the ground,
and `HipsHeight.Solve` reads a swinging foot's arc position, so the pelvis rises with the arc while
neither foot is carrying anything. Nothing here touches that; the default duty is 0.7, so no flight
phase exists on the bench yet.

A body that *rises* by up to `contactGrace` while ungrounded — a slow lift rather than a jump, whose
first 60 fps frame would already exceed the grace — now carries the pelvis up away from planted feet
by that much, which can put a foot outside `ReachLimit` by up to 0.0623 m. `ReachEnvelope.Clamp`
bounds it, exactly as it bounds every other prediction residue, but nothing tests it.
