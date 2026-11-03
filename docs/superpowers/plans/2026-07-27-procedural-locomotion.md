# Procedural Locomotion Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

> ⚠️ **Tasks 0–6 are done and committed. Tasks 7–12 of this document are SUPERSEDED by
> `2026-07-27-procedural-locomotion-part2.md` and must not be implemented as written here.**
>
> An audit of the finished maths core found three blockers and eight majors in Tasks 7–12, and the
> code they show is written against a `RigMetrics` and a `WrongnessProfile` that no longer exist —
> the fix agents on Tasks 1–6 added `HipToJointDrop`, `IkRootHeight`, `RestLegSpan`,
> `HipsHeightForReach`, `StridePhase.StepInterval`, and renamed `LateralSway` to
> `LateralSwayFactor`. Pasting the code below would not compile, and where it did it would put the
> pelvis 22% too high, bury the ground plane by 0.93 m, and silently discard two of every three
> steps. Tasks 0–6 below remain accurate as a record of what was built.

**Goal:** Replace clip-based walk/run/jump for the zombie character with a procedural rig — a distance-driven step planner, two-bone leg IK, a spring-driven upper body, and a jump that falls out of the springs instead of a clip.

**Architecture:** One orchestrator (`ProceduralRig`) runs everything in a single `LateUpdate` in a fixed order, writing over whatever the Animator produced. All stateless maths lives in one static file (`LocomotionMath`) and is unit-tested without a scene; the stateful pieces (`FootPlanner`, `HipsSolver`, `SpringChain`) are thin wrappers around it. Every tunable is a multiplier of a value measured off the rig at `Awake` (`RigMetrics`) — no absolute numbers.

**Tech Stack:** Unity 6000.5.4f1, C#, NUnit EditMode tests in `Assembly-CSharp-Editor` (no asmdef — tests there are auto-discovered), new Input System for the debug mover.

**Spec:** `../../../design/12-procedural-locomotion.wip.md` (outside the repo, at `C:\unity\darkFantasy\design\`)

---

## File Structure

| File | Responsibility |
|---|---|
| `Assets/Game/Scripts/Locomotion/RigMetrics.cs` | Measures the rig once. Pure data + one measuring function. Everything else asks it for lengths. |
| `Assets/Game/Scripts/Locomotion/LocomotionMath.cs` | Every stateless calculation: stride phase, step arc, two-bone IK, foot target resolution, hips height, wrongness profile. No `MonoBehaviour`, no scene access. |
| `Assets/Game/Scripts/Locomotion/ILocomotionSource.cs` | The interface the rig reads. Decouples the rig from whatever moves the character. |
| `Assets/Game/Scripts/Locomotion/DebugMover.cs` | Test-bench implementation of `ILocomotionSource`. WASD + auto route. |
| `Assets/Game/Scripts/Locomotion/FootPlanner.cs` | Holds per-foot state (planted/swinging, phase) and calls into `LocomotionMath`. |
| `Assets/Game/Scripts/Locomotion/HipsSolver.cs` | Hips height, bob, lean, yaw lag. |
| `Assets/Game/Scripts/Locomotion/SpringChain.cs` | Angular spring-damper on arms, head, chest. Fixed 120 Hz substep. |
| `Assets/Game/Scripts/Locomotion/ProceduralRig.cs` | The single `LateUpdate`. Owns order, zone weights, quantisation, gizmos. |
| `Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs` | All EditMode tests. Namespace `DarkFantasy.EditorTests`, matching `MovementSpeedTests.cs`. |

Runtime namespace is `DarkFantasy.Locomotion`. The existing runtime namespace is `DarkFantasy`; the sub-namespace keeps the new eight files from crowding it.

## Conventions this plan follows

- **Running tests:** through the `unityMCP` tool `run_tests` with `mode: EditMode`, then poll `get_test_job` with `wait_timeout: 60`. There is no `dotnet test` here.
- **Baseline:** 53 EditMode tests, 51 pass / 2 fail. The two failures are pre-existing float-epsilon comparisons in `AsciiRenderer.Tests.AsciiRuntimeControllerTests` (see `AGENTS.md`). A third, `Apply_AssetBackedTemplateRemainsUnchanged`, flips depending on whether `Apply Design 04+05` has touched the material. **Do not chase these.** Only failures in `ProceduralLocomotionTests` are yours.
- **After every code change:** `refresh_unity`, then `read_console` looking for `error CS`. A change is not done until the console is clean.
- **Commits:** the working tree already carries today's animation work (modified `zombie-rigged.fbx`, `DarkFantasy_Test.unity`, `AnimationTester.cs`, new `Assets/Game/Art/Animations/`). Task 0 commits that separately so the locomotion history stays clean.

---

### Task 0: Branch and commit the existing work

**Files:**
- Modify: nothing new — commits the current working tree

- [ ] **Step 1: Confirm what is uncommitted**

```bash
git -C C:/unity/darkFantasy/DarkFantasy status --short
```

Expected: modified `Assets/Game/Art/Models/zombie-rigged.fbx`, `Assets/Game/Art/Models/zombie-rigged.fbx.meta`, `Assets/Game/Scenes/Tests/DarkFantasy_Test.unity`, `Assets/Game/Scripts/AnimationTester.cs`, and untracked `Assets/Game/Art/Animations/`.

- [ ] **Step 2: Commit the animation work already on disk**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Art Assets/Game/Scenes Assets/Game/Scripts/AnimationTester.cs docs/superpowers/plans
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Mixamo animations, mirrored rig fix, animation tester with pose-fps stepping"
```

`AGENTS.md` and `design/` sit at `C:\unity\darkFantasy\`, one level above the repository root — they cannot be staged from here and are not versioned. Do not try.

- [ ] **Step 3: Branch off main**

```bash
git -C C:/unity/darkFantasy/DarkFantasy checkout -b procedural-locomotion
```

Creating a branch at HEAD changes no files, so the open Unity editor sees nothing and will not reimport.

- [ ] **Step 4: Create the folder**

```bash
mkdir -p C:/unity/darkFantasy/DarkFantasy/Assets/Game/Scripts/Locomotion
```

---

### Task 1: RigMetrics — measure the rig, kill the magic numbers

**Files:**
- Create: `Assets/Game/Scripts/Locomotion/RigMetrics.cs`
- Test: `Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs`

- [ ] **Step 1: Write the failing test**

Create `Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs`:

```csharp
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// Covers every stateless piece of the procedural locomotion rig. Nothing here touches a
    /// scene: the maths is deliberately separated from the MonoBehaviours so it can be run
    /// without an Animator, exactly like MovementSpeedTests does for the controller.
    /// </summary>
    public class ProceduralLocomotionTests
    {
        /// <summary>Measured off zombie-rigged.fbx on 2026-07-27. Used so the derived
        /// values in these tests read against a real character, not invented numbers.</summary>
        private static RigMetrics Zombie()
        {
            return new RigMetrics
            {
                Height = 1.8115f,
                LegLength = 0.5191f,
                Thigh = 0.3242f,
                Shin = 0.1391f,
                StanceWidth = 0.3640f,
                AnkleHeight = 0.0605f,
                RootToSole = 0.9264f,
                ArmLength = 0.5009f,
                HeadSize = 0.6910f,
                TorsoLength = 0.6021f,
            };
        }

        [Test]
        public void RigMetrics_LegChainIsThighPlusShin()
        {
            Assert.That(Zombie().LegChain, Is.EqualTo(0.4633f).Within(1e-4f));
        }

        [Test]
        public void RigMetrics_ReachLimitComesFromTheChainNotTheHipHeight()
        {
            RigMetrics m = Zombie();

            Assert.That(m.ReachLimit, Is.EqualTo(0.98f * m.LegChain).Within(1e-5f));
            Assert.That(
                m.ReachLimit,
                Is.LessThan(m.LegLength),
                "The knee sits low on this rig: the bone chain is shorter than hip height, " +
                "so using LegLength as the reach limit would ask for a pose the leg cannot hit.");
        }

        [Test]
        public void RigMetrics_FactorsScaleWithTheRig()
        {
            RigMetrics m = Zombie();

            Assert.That(m.Scaled(0.7f), Is.EqualTo(0.7f * m.LegLength).Within(1e-5f));

            RigMetrics twice = m;
            twice.LegLength = m.LegLength * 2f;
            Assert.That(
                twice.Scaled(0.7f),
                Is.EqualTo(2f * m.Scaled(0.7f)).Within(1e-5f),
                "Doubling the rig must double every derived length without touching the factor.");
        }
    }
}
```

- [ ] **Step 2: Run the test to verify it fails**

Run `run_tests` with `mode: EditMode`, `test_filter: ProceduralLocomotionTests`, then poll `get_test_job` with `wait_timeout: 60`.

Expected: compile error, `error CS0246: The type or namespace name 'RigMetrics' could not be found`.

- [ ] **Step 3: Write the implementation**

Create `Assets/Game/Scripts/Locomotion/RigMetrics.cs`:

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Every length the locomotion system is allowed to reason about, measured off the actual
    /// rig instead of typed in. Tunables are factors of these, so swapping the model or
    /// editing its proportions rescales the whole system without touching code.
    ///
    /// This matters more than it sounds: the zombie is not human-proportioned. Its legs are
    /// 0.287 of its height where a human is ~0.52, its head is 0.381 where a human is ~0.13,
    /// its thigh is 2.33x its shin where a human is about 1:1, and its arms are longer than
    /// its legs. Numbers lifted from human locomotion are off by roughly a factor of two.
    /// </summary>
    [System.Serializable]
    public struct RigMetrics
    {
        public float Height;
        public float LegLength;    // hips down to the sole, not the bone chain
        public float Thigh;
        public float Shin;
        public float StanceWidth;
        public float AnkleHeight;  // vertical only: the Foot bone is the ankle, not the sole
        public float RootToSole;
        public float ArmLength;
        public float HeadSize;
        public float TorsoLength;

        /// <summary>Sum of the two leg bones. Shorter than <see cref="LegLength"/> because the
        /// rest pose is not fully extended — this, not LegLength, bounds what IK can reach.</summary>
        public float LegChain => Thigh + Shin;

        /// <summary>Furthest a foot target may sit from the hip before the leg is asked to
        /// stretch. Kept just under the chain so the solver never sits exactly on the
        /// singularity.</summary>
        public float ReachLimit => 0.98f * LegChain;

        /// <summary>Turns a tunable factor into a length on this particular rig.</summary>
        public float Scaled(float factor) => factor * LegLength;

        public bool IsValid => Height > 0f && LegLength > 0f && Thigh > 0f && Shin > 0f;
    }
}
```

- [ ] **Step 4: Run the tests to verify they pass**

Run `run_tests` with `mode: EditMode`, `test_filter: ProceduralLocomotionTests`.

Expected: 3 passed, 0 failed.

- [ ] **Step 5: Check the console**

Run `read_console` with `types: ["error"]`. Expected: 0 entries.

- [ ] **Step 6: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion Assets/Game/Editor/Tests
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: RigMetrics so every tunable scales off the measured rig"
```

---

### Task 2: Measure RigMetrics off a live rig

**Files:**
- Modify: `Assets/Game/Scripts/Locomotion/RigMetrics.cs`

There is no unit test for this step — it needs an `Animator` and a skinned mesh, so it is verified by running it against the real model in Task 6 and comparing against the numbers already measured on 2026-07-27.

- [ ] **Step 1: Add the measuring function**

Append inside the `RigMetrics` struct in `Assets/Game/Scripts/Locomotion/RigMetrics.cs`:

```csharp
        /// <summary>
        /// Measures the rig in whatever pose it is currently in — call this from Awake before
        /// anything has posed it, so it reads the bind pose.
        /// </summary>
        public static RigMetrics Measure(Animator animator, SkinnedMeshRenderer skin)
        {
            var m = new RigMetrics();
            if (animator == null || skin == null || skin.sharedMesh == null)
            {
                return m;
            }

            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            Transform lUpLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Transform lLoLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform lFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lUpArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform lLoArm = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (hips == null || head == null || lFoot == null || rFoot == null)
            {
                return m;
            }

            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            Vector3[] verts = baked.vertices;
            Matrix4x4 toWorld = skin.transform.localToWorldMatrix;

            float soleY = float.PositiveInfinity;
            float topY = float.NegativeInfinity;
            for (int i = 0; i < verts.Length; i++)
            {
                float y = toWorld.MultiplyPoint3x4(verts[i]).y;
                if (y < soleY) soleY = y;
                if (y > topY) topY = y;
            }

            float footSoleY = LowestVertexOfBone(skin, baked, toWorld, "LeftFoot", soleY);
            Object.DestroyImmediate(baked);

            m.Height = topY - soleY;
            m.LegLength = hips.position.y - soleY;
            m.Thigh = lUpLeg != null && lLoLeg != null ? Vector3.Distance(lUpLeg.position, lLoLeg.position) : 0f;
            m.Shin = lLoLeg != null ? Vector3.Distance(lLoLeg.position, lFoot.position) : 0f;
            m.StanceWidth = Mathf.Abs(lFoot.position.x - rFoot.position.x);
            m.AnkleHeight = lFoot.position.y - footSoleY;
            m.RootToSole = animator.transform.position.y - soleY;
            m.ArmLength = lUpArm != null && lLoArm != null && lHand != null
                ? Vector3.Distance(lUpArm.position, lLoArm.position) + Vector3.Distance(lLoArm.position, lHand.position)
                : 0f;
            m.HeadSize = topY - head.position.y;
            m.TorsoLength = chest != null
                ? Vector3.Distance(hips.position, chest.position) + Vector3.Distance(chest.position, head.position)
                : Vector3.Distance(hips.position, head.position);
            return m;
        }

        /// <summary>
        /// Lowest world-space vertex weighted mostly to one bone. Used for the ankle offset:
        /// the sole under the foot, not the lowest point of the whole mesh, which on a posed
        /// rig can belong to the other leg.
        /// </summary>
        private static float LowestVertexOfBone(
            SkinnedMeshRenderer skin, Mesh baked, Matrix4x4 toWorld, string boneName, float fallback)
        {
            int boneIndex = -1;
            for (int i = 0; i < skin.bones.Length; i++)
            {
                if (skin.bones[i] != null && skin.bones[i].name == boneName)
                {
                    boneIndex = i;
                    break;
                }
            }

            if (boneIndex < 0)
            {
                return fallback;
            }

            var weights = skin.sharedMesh.GetAllBoneWeights();
            var perVertex = skin.sharedMesh.GetBonesPerVertex();
            Vector3[] verts = baked.vertices;

            float lowest = float.PositiveInfinity;
            int cursor = 0;
            for (int v = 0; v < perVertex.Length && v < verts.Length; v++)
            {
                int count = perVertex[v];
                for (int k = 0; k < count; k++)
                {
                    var w = weights[cursor + k];
                    if (w.boneIndex == boneIndex && w.weight > 0.5f)
                    {
                        float y = toWorld.MultiplyPoint3x4(verts[v]).y;
                        if (y < lowest) lowest = y;
                        break;
                    }
                }

                cursor += count;
            }

            return float.IsPositiveInfinity(lowest) ? fallback : lowest;
        }
```

Add `using UnityEngine;` is already present; no other change needed.

- [ ] **Step 2: Refresh and check the console**

Run `refresh_unity` with `scope: scripts`, `compile: request`, then `read_console` with `types: ["error"]`.

Expected: 0 errors.

- [ ] **Step 3: Run the existing tests to confirm nothing regressed**

Run `run_tests` with `mode: EditMode`, `test_filter: ProceduralLocomotionTests`. Expected: 3 passed.

- [ ] **Step 4: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/RigMetrics.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: measure RigMetrics from bones and the baked skin"
```

---

### Task 3: StridePhase — the step trigger

**Files:**
- Create: `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`
- Modify: `Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs`

- [ ] **Step 1: Write the failing tests**

Add to `ProceduralLocomotionTests`:

```csharp
        [Test]
        public void StridePhase_AStepIsHalfAStrideSoEachFootHoldsForExactlyOne()
        {
            RigMetrics m = Zombie();
            float stride = m.Scaled(0.7f);
            float interval = StridePhase.StepInterval(stride);

            Assert.That(
                interval,
                Is.EqualTo(stride * 0.5f).Within(1e-6f),
                "A stride is the full cycle and holds one step per foot.");

            bool step;
            int steps = 0;
            float accum = 0f;
            for (int i = 0; i < 4; i++)          // quarters of a stride: exact in binary floats
            {
                accum = StridePhase.Advance(accum, stride / 4f, interval, out step);
                if (step)
                {
                    steps++;
                }
            }

            Assert.That(
                steps,
                Is.EqualTo(StridePhase.StepsPerStride),
                "One stride of travel is two footfalls. Trigger once per stride instead and a " +
                "given foot only re-plants every second stride, dragging it a stride and a half " +
                "behind the hips — past the reach limit, where TwoBoneIk straightens and the " +
                "foot slides off its world target.");
        }

        [Test]
        public void StridePhase_TriggersExactlyAtTheStepInterval()
        {
            bool step;
            float accum = StridePhase.Advance(0f, 0.3f, 0.5f, out step);
            Assert.That(step, Is.False);
            Assert.That(accum, Is.EqualTo(0.3f).Within(1e-5f));

            accum = StridePhase.Advance(accum, 0.2f, 0.5f, out step);
            Assert.That(step, Is.True, "Reaching the step interval exactly must fire the step.");
            Assert.That(accum, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void StridePhase_CarriesTheRemainder()
        {
            bool step;
            float accum = StridePhase.Advance(0f, 0.8f, 0.5f, out step);

            Assert.That(step, Is.True);
            Assert.That(
                accum,
                Is.EqualTo(0.3f).Within(1e-5f),
                "Dropping the remainder would make fast movement drift out of phase.");
        }

        [Test]
        public void StridePhase_TurningInPlaceStillSteps()
        {
            RigMetrics m = Zombie();
            float yawRate = 180f * Mathf.Deg2Rad;      // half a turn per second
            float displacement = yawRate * 0.5f * (m.StanceWidth * 0.5f);

            bool step;
            float accum = 0f;
            for (int i = 0; i < 60 && !step; i++)
            {
                accum = StridePhase.Advance(
                    accum, displacement / 60f * 2f, StridePhase.StepInterval(m.Scaled(0.7f)), out step);
            }

            Assert.That(step, Is.True, "Spinning on the spot must eventually trigger a step.");
        }

        [Test]
        public void StridePhase_ZeroStepIntervalNeverSteps()
        {
            bool step;
            StridePhase.Advance(5f, 5f, 0f, out step);
            Assert.That(step, Is.False, "A zero stride must not divide by zero or spin the planner.");
        }
```

- [ ] **Step 2: Run to verify it fails**

`run_tests`, `mode: EditMode`, `test_filter: ProceduralLocomotionTests`.
Expected: `error CS0103: The name 'StridePhase' does not exist`.

- [ ] **Step 3: Write the implementation**

Create `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`:

```csharp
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
                accum -= stepInterval;
                step = true;
            }

            return accum;
        }
    }
}
```

- [ ] **Step 4: Run to verify it passes**

`run_tests`, `mode: EditMode`, `test_filter: ProceduralLocomotionTests`. Expected: 7 passed.

- [ ] **Step 5: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/LocomotionMath.cs Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: distance-driven stride phase"
```

---

### Task 4: TwoBoneIk — the leg solver

**Files:**
- Modify: `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`
- Modify: `Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs`

- [ ] **Step 1: Write the failing tests**

Add to `ProceduralLocomotionTests`:

```csharp
        [Test]
        public void TwoBoneIk_ReachableTargetIsHitExactly()
        {
            RigMetrics m = Zombie();
            var root = new Vector3(0f, m.LegLength, 0f);
            var target = new Vector3(0.1f, m.LegLength - m.ReachLimit * 0.9f, 0.1f);

            Vector3 mid, end;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out mid, out end);

            Assert.That(Vector3.Distance(end, target), Is.LessThan(1e-3f));
            Assert.That(Vector3.Distance(root, mid), Is.EqualTo(m.Thigh).Within(1e-3f), "Thigh must not stretch.");
            Assert.That(Vector3.Distance(mid, end), Is.EqualTo(m.Shin).Within(1e-3f), "Shin must not stretch.");
        }

        [Test]
        public void TwoBoneIk_UnreachableTargetStraightensInsteadOfStretching()
        {
            RigMetrics m = Zombie();
            var root = Vector3.zero;
            var target = new Vector3(0f, -(m.LegChain * 3f), 0f);

            Vector3 mid, end;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out mid, out end);

            Assert.That(
                Vector3.Distance(root, end),
                Is.EqualTo(m.LegChain).Within(1e-3f),
                "Out of range the leg extends to its full chain and stops — it must never stretch.");
            Assert.That(Vector3.Distance(root, mid), Is.EqualTo(m.Thigh).Within(1e-3f));
        }

        [Test]
        public void TwoBoneIk_DegenerateTargetProducesNoNaN()
        {
            RigMetrics m = Zombie();

            Vector3 mid, end;
            TwoBoneIk.Solve(Vector3.zero, m.Thigh, m.Shin, Vector3.zero, Vector3.forward, out mid, out end);

            Assert.That(float.IsNaN(mid.x) || float.IsNaN(mid.y) || float.IsNaN(mid.z), Is.False);
            Assert.That(float.IsNaN(end.x) || float.IsNaN(end.y) || float.IsNaN(end.z), Is.False);
        }

        [Test]
        public void TwoBoneIk_BendDirectionParallelToTheLegDoesNotProduceNaN()
        {
            RigMetrics m = Zombie();
            var target = new Vector3(0f, -m.LegChain * 0.5f, 0f);

            Vector3 mid, end;
            TwoBoneIk.Solve(Vector3.zero, m.Thigh, m.Shin, target, Vector3.down, out mid, out end);

            Assert.That(float.IsNaN(mid.x) || float.IsNaN(mid.y) || float.IsNaN(mid.z), Is.False,
                "A pole vector parallel to the limb is a degenerate cross product and must be handled.");
        }
```

- [ ] **Step 2: Run to verify it fails**

Expected: `error CS0103: The name 'TwoBoneIk' does not exist`.

- [ ] **Step 3: Write the implementation**

Append to `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`, inside the namespace:

```csharp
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
            end = distance >= chain ? root + direction * chain : target;
        }
    }
```

- [ ] **Step 4: Run to verify it passes**

Expected: 11 passed.

- [ ] **Step 5: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/LocomotionMath.cs Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: analytic two-bone IK with straighten-on-overreach"
```

---

### Task 5: FootTarget — where the foot may be put down

**Files:**
- Modify: `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`
- Modify: `Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs`

The probe is injected as a delegate. Without that, this — the piece most likely to be wrong — would need a scene to test, and would therefore go untested.

- [ ] **Step 1: Write the failing tests**

Add to `ProceduralLocomotionTests`:

```csharp
        /// <summary>Flat ground at y = 0 everywhere. </summary>
        private static FootTarget.GroundProbe FlatGround()
        {
            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, 0f, from.z);
                normal = Vector3.up;
                return from.y >= 0f && from.y - 0f <= maxDistance;
            };
        }

        /// <summary>Flat ground that simply stops existing past a line — the edge of a platform.</summary>
        private static FootTarget.GroundProbe GroundEndingAt(float maxZ)
        {
            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, 0f, from.z);
                normal = Vector3.up;
                return from.z <= maxZ && from.y >= 0f && from.y <= maxDistance;
            };
        }

        [Test]
        public void FootTarget_OnFlatGroundTakesTheFirstProbeAndLiftsByAnkleHeight()
        {
            RigMetrics m = Zombie();
            var desired = new Vector3(0.2f, 0f, 0.5f);
            var hipsGround = new Vector3(0.2f, 0f, 0f);

            Vector3 target, normal;
            int attempts;
            bool found = FootTarget.Resolve(
                desired, hipsGround, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                m.AnkleHeight, FlatGround(), out target, out normal, out attempts);

            Assert.That(found, Is.True);
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(target.y, Is.EqualTo(m.AnkleHeight).Within(1e-4f),
                "The Foot bone is the ankle, not the sole: without the lift the foot sinks into the floor.");
            Assert.That(target.z, Is.EqualTo(0.5f).Within(1e-4f));
        }

        /// <summary>
        /// A ramp tilted by <paramref name="degrees"/> about +X that crosses y = 0 at
        /// z = <paramref name="crossZ"/>. The one thing the flat fakes cannot express: a normal
        /// that is not world up, on a surface shallow enough to be accepted.
        /// </summary>
        private static FootTarget.GroundProbe Slope(float degrees, float crossZ)
        {
            Vector3 slopeNormal = (Quaternion.AngleAxis(degrees, Vector3.right) * Vector3.up).normalized;

            // Derived from the normal rather than from the angle, so the surface and the normal
            // it reports cannot drift apart whichever way the rotation happens to turn.
            float gradient = -slopeNormal.z / slopeNormal.y;

            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, (from.z - crossZ) * gradient, from.z);
                normal = slopeNormal;
                return from.y >= point.y && from.y - point.y <= maxDistance;
            };
        }

        [Test]
        public void FootTarget_OnASlopeLiftsAlongTheSurfaceNormalNotWorldUp()
        {
            RigMetrics m = Zombie();

            foreach (float degrees in new[] { 30f, 50f })
            {
                // The probe column crosses the ramp exactly at y = 0, so the hit point is the
                // desired spot itself and everything left over is the ankle lift.
                var desired = new Vector3(0f, 0f, 0.5f);

                Vector3 target, normal;
                int attempts;
                bool found = FootTarget.Resolve(
                    desired, Vector3.zero, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                    m.AnkleHeight, Slope(degrees, 0.5f), out target, out normal, out attempts);

                Assert.That(found, Is.True, degrees + " degrees is inside the 55 degree limit and must be walkable.");
                Assert.That(attempts, Is.EqualTo(1));

                Assert.That(
                    Vector3.Angle(normal, Vector3.up), Is.EqualTo(degrees).Within(1e-3f),
                    "The surface normal has to come back out, not the up vector that went in. The " +
                    "planner hands it straight to the foot's rotation, so returning up would lay the " +
                    "foot flat across a ramp and every flat-ground test would still pass.");

                Assert.That(
                    Vector3.Dot(target - desired, normal), Is.EqualTo(m.AnkleHeight).Within(1e-4f),
                    "The lift is measured along the normal: that is what keeps the sole on the ramp.");
                Assert.That(
                    Vector3.Distance(target, desired), Is.EqualTo(m.AnkleHeight).Within(1e-4f),
                    "And it is only the lift — with the length along the normal already pinned, this " +
                    "leaves target - point no room to be anything but normal * ankleHeight.");

                float cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
                Assert.That(
                    target.y, Is.EqualTo(m.AnkleHeight * cos).Within(1e-4f),
                    "Lifting along world up instead is indistinguishable on flat ground and wrong " +
                    "everywhere else: at " + degrees + " degrees it drives the sole " +
                    (m.AnkleHeight * (1f - cos)) + " m into the slope (spec 12: the offset goes " +
                    "along the surface normal, not along world up).");
            }
        }

        [Test]
        public void FootTarget_ShortensTowardTheBodyWhenTheGroundRunsOut()
        {
            RigMetrics m = Zombie();
            var desired = new Vector3(0f, 0f, 1.0f);
            var hipsGround = Vector3.zero;

            Vector3 target, normal;
            int attempts;
            bool found = FootTarget.Resolve(
                desired, hipsGround, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                m.AnkleHeight, GroundEndingAt(0.6f), out target, out normal, out attempts);

            Assert.That(found, Is.True);
            Assert.That(attempts, Is.GreaterThan(1), "The first probe is past the edge and must miss.");
            Assert.That(target.z, Is.LessThan(0.6f).And.GreaterThan(0f),
                "The foot must land short of the edge, not in the void and not under the hips.");
        }

        [Test]
        public void FootTarget_GivesUpAfterThreeAttemptsAndFallsBackUnderTheHips()
        {
            RigMetrics m = Zombie();
            FootTarget.GroundProbe never = (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = Vector3.zero;
                normal = Vector3.up;
                return false;
            };

            Vector3 target, normal2;
            int attempts;
            bool found = FootTarget.Resolve(
                new Vector3(0f, 0f, 1f), Vector3.zero, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                m.AnkleHeight, never, out target, out normal2, out attempts);

            Assert.That(found, Is.False);
            Assert.That(attempts, Is.EqualTo(3), "A frame over a pit must cost three probes, not an unbounded loop.");
            Assert.That(
                target,
                Is.EqualTo(new Vector3(0f, m.AnkleHeight, 0f)).Using(Vector3EqualityComparer.Instance),
                "The fallback must return an ankle position like the success path does, not the raw " +
                "sole plane: hipsGround is the ground under the body, and the planner assigns this " +
                "target to the foot whether the bool came back true or false. Hand it back bare and " +
                "every ledge and pit — the only place the fallback ever runs — plants the foot " +
                "0.06 m inside the floor.");
        }

        [Test]
        public void FootTarget_RejectsGroundSteeperThanTheSlopeLimit()
        {
            RigMetrics m = Zombie();
            FootTarget.GroundProbe steep = (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, 0f, from.z);
                normal = Quaternion.AngleAxis(70f, Vector3.right) * Vector3.up;
                return true;
            };

            Vector3 target, normal3;
            int attempts;
            bool found = FootTarget.Resolve(
                new Vector3(0f, 0f, 1f), Vector3.zero, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                m.AnkleHeight, steep, out target, out normal3, out attempts);

            Assert.That(found, Is.False, "70 degrees is past the 55 degree limit and must be refused.");
            Assert.That(attempts, Is.EqualTo(3));
        }
```

Add `using UnityEngine.TestTools.Utils;` to the test file's usings for `Vector3EqualityComparer`.

- [ ] **Step 2: Run to verify it fails**

Expected: `error CS0103: The name 'FootTarget' does not exist`.

- [ ] **Step 3: Write the implementation**

Append to `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`, inside the namespace:

```csharp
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
```

- [ ] **Step 4: Run to verify it passes**

Expected: 16 passed.

- [ ] **Step 5: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/LocomotionMath.cs Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: foot target resolution with injected ground probe"
```

---

### Task 6: StepArc, HipsHeight and Wrongness

**Files:**
- Modify: `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`
- Modify: `Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs`

- [ ] **Step 1: Write the failing tests**

Add to `ProceduralLocomotionTests`:

```csharp
        [Test]
        public void StepArc_EndsLandExactlyOnStartAndTarget()
        {
            RigMetrics m = Zombie();
            var from = new Vector3(0f, m.AnkleHeight, -0.2f);
            var to = new Vector3(0f, m.AnkleHeight, 0.2f);
            float arc = m.Scaled(0.12f);

            Assert.That(Vector3.Distance(StepArc.Sample(from, to, arc, Vector3.up, 0f), from), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(StepArc.Sample(from, to, arc, Vector3.up, 1f), to), Is.LessThan(1e-4f));
        }

        [Test]
        public void StepArc_NeverDipsBelowTheGroundLine()
        {
            RigMetrics m = Zombie();
            var from = new Vector3(0f, m.AnkleHeight, -0.2f);
            var to = new Vector3(0f, m.AnkleHeight, 0.2f);

            for (int i = 0; i <= 20; i++)
            {
                Vector3 p = StepArc.Sample(from, to, m.Scaled(0.12f), Vector3.up, i / 20f);
                Assert.That(p.y, Is.GreaterThanOrEqualTo(m.AnkleHeight - 1e-4f), "Progress " + i);
            }
        }

        [Test]
        public void HipsHeight_FollowsTheLowerFoot()
        {
            RigMetrics m = Zombie();
            float restHeight = m.LegLength;

            float onFlat = HipsHeight.Solve(0f, 0f, restHeight, m.Scaled(0.4f));
            float oneFootDown = HipsHeight.Solve(-0.15f, 0f, restHeight, m.Scaled(0.4f));

            Assert.That(onFlat, Is.EqualTo(restHeight).Within(1e-4f));
            Assert.That(
                oneFootDown, Is.LessThan(onFlat),
                "The hips must sink toward the lower foot, otherwise the other leg cannot reach.");
        }

        [Test]
        public void HipsHeight_DescentIsClamped()
        {
            RigMetrics m = Zombie();
            float restHeight = m.LegLength;
            float maxDrop = m.Scaled(0.4f);

            float deepDrop = HipsHeight.Solve(-10f, 0f, restHeight, maxDrop);

            Assert.That(
                deepDrop, Is.EqualTo(restHeight - maxDrop).Within(1e-4f),
                "One foot dangling into a hole must not drag the whole body down with it.");
        }

        [Test]
        public void Wrongness_AtZeroTheTwoSidesAreIdentical()
        {
            WrongnessProfile p = Wrongness.Evaluate(0f);

            Assert.That(p.LeftStrideScale, Is.EqualTo(p.RightStrideScale).Within(1e-6f));
            Assert.That(p.LeftArcScale, Is.EqualTo(p.RightArcScale).Within(1e-6f));
            Assert.That(p.TimingJitter, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(p.LateralSway, Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void Wrongness_AtOneOneFootDragsAndTheSidesDiverge()
        {
            WrongnessProfile p = Wrongness.Evaluate(1f);

            Assert.That(p.LeftArcScale, Is.LessThan(0.2f), "At full wrongness one foot scrapes the floor.");
            Assert.That(
                Mathf.Abs(p.LeftStrideScale - p.RightStrideScale), Is.GreaterThan(0.2f),
                "Symmetry is the thing that reads as robotic; full wrongness must break it.");
        }

        [Test]
        public void Wrongness_IsClampedOutsideZeroToOne()
        {
            Assert.That(Wrongness.Evaluate(-5f).LateralSway, Is.EqualTo(Wrongness.Evaluate(0f).LateralSway).Within(1e-6f));
            Assert.That(Wrongness.Evaluate(5f).LateralSway, Is.EqualTo(Wrongness.Evaluate(1f).LateralSway).Within(1e-6f));
        }
```

- [ ] **Step 2: Run to verify it fails**

Expected: `error CS0103: The name 'StepArc' does not exist`.

- [ ] **Step 3: Write the implementation**

Append to `Assets/Game/Scripts/Locomotion/LocomotionMath.cs`, inside the namespace:

```csharp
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
        /// </summary>
        public static float Solve(float leftFootY, float rightFootY, float restHeight, float maxDrop)
        {
            float lower = Mathf.Min(leftFootY, rightFootY);
            float higher = Mathf.Max(leftFootY, rightFootY);
            return Mathf.Max(lower + restHeight, higher + restHeight - maxDrop);
        }
    }

    /// <summary>How the gait is skewed away from a correct human walk.</summary>
    public struct WrongnessProfile
    {
        public float LeftStrideScale;
        public float RightStrideScale;
        public float LeftArcScale;
        public float RightArcScale;
        public float TimingJitter;
        public float LateralSway;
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
                LateralSway = 0.08f * w,
            };
        }
    }
```

- [ ] **Step 4: Run to verify it passes**

Expected: 23 passed.

- [ ] **Step 5: Check the whole EditMode suite against the baseline**

Run `run_tests` with `mode: EditMode` and no filter.

Expected: 53 pre-existing + 22 new = 75 tests. Pass count 73, fail count 2 — and both failures must be in `AsciiRenderer.Tests.AsciiRuntimeControllerTests`. Any failure inside `ProceduralLocomotionTests` is yours; the AsciiRenderer ones are not.

- [ ] **Step 6: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/LocomotionMath.cs Assets/Game/Editor/Tests/ProceduralLocomotionTests.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: step arc, hips height, wrongness profile"
```

---

### Task 7: ILocomotionSource and the debug mover

**Files:**
- Create: `Assets/Game/Scripts/Locomotion/ILocomotionSource.cs`
- Create: `Assets/Game/Scripts/Locomotion/DebugMover.cs`

No unit tests: this is input plumbing and a `CharacterController`, both of which need a scene. It is verified by driving it in play mode in Task 11.

- [ ] **Step 1: Write the interface**

Create `Assets/Game/Scripts/Locomotion/ILocomotionSource.cs`:

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Everything the procedural rig is allowed to know about whatever is moving the
    /// character. Keeping Facing and YawRate in here rather than reading them off the
    /// transform is what lets the test bench and the real player controller swap places
    /// without the animation code noticing.
    /// </summary>
    public interface ILocomotionSource
    {
        Vector3 WorldVelocity { get; }
        Vector3 Acceleration { get; }
        float VerticalSpeed { get; }
        bool IsGrounded { get; }
        Vector3 GroundNormal { get; }

        /// <summary>Downward speed at the moment of the last touchdown, positive. Latched on
        /// the airborne to grounded transition and cleared once the rig has consumed it.</summary>
        float LandingImpact { get; }

        Vector3 Facing { get; }

        /// <summary>Yaw change in radians per second. Feeds the stride accumulator so turning
        /// on the spot still makes the feet step.</summary>
        float YawRate { get; }

        /// <summary>0 is a correct human walk, 1 is a dead thing. See design/12.</summary>
        float Wrongness { get; }
    }
}
```

- [ ] **Step 2: Write the debug mover**

Create `Assets/Game/Scripts/Locomotion/DebugMover.cs`:

```csharp
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Test-bench driver. Exists so the procedural rig can be tuned without touching
    /// FirstPersonController or the camera. Delete once the rig moves to the real player.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DebugMover : MonoBehaviour, ILocomotionSource
    {
        [Header("Move")]
        [SerializeField] private float walkSpeed = 2.8f;
        [SerializeField] private float sprintSpeed = 5f;
        [SerializeField] private float acceleration = 20f;
        [SerializeField] private float turnSpeed = 220f;

        [Header("Jump")]
        [SerializeField] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = -14f;
        [SerializeField] private float terminalVelocity = -24f;

        [Header("Feel")]
        [Range(0f, 1f)]
        [SerializeField] private float wrongness;

        private CharacterController controller;
        private Vector3 horizontal;
        private float vertical;
        private Vector3 previousVelocity;
        private Vector3 acceleration3;
        private float previousYaw;
        private float yawRate;
        private bool wasGrounded;
        private float landingImpact;

        public Vector3 WorldVelocity => horizontal + Vector3.up * vertical;
        public Vector3 Acceleration => acceleration3;
        public float VerticalSpeed => vertical;
        public bool IsGrounded => controller != null && controller.isGrounded;
        public Vector3 GroundNormal => Vector3.up;
        public float LandingImpact => landingImpact;
        public Vector3 Facing => transform.forward;
        public float YawRate => yawRate;
        public float Wrongness => wrongness;

        /// <summary>Called by the rig once it has reacted to a touchdown.</summary>
        public void ConsumeLandingImpact()
        {
            landingImpact = 0f;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            previousYaw = transform.eulerAngles.y;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            float forward = 0f;
            float turn = 0f;
            bool sprinting = false;
            bool jumped = false;

            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) forward += 1f;
                if (keyboard.sKey.isPressed) forward -= 1f;
                if (keyboard.dKey.isPressed) turn += 1f;
                if (keyboard.aKey.isPressed) turn -= 1f;
                sprinting = keyboard.leftShiftKey.isPressed;
                jumped = keyboard.spaceKey.wasPressedThisFrame;
            }

            transform.Rotate(0f, turn * turnSpeed * Time.deltaTime, 0f);

            float targetSpeed = forward * (sprinting ? sprintSpeed : walkSpeed);
            Vector3 wanted = transform.forward * targetSpeed;
            horizontal = Vector3.MoveTowards(horizontal, wanted, acceleration * Time.deltaTime);

            bool grounded = controller.isGrounded;
            if (grounded && vertical < 0f)
            {
                vertical = -2f;
            }

            if (jumped && grounded)
            {
                vertical = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            vertical = Mathf.Max(vertical + gravity * Time.deltaTime, terminalVelocity);

            Vector3 velocity = horizontal + Vector3.up * vertical;
            controller.Move(velocity * Time.deltaTime);

            if (Time.deltaTime > 0f)
            {
                acceleration3 = (velocity - previousVelocity) / Time.deltaTime;
                float yaw = transform.eulerAngles.y;
                yawRate = Mathf.DeltaAngle(previousYaw, yaw) * Mathf.Deg2Rad / Time.deltaTime;
                previousYaw = yaw;
            }

            previousVelocity = velocity;

            bool groundedNow = controller.isGrounded;
            if (groundedNow && !wasGrounded)
            {
                landingImpact = Mathf.Abs(previousVelocity.y);
            }

            wasGrounded = groundedNow;
        }
    }
}
```

- [ ] **Step 3: Refresh and check the console**

Run `refresh_unity` with `scope: scripts`, `compile: request`, then `read_console` with `types: ["error"]`. Expected: 0 errors.

- [ ] **Step 4: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: source interface and test-bench mover"
```

---

### Task 8: FootPlanner

**Files:**
- Create: `Assets/Game/Scripts/Locomotion/FootPlanner.cs`

A plain class, not a `MonoBehaviour` — the orchestrator owns it. State only; every decision delegates to `LocomotionMath`.

- [ ] **Step 1: Write the implementation**

Create `Assets/Game/Scripts/Locomotion/FootPlanner.cs`:

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Holds which foot is planted and how far through its swing the other one is. Every
    /// actual decision lives in LocomotionMath; this is the state around it.
    /// </summary>
    public class FootPlanner
    {
        public struct Foot
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Vector3 SwingFrom;
            public Vector3 SwingTo;
            public Vector3 SwingToNormal;
            public float SwingProgress;
            public bool Swinging;
        }

        private Foot left;
        private Foot right;
        private float strideAccum;
        private bool nextIsLeft = true;

        public Foot Left => left;
        public Foot Right => right;

        /// <summary>
        /// Puts both feet flat under the hips. Called at startup and whenever the rig comes
        /// back from a full-body clip, where the planner's state describes a pose that no
        /// longer exists.
        /// </summary>
        public void Reset(Vector3 hipsGround, Vector3 facing, Vector3 up, RigMetrics metrics)
        {
            Vector3 side = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f);
            left = new Foot { Position = hipsGround - side + up * metrics.AnkleHeight, Normal = up };
            right = new Foot { Position = hipsGround + side + up * metrics.AnkleHeight, Normal = up };
            strideAccum = 0f;
            nextIsLeft = true;
        }

        /// <summary>
        /// Advances the stride accumulator and the swing. <paramref name="stepDuration"/> is
        /// how long a single swing takes; the trigger itself is distance-driven, so the gait
        /// stays in step at any speed without a blend tree.
        /// </summary>
        public void Tick(
            float deltaTime,
            Vector3 hipsGround,
            Vector3 facing,
            Vector3 up,
            float horizontalDisplacement,
            float yawRate,
            float strideLength,
            float stepDuration,
            float arcHeight,
            RigMetrics metrics,
            WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            float turnContribution = Mathf.Abs(yawRate) * (metrics.StanceWidth * 0.5f) * deltaTime;
            bool step;
            // StepInterval, not strideLength: the feet alternate, so a foot planted at
            // +strideLength/2 by BeginStep below only comes back to -strideLength/2 — the
            // excursion HipsHeightForReach is solved for — if a step falls due every half
            // stride. Passing the stride here doubles the stance and puts the trailing foot
            // past ReachLimit, where TwoBoneIk straightens and the foot slides.
            strideAccum = StridePhase.Advance(
                strideAccum, horizontalDisplacement + turnContribution,
                StridePhase.StepInterval(strideLength), out step);

            if (step && !left.Swinging && !right.Swinging)
            {
                BeginStep(hipsGround, facing, up, strideLength, metrics, wrongness, probe);
            }

            AdvanceSwing(ref left, deltaTime, stepDuration, arcHeight * wrongness.LeftArcScale, up);
            AdvanceSwing(ref right, deltaTime, stepDuration, arcHeight * wrongness.RightArcScale, up);
        }

        private void BeginStep(
            Vector3 hipsGround,
            Vector3 facing,
            Vector3 up,
            float strideLength,
            RigMetrics metrics,
            WrongnessProfile wrongness,
            FootTarget.GroundProbe probe)
        {
            float sideSign = nextIsLeft ? -1f : 1f;
            float strideScale = nextIsLeft ? wrongness.LeftStrideScale : wrongness.RightStrideScale;
            Vector3 side = Vector3.Cross(up, facing).normalized * (metrics.StanceWidth * 0.5f * sideSign);
            Vector3 desired = hipsGround + facing.normalized * (strideLength * 0.5f * strideScale) + side;

            Vector3 target, normal;
            int attempts;
            FootTarget.Resolve(
                desired, hipsGround, up,
                metrics.Scaled(0.5f), metrics.Scaled(1f), 55f, metrics.AnkleHeight,
                probe, out target, out normal, out attempts);

            ref Foot foot = ref nextIsLeft ? ref left : ref right;
            foot.SwingFrom = foot.Position;
            foot.SwingTo = target;
            foot.SwingToNormal = normal;
            foot.SwingProgress = 0f;
            foot.Swinging = true;

            nextIsLeft = !nextIsLeft;
        }

        private static void AdvanceSwing(ref Foot foot, float deltaTime, float stepDuration, float arcHeight, Vector3 up)
        {
            if (!foot.Swinging)
            {
                return;
            }

            foot.SwingProgress += stepDuration > 0f ? deltaTime / stepDuration : 1f;
            if (foot.SwingProgress >= 1f)
            {
                foot.SwingProgress = 1f;
                foot.Swinging = false;
                foot.Position = foot.SwingTo;
                foot.Normal = foot.SwingToNormal;
                return;
            }

            foot.Position = StepArc.Sample(foot.SwingFrom, foot.SwingTo, arcHeight, up, foot.SwingProgress);
            foot.Normal = Vector3.Slerp(foot.Normal, foot.SwingToNormal, foot.SwingProgress);
        }
    }
}
```

- [ ] **Step 2: Refresh and check the console**

`refresh_unity` scope scripts, then `read_console` types error. Expected: 0 errors.

- [ ] **Step 3: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/FootPlanner.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: foot planner state around the stride maths"
```

---

### Task 9: HipsSolver and SpringChain

**Files:**
- Create: `Assets/Game/Scripts/Locomotion/HipsSolver.cs`
- Create: `Assets/Game/Scripts/Locomotion/SpringChain.cs`

- [ ] **Step 1: Write HipsSolver**

Create `Assets/Game/Scripts/Locomotion/HipsSolver.cs`:

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Vertical and angular placement of the pelvis. The part that follows the character
    /// capsule is not quantised — freeze that and the mesh detaches from the collider. Only
    /// the offsets computed here are.
    /// </summary>
    public class HipsSolver
    {
        private float yawLag;
        private float squat;

        public struct Result
        {
            public float HeightOffset;   // relative to the capsule, local
            public Vector3 LeanEuler;
            public float YawOffset;
        }

        public Result Solve(
            float deltaTime,
            float leftFootY,
            float rightFootY,
            float capsuleGroundY,
            Vector3 acceleration,
            Vector3 facing,
            float landingImpact,
            float strideProgress,
            RigMetrics metrics,
            float bobFactor,
            float leanPerAccel,
            float maxLeanDegrees,
            float yawLagTime,
            float squatPerImpact,
            float squatRecoveryTime)
        {
            float restHeight = metrics.LegLength;
            float solved = HipsHeight.Solve(
                leftFootY - capsuleGroundY, rightFootY - capsuleGroundY, restHeight, metrics.Scaled(0.4f));

            float bob = Mathf.Sin(strideProgress * Mathf.PI * 2f) * metrics.Scaled(bobFactor);

            squat += landingImpact * squatPerImpact;
            squat = Mathf.MoveTowards(squat, 0f, deltaTime / Mathf.Max(squatRecoveryTime, 1e-3f) * metrics.Scaled(0.3f));

            Vector3 planar = Vector3.ProjectOnPlane(acceleration, Vector3.up);
            float pitch = Mathf.Clamp(Vector3.Dot(planar, facing.normalized) * leanPerAccel, -maxLeanDegrees, maxLeanDegrees);
            float roll = Mathf.Clamp(
                Vector3.Dot(planar, Vector3.Cross(Vector3.up, facing).normalized) * leanPerAccel,
                -maxLeanDegrees, maxLeanDegrees);

            float targetYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            yawLag = Mathf.LerpAngle(yawLag, targetYaw, 1f - Mathf.Exp(-deltaTime / Mathf.Max(yawLagTime, 1e-3f)));

            return new Result
            {
                HeightOffset = solved + bob - squat,
                LeanEuler = new Vector3(pitch, 0f, -roll),
                YawOffset = Mathf.DeltaAngle(targetYaw, yawLag),
            };
        }

        public void Reset()
        {
            yawLag = 0f;
            squat = 0f;
        }
    }
}
```

- [ ] **Step 2: Write SpringChain**

Create `Assets/Game/Scripts/Locomotion/SpringChain.cs`:

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Angular spring-dampers on the bones that are supposed to lag: arms, head, chest. This
    /// is where the jump comes from — the pelvis accelerates upward, the pendulum falls
    /// behind, and the arms drop without a single line of jump-specific code.
    ///
    /// The integrator runs on a fixed 120 Hz substep rather than Time.deltaTime. Integrating
    /// a spring at the display rate makes the same stiffness feel different at 60 and 144 fps,
    /// which only ever gets noticed on somebody else's monitor.
    /// </summary>
    public class SpringChain
    {
        private const float SubstepHz = 120f;
        private const float Substep = 1f / SubstepHz;

        [System.Serializable]
        public struct BoneSpring
        {
            public Transform Bone;
            public float Stiffness;
            public float Damping;
            public float DegreesPerAcceleration;
            public float MaxDegrees;
            public Vector3 SwingAxis;
        }

        private float[] angle;
        private float[] velocity;
        private float accumulator;

        public void EnsureSize(int count)
        {
            if (angle != null && angle.Length == count)
            {
                return;
            }

            angle = new float[count];
            velocity = new float[count];
        }

        public void ResetVelocities()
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
        /// Integrates every spring, then writes the resulting swing on top of whatever
        /// rotation the bone already carries.
        /// </summary>
        public void Tick(float deltaTime, BoneSpring[] springs, Vector3 acceleration, float weight)
        {
            if (springs == null || springs.Length == 0)
            {
                return;
            }

            EnsureSize(springs.Length);

            accumulator += Mathf.Min(deltaTime, 0.25f);
            while (accumulator >= Substep)
            {
                accumulator -= Substep;
                for (int i = 0; i < springs.Length; i++)
                {
                    BoneSpring s = springs[i];
                    if (s.Bone == null)
                    {
                        continue;
                    }

                    Vector3 axisWorld = s.Bone.TransformDirection(
                        s.SwingAxis == Vector3.zero ? Vector3.right : s.SwingAxis.normalized);
                    float drive = Vector3.Dot(acceleration, Vector3.Cross(axisWorld, s.Bone.up));
                    float target = Mathf.Clamp(drive * s.DegreesPerAcceleration, -s.MaxDegrees, s.MaxDegrees);

                    velocity[i] += (-s.Stiffness * (angle[i] - target) - s.Damping * velocity[i]) * Substep;
                    angle[i] += velocity[i] * Substep;
                    angle[i] = Mathf.Clamp(angle[i], -s.MaxDegrees, s.MaxDegrees);
                }
            }

            for (int i = 0; i < springs.Length; i++)
            {
                BoneSpring s = springs[i];
                if (s.Bone == null)
                {
                    continue;
                }

                Vector3 axis = s.SwingAxis == Vector3.zero ? Vector3.right : s.SwingAxis.normalized;
                s.Bone.localRotation = s.Bone.localRotation * Quaternion.AngleAxis(angle[i] * weight, axis);
            }
        }
    }
}
```

- [ ] **Step 3: Refresh and check the console**

`refresh_unity`, then `read_console` types error. Expected: 0 errors.

- [ ] **Step 4: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: hips solver and fixed-substep spring chain"
```

---

### Task 10: ProceduralRig — the single LateUpdate

**Files:**
- Create: `Assets/Game/Scripts/Locomotion/ProceduralRig.cs`

- [ ] **Step 1: Write the orchestrator**

Create `Assets/Game/Scripts/Locomotion/ProceduralRig.cs`:

```csharp
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// The one place bones are written. Order is fixed here rather than spread across several
    /// components' Update methods: a drifting write order produces every-other-frame jitter
    /// that reads as a physics bug and takes hours to find.
    ///
    /// Runs in LateUpdate so the Animator has already laid down whatever action clip is
    /// playing and this writes over the top of a finished pose.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class ProceduralRig : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private Animator animator;
        [SerializeField] private SkinnedMeshRenderer skin;
        [SerializeField] private MonoBehaviour sourceBehaviour;   // must implement ILocomotionSource
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Factors, not lengths — see design/12")]
        [SerializeField] private float strideFactor = 0.7f;
        [SerializeField] private float arcFactor = 0.12f;
        [SerializeField] private float bobFactor = 0.1f;
        [SerializeField] private float stepDurationAtWalk = 0.22f;
        [SerializeField] private float minStepDuration = 0.09f;

        [Header("Hips")]
        [SerializeField] private float leanPerAcceleration = 1.2f;
        [SerializeField] private float maxLeanDegrees = 14f;
        [SerializeField] private float yawLagTime = 0.12f;
        [SerializeField] private float squatPerImpact = 0.01f;
        [SerializeField] private float squatRecoveryTime = 0.25f;

        [Header("Springs")]
        [SerializeField] private SpringChain.BoneSpring[] springs;

        [Header("Zone weights")]
        [Range(0f, 1f)][SerializeField] private float legWeight = 1f;
        [Range(0f, 1f)][SerializeField] private float bodyWeight = 1f;

        [Header("Pose frequency")]
        [Tooltip("0 disables quantisation. See design/12: only the listed quantities step.")]
        [SerializeField] private int poseFps = 12;

        [Header("Debug")]
        [SerializeField] private bool drawGizmos = true;

        private ILocomotionSource source;
        private RigMetrics metrics;
        private readonly FootPlanner planner = new FootPlanner();
        private readonly HipsSolver hips = new HipsSolver();
        private readonly SpringChain chain = new SpringChain();
        private FootTarget.GroundProbe probe;

        private Transform hipsBone;
        private Transform leftUpperLeg, leftLowerLeg, leftFoot;
        private Transform rightUpperLeg, rightLowerLeg, rightFoot;

        private Vector3 previousPosition;
        private float quantisedClock;
        private float strideProgress;
        private bool wasSuppressed;

        private void Awake()
        {
            source = sourceBehaviour as ILocomotionSource;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (skin == null) skin = GetComponentInChildren<SkinnedMeshRenderer>();

            metrics = RigMetrics.Measure(animator, skin);

            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);

            probe = ProbeGround;
            previousPosition = transform.position;
            planner.Reset(GroundUnderRoot(), transform.forward, Vector3.up, metrics);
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

        private Vector3 GroundUnderRoot()
        {
            return transform.position - Vector3.up * metrics.RootToSole;
        }

        private void LateUpdate()
        {
            if (source == null || !metrics.IsValid)
            {
                return;
            }

            float dt = Time.deltaTime;

            // Coming back from a full-body clip: the planner's planted foot and the springs'
            // stored velocities describe a pose that no longer exists. Re-seed rather than
            // resume, or the first step after standing up kicks backwards.
            bool suppressed = legWeight <= 0.001f;
            if (wasSuppressed && !suppressed)
            {
                planner.Reset(GroundUnderRoot(), source.Facing, Vector3.up, metrics);
                chain.ResetVelocities();
            }

            wasSuppressed = suppressed;

            Vector3 delta = transform.position - previousPosition;
            previousPosition = transform.position;
            float horizontalDisplacement = Vector3.ProjectOnPlane(delta, Vector3.up).magnitude;

            float speed = Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up).magnitude;
            WrongnessProfile wrongness = Wrongness.Evaluate(source.Wrongness);

            float strideLength = metrics.Scaled(strideFactor);
            float stepDuration = Mathf.Max(
                minStepDuration,
                stepDurationAtWalk * (speed > 0.01f ? 2.8f / speed : 1f));

            if (source.IsGrounded && legWeight > 0.001f)
            {
                planner.Tick(
                    dt, GroundUnderRoot(), source.Facing, Vector3.up,
                    horizontalDisplacement, source.YawRate,
                    strideLength, stepDuration, metrics.Scaled(arcFactor),
                    metrics, wrongness, probe);
            }

            if (strideLength > 0f)
            {
                strideProgress = Mathf.Repeat(strideProgress + horizontalDisplacement / strideLength, 1f);
            }

            HipsSolver.Result hipsResult = hips.Solve(
                dt, planner.Left.Position.y, planner.Right.Position.y,
                GroundUnderRoot().y, source.Acceleration, source.Facing,
                source.LandingImpact, strideProgress, metrics,
                bobFactor, leanPerAcceleration, maxLeanDegrees, yawLagTime,
                squatPerImpact, squatRecoveryTime);

            var mover = source as DebugMover;
            if (mover != null)
            {
                mover.ConsumeLandingImpact();
            }

            ApplyHips(hipsResult, Quantise(hipsResult.HeightOffset));
            ApplyLeg(leftUpperLeg, leftLowerLeg, leftFoot, planner.Left);
            ApplyLeg(rightUpperLeg, rightLowerLeg, rightFoot, planner.Right);

            chain.Tick(dt, springs, source.Acceleration, bodyWeight);
        }

        /// <summary>
        /// Snaps a local offset onto the pose grid. Only local offsets go through here —
        /// world foot targets are quantised at the planner, and the hips' tracking of the
        /// capsule is never quantised at all.
        /// </summary>
        private float Quantise(float value)
        {
            if (poseFps <= 0)
            {
                return value;
            }

            quantisedClock = Mathf.Floor(Time.time * poseFps) / poseFps;
            float step = 1f / poseFps;
            return Mathf.Floor(value / (step * 0.01f)) * (step * 0.01f);
        }

        private void ApplyHips(HipsSolver.Result result, float quantisedHeight)
        {
            if (hipsBone == null)
            {
                return;
            }

            Vector3 position = transform.position;
            position.y = GroundUnderRoot().y + quantisedHeight * legWeight;
            hipsBone.position = Vector3.Lerp(hipsBone.position, position, legWeight);
            hipsBone.rotation =
                Quaternion.Euler(result.LeanEuler * legWeight)
                * Quaternion.AngleAxis(result.YawOffset * legWeight, Vector3.up)
                * hipsBone.rotation;
        }

        private void ApplyLeg(Transform upper, Transform lower, Transform foot, FootPlanner.Foot state)
        {
            if (upper == null || lower == null || foot == null || legWeight <= 0.001f)
            {
                return;
            }

            Vector3 mid, end;
            TwoBoneIk.Solve(
                upper.position, metrics.Thigh, metrics.Shin, state.Position,
                transform.forward, out mid, out end);

            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, mid - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, end - mid) * lower.rotation;
            foot.rotation = Quaternion.FromToRotation(foot.up, state.Normal) * foot.rotation;
        }

        private void OnDrawGizmos()
        {
            if (!drawGizmos || !Application.isPlaying || !metrics.IsValid)
            {
                return;
            }

            Gizmos.color = planner.Left.Swinging ? Color.yellow : Color.green;
            Gizmos.DrawWireSphere(planner.Left.Position, 0.04f);
            Gizmos.color = planner.Right.Swinging ? Color.yellow : Color.green;
            Gizmos.DrawWireSphere(planner.Right.Position, 0.04f);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(GroundUnderRoot(), GroundUnderRoot() + Vector3.up * metrics.LegLength);
        }
    }
}
```

- [ ] **Step 2: Refresh and check the console**

`refresh_unity`, then `read_console` types error. Expected: 0 errors.

- [ ] **Step 3: Run the whole EditMode suite**

Expected: 75 tests, 73 pass, the same 2 pre-existing AsciiRenderer failures.

- [ ] **Step 4: Commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scripts/Locomotion/ProceduralRig.cs
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: orchestrator with fixed write order, zone weights and gizmos"
```

---

### Task 11: Wire the bench into the scene and look at it

**Files:**
- Modify: `Assets/Game/Scenes/Tests/DarkFantasy_Test.unity`

- [ ] **Step 1: Build the bench object**

Using `manage_gameobject`, create a GameObject `ProceduralBench` at the start of `F_SprintLane` — world position `(-13, 1.2, -13)`. Add:

- `CharacterController` with `height = 1.81`, `radius = 0.25`, `center = (0, 0.9, 0)` — taken from `RigMetrics.Height`, not invented.
- `DebugMover`
- a child instance of `Assets/Game/Art/Models/zombie-rigged.fbx`

- [ ] **Step 2: Add and wire ProceduralRig**

Add `ProceduralRig` to `ProceduralBench` and set: `animator` and `skin` to the child model's components, `sourceBehaviour` to the `DebugMover`, `groundMask` to `Default`.

- [ ] **Step 3: Fill the spring array**

Four entries, bones taken from the child model:

| Bone | Stiffness | Damping | DegreesPerAcceleration | MaxDegrees | SwingAxis |
|---|---|---|---|---|---|
| `LeftUpperArm` | 90 | 14 | 1.6 | 45 | `(1,0,0)` |
| `RightUpperArm` | 90 | 14 | 1.6 | 45 | `(1,0,0)` |
| `Head` | 55 | 9 | 2.4 | 25 | `(1,0,0)` |
| `Chest` | 120 | 18 | 0.8 | 12 | `(1,0,0)` |

The head is deliberately the softest: it is 38% of this character's height, so its lag is the most visible thing in the whole system.

- [ ] **Step 4: Disable the old tester on the other zombie**

The existing `ZombieRigged` object keeps its `AnimationTester`. Set that GameObject inactive while benching so two rigs do not fight for the camera.

- [ ] **Step 5: Enter play mode and drive it**

WASD to move, shift to sprint, space to jump. Watch:
- feet stay on `C_Steps` and `D_Slopes` without sinking (`ankleHeight` correct)
- at the lip of `A_GapLane` the foot shortens instead of stepping into the gap (gizmo turns from green to yellow and the target sphere pulls back)
- on jump the arms fall at take-off and overshoot up on landing, with no jump clip anywhere

- [ ] **Step 6: Verify the measured metrics against the 2026-07-27 numbers**

Run `execute_code` in play mode and print `RigMetrics.Measure` for the bench model. Expected within 1e-3: `Height 1.8115`, `LegLength 0.5191`, `Thigh 0.3242`, `Shin 0.1391`, `StanceWidth 0.3640`, `AnkleHeight 0.0605`, `RootToSole 0.9264`, `ArmLength 0.5009`.

A mismatch means the rig changed since the spec was written — stop and re-measure before tuning anything.

- [ ] **Step 7: Exit play mode, save the scene, commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scenes/Tests/DarkFantasy_Test.unity
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: procedural bench wired into the test scene"
```

Scene edits must be made outside play mode — changes made during play are discarded on exit.

---

### Task 12: Tune on the bench and close the open question

**Files:**
- Modify: `Assets/Game/Scenes/Tests/DarkFantasy_Test.unity` (inspector values only)

- [ ] **Step 1: Tune the factors, in this order**

`strideFactor` until the feet stop sliding at walk speed, then `stepDurationAtWalk`, then `arcFactor`, then `bobFactor`. Only these factors — never the absolute lengths, which come from `RigMetrics`.

- [ ] **Step 2: Answer the swing-sampling question from the spec**

Set `poseFps` to 12 and sprint down `F_SprintLane`. At `strideFactor 0.7` a swing lasts about 0.13 s, so the arc gets one or two samples and `sin(pi * progress)` may vanish entirely.

Decide by looking:
- if the foot teleporting from start to target reads as the intended PSX stepping, keep it and record the decision in `design/12-procedural-locomotion.wip.md`
- if the arc is needed, switch the swing to a fixed number of samples per step instead of the 12 fps grid — the fallback already written into the spec

- [ ] **Step 3: Compare 12 against 15 with the ASCII pass on**

This is the other open question in both `design/11-animations.md` and `design/12`. It can only be answered with the ASCII renderer feature enabled, because the spatial quantisation of the render and the temporal quantisation of the pose multiply.

- [ ] **Step 4: Record the answers in the spec and commit**

```bash
git -C C:/unity/darkFantasy/DarkFantasy add Assets/Game/Scenes/Tests/DarkFantasy_Test.unity
git -C C:/unity/darkFantasy/DarkFantasy commit -m "Locomotion: tuned factors on the bench"
```

`design/` is outside the git repository, so spec edits are saved but not committed.

---

## Self-Review

**Spec coverage.** Architecture and execution order → Task 10. `ILocomotionSource` including `Facing`/`YawRate` → Task 7. Zone weights and the full-body clip case → Task 10 (`legWeight`/`bodyWeight` plus the re-seed on release). Step planner including the three-attempt probe → Tasks 3 and 5, wired in Task 8. Ankle offset and root-to-sole → Tasks 1, 2 and 5. Hips → Tasks 6 and 9. Springs at fixed substep → Task 9. Jump → falls out of Task 9's springs plus the `LandingImpact` path in Task 10; `tuck`/`reach` are **not yet implemented** and are the one deliberate gap — see below. Wrongness → Task 6, applied in Task 8. Bench and gizmos → Tasks 7, 10, 11. `RigMetrics` → Tasks 1 and 2. Tests → every maths task.

**Known gap, deliberate:** the airborne `tuck`/`reach` leg curves from the spec's jump section have no task. They need the ground planner switched off and the legs driven directly, which is a different code path from the planted-foot IK in Task 10. Add it as Task 13 once the grounded case is confirmed working on the bench — implementing it blind, before seeing how the planner behaves at the moment of take-off, would be guessing.

**Placeholder scan:** no TBDs. Every code step carries complete code. The two steps without code (Task 11, Task 12) are editor and tuning actions, and both name the exact objects, values and expected numbers.

**Type consistency:** `RigMetrics` fields are referenced identically in Tasks 1, 2, 5, 6, 8, 10 and 11. `FootTarget.GroundProbe` has one signature, used by the tests in Task 5, the planner in Task 8 and `ProbeGround` in Task 10. `FootPlanner.Foot` is read in Task 10 exactly as declared in Task 8. `WrongnessProfile` field names match between Task 6 and Task 8.
