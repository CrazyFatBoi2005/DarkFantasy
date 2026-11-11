using System;
using System.Collections.Generic;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Contacts.Batched;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>One owned actor; samples closed paths and feeds actual controller motion to Phase A.</summary>
    public sealed partial class GaitShowcaseLoop : MonoBehaviour
    {
        private CharacterController capsule;
        private LabCharacterMotor motor;
        private RigBinding rig;
        private Transform head;
        private UHPAGaitSettings settings;
        private Vector3 laneOrigin;
        private double elapsed;
        // Terrain mode (spec terrain §8): the root rides the course kinematically and the feet probe the
        // real colliders through the director's single UHPASurfaceQueryBatch.
        private bool terrain;
        private TerrainCourse course;
        private float terrainSpeedFactor = 1f;
        private float terrainFacing;
        private Vector3 terrainVelocity;
        private float terrainYawRate;
        private bool gapStopLatched;
        private float gapClockScale = 1f;
        /// <summary>Optional running comparison on the rocks; the slow lane remains a slow walk.</summary>
        public bool RunUneven { get; set; }
        public bool GapControllerStopped => course.IsGaps && gapStopLatched && gapClockScale <= 0f;
        private UHPATerrainProbes terrainProbes;
        private UHPAWallProbes wallProbes;
        // Jump station (spec jump.md): a ballistic host route precomputed at 240 Hz (absolute, no drift).
        private bool jumpRoute;
        private float[] routeZ, routeY, routeVy, routeLanding;
        private byte[] routeGrounded, routePress;
        private float routeHalfSeconds, routeTurnStart;
        private const float RouteHz = 240f;
        private bool jumpGrounded = true, jumpPressed;
        private float jumpVy, jumpLandingSeconds;
        private float jumpGroundHeight;
        private Vector3 jumpGroundNormal = Vector3.up;
        public JumpDropCourse DropCourse { get; private set; }
        /// <summary>0 outside the appended circuit's three drop cases; otherwise 1=.5L, 2=1L, 3=1.5L.</summary>
        public int JumpDropIndex { get; private set; }
        public float DropCourseStartSeconds => routeHalfSeconds;
        public float JumpRouteSeconds => 2f * routeHalfSeconds + (DropCourse?.Duration ?? 0f);
        public float JumpGroundHeight => laneOrigin.y + jumpGroundHeight;
        private double previousElapsed;
        private bool wallsRoute;
        public bool IsWalls => wallsRoute;
        public WallCourse Walls { get; private set; }
        public float WallStopSeconds => Walls?.StopSeconds ?? 0f;
        private bool vaultRoute;
        private UHPAVaultProbes vaultProbes;
        private UHPAVaultCommand vaultCommand;
        private float vaultRouteRate = 1f;
        public bool IsVault => vaultRoute;
        public UHPAGaitSettings Settings => settings;
        public const int VaultWallCount = 3;
        public float VaultWallHeight(int index)
        {
            var body = Character.RigData.Body;
            // Bind measurements are metres in the visual root's rotation frame. Subtract the sole-contact
            // floor so an imported root offset does not change the obstacle's anatomical height.
            float floor = .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y);
            if (index == 0)
            {
                float knee = .5f * (body.LeftLeg.MiddleReference.y + body.RightLeg.MiddleReference.y) - floor;
                return Mathf.Max(knee, (UHPAVaultQuery.MinimumLegFraction + settings.VaultClearanceFraction) * LegReach);
            }
            if (index == 1) return body.HipsReference.y - floor;
            // Baked ChestReference falls back to SpineReference; the showcase uses the shoulder midpoint
            // instead when the rig has no chest landmark.
            float chest = rig[BoneRole.Chest] != null ? body.ChestReference.y
                : .5f * (body.LeftArm.UpperReference.y + body.RightArm.UpperReference.y);
            return chest - floor;
        }
        public float VaultWallDepth => .12f * BodyHeight;
        // Six leg reaches leave a complete landing/recovery stride between neighbouring barriers.
        public float VaultWallFront(int index) => (index - 1) * 6f * LegReach;
        public readonly List<UHPAVaultResult> VaultLog = new List<UHPAVaultResult>(64);
        // Mantle station (terrain §6b): a kinematic host walks to each cube and, still walking, presses the
        // button at the press distance; it follows the mantle root path and walks on at the exit speed. A
        // rejected cube stops the walk before the face.
        private enum MantleStep : byte { Walk, Query, Climb, Stopping, Rejected }
        private bool mantle;
        private UHPAMantleProbes mantleProbes;
        private MantleStep mantleStep;
        private int mantleCube;
        private float mantleClock, walkTo, walkSpeed, stopFrom, stopSpeed, stopSeconds;
        private UHPAMantlePlan mantlePlan;
        private float mantleTime;
        private bool mantleActive;
        public bool IsTerrain => terrain;
        public bool IsMantle => mantle;
        public MantleTower Tower { get; private set; }
        /// <summary>Controller capsule radius of the mantle host (as the flat showcase capsule).</summary>
        public float CapsuleRadius => .15f * BodyHeight;
        /// <summary>Every finished query of this run: the cube index and its result.</summary>
        public readonly List<KeyValuePair<int, UHPAMantleResult>> MantleLog = new List<KeyValuePair<int, UHPAMantleResult>>(MantleTower.Cubes);
        public UHPAMantlePlan MantlePlan => mantlePlan;
        public bool MantleActive => mantleActive;
        public float MantleTime => mantleTime;
        public int MantleCube => mantleCube;
        public TerrainCourse Course => course;
        public Vector3 LaneOrigin => laneOrigin;
        public int StationIndex { get; private set; }
        public int BodyIndex { get; private set; }
        public string BodyName { get; private set; }
        public bool RightHandItem { get; private set; }
        public string StationTitle { get; private set; }
        public Vector3 StationCenter { get; private set; }
        public float StationExtent { get; private set; }
        public float BodyHeight { get; private set; }
        // Head position follows the evaluated pose; height also covers fixtures that failed to bind.
        public Vector3 LabelPosition => (head != null
            ? head.position : transform.position + Vector3.up * Mathf.Max(1, BodyHeight))
            + Vector3.up * (Mathf.Max(1, BodyHeight) * .18f);
        public float LegReach { get; private set; }
        public bool IsBound => Character != null && Character.Graph != null && Failure == null;
        public string Failure { get; private set; }
        public UHPACharacter Character { get; private set; }
        public RigBinding Rig => rig;
        public UHPAGaitMotionSource GaitSource { get; private set; }
        /// <summary>The profile settings currently supplied to this actor's gait (including live tuning).</summary>
        public UHPAGaitSettings GaitSettings => settings;
        /// <summary>Showcase-wide route speed multiplier (tuning panel).</summary>
        public static float RouteSpeedScale = 1f;
        /// <summary>Seconds per 180 deg turn on the spot (station 4); healthy adults take about 1.0-1.3 s.</summary>
        public static float StandingTurnSeconds = 1.25f;
        /// <summary>Seconds per 180 deg crawl turn (station 9).</summary>
        public static float CrawlTurnSeconds = 5f;

        /// <summary>Live settings change from the tuning panel; the gait phase is kept.</summary>
        public void ApplySettings(in UHPAGaitSettings value)
        {
            settings = value;
            GaitSource?.SetSettings(value);
        }

        public double TravelledCircleRadians => StationIndex < 2 ? elapsed * WalkSpeed * (StationIndex == 1 ? 2 : 1) / (6 * LegReach) : 0;
        private float WalkSpeed => Mathf.Sqrt(.2f * 9.81f * LegReach);
        private double PathClock => elapsed * (StationIndex == 8
            ? Math.Sqrt(settings.CrawlFroude * settings.Gravity / (.03f * 9.81f))
                * (RightHandItem ? settings.CrawlHeldSpeedFactor : 1f) : 1d);

        // Distance along a straight crawl leg whose speed ramps linearly in and out over `ramp` seconds.
        private static float CrawlRamp(float t, float duration, float ramp, float speed)
        {
            if (t < ramp) return speed * t * t / (2 * ramp);
            if (t < duration - ramp) return speed * (t - ramp * .5f);
            float left = duration - t;
            return speed * (duration - ramp) - speed * left * left / (2 * ramp);
        }

        public void Initialize(LabRigFixture fixture, UHPAGaitProfile profile, int station, int body,
            string title, string bodyName, Vector3 center, float extent, Vector3 origin, bool rightHandItem = false)
        {
            StationIndex = station; BodyIndex = body; StationTitle = title; BodyName = bodyName;
            StationCenter = center; StationExtent = extent; laneOrigin = origin;
            RightHandItem = rightHandItem;
            try
            {
                foreach (var animator in GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                // Fixture physics must never push neighbouring actors or obstruct their ground probes.
                foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var rb in GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.detectCollisions = false; }
                if (!RigBinder.TryBind(transform.Find("Visual"), fixture.Profile, out rig, out var report))
                {
                    string reason = "Rig binding failed";
                    for (int i = 0; i < report.Issues.Count; i++)
                        if (report.Issues[i].IsError) reason += "; " + report.Issues[i].Message;
                    throw new InvalidOperationException(reason);
                }
                head = rig[BoneRole.Head];
                BodyHeight = rig.Height;
                LegReach = HumanoidMeasurements.Capture(rig).MinimumLegReach;
                if (LegReach <= 0) throw new InvalidOperationException("MinimumLegReach <= 0");
                var visual = rig.Root.gameObject;
                visual.SetActive(false);
                Character = visual.AddComponent<UHPACharacter>();
                Character.Initialize(fixture.Profile);
                Character.AutomaticUpdate = false;
                visual.SetActive(true);
                if (Character.Graph == null) throw new InvalidOperationException("UHPA graph binding failed");
                Character.Graph.SetManualUpdate(true);
                settings = profile == null ? UHPAGaitSettings.Default : profile.Capture();
                if (terrain) { RestartLoop(); return; }
                capsule = gameObject.AddComponent<CharacterController>();
                capsule.enabled = false;
                capsule.height = rig.Height * 1.1f; capsule.radius = rig.Height * .15f;
                if (StationIndex == 8) capsule.height = Mathf.Max(capsule.radius * 2, capsule.height * .5f);
                capsule.center = Vector3.up * capsule.height * .5f;
                capsule.skinWidth = rig.Height * .005f; capsule.minMoveDistance = 0;
                capsule.stepOffset = rig.Height * .1f;
                capsule.enabled = true;
                motor = gameObject.AddComponent<LabCharacterMotor>();
                RestartLoop();
            }
            catch (Exception e)
            {
                Failure = e.Message;
                if (Character != null) Character.enabled = false;
                if (capsule != null) capsule.enabled = false;
            }
        }

        public void IgnoreCollisionWith(GaitShowcaseLoop other)
        {
            if (capsule != null && other.capsule != null)
                UnityEngine.Physics.IgnoreCollision(capsule, other.capsule);
        }

        /// <summary>Terrain mode: call before Initialize. speedFactor scales the walking speed; facingDegrees
        /// is the body yaw relative to the walking direction (180 backward, 90 sideways).</summary>
        public void ConfigureTerrain(in TerrainCourse terrainCourse, float speedFactor, float facingDegrees = 0f)
        {
            terrain = true; course = terrainCourse; terrainSpeedFactor = speedFactor; terrainFacing = facingDegrees;
        }

        /// <summary>Jump station apex heights in leg lengths (the host's choice, as a controller's would be).</summary>
        public const float StandingJumpFraction = .45f, RunningJumpFraction = .5f;

        /// <summary>Jump station: call after ConfigureTerrain and before Initialize.</summary>
        public void ConfigureJumps() => jumpRoute = true;

        /// <summary>Wall station: a close pass, a shoulder-width corridor, then a hard controller stop.</summary>
        public void ConfigureWalls() => wallsRoute = true;

        public void ConfigureVaults() => vaultRoute = true;

        /// <summary>
        /// One half of the jump route, forward along +Z, then mirrored back: stand, standing jump (apex 0.45 L),
        /// settle, speed up to a run (twice the walking speed), running jump (apex 0.5 L) without losing
        /// speed, run on, slow to a stop, turn on the spot. The controller takes off JumpTakeoffSeconds after
        /// the press (user decision); flight is ballistic under 9.81 m/s2. Hosts report Grounded, the
        /// vertical velocity and the predicted time to touchdown, as the spec asks.
        /// </summary>
        private void BuildJumpRoute()
        {
            float g = 9.81f, walk = WalkSpeed * terrainSpeedFactor, run = 2f * walk, ramp = 1.2f;
            float takeoff = Mathf.Max(0f, settings.JumpTakeoffSeconds);
            var z = new System.Collections.Generic.List<float>(); var y = new System.Collections.Generic.List<float>();
            var vyList = new System.Collections.Generic.List<float>(); var land = new System.Collections.Generic.List<float>();
            var grounded = new System.Collections.Generic.List<byte>(); var press = new System.Collections.Generic.List<byte>();
            float dt = 1f / RouteHz, pz = -2.5f * LegReach, py = 0f, vy = 0f, speed = 0f;
            void Sample(byte pressed)
            {
                float landing = 0f;
                if (py > 0f || vy > 0f) landing = (vy + Mathf.Sqrt(vy * vy + 2f * g * Mathf.Max(0f, py))) / g;
                z.Add(pz); y.Add(py); vyList.Add(vy); land.Add(landing);
                grounded.Add((byte)(py > 0f || vy > 0f ? 0 : 1)); press.Add(pressed);
            }
            void Advance(float seconds, float targetSpeed, float apex = -1f)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(seconds * RouteHz));
                float start = speed;
                for (int i = 0; i < n; i++)
                {
                    byte pressed = 0;
                    if (apex >= 0f && i == 0) pressed = 1;
                    if (apex >= 0f && i == Mathf.RoundToInt(takeoff * RouteHz)) vy = Mathf.Sqrt(2f * g * apex * LegReach);
                    float u = (i + 1f) / n;
                    speed = apex >= 0f ? speed : Mathf.Lerp(start, targetSpeed, u * u * (3f - 2f * u));
                    pz += speed * dt;
                    if (py > 0f || vy > 0f)
                    {
                        vy -= g * dt; py += vy * dt;
                        if (py <= 0f) { py = 0f; vy = 0f; }
                    }
                    Sample(pressed);
                }
            }
            Advance(1f, 0f);
            // Standing jump: press, takeoff delay, flight 2 vy / g, then settle.
            // Countermovement jump of an untrained adult man: about 0.4 m, some 0.45 of a 0.9 m leg (more with
            // the arm swing); a running jump goes higher (user feedback 2026-11-08: 0.3 L looked low).
            float standFlight = 2f * Mathf.Sqrt(2f * g * StandingJumpFraction * LegReach) / g;
            Advance(takeoff + standFlight + .9f, 0f, StandingJumpFraction);
            Advance(ramp, run);
            Advance(.4f, run);
            float runFlight = 2f * Mathf.Sqrt(2f * g * RunningJumpFraction * LegReach) / g;
            Advance(takeoff + runFlight + .4f, run, RunningJumpFraction);
            Advance(ramp, 0f);
            Advance(.8f, 0f);
            routeTurnStart = z.Count / RouteHz;
            float turn = Mathf.Max(.1f, StandingTurnSeconds);
            Advance(turn + .8f, 0f);
            routeZ = z.ToArray(); routeY = y.ToArray(); routeVy = vyList.ToArray(); routeLanding = land.ToArray();
            routeGrounded = grounded.ToArray(); routePress = press.ToArray();
            routeHalfSeconds = routeZ.Length / RouteHz;
            float end = routeZ[Mathf.Clamp(Mathf.FloorToInt(routeTurnStart * RouteHz) - 1, 0, routeZ.Length - 1)];
            DropCourse = new JumpDropCourse(LegReach, BodyHeight, walk, g, end,
                end - routeZ[0], ramp, turn);
            StationCenter = new Vector3(StationCenter.x, StationCenter.y, laneOrigin.z + DropCourse.MidpointZ);
            StationExtent = Mathf.Max(StationExtent, DropCourse.Extent);
        }

        private void JumpPath(double seconds, out Vector3 position, out float yaw)
        {
            if (routeZ == null) BuildJumpRoute();
            double period = JumpRouteSeconds;
            float t = (float)(seconds % period);
            float previous = (float)(previousElapsed % period);
            JumpDropIndex = 0;
            jumpGroundHeight = 0f; jumpGroundNormal = Vector3.up;
            if (t >= routeHalfSeconds && t < routeHalfSeconds + DropCourse.Duration)
            {
                var sample = DropCourse.At(t - routeHalfSeconds);
                position = laneOrigin + sample.Position; yaw = sample.Yaw;
                jumpGrounded = sample.Grounded; jumpVy = sample.VerticalVelocity;
                jumpLandingSeconds = sample.LandingSeconds; jumpPressed = false;
                JumpDropIndex = sample.DropIndex;
                jumpGroundHeight = DropCourse.RootHeight(sample.Position.x, sample.Position.z);
                jumpGroundNormal = DropCourse.SurfaceNormal(sample.Position.x, sample.Position.z);
                return;
            }
            if (t >= routeHalfSeconds + DropCourse.Duration) t -= DropCourse.Duration;
            bool previousInCourse = previous >= routeHalfSeconds && previous < routeHalfSeconds + DropCourse.Duration;
            if (previous >= routeHalfSeconds + DropCourse.Duration) previous -= DropCourse.Duration;
            bool back = t >= routeHalfSeconds;
            float u = back ? t - routeHalfSeconds : t;
            int k = Mathf.Clamp(Mathf.FloorToInt(u * RouteHz), 0, routeZ.Length - 1);
            float start = routeZ[0], end = routeZ[routeTurnStart > 0 ? Mathf.Clamp(Mathf.FloorToInt(routeTurnStart * RouteHz) - 1, 0, routeZ.Length - 1) : routeZ.Length - 1];
            float z = back ? end - (routeZ[k] - start) : routeZ[k];
            float spin = Mathf.Clamp01((u - routeTurnStart - .4f) / Mathf.Max(.1f, StandingTurnSeconds));
            spin = spin * spin * spin * (spin * (spin * 6 - 15) + 10);
            yaw = (back ? 180 : 0) + 180 * spin;
            position = laneOrigin + new Vector3(0, routeY[k], z);
            jumpGrounded = routeGrounded[k] != 0;
            jumpVy = routeVy[k];
            jumpLandingSeconds = routeLanding[k];
            // A press inside (previous, current] host time.
            bool sameHalf = !previousInCourse && (previous >= routeHalfSeconds) == back && previous <= t;
            int k0 = sameHalf ? Mathf.Clamp(Mathf.FloorToInt((previous - (back ? routeHalfSeconds : 0)) * RouteHz), -1, routeZ.Length - 1) : -1;
            jumpPressed = false;
            for (int i = Mathf.Max(0, k0 + 1); i <= k; i++) if (routePress[i] != 0) jumpPressed = true;
        }
        /// <summary>Mantle station: call after ConfigureTerrain and before Initialize.</summary>
        public void ConfigureMantle() => mantle = true;

        private void ResetGaitSource()
        {
            if (GaitSource == null) GaitSource = new UHPAGaitMotionSource(Character.RigData, settings, nativeTraversal: terrain);
            else GaitSource.Reset();
        }

        public void RestartLoop()
        {
            if (!IsBound) return;
            elapsed = previousElapsed = 0;
            gapStopLatched = false; gapClockScale = 1f;
            if (vaultRoute) { vaultRouteRate = 1f; vaultCommand = default; vaultProbes = null; VaultLog.Clear(); }
            if (obstacleRoute) { RestartObstacles(); return; }
            if (terrain && mantle)
            {
                Tower = new MantleTower(LegReach, BodyHeight);
                transform.SetPositionAndRotation(laneOrigin, Quaternion.identity);
                terrainVelocity = Vector3.zero; terrainYawRate = 0;
                mantleCube = 0; mantleActive = false; mantleTime = 0;
                MantleLog.Clear();
                BeginWalk(0f);
                transform.SetPositionAndRotation(laneOrigin, Quaternion.identity);
                ResetGaitSource();
                Character.SetMotionSource(GaitSource);
                FeedTerrain(null, 0);
                return;
            }
            if (terrain)
            {
                if (wallsRoute)
                {
                    Walls = new WallCourse(Character.RigData.Body, WalkSpeed * terrainSpeedFactor, CapsuleRadius, settings.GaitResponseSeconds);
                    StationCenter = laneOrigin + Vector3.forward * (Walls.EndFace * .5f);
                    StationExtent = Mathf.Max(StationExtent, Walls.EndFace * .5f + BodyHeight);
                }
                TerrainPath(0, out var start, out var startYaw);
                transform.SetPositionAndRotation(start, Quaternion.Euler(0, startYaw, 0));
                terrainVelocity = Vector3.zero; terrainYawRate = 0;
                ResetGaitSource();
                Character.SetMotionSource(GaitSource);
                FeedTerrain(null, 0);
                return;
            }
            SamplePath(StationIndex, 0, LegReach, out var offset, out var yaw);
            capsule.enabled = false;
            transform.SetPositionAndRotation(laneOrigin + offset, Quaternion.Euler(0, yaw, 0));
            capsule.enabled = true;
            motor.ResetMotion();
            ResetGaitSource();
            Character.SetMotionSource(GaitSource);
            Feed(default, 0);
        }

        public void Tick(float dt)
        {
            if (!IsBound || dt <= 0 || terrain) return;
            elapsed += dt * RouteSpeedScale;
            SamplePath(StationIndex, PathClock, LegReach, out var offset, out var yaw);
            var target = laneOrigin + offset;
            var velocity = Vector3.ProjectOnPlane(target - transform.position, Vector3.up) / dt;
            float yawRate = Mathf.DeltaAngle(transform.eulerAngles.y, yaw) / dt;
            var motion = motor.Step(new LabMotionCommand(velocity, yawRate), dt);
            Feed(motion, dt);
        }

        private void Feed(in LabMotionSample motion, float dt)
        {
            GaitSource.SetInput(new UHPAGaitInput
            {
                RootPosition = rig.Root.position, RootRotation = rig.Root.rotation,
                ActualVelocity = motion.Velocity, YawRate = math.radians(motion.YawRate),
                GroundPoint = motion.GroundPoint, GroundNormal = new float3(0, 1, 0),
                HasGroundedSample = 1, Grounded = (byte)(motion.Grounded ? 1 : 0),
                Running = (byte)(StationIndex == 1 ? 1 : 0),
                CrawlRequested = (byte)(StationIndex == 8 ? 1 : 0), RightHandHeld = (byte)(RightHandItem ? 1 : 0),
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity, DeltaTime = dt
            });
            Character.Tick(dt);
            Character.Graph.Evaluate(dt);
        }


        // Closed route: flat approach, up the course, plateau, stop, turn on the spot, back down, stop, turn.
        // Speed ramps in and out over 0.8 s (no instantaneous starts or stops).
        private void TerrainPath(double seconds, out Vector3 position, out float yaw)
        {
            if (wallsRoute) { position = laneOrigin + Walls.Position((float)seconds); yaw = 0f; return; }
            if (jumpRoute) { JumpPath(seconds, out position, out yaw); return; }
            if (vaultRoute) { VaultPath(seconds, out position, out yaw); return; }
            float walk = WalkSpeed * terrainSpeedFactor * (course.IsUneven && RunUneven && BodyIndex != 2 ? 2f : 1f), ramp = .8f, pause = 1f;
            float turn = Mathf.Max(.1f, StandingTurnSeconds);
            float start = -2.5f * LegReach, end = course.Run + 2.5f * LegReach, span = end - start;
            float legSeconds = span / walk + ramp;
            float half = legSeconds + pause + turn + pause;
            float t = (float)(seconds % (2 * half)), u = t % half;
            bool back = t >= half;
            float travelled = u < legSeconds ? CrawlRamp(u, legSeconds, ramp, walk) : span;
            float z = back ? end - travelled : start + travelled;
            float spin = u < legSeconds + pause ? 0 : Mathf.Clamp01((u - legSeconds - pause) / turn);
            spin = spin * spin * spin * (spin * (spin * 6 - 15) + 10);
            yaw = (back ? 180 : 0) + 180 * spin + terrainFacing;
            position = laneOrigin + new Vector3(0, course.RootHeight(z), z);
        }

        // Align the moving query with the measured clip's first hip pose. The pure helper respects the
        // existing probe reach and imported hip origin, so the source approach retains its forward travel.
        private float Standoff => MantleReference.ApproachStandoff(Character.RigData.Body, CapsuleRadius, Tower.Rise(mantleCube));

        private void BeginWalk(float speed)
        {
            walkTo = Tower.Face(Mathf.Min(mantleCube, MantleTower.Cubes - 1)) - Standoff;
            walkSpeed = speed;
            mantleClock = 0;
            mantleStep = MantleStep.Walk;
        }

        private const float MantleRamp = .6f, MantleRejectedSeconds = 2.5f;

        private void WalkOn(float dt)
        {
            float speed = WalkSpeed * terrainSpeedFactor;
            walkSpeed = Mathf.Min(speed, walkSpeed + speed / MantleRamp * dt);
            float z = transform.position.z - laneOrigin.z + walkSpeed * dt;
            transform.SetPositionAndRotation(laneOrigin + new Vector3(0, Tower.SurfaceHeight(z), z), Quaternion.identity);
        }

        private void MoveMantle(float dt)
        {
            var previous = transform.position;
            float previousYaw = transform.eulerAngles.y;
            mantleClock += dt;
            switch (mantleStep)
            {
                case MantleStep.Walk:
                    WalkOn(dt);
                    if (transform.position.z - laneOrigin.z < walkTo) break;
                    mantleProbes ??= new UHPAMantleProbes(GetComponentsInChildren<Collider>(true));
                    mantleProbes.Request(MantleQueryInput(walkSpeed));
                    mantleStep = MantleStep.Query;
                    break;
                case MantleStep.Query:
                    WalkOn(dt);
                    break;
                case MantleStep.Stopping:
                {
                    // Linear deceleration to rest over the distance left before the capsule touches the face.
                    float u = Mathf.Min(mantleClock, stopSeconds);
                    float z = stopFrom + stopSpeed * u - .5f * stopSpeed / stopSeconds * u * u;
                    transform.SetPositionAndRotation(laneOrigin + new Vector3(0, Tower.SurfaceHeight(z), z), Quaternion.identity);
                    if (mantleClock >= stopSeconds) { mantleStep = MantleStep.Rejected; mantleClock = 0; }
                    break;
                }
                case MantleStep.Climb:
                {
                    mantleTime = Mathf.Min(1f, mantleTime + dt / mantlePlan.Duration);
                    MantleCycle.SampleRoot(mantlePlan, mantleTime, out var position, out var rotation);
                    transform.SetPositionAndRotation(position, rotation);
                    mantleActive = true;
                    break;
                }
                case MantleStep.Rejected:
                    if (mantleClock >= MantleRejectedSeconds) { RestartLoop(); return; }
                    break;
            }
            terrainVelocity = (transform.position - previous) / dt;
            terrainYawRate = Mathf.DeltaAngle(previousYaw, transform.eulerAngles.y) / dt;
        }

        private UHPAMantleQueryInput MantleQueryInput(float speed) => new UHPAMantleQueryInput
        {
            RootPosition = transform.position, RootRotation = transform.rotation,
            Velocity = transform.rotation * Vector3.forward * speed,
            SupportPoint = laneOrigin + new Vector3(0, Tower.SurfaceHeight(transform.position.z - laneOrigin.z), transform.position.z - laneOrigin.z),
            CapsuleRadius = CapsuleRadius, Grounded = 1
        };

        // The height policy changes route-clock rate before a high obstacle; active plans retain their captured speed.
        private void VaultPath(double seconds, out Vector3 position, out float yaw)
        {
            float speed = Mathf.Sqrt((BodyIndex == 2 ? .8f : 1.25f) * settings.Gravity * LegReach);
            float ramp = Mathf.Max(.1f, StandingTurnSeconds), pause = ramp;
            float runout = .5f * speed * ramp + Mathf.Max(
                VaultCycle.Lookahead(Character.RigData.Body, settings, speed) + 4f * settings.SpeedResponseSeconds * speed,
                speed * (2f * VaultCycle.MaximumVerticalSpeed(Character.RigData.Body, settings) / settings.Gravity + 1f / settings.RunFrequencyMin));
            float start = VaultWallFront(0) - runout;
            float end = VaultWallFront(VaultWallCount - 1) + VaultWallDepth + runout;
            float travel = (end - start) / speed + ramp;
            float half = travel + 3f * pause;
            float t = (float)(seconds % (2f * half)), u = t % half;
            bool back = t >= half;
            float distance = u < travel ? CrawlRamp(u, travel, ramp, speed) : end - start;
            float spin = Mathf.Clamp01((u - travel - pause) / pause);
            spin = spin * spin * spin * (spin * (spin * 6f - 15f) + 10f);
            yaw = (back ? 180f : 0f) + 180f * spin;
            position = laneOrigin + Vector3.forward * (back ? end - distance : start + distance);
        }

        private UHPAVaultQueryInput VaultQueryInput() => new UHPAVaultQueryInput
        {
            RootPosition = rig.Root.position, RootRotation = rig.Root.rotation,
            SupportPoint = new float3(rig.Root.position.x, laneOrigin.y, rig.Root.position.z),
            CapsuleRadius = CapsuleRadius, Velocity = terrainVelocity, Grounded = 1
        };

        private UHPAVaultCommand UpdateVault(UHPASurfaceQueryBatch batch)
        {
            if (batch != null && vaultProbes != null)
            {
                vaultProbes.Read(batch, Character.RigData.Body, settings);
                if (vaultProbes.TryTakeResult(out var result) && result.Allowed != 0)
                {
                    vaultCommand = new UHPAVaultCommand { Armed = 1, Obstacle = result.Obstacle };
                    // Keep bounded diagnostic history even when the scene is left running overnight.
                    if (VaultLog.Count == VaultLog.Capacity) VaultLog.RemoveAt(0);
                    VaultLog.Add(result);
                }
            }
            if (vaultCommand.Armed != 0 && math.dot((float3)transform.position - vaultCommand.Obstacle.EdgePoint,
                vaultCommand.Obstacle.Into) > vaultCommand.Obstacle.Depth + LegReach)
                vaultCommand = default;
            var command = vaultCommand;
            float target = command.Armed != 0 ? VaultCycle.ApproachSpeedFraction(command.Obstacle, Character.RigData.Body, settings) : 1f;
            // Finish braking or recovery before the constant-speed pose plan captures a stance.
            if (Mathf.Abs(vaultRouteRate - target) > 1e-4f) command.Armed = 0;
            return command;
        }

        /// <summary>Terrain pass 1: move the root along the course.</summary>
        public void MoveTerrain(float dt)
        {
            if (!IsBound || dt <= 0) return;
            if (mantle) { MoveMantle(dt); return; }
            if (obstacleRoute) { MoveObstacles(dt); return; }
            previousElapsed = elapsed;
            if (vaultRoute)
            {
                var phase = GaitSource.State.Vault.Phase;
                bool active = phase == UHPAVaultPhase.Takeoff || phase == UHPAVaultPhase.Flight || phase == UHPAVaultPhase.Landing;
                if (!active)
                {
                    float target = vaultCommand.Armed != 0 ? VaultCycle.ApproachSpeedFraction(vaultCommand.Obstacle, Character.RigData.Body, settings) : 1f;
                    float runSpeed = Mathf.Sqrt((BodyIndex == 2 ? .8f : 1.25f) * settings.Gravity * LegReach);
                    float stride = Mathf.Max(GaitSource.State.Stride, LegReach);
                    // Braking impulse is delivered during the final support contacts; using entire
                    // airborne step periods postponed a high-wall plan until its takeoff was unreachable.
                    float duration = GaitSource.State.DutyFactor * settings.VaultSlowApproachSteps * stride / runSpeed;
                    vaultRouteRate = Mathf.MoveTowards(vaultRouteRate, target,
                        dt * (1f - settings.VaultSlowSpeedFraction) / Mathf.Max(duration, dt));
                }
            }
            if (course.IsGaps)
            {
                // The controller consumes animation feedback; the route clock then decelerates smoothly.
                // A final capsule-sized safety margin prevents a late response from carrying the host off.
                float z = transform.position.z - laneOrigin.z;
                if (z > course.WideGapStart - LegReach && GaitSource.State.TerrainFeedback.Blocked != 0)
                    gapStopLatched = true;
                if (z >= course.WideGapStart - CapsuleRadius - .1f * LegReach) gapStopLatched = true;
                if (gapStopLatched) gapClockScale = Mathf.MoveTowards(gapClockScale, 0f, dt / settings.RestReturnSeconds);
            }
            elapsed += dt * RouteSpeedScale * (vaultRoute ? vaultRouteRate : course.IsGaps ? gapClockScale : 1f);
            TerrainPath(elapsed, out var position, out var yaw);
            if (course.IsGaps) position.z = Mathf.Min(position.z, laneOrigin.z + course.WideGapStart - .15f * LegReach);
            terrainVelocity = (position - transform.position) / dt;
            terrainYawRate = Mathf.DeltaAngle(transform.eulerAngles.y, yaw) / dt;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        }

        /// <summary>Terrain pass 2: queue this body's probes (package UHPATerrainProbes).</summary>
        public void CollectTerrain(UHPASurfaceQueryBatch batch)
        {
            if (!IsBound) return;
            terrainProbes ??= new UHPATerrainProbes(GetComponentsInChildren<Collider>(true));
            terrainProbes.Collect(batch, GaitSource.State, Character.RigData.Body, settings,
                rig[BoneRole.Hips].position, rig.Root.position, rig.Root.rotation, rig.Height, GaitSource.MantlePlan);
            if (!mantle && !vaultRoute)
            {
                wallProbes ??= new UHPAWallProbes(GetComponentsInChildren<Collider>(true));
                var point = transform.position;
                float z = point.z - laneOrigin.z;
                float groundY = laneOrigin.y + (jumpRoute ? jumpGroundHeight : course.RootHeight(z));
                wallProbes.Collect(batch, Character.RigData.Body, settings, rig.Root.position, rig.Root.rotation,
                    new Vector3(point.x, groundY, point.z));
            }
            mantleProbes?.Collect(batch, Character.RigData.Body, settings);
            if (vaultRoute)
            {
                vaultProbes ??= new UHPAVaultProbes(GetComponentsInChildren<Collider>(true));
                if (!vaultProbes.Pending && vaultCommand.Armed == 0
                    && terrainVelocity.magnitude >= VaultCycle.MinimumSpeed(Character.RigData.Body, settings))
                    vaultProbes.Request(VaultQueryInput());
                vaultProbes.Collect(batch, Character.RigData.Body, settings);
            }
        }

        // Mantle bookkeeping after the probes: start a climb on an allowed result, stop on a rejection, and
        // finish a climb once its time reached 1 (the command goes inactive, gravity would return here).
        private UHPAMantleCommand UpdateMantle(UHPASurfaceQueryBatch batch)
        {
            if (batch != null && mantleProbes != null)
            {
                mantleProbes.Read(batch, Character.RigData.Body, settings);
                if (mantleProbes.TryTakeResult(out var result))
                {
                    MantleLog.Add(new KeyValuePair<int, UHPAMantleResult>(mantleCube, result));
                    if (UHPATraversalPlanner.TryPlanMantle(result, Character.RigData.Body, settings, MantleQueryInput(walkSpeed), out mantlePlan))
                    {
                        mantleStep = MantleStep.Climb;
                        mantleTime = 0;
                    }
                    else
                    {
                        float z = transform.position.z - laneOrigin.z;
                        stopFrom = z;
                        stopSpeed = walkSpeed;
                        float room = Mathf.Max(.05f * LegReach, Tower.Face(Mathf.Min(mantleCube, MantleTower.Cubes - 1)) - CapsuleRadius - .05f * LegReach - z);
                        stopSeconds = Mathf.Max(1e-3f, 2f * room / Mathf.Max(stopSpeed, 1e-3f));
                        mantleStep = stopSpeed > 1e-3f ? MantleStep.Stopping : MantleStep.Rejected;
                        mantleClock = 0;
                    }
                }
            }
            if (mantleStep == MantleStep.Climb && mantleActive && mantleTime >= 1f)
            {
                var command = new UHPAMantleCommand { Active = 1, Time = 1f, Plan = mantlePlan };
                // The frame that reached t = 1 still poses the end of the mantle; the next one walks on.
                mantleActive = false;
                mantleCube++;
                BeginWalk(mantlePlan.ExitSpeed);
                return command;
            }
            return mantleActive ? new UHPAMantleCommand { Active = 1, Time = mantleTime, Plan = mantlePlan } : default;
        }

        /// <summary>Terrain pass 3: read this body's probe results and step the gait.</summary>
        public void FeedTerrain(UHPASurfaceQueryBatch batch, float dt)
        {
            if (!IsBound) return;
            var position = transform.position;
            float z = position.z - laneOrigin.z;
            var input = new UHPAGaitInput
            {
                RootPosition = rig.Root.position, RootRotation = rig.Root.rotation,
                ActualVelocity = terrainVelocity, YawRate = math.radians(terrainYawRate),
                GroundPoint = new Vector3(position.x, laneOrigin.y + (jumpRoute ? jumpGroundHeight : course.RootHeight(z)), position.z),
                GroundNormal = jumpRoute ? (float3)jumpGroundNormal : (float3)course.RootNormal(z),
                HasGroundedSample = 1, Grounded = (byte)(!jumpRoute || jumpGrounded ? 1 : 0),
                JumpRequested = (byte)(jumpRoute && jumpPressed ? 1 : 0),
                VerticalVelocity = jumpRoute ? jumpVy * RouteSpeedScale : 0f,
                LandingSeconds = jumpRoute ? jumpLandingSeconds / Mathf.Max(RouteSpeedScale, 1e-3f) : 0f,
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity, DeltaTime = dt
            };
            if (course.IsUneven && RunUneven && BodyIndex != 2) input.Running = 1;
            if (vaultRoute) { input.Running = 1; input.Vault = UpdateVault(batch); }
            if (obstacleRoute) { input.Running = (byte)(ObstacleRunning ? 1 : 0); input.ObstacleDesiredSpeed = obstacleDesiredSpeed; }
            // Once traversal owns the wall, its top must not become an ordinary gait landing.
            // Keep the flat course support through approach, vault and the exit pose transition.
            if (batch != null && (!vaultRoute || (vaultCommand.Armed == 0 && GaitSource.Output.Vault.Blend <= 0f)))
                terrainProbes?.Fill(batch, ref input);
            if (batch != null && !mantle && !vaultRoute) wallProbes?.Fill(batch, ref input);
            if (mantle)
            {
                input.GroundNormal = new float3(0, 1, 0);
                input.GroundPoint = laneOrigin + new Vector3(0, Tower.SurfaceHeight(z), z);
                input.Mantle = UpdateMantle(batch);
            }
            GaitSource.SetInput(input);
            Character.Tick(dt);
            Character.Graph.Evaluate(dt);
        }

        /// <summary>Absolute closed trajectories avoid integration drift over indefinite viewing sessions.</summary>
        public static void SamplePath(int station, double seconds, float leg, out Vector3 offset, out float yaw)
        {
            float walk = Mathf.Sqrt(.2f * 9.81f * leg), run = walk * 2;
            offset = Vector3.zero; yaw = 0;
            if (station < 2)
            {
                double angle = seconds * (station == 1 ? run : walk) / (6 * leg);
                float a = (float)(angle % (2 * Math.PI));
                offset = new Vector3(6 * leg * Mathf.Cos(a), 0, 6 * leg * Mathf.Sin(a));
                yaw = -a * Mathf.Rad2Deg;
            }
            else if (station == 2)
            {
                float t = (float)(seconds % 10);
                float distance = t < 3 ? walk * t : t < 5 ? walk * 3 : t < 8 ? walk * (8 - t) : 0;
                offset.z = distance - walk * 1.5f;
                yaw = t < 3 ? 0 : t < 5 ? (t - 3) * 90 : t < 8 ? 180 : 180 + (t - 8) * 90;
            }
            else if (station == 3)
            {
                // 180 deg in StandingTurnSeconds (default 1.25 s), 2.25 s pause, back, 2.25 s pause.
                float turnSeconds = Mathf.Max(.1f, StandingTurnSeconds), rate = 180f / turnSeconds, pause = 2.25f;
                float t = (float)(seconds % (2 * (turnSeconds + pause)));
                float back = turnSeconds + pause;
                yaw = t < turnSeconds ? t * rate : t < back ? 180 : t < back + turnSeconds ? 180 - (t - back) * rate : 0;
            }
            else if (station == 4)
            {
                // A slower return needs more time to close the same distance without a teleport.
                float backSeconds = 3 / .7f;
                float t = (float)(seconds % (5 + backSeconds));
                float distance = t < 3 ? walk * t : t < 4 ? 3 * walk : t < 4 + backSeconds ? 3 * walk - (t - 4) * .7f * walk : 0;
                offset.z = distance - 1.5f * walk;
            }
            else if (station == 5)
            {
                float t = (float)(seconds % 7);
                float distance = t < 2.5f ? t * walk : t < 3.5f ? 2.5f * walk : t < 6 ? (6 - t) * walk : 0;
                offset.x = distance - 1.25f * walk;
            }
            else if (station == 8)
            {
                // Crawl legs ramp speed in and out (no instantaneous stops) and turn slowly in place:
                // a 90 deg/s pivot made every support step twice as often as straight crawling.
                float crawl = Mathf.Sqrt(.03f * 9.81f * leg);
                const float leg1 = 6f, ramp = .8f;
                float turn = Mathf.Max(.5f, CrawlTurnSeconds);
                float t = (float)(seconds % (2 * (leg1 + turn)));
                float span = crawl * (leg1 - ramp);
                float distance = t < leg1 ? CrawlRamp(t, leg1, ramp, crawl)
                    : t < leg1 + turn ? span
                    : t < 2 * leg1 + turn ? span - CrawlRamp(t - leg1 - turn, leg1, ramp, crawl) : 0;
                offset.z = distance - span * .5f;
                float turnT = t < leg1 ? 0 : t < leg1 + turn ? (t - leg1) / turn
                    : t < 2 * leg1 + turn ? 1 : 1 + (t - 2 * leg1 - turn) / turn;
                float whole = Mathf.Floor(turnT), part = turnT - whole;
                yaw = 180 * (whole + part * part * part * (part * (part * 6 - 15) + 10));
            }
            else if (station == 6)
            {
                float t = (float)(seconds % 24), half = t % 12;
                float total = 2 * walk + 1.5f * (walk + run);
                float distance;
                if (half < 1) distance = walk * half;
                else if (half < 2.5f) { float u = half - 1; distance = walk + walk * u + (run - walk) * u * u / 3; }
                else if (half < 4) { float u = half - 2.5f; distance = walk + .75f * (walk + run) + run * u - (run - walk) * u * u / 3; }
                else if (half < 6) { float u = half - 4; distance = walk + 1.5f * (walk + run) + walk * u - walk * u * u / 4; }
                else distance = total;
                offset.z = (t < 12 ? distance : total - distance) - total * .5f;
                float turn = Mathf.Clamp01((half - 6) / 2) * 180;
                yaw = (t < 12 ? 0 : 180) + turn;
            }
        }
    }
}
