using System;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>One owned actor; samples closed paths and feeds actual controller motion to Phase A.</summary>
    public sealed class GaitShowcaseLoop : MonoBehaviour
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
        private Vector3 terrainVelocity;
        private float terrainYawRate;
        private int queryOwner;
        private readonly int[] footSlots = new int[2];
        private readonly int[] soleSlots = new int[4];
        private readonly int[] profileSlots = new int[2 * UHPASwingProfile.Samples];
        public bool IsTerrain => terrain;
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

        /// <summary>Terrain mode: call before Initialize. speedFactor scales the walking speed.</summary>
        public void ConfigureTerrain(in TerrainCourse terrainCourse, float speedFactor)
        {
            terrain = true; course = terrainCourse; terrainSpeedFactor = speedFactor;
        }

        public void RestartLoop()
        {
            if (!IsBound) return;
            elapsed = 0;
            if (terrain)
            {
                TerrainPath(0, out var start, out var startYaw);
                transform.SetPositionAndRotation(start, Quaternion.Euler(0, startYaw, 0));
                terrainVelocity = Vector3.zero; terrainYawRate = 0;
                GaitSource = new UHPAGaitMotionSource(Character.RigData, settings);
                Character.SetMotionSource(GaitSource);
                FeedTerrain(null, 0);
                return;
            }
            SamplePath(StationIndex, 0, LegReach, out var offset, out var yaw);
            capsule.enabled = false;
            transform.SetPositionAndRotation(laneOrigin + offset, Quaternion.Euler(0, yaw, 0));
            capsule.enabled = true;
            motor.ResetMotion();
            GaitSource = new UHPAGaitMotionSource(Character.RigData, settings);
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
            float walk = WalkSpeed * terrainSpeedFactor, ramp = .8f, pause = 1f;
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
            yaw = (back ? 180 : 0) + 180 * spin;
            position = laneOrigin + new Vector3(0, course.RootHeight(z), z);
        }

        /// <summary>Terrain pass 1: move the root along the course.</summary>
        public void MoveTerrain(float dt)
        {
            if (!IsBound || dt <= 0) return;
            elapsed += dt * RouteSpeedScale;
            TerrainPath(elapsed, out var position, out var yaw);
            terrainVelocity = (position - transform.position) / dt;
            terrainYawRate = Mathf.DeltaAngle(transform.eulerAngles.y, yaw) / dt;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        }

        private SupportProbeRequest Probe(Vector3 candidate) => new SupportProbeRequest(
            rig[BoneRole.Hips].position, candidate, rig.Root.rotation, Vector3.zero, Vector3.up,
            rig.Height, rig.Height * 2, 0, rig.Height * 4, 60);

        /// <summary>
        /// Terrain pass 2: queue this body's probes (terrain spec §1/§2): each foot's planted contact or
        /// landing target, and for a swinging foot the 8 surface samples under its swing chord plus the
        /// heel and toe of its landing pose. Planned from the previous update's gait state.
        /// </summary>
        public void CollectTerrain(UHPASurfaceQueryBatch batch)
        {
            if (!IsBound) return;
            if (queryOwner == 0) queryOwner = batch.RegisterOwner(GetComponentsInChildren<Collider>(true));
            var state = GaitSource.State;
            var bodyData = Character.RigData.Body;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                var limb = left ? bodyData.LeftLeg : bodyData.RightLeg;
                var foot = left ? state.LeftFoot : state.RightFoot;
                Vector3 point = state.Initialized == 0
                    ? rig.Root.position + rig.Root.rotation * (Vector3)limb.ContactReference
                    : (Vector3)(foot.Planted != 0 ? foot.ContactPosition : foot.LandingTarget);
                footSlots[side] = batch.Add(queryOwner, Probe(point));
                bool swinging = state.Initialized != 0 && foot.Planted == 0;
                for (int k = 0; k < UHPASwingProfile.Samples; k++)
                    profileSlots[side * UHPASwingProfile.Samples + k] = swinging
                        ? batch.Add(queryOwner, Probe(Vector3.Lerp(foot.LiftoffPoint, foot.LandingTarget, UHPASwingProfile.Parameter(k)))) : -1;
                if (swinging)
                {
                    GaitCycle.LandingSolePoints(foot, limb, bodyData, settings, out var heel, out var toe);
                    soleSlots[side * 2] = batch.Add(queryOwner, Probe(heel));
                    soleSlots[side * 2 + 1] = batch.Add(queryOwner, Probe(toe));
                }
                else soleSlots[side * 2] = soleSlots[side * 2 + 1] = -1;
            }
        }

        private static UHPAGroundHit Hit(UHPASurfaceQueryBatch batch, int slot)
        {
            if (batch == null || slot < 0) return default;
            var result = batch.GetResult(slot);
            return result.Succeeded ? new UHPAGroundHit { Point = result.Hit.Point, Normal = result.Hit.Normal, Valid = 1 } : default;
        }

        private static UHPASwingProfile Profile(UHPASurfaceQueryBatch batch, int[] slots, int offset)
        {
            var profile = new UHPASwingProfile { Valid = 1 };
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                var hit = Hit(batch, slots[offset + k]);
                if (hit.Valid == 0) return default;
                if (k < 4) profile.HeightsA[k] = hit.Point.y; else profile.HeightsB[k - 4] = hit.Point.y;
            }
            return profile;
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
                GroundPoint = position, GroundNormal = (float3)course.RootNormal(z),
                HasGroundedSample = 1, Grounded = 1,
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity, DeltaTime = dt
            };
            if (batch != null)
            {
                input.LeftGroundHit = Hit(batch, footSlots[0]);
                input.RightGroundHit = Hit(batch, footSlots[1]);
                input.LeftHeelHit = Hit(batch, soleSlots[0]); input.LeftToeHit = Hit(batch, soleSlots[1]);
                input.RightHeelHit = Hit(batch, soleSlots[2]); input.RightToeHit = Hit(batch, soleSlots[3]);
                if (profileSlots[0] >= 0) input.LeftSwingProfile = Profile(batch, profileSlots, 0);
                if (profileSlots[UHPASwingProfile.Samples] >= 0) input.RightSwingProfile = Profile(batch, profileSlots, UHPASwingProfile.Samples);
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
