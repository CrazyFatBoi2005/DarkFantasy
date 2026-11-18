using UHPA.Baked;
using UHPA.Contacts.Batched;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// The player-driven side of the UHPA traversal mechanics (docs/uhpa/specs/climb.md, vault.md, jump.md). One key
    /// (the jump key) is the context action; WatcherUhpaLocomotion calls this around its probe batch each frame:
    /// <c>PreFrame</c> (key press, root motion), <c>Collect</c> (probes), <c>PostFill</c> (results, commands).
    ///
    /// It reuses the host logic of the lab showcase (GaitShowcaseLoop): the same queries and commands, the mantle root
    /// follows <see cref="MantleCycle.SampleRoot"/>, a vault keeps a straight constant-speed run at the obstacle's
    /// approach-speed policy with the root on the floor, and a jump is the mover's own jump with the pose handed to the
    /// jump layer (JumpRequested, Grounded, VerticalVelocity, LandingSeconds). No pose, timetable, threshold or speed of
    /// the package is changed here.
    ///
    /// While a mantle or a vault is under way the body belongs to this class (the mover's ExternalMotion): the
    /// CharacterController stays enabled but is not moved, the transform is set directly and the capsule overlaps the
    /// ledge, as the showcase's kinematic root does. Control returns at the end with the exit velocity.
    /// </summary>
    public sealed class WatcherTraversal
    {
        public enum Stage : byte { None, Deciding, MantleClimb, VaultRun, JumpFlight }
        public enum Choice : byte { Mantle, Vault, Jump }

        /// <summary>
        /// THE trigger mapping (a proposal, to be confirmed by the user): the context key climbs a ledge the mantle
        /// query accepts, otherwise vaults a wall the vault query accepts (it needs a run), otherwise jumps.
        /// </summary>
        public static Choice Choose(bool mantleAccepted, bool vaultAccepted)
            => mantleAccepted ? Choice.Mantle : vaultAccepted ? Choice.Vault : Choice.Jump;

        // The showcase's run speed for a vault is sqrt(1.25 g L); the approach-speed policy scales it by obstacle height.
        public const float VaultRunSpeedFactor = 1.25f;
        private const float MantleOffsetSeconds = .4f, MaximumStartGap = .9f, VaultAcceleration = 12f, VaultTurnDegrees = 420f;
        private const int DecideFrameLimit = 12, JumpGuardFrames = 900;

        private readonly PlayerBodyMover mover;
        private readonly CharacterController controller;
        private readonly Transform player, model;
        private readonly WatcherStyleMotionSource gait;
        private readonly UHPABodyData body;
        private readonly UHPAMantleProbes mantleProbes;
        private readonly UHPAVaultProbes vaultProbes;
        private readonly int groundMask;
        private readonly RaycastHit[] hits = new RaycastHit[16];

        private Stage stage;
        private int seenPresses, decideFrames, jumpFrames, pressWindow;
        private const int PressGraceFrames = 8;
        private byte rightHeld, leftHeld;
        private bool mantleDone, vaultDone, vaultWanted;
        private UHPAMantleResult mantleResult;
        private UHPAVaultResult vaultResult;
        private UHPAMantlePlan mantlePlan;
        private Vector3 pressVelocity;

        // Mantle
        private float mantleTime, mantleClock, rootLift;
        private Vector3 startOffset;
        // Vault
        private UHPAVaultCommand vaultCommand;
        private float vaultSpeed, vaultClock, vaultHeld, vaultTarget;
        private bool vaultSawActive;
        private Vector3 vaultInto;
        // Kinematic motion the input reports (the body does not move through the controller)
        private Vector3 previousRoot;
        private float previousYaw;
        private bool hasPrevious;

        public WatcherTraversal(PlayerBodyMover mover, CharacterController controller, Transform model,
            WatcherStyleMotionSource gait, LayerMask groundMask)
        {
            this.mover = mover; this.controller = controller; player = mover.transform; this.model = model;
            this.gait = gait; body = gait.Body; this.groundMask = groundMask;
            var colliders = player.GetComponentsInChildren<Collider>(true);
            mantleProbes = new UHPAMantleProbes(colliders);
            vaultProbes = new UHPAVaultProbes(colliders);
            seenPresses = mover.JumpPressCount;
        }

        public const int MaximumProbes = UHPAMantleProbes.MaximumProbes + UHPAVaultProbes.MaximumProbes;
        public Stage Current => stage;
        /// <summary>The kinematic stages: the transform is set here and the mover integrates nothing.</summary>
        public bool OwnsBody => stage == Stage.MantleClimb || stage == Stage.VaultRun;
        /// <summary>UHPA keeps the pose through these (also in the air: a jump is never handed to the legacy rig).</summary>
        public bool KeepsPose => stage == Stage.MantleClimb || stage == Stage.VaultRun || stage == Stage.JumpFlight;
        public Vector3 Velocity { get; private set; }
        public float YawRate { get; private set; }
        public bool VaultArmed => vaultCommand.Armed != 0;
        public bool SuppressTerrainFeet => stage == Stage.VaultRun || gait.GaitOutput.Vault.Blend > 0f;
        public UHPAMantleResult LastMantle => mantleResult;
        public UHPAVaultResult LastVault => vaultResult;
        public Choice LastChoice { get; private set; } = Choice.Jump;
        public int Decisions { get; private set; }

        public void SetHands(byte right, byte left) { rightHeld = right; leftHeld = left; }

        private UHPAGaitSettings Settings => gait.Settings;
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        // ---- frame protocol -------------------------------------------------------------------------------------

        public void PreFrame(float dt, bool canStart)
        {
            bool pressed = mover.JumpPressCount != seenPresses;
            seenPresses = mover.JumpPressCount;
            // A press that lands on a frame the body cannot start (a step edge flickers the grounded flag) is kept for a few frames.
            if (pressed) pressWindow = PressGraceFrames;
            if (stage == Stage.None && pressWindow > 0)
            {
                if (canStart) { pressWindow = 0; Begin(); }
                else pressWindow--;
            }
            // Keep a press across the touchdown frame, before PostFill returns traversal to idle.
            else if (stage != Stage.None && !(stage == Stage.JumpFlight && mover.IsGrounded && !mover.JumpPending))
                pressWindow = 0;
            if (dt <= 0f) return;
            if (stage == Stage.MantleClimb) MoveMantle(dt);
            else if (stage == Stage.VaultRun) MoveVault(dt);
            else hasPrevious = false;
        }

        public void Collect(UHPASurfaceQueryBatch batch)
        {
            mantleProbes.Collect(batch, body, Settings);
            vaultProbes.Collect(batch, body, Settings);
        }

        /// <summary>Reads this frame's results and writes the traversal fields of the gait input.</summary>
        public void PostFill(UHPASurfaceQueryBatch batch, float dt, ref UHPAGaitInput input)
        {
            mantleProbes.Read(batch, body, Settings);
            vaultProbes.Read(batch, body, Settings);
            if (stage == Stage.Deciding) Decide(ref input);
            switch (stage)
            {
                case Stage.MantleClimb: FillMantle(ref input); break;
                case Stage.VaultRun: FillVault(ref input); break;
                case Stage.JumpFlight: FillJump(ref input); break;
            }
            if (OwnsBody)
            {
                input.ActualVelocity = Velocity;
                input.YawRate = YawRate;
            }
        }

        /// <summary>Drops whatever is under way and gives the body back (ragdoll, the legacy rig, a disabled adapter).</summary>
        public void Abort()
        {
            if (stage == Stage.None) return;
            if (OwnsBody) Handback(Vector3.zero, false);
            vaultCommand = default;
            mover.CancelJump();
            stage = Stage.None;
        }

        // ---- the decision ---------------------------------------------------------------------------------------

        private void Begin()
        {
            Vector3 forward = Flat(model.forward).normalized;
            float speed = Mathf.Max(0f, Vector3.Dot(Flat(mover.WorldVelocity), forward));
            pressVelocity = forward * speed;
            var mantleInput = MantleInput(pressVelocity);
            mantleProbes.Request(in mantleInput);
            vaultWanted = speed >= VaultCycle.MinimumSpeed(body, Settings);
            if (vaultWanted)
            {
                var vaultInput = VaultInput(pressVelocity);
                vaultProbes.Request(in vaultInput);
            }
            mantleDone = vaultDone = false;
            decideFrames = 0;
            stage = Stage.Deciding;
        }

        private UHPAMantleQueryInput MantleInput(Vector3 velocity)
        {
            GroundBelow(model.position + Vector3.up * .3f, 3f, out Vector3 ground, out _);
            return new UHPAMantleQueryInput
            {
                RootPosition = model.position, RootRotation = model.rotation, Velocity = velocity,
                SupportPoint = ground, CapsuleRadius = controller.radius, Grounded = 1,
                LeftHandHeld = leftHeld, RightHandHeld = rightHeld
            };
        }

        private UHPAVaultQueryInput VaultInput(Vector3 velocity)
        {
            GroundBelow(model.position + Vector3.up * .3f, 3f, out Vector3 ground, out _);
            return new UHPAVaultQueryInput
            {
                RootPosition = model.position, RootRotation = model.rotation, Velocity = velocity,
                SupportPoint = new float3(model.position.x, ground.y, model.position.z),
                CapsuleRadius = controller.radius, Grounded = 1,
                LeftHandHeld = leftHeld, RightHandHeld = rightHeld
            };
        }

        private void Decide(ref UHPAGaitInput input)
        {
            if (mantleProbes.TryTakeResult(out var mantle)) { mantleResult = mantle; mantleDone = true; }
            if (vaultProbes.TryTakeResult(out var vault)) { vaultResult = vault; vaultDone = true; }
            bool finished = mantleDone && (!vaultWanted || vaultDone);
            if (!finished && ++decideFrames <= DecideFrameLimit) return;
            // A timed-out query counts as a refusal: the key then jumps.
            bool mantleOk = mantleDone && mantleResult.Allowed != 0 && TryPlanMantle();
            bool vaultOk = vaultDone && vaultResult.Allowed != 0 && VaultReachable(vaultResult.Obstacle);
            LastChoice = Choose(mantleOk, vaultOk);
            Decisions++;
            switch (LastChoice)
            {
                case Choice.Mantle: StartMantle(); break;
                case Choice.Vault: StartVault(); break;
                default: StartJump(ref input); break;
            }
        }

        // ---- mantle ---------------------------------------------------------------------------------------------

        private bool TryPlanMantle()
        {
            var planInput = MantleInput(pressVelocity);
            if (!UHPATraversalPlanner.TryPlanMantle(mantleResult, body, Settings, planInput, out mantlePlan)) return false;
            MantleCycle.SampleRoot(mantlePlan, 0f, out float3 start, out _);
            Vector3 gap = (Vector3)start - player.position;
            gap.y = 0f;
            // The plan starts a measured stand-off from the face; a body much farther or closer than that is refused
            // (the key then jumps) rather than dragged across the floor.
            return gap.magnitude <= MaximumStartGap;
        }

        private void StartMantle()
        {
            MantleCycle.SampleRoot(mantlePlan, 0f, out float3 start, out _);
            startOffset = player.position - (Vector3)start;
            GroundBelow(player.position + Vector3.up * .3f, 3f, out Vector3 ground, out _);
            rootLift = Mathf.Max(0f, player.position.y - ground.y);
            mantleTime = 0f; mantleClock = 0f;
            Begin(Stage.MantleClimb);
        }

        private void Begin(Stage next)
        {
            stage = next;
            mover.ExternalMotion = true;
            hasPrevious = false;
            Velocity = Vector3.zero; YawRate = 0f;
        }

        private void MoveMantle(float dt)
        {
            mantleClock += dt;
            mantleTime = Mathf.Min(1f, mantleTime + dt / Mathf.Max(mantlePlan.Duration, .1f));
            MantleCycle.SampleRoot(mantlePlan, mantleTime, out float3 p, out quaternion r);
            float blend = 1f - Smooth(mantleClock / MantleOffsetSeconds);
            Vector3 position = (Vector3)p + startOffset * blend;
            float rise = mantlePlan.ReferenceDriven != 0 ? mantlePlan.Times.TrailOn : mantlePlan.Hip2.T;
            position.y += rootLift * Smooth(mantleTime / Mathf.Max(.05f, rise));
            float yaw = ((Quaternion)r).eulerAngles.y;
            Place(position, yaw, dt);
        }

        private void FillMantle(ref UHPAGaitInput input)
        {
            GroundBelow(player.position + Vector3.up * 2f, 4f, out Vector3 ground, out _);
            input.GroundNormal = new float3(0, 1, 0);
            input.GroundPoint = ground;
            input.Grounded = 1;
            input.Mantle = new UHPAMantleCommand { Active = 1, Time = mantleTime, Plan = mantlePlan };
            // The frame that reached t = 1 still poses the end of the mantle; the next one walks on.
            if (mantleTime >= 1f)
            {
                Vector3 forward = Flat(model.forward).normalized;
                Handback(forward * mantlePlan.ExitSpeed, true);
            }
        }

        // ---- vault ----------------------------------------------------------------------------------------------

        private float RunSpeed => Mathf.Sqrt(VaultRunSpeedFactor * Settings.Gravity * body.MinimumLegReach);

        /// <summary>
        /// The pose plan needs a run of its own after the speed has settled (measured on the lab: about 0.7 s at the run
        /// speed; a press closer than that to the wall only stops the body at it). A press without that room jumps.
        /// </summary>
        public const float VaultPlanSeconds = .72f;

        // The showcase runs at RunSpeed; a faster body keeps its speed (up to the cap) and a slower one is brought up to it.
        // The height policy then scales the result (high walls are approached slower).
        private float ApproachSpeed(in UHPAVaultObstacle obstacle, float entrySpeed)
            => VaultCycle.ApproachSpeedFraction(obstacle, body, Settings) * Mathf.Clamp(entrySpeed, RunSpeed, VaultSpeedCap);
        public const float VaultSpeedCap = 4.2f;
        private float vaultEntrySpeed;

        private bool VaultReachable(in UHPAVaultObstacle obstacle)
        {
            Vector3 into = Flat((Vector3)obstacle.Into).normalized;
            float speed = Mathf.Max(0f, Vector3.Dot(Flat(mover.WorldVelocity), into));
            float target = ApproachSpeed(obstacle, speed);
            float brake = speed > target ? (speed * speed - target * target) / (2f * VaultAcceleration) : 0f;
            float toFace = math.dot((float3)((Vector3)obstacle.EdgePoint - player.position), obstacle.Into);
            return toFace >= brake + VaultPlanSeconds * target;
        }

        private void StartVault()
        {
            var obstacle = vaultResult.Obstacle;
            vaultInto = Flat((Vector3)obstacle.Into).normalized;
            vaultCommand = new UHPAVaultCommand { Armed = 0, Obstacle = obstacle };
            vaultSpeed = Mathf.Max(0f, Vector3.Dot(Flat(mover.WorldVelocity), vaultInto));
            vaultEntrySpeed = vaultSpeed;
            vaultClock = vaultHeld = 0f;
            vaultSawActive = false;
            GroundBelow(player.position + Vector3.up * .3f, 3f, out Vector3 ground, out _);
            rootLift = Mathf.Max(0f, player.position.y - ground.y);
            Begin(Stage.VaultRun);
        }

        private static bool Active(UHPAVaultPhase phase)
            => phase == UHPAVaultPhase.Takeoff || phase == UHPAVaultPhase.Flight || phase == UHPAVaultPhase.Landing;

        private void MoveVault(float dt)
        {
            vaultClock += dt;
            var obstacle = vaultCommand.Obstacle;
            var phase = gait.GaitOutput.Vault.Phase;
            bool active = Active(phase);
            vaultSawActive |= active;
            vaultTarget = ApproachSpeed(obstacle, vaultEntrySpeed);
            vaultSpeed = Mathf.MoveTowards(vaultSpeed, vaultTarget, VaultAcceleration * dt);
            float toFace = math.dot((float3)((Vector3)obstacle.EdgePoint - player.position), obstacle.Into) - controller.radius;
            float speed = vaultSpeed;
            if (!active && !vaultSawActive && toFace <= .02f)
            {
                // Never carry a missed vault into the wall: hold at the capsule's distance from the face.
                speed = 0f;
                vaultHeld += dt;
            }
            Vector3 position = player.position + vaultInto * (speed * dt);
            float along = math.dot((float3)(position - (Vector3)obstacle.EdgePoint), obstacle.Into);
            float floor = along > obstacle.Depth ? obstacle.BackFloorHeight : obstacle.FloorHeight;
            position.y = floor + rootLift;
            float yaw = Mathf.MoveTowardsAngle(player.eulerAngles.y, Mathf.Atan2(vaultInto.x, vaultInto.z) * Mathf.Rad2Deg,
                VaultTurnDegrees * dt);
            Place(position, yaw, dt);
            // Armed only at the policy speed: the pose plan captures a stance at constant speed.
            vaultCommand.Armed = (byte)(Mathf.Abs(vaultSpeed - vaultTarget) < .02f && vaultHeld <= 0f ? 1 : 0);
        }

        private void FillVault(ref UHPAGaitInput input)
        {
            input.Running = 1;
            input.Vault = vaultCommand;
            var obstacle = vaultCommand.Obstacle;
            GroundBelow(player.position + Vector3.up * .3f, 3f, out Vector3 ground, out Vector3 normal);
            // The floor of the approach (or of the landing), never the wall top the root passes over.
            float along = math.dot((float3)(player.position - (Vector3)obstacle.EdgePoint), obstacle.Into);
            ground.y = along > obstacle.Depth ? obstacle.BackFloorHeight : obstacle.FloorHeight;
            input.GroundPoint = new Vector3(player.position.x, ground.y, player.position.z);
            input.GroundNormal = new float3(0, 1, 0);
            input.Grounded = 1;
            var phase = gait.GaitOutput.Vault.Phase;
            bool beyond = along > obstacle.Depth + body.MinimumLegReach;
            if (vaultSawActive && beyond) Handback(vaultInto * vaultSpeed, true);
            else if (!vaultSawActive && (phase == UHPAVaultPhase.Missed || vaultHeld > .25f || vaultClock > 5f))
            {
                // The plan found no takeoff (it depends on the stride phase): the key still does something, it jumps.
                Vector3 carried = vaultInto * Mathf.Max(vaultSpeed, 0f);
                Handback(carried, true);
                StartJump(ref input);
            }
            else if (vaultClock > 8f) Handback(Vector3.zero, true);
        }

        // ---- jump -----------------------------------------------------------------------------------------------

        private void StartJump(ref UHPAGaitInput input)
        {
            mover.JumpTakeoffDelay = Settings.JumpTakeoffSeconds;
            mover.TriggerJump();
            input.JumpRequested = 1;
            jumpFrames = 0;
            stage = Stage.JumpFlight;
        }

        private void FillJump(ref UHPAGaitInput input)
        {
            jumpFrames++;
            bool airborne = !mover.IsGrounded;
            input.Grounded = (byte)(airborne ? 0 : 1);
            input.VerticalVelocity = mover.VerticalSpeed;
            if (airborne)
            {
                bool found = GroundBelow(player.position + Vector3.up * .3f, 30f, out Vector3 ground, out Vector3 normal);
                input.GroundPoint = found ? ground : (Vector3)input.GroundPoint;
                if (found) input.GroundNormal = normal;
                float height = found ? player.position.y - ground.y : 0f;
                input.LandingSeconds = found ? LandingSeconds(mover.VerticalSpeed, height, mover.GravityMagnitude) : 0f;
            }
            // Physical touchdown ends traversal; the landing pose settles independently.
            bool landed = !airborne && !mover.JumpPending;
            if ((landed && jumpFrames > 4) || jumpFrames > JumpGuardFrames) { stage = Stage.None; }
        }

        /// <summary>Time to touchdown of a ballistic flight: the root height above the ground and the vertical speed.</summary>
        public static float LandingSeconds(float verticalSpeed, float height, float gravity)
        {
            if (gravity <= 1e-4f) return 0f;
            float discriminant = verticalSpeed * verticalSpeed + 2f * gravity * Mathf.Max(0f, height);
            return Mathf.Max(0f, (verticalSpeed + Mathf.Sqrt(discriminant)) / gravity);
        }

        // ---- shared ---------------------------------------------------------------------------------------------

        private static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        // Sets the kinematic pose and the velocity the gait is told it moved with. The body turns about its axis while
        // the gaze stays where it was in the world (TurnBody), so the camera is not dragged round by the plan.
        private void Place(Vector3 position, float yaw, float dt)
        {
            float turn = Mathf.DeltaAngle(player.eulerAngles.y, yaw);
            mover.TurnBody(turn);
            Vector3 before = hasPrevious ? previousRoot : player.position;
            player.position = position;
            Physics.SyncTransforms();
            Velocity = dt > 0f ? (position - before) / dt : Vector3.zero;
            YawRate = dt > 0f ? turn * Mathf.Deg2Rad / dt : 0f;
            previousRoot = position;
            hasPrevious = true;
        }

        private void Handback(Vector3 velocity, bool grounded)
        {
            vaultCommand = default;
            if (grounded && GroundBelow(player.position + Vector3.up * 1f, 3f, out Vector3 ground, out _))
            {
                Vector3 position = player.position;
                position.y = ground.y + rootLift;
                player.position = position;
            }
            Physics.SyncTransforms();
            mover.ExternalMotion = false;
            mover.ResumeFrom(velocity);
            hasPrevious = false;
            Velocity = Vector3.zero; YawRate = 0f;
            stage = Stage.None;
        }

        private bool GroundBelow(Vector3 origin, float distance, out Vector3 point, out Vector3 normal)
        {
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, distance, groundMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            point = origin + Vector3.down * Mathf.Min(distance, 1f);
            normal = Vector3.up;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance >= nearest || hits[i].normal.y < .35f || hits[i].transform.IsChildOf(player)) continue;
                nearest = hits[i].distance; point = hits[i].point; normal = hits[i].normal; found = true;
            }
            return found;
        }
    }
}
