using Unity.Mathematics;

namespace UHPA.Gait
{
    public enum UHPAGaitMode : byte { Idle, Walk, Run, Crawl }
    public enum UHPAGaitTransition : byte { Rest, Starting, Moving, Stopping, Settling, Returning, Resetting }
    public enum UHPACrawlRejectedReason : byte { None, HandsOccupied }
    public enum UHPAFootPivot : byte { Ankle, Heel, Toe }

    public struct UHPAGroundHit
    {
        public float3 Point;
        public float3 Normal;
        public byte Valid;
    }

    /// <summary>
    /// Terrain spec §1: surface heights (world up, metres) under the swing chord from the foot's
    /// liftoff point to its landing target, sampled by the host (batched probes) at chord parameters
    /// (k + 1) / 9, k = 0..7. Valid 0 means flat ground / no profile.
    /// </summary>
    public struct UHPASwingProfile
    {
        public float4 HeightsA, HeightsB;
        public float4 CentreHeightsA, CentreHeightsB;
        public byte HasCentreHeights;
        public byte Valid;
        /// <summary>World chord actually queried. Optional for hosts supplying heights on the current
        /// chord directly; batched hosts retain it because a landing can be replanned after collection.</summary>
        public float3 SampleStart, SampleEnd;
        public byte HasSampleChord;

        public const int Samples = 8;
        public static float Parameter(int k) => (k + 1) / (Samples + 1f);
        public float Height(int k) => k < 4 ? HeightsA[k] : HeightsB[k - 4];

        public float PerceptionHeight(int k) => HasCentreHeights == 0 ? Height(k)
            : k < 4 ? CentreHeightsA[k] : CentreHeightsB[k - 4];

        public float ParameterOnChord(int k, float3 start, float3 end)
        {
            if (HasSampleChord == 0) return Parameter(k);
            float2 chord = (end - start).xz;
            return math.dot((math.lerp(SampleStart, SampleEnd, Parameter(k)) - start).xz, chord)
                / math.max(math.lengthsq(chord), 1e-8f);
        }

        public float SpacingOnChord(float3 start, float3 end)
        {
            if (HasSampleChord == 0) return 1f / (Samples + 1f);
            float2 chord = (end - start).xz;
            return math.abs(math.dot((SampleEnd - SampleStart).xz, chord))
                / (math.max(math.lengthsq(chord), 1e-8f) * (Samples + 1f));
        }
    }

    /// <summary>
    /// Crawl: surface points (world metres) behind a knee where its shin lies, probed by the host at
    /// <see cref="CrawlContact.ShinSamplePoint"/> of the knee's planted contact or landing target.
    /// Valid 0 means no samples (the shin then lies on the knee's surface plane).
    /// </summary>
    public struct UHPAShinProfile
    {
        public float3 PointA, PointB, PointC;
        public byte Valid;

        public float3 Point(int k) => k == 0 ? PointA : k == 1 ? PointB : PointC;
    }

    public struct UHPAFootPivotOverride
    {
        public byte HasValue;
        // Calibrated sole points relative to ContactReference, root rotation frame, metres.
        public float3 HeelOffsetInRoot;
        public float3 ToeOffsetInRoot;
    }

    /// <summary>All rotations are unit quaternions, yaw rates radians/second, positions world metres.
    /// SupportDelta maps previous world points to current world points, as in SupportResolution.
    /// The host carries the root. SupportVelocity is measured at the root, not the support origin.
    /// SupportId zero means static world. Supply the absolute support pose as well as its delta.</summary>
    public struct UHPAGaitInput
    {
        public UHPAWallSample Walls;
        public float3 RootPosition;
        public quaternion RootRotation;
        public float3 ActualVelocity;
        /// <summary>Optional controller speed before obstacle root clipping (m/s). Zero uses measured velocity.</summary>
        public float ObstacleDesiredSpeed;
        public float YawRate;
        public float3 GroundPoint;
        public float3 GroundNormal;
        public float3 SupportVelocity;
        public float SupportYawRate;
        public float3 SupportPosition;
        public quaternion SupportRotation;
        public float3 SupportDeltaPosition;
        public quaternion SupportDeltaRotation;
        public ulong SupportId;
        public uint SupportRevision;
        public byte HasSupportTransport;
        public byte Running;
        // Healthy flat-ground gait records the sample; airborne planning belongs to a later port.
        public byte HasGroundedSample;
        public byte Grounded;
        public UHPAFootPivotOverride LeftPivots;
        public UHPAFootPivotOverride RightPivots;
        public byte CrawlRequested;
        /// <summary>Jump (docs/uhpa/specs/jump.md): 1 on the host frame the player presses jump; the
        /// controller takes off after UHPAGaitSettings.JumpTakeoffSeconds. Needs HasGroundedSample/Grounded.</summary>
        public byte JumpRequested;
        /// <summary>Root vertical velocity (m/s, world up), which ActualVelocity loses to the ground plane.</summary>
        public float VerticalVelocity;
        /// <summary>Host's predicted time to touchdown in flight (s; 0 or less = unknown).</summary>
        public float LandingSeconds;
        public UHPAGroundHit LeftPalmGroundHit, RightPalmGroundHit;
        /// <summary>Crawl: ground under each knee support (planted contact or landing target). When not
        /// valid the knee uses Left/RightGroundHit, then the ground plane.</summary>
        public UHPAGroundHit LeftKneeGroundHit, RightKneeGroundHit;
        /// <summary>Crawl: surface behind each knee where the shin lies (see UHPAShinProfile).</summary>
        public UHPAShinProfile LeftShinProfile, RightShinProfile;
        /// <summary>Crawl: ground just ahead of each knee support (CrawlContact.KneeFrontPoint), so a knee
        /// lands clear of a riser it would otherwise roll into.</summary>
        public UHPAGroundHit LeftKneeFrontHit, RightKneeFrontHit;
        /// <summary>Crawl: ground at <see cref="UHPACrawlState.AheadPoint"/>, beyond the leading supports along
        /// the travel direction, so a downward flight is seen before any support reaches its edge.</summary>
        public UHPAGroundHit CrawlAheadHit;
        public byte LeftHandHeld;
        public byte RightHandHeld;
        /// <summary>Crawl: a lost leg has no knee or foot support (the remaining supports re-phase into three slots,
        /// the same as with one hand held). The host hides or relaxes the leg; zero means present.</summary>
        public byte LeftLegMissing, RightLegMissing;
        /// <summary>Crawl: start the crawl already fully blended (the host fades in its own lying pose, e.g. after a
        /// ragdoll), instead of passing through the standing pose. Only acts while the crawl is not yet running.</summary>
        public byte CrawlImmediate;
        public float DeltaTime;
        /// <summary>Terrain queries own the per-foot hits (future landing targets while swinging),
        /// even when an individual swing profile is unavailable. Zero preserves single-plane hosts.</summary>
        public byte HasTerrainProbeSample;
        public UHPAGroundHit LeftGroundHit;
        public UHPAGroundHit RightGroundHit;
        public UHPAObstacleSpan LeftObstacle, RightObstacle;
        public UHPAGroundHit TerrainObstacleHit;
        public UHPASwingProfile LeftSwingProfile;
        public UHPASwingProfile RightSwingProfile;
        /// <summary>Terrain §2: hits under the heel and toe of each landing target (points from
        /// GaitCycle.LandingSolePoints), so the landing can move off a riser or nosing.</summary>
        public UHPAGroundHit LeftHeelHit, LeftToeHit, RightHeelHit, RightToeHit;
        /// <summary>Terrain §2: hits under the inner and outer sole edges of each landing target, so a riser
        /// under the side of the sole moves the landing too (walking sideways the edges run along the foot,
        /// where the heel and toe probes cannot see them).</summary>
        public UHPAGroundHit LeftInnerHit, LeftOuterHit, RightInnerHit, RightOuterHit;
        /// <summary>Terrain §6b: the controller's mantle command (see MantleCycle).</summary>
        public UHPATerrainFoothold LeftFoothold, RightFoothold;
        public UHPAMantleCommand Mantle;
        /// <summary>Vault (docs/uhpa/specs/vault.md): a thin obstacle ahead of the running body (see VaultCycle).</summary>
        public UHPAVaultCommand Vault;
    }

    public struct UHPAFootGaitState
    {
        // Six contacts share this payload. Keep flags in one word so richer obstacle caches
        // do not increase Mono's outgoing struct-copy budget. Readonly getters avoid defensive copies.
        private uint flags;
        private readonly byte Flag(int bit) => (byte)((flags >> bit) & 1u);
        private void Flag(int bit, byte value) => flags = (flags & ~(1u << bit)) | ((value != 0 ? 1u : 0u) << bit);
        public byte ObstacleBlocked { readonly get => Flag(0); set => Flag(0, value); }
        public byte ObstaclePrelift { readonly get => Flag(1); set => Flag(1, value); }
        public byte Planted { readonly get => Flag(2); set => Flag(2, value); }
        public byte LiftPending { readonly get => Flag(3); set => Flag(3, value); }
        public byte SwingTracked { readonly get => Flag(4); set => Flag(4, value); }
        public byte RollBoundValid { readonly get => Flag(5); set => Flag(5, value); }
        public byte TargetFrozen { readonly get => Flag(6); set => Flag(6, value); }
        public byte MeasuredLanding { readonly get => Flag(7); set => Flag(7, value); }
        public byte TerrainRejected { readonly get => Flag(8); set => Flag(8, value); }
        public byte RecoveringSupport { readonly get => Flag(9); set => Flag(9, value); }
        public byte LandingUnsupported { readonly get => Flag(10); set => Flag(10, value); }
        public byte SettleStepsRemaining { readonly get => (byte)(flags >> 16); set => flags = (flags & 0xFF00FFFFu) | ((uint)value << 16); }
        public UHPAObstacleSweepCache ObstacleSweep;
        public UHPAObstacleSpan Obstacle;
        /// <summary>Crawl: a due liftoff waits until the remaining supports keep a stable base.</summary>
        public float ObstacleLeading, ObstacleTrailing, ObstacleLiftoffRoll, ObstacleTouchdownRoll;
        public UHPAFootPivotOverride Pivots;
        public float RejectionHeight, RecoveryRollRadians;
        public float2 RejectedFootprint;
        /// <summary>The next surface is below walkable step reach; keep this foot free until the host falls.</summary>
        /// <summary>Terrain §2: landing shift along the walking direction that keeps the sole on one tread.</summary>
        public float LandingShift;
        /// <summary>Terrain §2: landing shift across the walking direction (root right, metres), from the sole
        /// side probes.</summary>
        public float LandingShiftSide;
        /// <summary>Terrain §3: the support level a landing is compared with for the step-over limit: the
        /// higher of the liftoff and the other planted foot (on stairs a step spans two rises from the liftoff
        /// but one from the other foot).</summary>
        public float StepOverBase;
        /// <summary>Terrain §5: how far (metres, along the walking direction) the planned tread lies ahead of
        /// the phase-planned landing in the current swing; the stride absorbs it over one cycle.</summary>
        public float StairLead;
        /// <summary>Terrain §5, walking sideways on stairs: the lateral contact spacing (metres) the step-to
        /// planner gave this swing, which the swing separation then keeps (0 = the default half hip width).</summary>
        public float StepToSpacing;
        // Swing chord parameter where the surface first leaves the liftoff surface plane (0 = unknown).
        public float LiftoffTreadEnd;
        // Swing chord parameter where the landing surface plane begins (last profile sample off it; 0 = all on it).
        public float LandingTreadStart;
        // Query interval expressed on the current chord, including landing replans.
        public float SwingProfileSpacing;
        // Obstacle lift of the last swing update and its swing progress (lowering is rate-limited).
        public float HeldLift, HeldLiftProgress;
        // Horizontal inertialization of landing re-plans: offset faded out by touchdown.
        public float3 SwingOffset, LastLandingTarget;
        public float SwingOffsetBlend;
        /// <summary>Crawl: phase span of the current swing (shortened when a liftoff was delayed).</summary>
        public float SwingSpan;
        public float Phase;
        public float SwingProgress;
        public float SwingSeconds;
        public float RollRadians;
        /// <summary>Terrain §4: the planted ankle-range roll bound of the previous sub-step (radians; 0 when
        /// none: swinging, reset, or not yet computed). See <see cref="RollBoundValid"/>.</summary>
        public float RollBound;
        public UHPAFootPivot Pivot;
        public int StepCount;
        public float3 LastPlantPosition;
        public float3 LastPlantLocalPosition;
        public float3 ContactPosition;
        public quaternion ContactRotation;
        public float3 Normal;
        public float3 LiftoffPoint;
        public float3 LiftoffAnkleCorrection;
        public float3 LiftoffLocalAnkleCorrection;
        public float3 LandingTarget;
        public quaternion LiftoffRotation;
        public quaternion LandingRotation;
        public float3 LiftoffNormal;
        public float3 LandingNormal;
        public ulong SupportId;
        public uint SupportRevision;
        public float3 AnchorLocalPosition;
        public quaternion AnchorLocalRotation;
        public float3 AnchorLocalNormal;
        public float3 LiftoffLocalPosition;
        public float3 LandingLocalPosition;
        public quaternion LiftoffLocalRotation;
        public quaternion LandingLocalRotation;
        public float3 LiftoffLocalNormal;
        public float3 LandingLocalNormal;
    }

    public struct UHPAFootGaitOutput
    {
        /// <summary>IK target for the ankle/end bone, including support offset and pivot roll.</summary>
        public float3 Position;
        public quaternion Rotation;
        /// <summary>Material sole contact (before roll); this is the no-slip anchor, not the ankle.</summary>
        public float3 ContactPosition;
        public byte Planted;
        public float Weight;
    }

    public struct UHPAHandGaitOutput
    {
        public float3 TargetInRoot;
        public float3 ElbowInRoot;
        public byte HasArmClearance;
        public float Weight;
        public float ShoulderRadians;
        public float ElbowRadians;
    }

    public struct UHPAGaitOutput
    {
        public UHPAFootGaitOutput LeftKnee, RightKnee, LeftPalm, RightPalm;
        public float CrawlBlend, CrawlSpeedCap;
        public UHPACrawlRejectedReason CrawlRejected;
        /// <summary>
        /// Crawl: 1 while the crawl descends a flight feet first (people turn round and crawl down stairs
        /// backward, Berger et al. 2007). Host contract: while it is 1, turn the actor to face
        /// <see cref="CrawlFacing"/> (uphill, opposite the travel) and keep moving along the travel direction,
        /// so the actor backs down; CrawlSpeedCap is 0 until the facing is within ~60 deg of it. When it
        /// returns to 0 (all supports on the floor below, no drop ahead) resume the normal facing.
        /// </summary>
        public byte CrawlDescendBackward;
        /// <summary>Crawl: requested world facing (unit, horizontal) while CrawlDescendBackward is 1, else zero.</summary>
        public float3 CrawlFacing;
        public UHPAFootGaitOutput LeftFoot;
        public UHPAFootGaitOutput RightFoot;
        public float3 PelvisOffsetInRoot;
        public quaternion PelvisRotation;
        public float TorsoLeanRadians;
        public float TorsoCounterYawRadians;
        /// <summary>Root-relative compensation for torso pitch/yaw; host supplies controller gaze later.</summary>
        public quaternion HeadRotation;
        public UHPAHandGaitOutput LeftHand;
        public UHPAHandGaitOutput RightHand;
        public int LeftStepCount;
        public int RightStepCount;
        public int ResetCount;
        public int NonFiniteInputCount;
        public UHPAGaitMode Mode;
        /// <summary>Terrain §6b: mantle blend, phase and palm targets. The vault poses its palm and the knee
        /// hinge through the same channel.</summary>
        public UHPAMantleOutput Mantle;
        /// <summary>Vault phase and progress (docs/uhpa/specs/vault.md).</summary>
        public UHPAVaultOutput Vault;
    }

    public struct UHPACrawlState
    {
        public byte Initialized;
        public float Phase, DutyFactor, Stride, Blend;
        public float3 PreviousRootPosition;
        public quaternion PreviousRootRotation;
        public UHPAFootGaitState LeftPalm, RightPalm, LeftKnee, RightKnee;
        // Whole-body solve, warm-started each frame: pelvis offset (root frame) and the rotation
        // vector added to the nominal crawl pelvis pitch.
        public float3 BodyOffset, BodyRotation;
        /// <summary>Body-specific nominal trunk pitch (radians), see CrawlBodySolver.NominalPitch.</summary>
        public float NominalPitch;
        public byte BodySolved;
        /// <summary>Stairs: smallest tread-to-tread level change a support landing has crossed on the current
        /// flight (metres, 0 = none) and the seconds since one was last seen.</summary>
        public float StairRise, StairSeconds;
        /// <summary>Backward crawl weight (0 forward, 1 travelling opposite the facing), eased over half a cycle.</summary>
        public float Backward;
        /// <summary>Last horizontal travel direction (world, unit) seen while moving.</summary>
        public float3 TravelDirection;
        /// <summary>World point the host probes into UHPAGaitInput.CrawlAheadHit, AheadDistance along the travel.</summary>
        public float3 AheadPoint;
        public float AheadDistance;
        /// <summary>1 while descending a flight feet first (see UHPAGaitOutput.CrawlDescendBackward).</summary>
        public byte DescendBackward;
    }

    /// <summary>The part of <see cref="UHPAMantleCommand"/> the gait keeps from the previous accepted sample.
    /// The plan itself is not kept here (see <see cref="UHPAGaitState.PreviousInput"/>).</summary>
    public struct UHPAPreviousMantle
    {
        public float Time;
        public byte Active;
        /// <summary>1 when the previous command carried a valid plan.</summary>
        public byte PlanValid;
    }

    /// <summary>
    /// The previous accepted <see cref="UHPAGaitInput"/> as the gait stores it: every field of the input except the
    /// mantle plan (2,280 bytes, one more copy of it pushed <see cref="UHPAGaitState"/> past Mono's 10,000 byte
    /// by-value copy limit). Field names and types match <see cref="UHPAGaitInput"/>; fields are ordered to avoid
    /// padding. <see cref="UHPAGaitInputLayoutTests"/> keeps the two in step. Generated field list; edit with it.
    /// </summary>
    public struct UHPAGaitPreviousInput
    {
        public ulong SupportId;
        public UHPAWallSample Walls;
        public float3 RootPosition;
        public quaternion RootRotation;
        public float3 ActualVelocity;
        public float ObstacleDesiredSpeed;
        public float YawRate;
        public float3 GroundPoint;
        public float3 GroundNormal;
        public float3 SupportVelocity;
        public float SupportYawRate;
        public float3 SupportPosition;
        public quaternion SupportRotation;
        public float3 SupportDeltaPosition;
        public quaternion SupportDeltaRotation;
        public uint SupportRevision;
        public UHPAFootPivotOverride LeftPivots;
        public UHPAFootPivotOverride RightPivots;
        public float VerticalVelocity;
        public float LandingSeconds;
        public UHPAGroundHit LeftPalmGroundHit;
        public UHPAGroundHit RightPalmGroundHit;
        public UHPAGroundHit LeftKneeGroundHit;
        public UHPAGroundHit RightKneeGroundHit;
        public UHPAShinProfile LeftShinProfile;
        public UHPAShinProfile RightShinProfile;
        public UHPAGroundHit LeftKneeFrontHit;
        public UHPAGroundHit RightKneeFrontHit;
        public UHPAGroundHit CrawlAheadHit;
        public float DeltaTime;
        public UHPAGroundHit LeftGroundHit;
        public UHPAGroundHit RightGroundHit;
        public UHPAObstacleSpan LeftObstacle;
        public UHPAObstacleSpan RightObstacle;
        public UHPAGroundHit TerrainObstacleHit;
        public UHPASwingProfile LeftSwingProfile;
        public UHPASwingProfile RightSwingProfile;
        public UHPAGroundHit LeftHeelHit;
        public UHPAGroundHit LeftToeHit;
        public UHPAGroundHit RightHeelHit;
        public UHPAGroundHit RightToeHit;
        public UHPAGroundHit LeftInnerHit;
        public UHPAGroundHit LeftOuterHit;
        public UHPAGroundHit RightInnerHit;
        public UHPAGroundHit RightOuterHit;
        public UHPATerrainFoothold LeftFoothold;
        public UHPATerrainFoothold RightFoothold;
        public UHPAVaultCommand Vault;
        public UHPAPreviousMantle Mantle;
        public byte HasSupportTransport;
        public byte Running;
        public byte HasGroundedSample;
        public byte Grounded;
        public byte CrawlRequested;
        public byte JumpRequested;
        public byte LeftHandHeld;
        public byte RightHandHeld;
        public byte LeftLegMissing;
        public byte RightLegMissing;
        public byte CrawlImmediate;
        public byte HasTerrainProbeSample;

        public static UHPAGaitPreviousInput From(in UHPAGaitInput input)
        {
            var p = new UHPAGaitPreviousInput();
            p.Walls = input.Walls;
            p.RootPosition = input.RootPosition;
            p.RootRotation = input.RootRotation;
            p.ActualVelocity = input.ActualVelocity;
            p.ObstacleDesiredSpeed = input.ObstacleDesiredSpeed;
            p.YawRate = input.YawRate;
            p.GroundPoint = input.GroundPoint;
            p.GroundNormal = input.GroundNormal;
            p.SupportVelocity = input.SupportVelocity;
            p.SupportYawRate = input.SupportYawRate;
            p.SupportPosition = input.SupportPosition;
            p.SupportRotation = input.SupportRotation;
            p.SupportDeltaPosition = input.SupportDeltaPosition;
            p.SupportDeltaRotation = input.SupportDeltaRotation;
            p.SupportId = input.SupportId;
            p.SupportRevision = input.SupportRevision;
            p.HasSupportTransport = input.HasSupportTransport;
            p.Running = input.Running;
            p.HasGroundedSample = input.HasGroundedSample;
            p.Grounded = input.Grounded;
            p.LeftPivots = input.LeftPivots;
            p.RightPivots = input.RightPivots;
            p.CrawlRequested = input.CrawlRequested;
            p.JumpRequested = input.JumpRequested;
            p.VerticalVelocity = input.VerticalVelocity;
            p.LandingSeconds = input.LandingSeconds;
            p.LeftPalmGroundHit = input.LeftPalmGroundHit;
            p.RightPalmGroundHit = input.RightPalmGroundHit;
            p.LeftKneeGroundHit = input.LeftKneeGroundHit;
            p.RightKneeGroundHit = input.RightKneeGroundHit;
            p.LeftShinProfile = input.LeftShinProfile;
            p.RightShinProfile = input.RightShinProfile;
            p.LeftKneeFrontHit = input.LeftKneeFrontHit;
            p.RightKneeFrontHit = input.RightKneeFrontHit;
            p.CrawlAheadHit = input.CrawlAheadHit;
            p.LeftHandHeld = input.LeftHandHeld;
            p.RightHandHeld = input.RightHandHeld;
            p.LeftLegMissing = input.LeftLegMissing;
            p.RightLegMissing = input.RightLegMissing;
            p.CrawlImmediate = input.CrawlImmediate;
            p.DeltaTime = input.DeltaTime;
            p.HasTerrainProbeSample = input.HasTerrainProbeSample;
            p.LeftGroundHit = input.LeftGroundHit;
            p.RightGroundHit = input.RightGroundHit;
            p.LeftObstacle = input.LeftObstacle;
            p.RightObstacle = input.RightObstacle;
            p.TerrainObstacleHit = input.TerrainObstacleHit;
            p.LeftSwingProfile = input.LeftSwingProfile;
            p.RightSwingProfile = input.RightSwingProfile;
            p.LeftHeelHit = input.LeftHeelHit;
            p.LeftToeHit = input.LeftToeHit;
            p.RightHeelHit = input.RightHeelHit;
            p.RightToeHit = input.RightToeHit;
            p.LeftInnerHit = input.LeftInnerHit;
            p.LeftOuterHit = input.LeftOuterHit;
            p.RightInnerHit = input.RightInnerHit;
            p.RightOuterHit = input.RightOuterHit;
            p.LeftFoothold = input.LeftFoothold;
            p.RightFoothold = input.RightFoothold;
            p.Vault = input.Vault;
            p.Mantle = new UHPAPreviousMantle { Time = input.Mantle.Time, Active = input.Mantle.Active, PlanValid = input.Mantle.Plan.Valid };
            return p;
        }

        /// <summary>The stored input with an empty mantle plan whose only content is Valid; the plan itself is
        /// owned by the host (<see cref="GaitCycle"/> mantle hold).</summary>
        public readonly UHPAGaitInput ToInput()
        {
            var i = new UHPAGaitInput();
            i.Walls = Walls;
            i.RootPosition = RootPosition;
            i.RootRotation = RootRotation;
            i.ActualVelocity = ActualVelocity;
            i.ObstacleDesiredSpeed = ObstacleDesiredSpeed;
            i.YawRate = YawRate;
            i.GroundPoint = GroundPoint;
            i.GroundNormal = GroundNormal;
            i.SupportVelocity = SupportVelocity;
            i.SupportYawRate = SupportYawRate;
            i.SupportPosition = SupportPosition;
            i.SupportRotation = SupportRotation;
            i.SupportDeltaPosition = SupportDeltaPosition;
            i.SupportDeltaRotation = SupportDeltaRotation;
            i.SupportId = SupportId;
            i.SupportRevision = SupportRevision;
            i.HasSupportTransport = HasSupportTransport;
            i.Running = Running;
            i.HasGroundedSample = HasGroundedSample;
            i.Grounded = Grounded;
            i.LeftPivots = LeftPivots;
            i.RightPivots = RightPivots;
            i.CrawlRequested = CrawlRequested;
            i.JumpRequested = JumpRequested;
            i.VerticalVelocity = VerticalVelocity;
            i.LandingSeconds = LandingSeconds;
            i.LeftPalmGroundHit = LeftPalmGroundHit;
            i.RightPalmGroundHit = RightPalmGroundHit;
            i.LeftKneeGroundHit = LeftKneeGroundHit;
            i.RightKneeGroundHit = RightKneeGroundHit;
            i.LeftShinProfile = LeftShinProfile;
            i.RightShinProfile = RightShinProfile;
            i.LeftKneeFrontHit = LeftKneeFrontHit;
            i.RightKneeFrontHit = RightKneeFrontHit;
            i.CrawlAheadHit = CrawlAheadHit;
            i.LeftHandHeld = LeftHandHeld;
            i.RightHandHeld = RightHandHeld;
            i.LeftLegMissing = LeftLegMissing;
            i.RightLegMissing = RightLegMissing;
            i.CrawlImmediate = CrawlImmediate;
            i.DeltaTime = DeltaTime;
            i.HasTerrainProbeSample = HasTerrainProbeSample;
            i.LeftGroundHit = LeftGroundHit;
            i.RightGroundHit = RightGroundHit;
            i.LeftObstacle = LeftObstacle;
            i.RightObstacle = RightObstacle;
            i.TerrainObstacleHit = TerrainObstacleHit;
            i.LeftSwingProfile = LeftSwingProfile;
            i.RightSwingProfile = RightSwingProfile;
            i.LeftHeelHit = LeftHeelHit;
            i.LeftToeHit = LeftToeHit;
            i.RightHeelHit = RightHeelHit;
            i.RightToeHit = RightToeHit;
            i.LeftInnerHit = LeftInnerHit;
            i.LeftOuterHit = LeftOuterHit;
            i.RightInnerHit = RightInnerHit;
            i.RightOuterHit = RightOuterHit;
            i.LeftFoothold = LeftFoothold;
            i.RightFoothold = RightFoothold;
            i.Vault = Vault;
            i.Mantle.Active = Mantle.Active;
            i.Mantle.Time = Mantle.Time;
            i.Mantle.Plan.Valid = Mantle.PlanValid;
            return i;
        }
    }

    /// <summary>Instance-owned, blittable state. Initialize before use; Step also initializes a zero state.</summary>
    public struct UHPAGaitState
    {
        // Leg-only tables must not be duplicated in the four crawl support states.
        public UHPAObstacleSwingCurve LeftObstacleCurve, RightObstacleCurve;
        public UHPAWallBraceState WallBrace;
        /// <summary>Terrain §4: downhill walking latch, released only above the hysteresis grade.</summary>
        public byte DownhillRunLimited;
        public UHPATerrainFeedback TerrainFeedback;
        public UHPACrawlState Crawl;
        public UHPAJumpState Jump;
        public byte Initialized;
        public float3 SmoothedVelocity;
        public float3 PreviousSmoothedVelocity;
        public float Froude;
        public UHPAGaitMode Mode;
        public float DutyFactor;
        public float Stride;
        public float Frequency;
        /// <summary>Terrain §5: detected stair tread depth along the swing chords (metres, 0 = none) and
        /// the time since it was last seen. StairTreadMin/Max: the interval the true depth is known to lie
        /// in (intersection of all bounded measurements of the current flight); StairTread is its middle.</summary>
        public float StairTread, StairSeconds, StairTreadMin, StairTreadMax;
        // Integrated gait cycles since the last observed riser; catch-up cannot shorten past time.
        public float StairCycleAge;
        // A predicted first riser is not yet a traversed flight: the approach floor is not a landing.
        public float StairFlightStartHeight;
        public byte StairFlightEntered;
        /// <summary>Terrain §5 footstep planning: a world point on one riser edge (nosing line) and the
        /// horizontal uphill direction of the flight; edges repeat every StairTread along it. The edge is
        /// known to lie within [StairEdgeLow, StairEdgeHigh] metres of StairEdge along the direction.</summary>
        public float3 StairEdge, StairUphill;
        public float StairEdgeLow, StairEdgeHigh;
        /// <summary>Surface height of the tread just uphill of StairEdge (metres; probed, so exact): tread n
        /// of the grid lies n StairRise above it. Which tread a foot stands on follows from its height,
        /// where its place along the grid can sit within the edge uncertainty of a nosing.</summary>
        public float StairEdgeHeight;
        /// <summary>The first riser edge seen on the flight, kept fixed (not re-centred): risers seen several
        /// treads from it bound the tread depth over a long baseline. Within [StairAnchorLow, High] along
        /// StairUphill.</summary>
        public float3 StairAnchor;
        public float StairAnchorLow, StairAnchorHigh;
        /// <summary>The last riser seen alone in a swing chord while no flight was known (point, interval along
        /// its uphill direction, that direction): two such risers from consecutive steps give the first tread
        /// estimate when the steps are shorter than two treads (walking sideways, small strides).</summary>
        public float3 StairLastRiser, StairLastUphill;
        public float StairLastLow, StairLastHigh, StairLastRiserHeight;
        public byte StairLastRiserValid;
        /// <summary>Riser height of the flight (metres; exact, from the probed heights).</summary>
        public float StairRise;
        public byte StairEdgeValid;
        /// <summary>Last actually observed riser of a confirmed flight; survives a plateau pause.</summary>
        public UHPAStairRiserMemory StairMemory;
        /// <summary>1 on the first 240 Hz sub-step of a host update, when the host's probes still match
        /// the planned chords and landings.</summary>
        public byte FreshProbes;
        public float Phase;
        public UHPAGaitTransition Transition;
        public float TransitionSeconds;
        public float3 PreviousRootPosition;
        public quaternion PreviousRootRotation;
        /// <summary>The previous accepted input without the mantle plan; read it in place (zero-copy) inside the gait.</summary>
        public UHPAGaitPreviousInput Previous;
        /// <summary>The previous accepted input as a value (a 3.9 KB copy per read: use <see cref="Previous"/> in hot
        /// code). Its mantle command has Active, Time and Plan.Valid only: the plan lives with the host (see
        /// <see cref="GaitCycle.Step(ref UHPAGaitState, in UHPABodyData, in UHPAGaitSettings, in UHPAGaitInput, ref UHPAMantlePlan, out UHPAGaitOutput, bool)"/>).</summary>
        public UHPAGaitInput PreviousInput
        {
            readonly get => Previous.ToInput();
            set => Previous = UHPAGaitPreviousInput.From(value);
        }
        public UHPAFootGaitState LeftFoot;
        public UHPAFootGaitState RightFoot;
        public float LeftArmRadians;
        public float RightArmRadians;
        public float3 PelvisOffsetInRoot;
        public quaternion PelvisRotation;
        // Velocity of the smoothed pelvis offset (critically damped spring).
        public float3 PelvisVelocity;
        public float TerrainPelvisBlend;
        public float TorsoLeanRadians;
        public float TorsoCounterYawRadians;
        /// <summary>Terrain §4/§5: extra head pitch (radians, + = down) toward the treads ahead going down stairs.</summary>
        public float HeadPitchRadians;
        public int ResetCount;
        public int NonFiniteInputCount;
        public UHPAGaitOutput LastOutput;
        public float3 ReturnPelvisOffset;
        public quaternion ReturnPelvisRotation;
        public float ReturnLean;
        public UHPAMantleState Mantle;
        public UHPAVaultState Vault;
    }
}
