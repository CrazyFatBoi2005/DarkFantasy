using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>All distances are fractions of leg reach unless explicitly named otherwise.</summary>
    public struct UHPAGaitSettings
    {
        public float CrawlFroude, CrawlStrideFraction, CrawlHeldSpeedFactor, CrawlTransitionSeconds, CrawlPalmOffsetFraction;
        /// <summary>Crawl cadence on a stair flight over the flat cadence (hypothesis 1: see CrawlCycle.StairSpeedFactor).</summary>
        public float CrawlStairCadenceFraction;
        public float SpeedResponseSeconds;
        public float Gravity;
        public float RunEnterFroude;
        public float RunExitFroude;
        public float IdleSpeedFraction;
        public float IdleYawRate;
        public float StrideCoefficient;
        public float StrideExponent;
        public float WalkStrideMinFraction;
        public float WalkStrideMaxFraction;
        public float RunStrideMinFraction;
        public float RunStrideMaxFraction;
        public float WalkFrequencyMin;
        public float WalkFrequencyMax;
        public float RunFrequencyMin;
        public float RunFrequencyMax;
        public float BackwardStrideFactor;
        public float SidewaysStrideMaxFraction;
        public float PhaseAdvanceMax;
        public float WalkDutySlow;
        public float WalkDutyFast;
        public float WalkDutyFroude;
        public float RunDutySlow;
        public float RunDutyFast;
        public float RunDutyFroudeStart;
        public float RunDutyFroudeRange;
        public float GaitResponseSeconds;
        public float CapturePointGain;
        public float RetargetUntil;
        public float MinimumHalfWidthFraction;
        public float FootLiftFraction;
        public float SwingPeak;
        public float LiftSpeedBase;
        public float LiftFroude;
        public float RunLiftFactor;
        public float WalkHeelDegrees;
        public float WalkToeDegrees;
        public float RunHeelDegrees;
        public float RunToeDegrees;
        public float HeelRollEnd;
        public float ToeRollStart;
        public float FootLengthHeightFraction;
        public float RollRateDegrees;
        public float AnkleDorsiflexionDegrees;
        public float AnkleInversionDegrees;
        public float AnkleEversionDegrees;
        public float PelvisSmoothingHalfLife;
        public float TerrainLeanFraction;
        public float DownhillLeanMaxDegrees;
        public float StairGazeTreads;
        public float StepOverFraction;
        public float JumpTakeoffSeconds;
        public float JumpCrouchFraction;
        public float JumpTuckFraction;
        public float JumpPreExtendSeconds;
        public float JumpAbsorbMinFraction;
        public float JumpAbsorbMaxFraction;
        public float JumpArmBackDegrees;
        public float JumpArmForwardDegrees;
        public float JumpCrouchLeanDegrees;
        public float JumpCompressionFraction;
        public float JumpRunningCompressionFraction;
        public float JumpSplitFraction;
        public float JumpLandingToeDegrees;
        /// <summary>Vault (docs/uhpa/specs/vault.md): margin every body part keeps over the obstacle, fraction of
        /// L (hypothesis; the mantle's feet clear the edge by 0.07 L).</summary>
        public float VaultClearanceFraction;
        /// <summary>Maximum obstacle height / H; initial routing hypothesis.</summary>
        public float VaultMaximumHeightFraction;
        /// <summary>Maximum obstacle depth / H; initial routing hypothesis.</summary>
        public float VaultMaximumDepthFraction;
        /// <summary>Landing probe offset beyond maximum obstacle depth / L.</summary>
        public float VaultLandingProbeFraction;
        /// <summary>Allowed landing floor height difference / L.</summary>
        public float VaultLandingStepFraction;
        /// <summary>Forward probe base reach / H.</summary>
        public float VaultLookaheadHeightFraction;
        /// <summary>Additional probe reach = speed times this many seconds.</summary>
        public float VaultLookaheadSeconds;

        /// <summary>Vault: maximum ballistic rise / L, derived for the measured chest course including the
        /// posed limb envelope; a project ability setting, not human biomechanical data.</summary>
        public float VaultJumpFraction;
        /// <summary>Vault: pelvis turn and tilt toward the legs' side and trunk lean back over the crossing
        /// (degrees; hypotheses from the reference frames).</summary>
        public float VaultPelvisYawDegrees, VaultPelvisRollDegrees, VaultLeanBackDegrees;
        /// <summary>Minimum ballistic hips rise / H; a tuning hypothesis.</summary>
        public float VaultMinimumRiseHeightFraction;
        /// <summary>Capsule radii / H used to plan clearance; rig-shape hypotheses, not measured mesh bounds.</summary>
        public float VaultThighRadiusFraction, VaultShinRadiusFraction, VaultPelvisRadiusFraction;
        /// <summary>Additional trunk roll toward the planted palm, degrees; reach-tuning hypothesis.</summary>
        public float VaultExtraRollDegrees;
        /// <summary>Candidate takeoff duration / actual remaining stance. A maximum above 1 permits extension
        /// only for obstacles above hip height, subject to takeoff-leg reach.</summary>
        public float VaultStanceMinimumFactor, VaultStanceMaximumFactor;
        /// <summary>Minimum tuck travel time / sqrt(L/g); a timing hypothesis.</summary>
        public float VaultFoldTimeFactor;
        /// <summary>Maximum airborne ankle plantarflexion, degrees; an artistic pose limit.</summary>
        public float VaultPlantarflexionDegrees;
        /// <summary>Hand release blend duration in seconds; a contact-transition hypothesis.</summary>
        public float VaultHandReleaseSeconds;
        /// <summary>Planted shoulder-to-wrist distance / measured arm reach; a contact-tuning hypothesis.</summary>
        public float VaultArmReachFraction;
        /// <summary>Landing foot reach ahead of hips / L; a stride-tuning hypothesis.</summary>
        public float VaultLandingReachFraction;
        /// <summary>Exit decay half-life and duration in seconds; transition-tuning hypotheses.</summary>
        public float VaultInertiaHalfLife, VaultBlendOutSeconds;
        /// <summary>Toe-off foot roll in degrees and its duration in seconds; pose-tuning hypotheses.</summary>
        public float VaultToeOffDegrees, VaultToeOffSeconds;
        /// <summary>Entry pose decay half-life in seconds; a transition-tuning hypothesis.</summary>
        public float VaultStartHalfLife;
        /// <summary>Tucked ankle offsets from its hip joint / L, in the pelvis frame; pose hypotheses.</summary>
        public float VaultTuckSideFraction, VaultTuckDownFraction, VaultTuckForwardFraction;
        /// <summary>Additional hips clearance above the pelvis capsule / L; a planning hypothesis.</summary>
        public float VaultHipClearanceExtraFraction;
        /// <summary>Leading leg envelope before the obstacle front / L; planning hypothesis.</summary>
        public float VaultFoldFrontFraction;
        /// <summary>Ballistic clearance padding / L on each side of the obstacle; planning hypothesis.</summary>
        public float VaultBallisticPaddingFraction;
        /// <summary>Duration of the entry pelvis/head rotation blend, seconds; transition hypothesis.</summary>
        public float VaultRotationBlendSeconds;
        /// <summary>Airborne foot pose plantarflexion in degrees before contact limiting; artistic hypothesis.</summary>
        public float VaultFlightFootDegrees;
        /// <summary>Plant-side arm reach pose before palm IK, degrees; artistic hypothesis.</summary>
        public float VaultReachArmDegrees;
        /// <summary>Airborne elbow flexion in radians; artistic hypothesis. Radians preserve the existing pose value.</summary>
        public float VaultFreeElbowRadians;
        /// <summary>Takeoff load acceleration bound in multiples of configured gravity; project limit based on the supplied jump comparison, not human biomechanical data.</summary>
        public float VaultLoadAccelerationG;
        public float JumpStandingPreparationSeconds;
        public float JumpRunningPreparationSeconds;
        public float JumpLeadHipDegrees;
        public float JumpTrailHipDegrees;
        public float JumpFlightKneeDegrees;
        public float JumpRunPoseAscentFraction;
        public float JumpRunArmDegrees;
        public float JumpRunForwardElbowDegrees;
        public float JumpStrideLandingHeightFraction;
        public float JumpDropMaxHeightFraction;
        public float PelvisRestLowerFraction;
        public float MaxPelvisDropFraction;
        public float LegExtensionLimit;
        public float WalkBobFraction;
        public float WalkBobFroude;
        public float RunBobFraction;
        public float LateralSwayWidthFraction;
        public float SwayFroude;
        public float PelvisYawDegrees;
        public float PelvisYawSpeedFraction;
        public float PelvisListDegrees;
        public float AccelerationLeanGain;
        public float LeanMinDegrees;
        public float LeanMaxDegrees;
        public float WalkLeanDegrees;
        public float RunLeanMinDegrees;
        public float RunLeanMaxDegrees;
        public float LeanResponseSeconds;
        public float TorsoCounterRotation;
        public float WalkArmDegrees;
        public float ArmFroude;
        public float RunArmDegrees;
        public float WalkElbowDegrees;
        public float RunElbowDegrees;
        public float SettleFraction;
        public float TwoSettleStepsFraction;
        public float RestReturnSeconds;
        public float TurnStepDegrees;
        public float RootJumpFraction;
        public float SoftResetSeconds;
        /// <summary>Mantle duration T = MantleTimeK·√(L/g) + MantleTimeC·Δh/L (terrain §6b; hypotheses, tuned
        /// so Watcher takes about 0.8–1.2 s over the height classes).</summary>
        public float MantleTimeK, MantleTimeC;
        /// <summary>Mantle lead leg: largest hip flexion of the thigh against the pelvis (degrees). AAOS normal
        /// range with the knee bent, 120° (Greene and Heckman 1994).</summary>
        public float MantleHipFlexionDegrees;
        /// <summary>Mantle: smallest distance between a knee and the trunk line (hips, spine, chest, head),
        /// fraction of the thigh length (hypothesis: the torso's half depth plus the thigh's radius).</summary>
        public float MantleKneeClearanceFraction;

        public static UHPAGaitSettings Default => new UHPAGaitSettings
        {
            CrawlFroude = .03f, CrawlStrideFraction = .8f, CrawlHeldSpeedFactor = .7f, CrawlTransitionSeconds = .4f, CrawlPalmOffsetFraction = .025f,
            CrawlStairCadenceFraction = 1f,
            SpeedResponseSeconds = 0.12f,
            Gravity = 9.81f,
            RunEnterFroude = 0.55f,
            RunExitFroude = 0.45f,
            IdleSpeedFraction = 0.05f,
            IdleYawRate = 0.15f,
            StrideCoefficient = 2.3f,
            StrideExponent = 0.3f,
            WalkStrideMinFraction = 0.4f,
            WalkStrideMaxFraction = 2f,
            RunStrideMinFraction = 0.8f,
            RunStrideMaxFraction = 3f,
            WalkFrequencyMin = 0.6f,
            WalkFrequencyMax = 1.2f,
            RunFrequencyMin = 1.2f,
            RunFrequencyMax = 1.8f,
            BackwardStrideFactor = 0.7f,
            SidewaysStrideMaxFraction = 0.6f,
            PhaseAdvanceMax = 0.25f,
            WalkDutySlow = 0.65f,
            WalkDutyFast = 0.55f,
            WalkDutyFroude = 0.5f,
            RunDutySlow = 0.42f,
            RunDutyFast = 0.3f,
            RunDutyFroudeStart = 0.5f,
            RunDutyFroudeRange = 2.5f,
            GaitResponseSeconds = 0.2f,
            CapturePointGain = 0.5f,
            RetargetUntil = 0.7f,
            MinimumHalfWidthFraction = 0.5f,
            FootLiftFraction = 0.08f,
            SwingPeak = 0.4f,
            LiftSpeedBase = 0.6f,
            LiftFroude = 0.5f,
            RunLiftFactor = 1.5f,
            WalkHeelDegrees = 12f,
            WalkToeDegrees = 30f,
            RunHeelDegrees = 4f,
            RunToeDegrees = 35f,
            HeelRollEnd = 0.15f,
            ToeRollStart = 0.7f,
            FootLengthHeightFraction = 0.15f,
            RollRateDegrees = 240f,
            AnkleDorsiflexionDegrees = 40f,
            AnkleInversionDegrees = 35f,
            AnkleEversionDegrees = 15f,
            PelvisSmoothingHalfLife = 0.05f,
            TerrainLeanFraction = 0.5f,
            DownhillLeanMaxDegrees = 8f,
            StairGazeTreads = 3f,
            StepOverFraction = 0.5f,
            JumpTakeoffSeconds = 0.12f,
            JumpCrouchFraction = 0.25f,
            JumpTuckFraction = 0.25f,
            JumpPreExtendSeconds = 0.12f,
            JumpAbsorbMinFraction = 0.05f,
            JumpAbsorbMaxFraction = 0.35f,
            JumpArmBackDegrees = 45f,
            JumpArmForwardDegrees = 120f,
            JumpCrouchLeanDegrees = 35f,
            JumpCompressionFraction = .701f / (.701f + .301f),
            JumpRunningCompressionFraction = .054f / .233f,
            JumpSplitFraction = .5f,
            JumpLandingToeDegrees = 21.25f,
            VaultMaximumHeightFraction = 1f,
            VaultMaximumDepthFraction = .33f,
            VaultLandingProbeFraction = .5f,
            VaultLandingStepFraction = .25f,
            VaultLookaheadHeightFraction = .42f,
            VaultLookaheadSeconds = .55f,
            VaultClearanceFraction = 0.05f, VaultJumpFraction = 1.4f,
            VaultPelvisYawDegrees = 15f, VaultPelvisRollDegrees = 65f, VaultLeanBackDegrees = 15f,
            VaultMinimumRiseHeightFraction = .06f,
            VaultThighRadiusFraction = .05f, VaultShinRadiusFraction = .035f, VaultPelvisRadiusFraction = .0955f,
            VaultExtraRollDegrees = 45f,
            VaultStanceMinimumFactor = .25f, VaultStanceMaximumFactor = 1.25f,
            VaultFoldTimeFactor = .65f, VaultPlantarflexionDegrees = 45f, VaultHandReleaseSeconds = .08f,
            VaultArmReachFraction = .97f, VaultLandingReachFraction = .2f,
            VaultInertiaHalfLife = .09f, VaultBlendOutSeconds = .4f,
            VaultToeOffDegrees = 28f, VaultToeOffSeconds = .08f, VaultStartHalfLife = .06f,
            VaultTuckSideFraction = .15f, VaultTuckDownFraction = .35f, VaultTuckForwardFraction = .35f,
            VaultHipClearanceExtraFraction = 0f,
            VaultFoldFrontFraction = .55f,
            VaultBallisticPaddingFraction = .35f,
            VaultRotationBlendSeconds = .15f,
            VaultFlightFootDegrees = 30f,
            VaultReachArmDegrees = 70f,
            VaultFreeElbowRadians = .3f,
            VaultLoadAccelerationG = 23f,
            JumpStandingPreparationSeconds = .68f,
            JumpRunningPreparationSeconds = .233f,
            JumpLeadHipDegrees = 75f,
            JumpTrailHipDegrees = -25f,
            JumpFlightKneeDegrees = 70f,
            JumpRunPoseAscentFraction = .22f / .45f,
            JumpRunArmDegrees = 80f,
            JumpRunForwardElbowDegrees = 35f,
            JumpStrideLandingHeightFraction = .5f,
            JumpDropMaxHeightFraction = 1.5f,
            PelvisRestLowerFraction = 0.04f,
            MaxPelvisDropFraction = 0.2f,
            LegExtensionLimit = 0.98f,
            WalkBobFraction = 0.025f,
            WalkBobFroude = 0.25f,
            RunBobFraction = 0.04f,
            LateralSwayWidthFraction = 0.2f,
            SwayFroude = 0.5f,
            PelvisYawDegrees = 4f,
            PelvisYawSpeedFraction = 0.5f,
            PelvisListDegrees = 3f,
            AccelerationLeanGain = 1f,
            LeanMinDegrees = -8f,
            LeanMaxDegrees = 12f,
            WalkLeanDegrees = 2f,
            RunLeanMinDegrees = 6f,
            RunLeanMaxDegrees = 10f,
            LeanResponseSeconds = 0.15f,
            TorsoCounterRotation = 0.7f,
            WalkArmDegrees = 18f,
            ArmFroude = 0.25f,
            RunArmDegrees = 35f,
            WalkElbowDegrees = 15f,
            RunElbowDegrees = 85f,
            SettleFraction = 0.015f,
            TwoSettleStepsFraction = 0.3f,
            RestReturnSeconds = 0.3f,
            TurnStepDegrees = 25f,
            RootJumpFraction = 0.5f,
            SoftResetSeconds = 0.15f,
            MantleTimeK = 0.9f, MantleTimeC = 0.6f,
            MantleHipFlexionDegrees = 120f, MantleKneeClearanceFraction = 0.45f,
        };
    }

    /// <summary>Pure validation: the returned count is suitable for editor/test diagnostics.
    /// No global counter is touched by jobs. Non-finite values use the documented default.</summary>
    public static class UHPAGaitValidation
    {
        public static int Validate(ref UHPAGaitSettings value)
        {
            var defaults = UHPAGaitSettings.Default;
            int count = 0;
            count += Clamp(ref value.CrawlFroude, .001f, .1f, defaults.CrawlFroude);
            count += Clamp(ref value.CrawlStrideFraction, .1f, 1f, defaults.CrawlStrideFraction);
            count += Clamp(ref value.CrawlHeldSpeedFactor, .1f, 1f, defaults.CrawlHeldSpeedFactor);
            count += Clamp(ref value.CrawlTransitionSeconds, .05f, 2f, defaults.CrawlTransitionSeconds);
            count += Clamp(ref value.CrawlPalmOffsetFraction, .001f, .1f, defaults.CrawlPalmOffsetFraction);
            count += Clamp(ref value.CrawlStairCadenceFraction, .25f, 1.5f, defaults.CrawlStairCadenceFraction);
            count += Clamp(ref value.SpeedResponseSeconds, 0.001f, 1f, defaults.SpeedResponseSeconds);
            count += Clamp(ref value.Gravity, 0.1f, 30f, defaults.Gravity);
            count += Clamp(ref value.RunEnterFroude, 0.01f, 3f, defaults.RunEnterFroude);
            count += Clamp(ref value.RunExitFroude, 0f, 3f, defaults.RunExitFroude);
            count += Clamp(ref value.IdleSpeedFraction, 0.001f, 0.2f, defaults.IdleSpeedFraction);
            count += Clamp(ref value.IdleYawRate, 0.001f, 1f, defaults.IdleYawRate);
            count += Clamp(ref value.StrideCoefficient, 0.1f, 5f, defaults.StrideCoefficient);
            count += Clamp(ref value.StrideExponent, 0.05f, 1f, defaults.StrideExponent);
            count += Clamp(ref value.WalkStrideMinFraction, 0.01f, 4f, defaults.WalkStrideMinFraction);
            count += Clamp(ref value.WalkStrideMaxFraction, 0.01f, 4f, defaults.WalkStrideMaxFraction);
            count += Clamp(ref value.RunStrideMinFraction, 0.01f, 5f, defaults.RunStrideMinFraction);
            count += Clamp(ref value.RunStrideMaxFraction, 0.01f, 5f, defaults.RunStrideMaxFraction);
            count += Clamp(ref value.WalkFrequencyMin, 0.05f, 4f, defaults.WalkFrequencyMin);
            count += Clamp(ref value.WalkFrequencyMax, 0.05f, 4f, defaults.WalkFrequencyMax);
            count += Clamp(ref value.RunFrequencyMin, 0.05f, 5f, defaults.RunFrequencyMin);
            count += Clamp(ref value.RunFrequencyMax, 0.05f, 5f, defaults.RunFrequencyMax);
            count += Clamp(ref value.BackwardStrideFactor, 0.1f, 1f, defaults.BackwardStrideFactor);
            count += Clamp(ref value.SidewaysStrideMaxFraction, 0.05f, 2f, defaults.SidewaysStrideMaxFraction);
            count += Clamp(ref value.PhaseAdvanceMax, 0.01f, 0.25f, defaults.PhaseAdvanceMax);
            count += Clamp(ref value.WalkDutySlow, 0.5f, 0.9f, defaults.WalkDutySlow);
            count += Clamp(ref value.WalkDutyFast, 0.5f, 0.9f, defaults.WalkDutyFast);
            count += Clamp(ref value.WalkDutyFroude, 0.01f, 3f, defaults.WalkDutyFroude);
            count += Clamp(ref value.RunDutySlow, 0.1f, 0.49f, defaults.RunDutySlow);
            count += Clamp(ref value.RunDutyFast, 0.1f, 0.49f, defaults.RunDutyFast);
            count += Clamp(ref value.RunDutyFroudeStart, 0f, 3f, defaults.RunDutyFroudeStart);
            count += Clamp(ref value.RunDutyFroudeRange, 0.01f, 5f, defaults.RunDutyFroudeRange);
            count += Clamp(ref value.GaitResponseSeconds, 0.001f, 1f, defaults.GaitResponseSeconds);
            count += Clamp(ref value.CapturePointGain, 0f, 2f, defaults.CapturePointGain);
            count += Clamp(ref value.RetargetUntil, 0.1f, 0.9f, defaults.RetargetUntil);
            count += Clamp(ref value.MinimumHalfWidthFraction, 0.25f, 1f, defaults.MinimumHalfWidthFraction);
            count += Clamp(ref value.FootLiftFraction, 0.001f, 0.5f, defaults.FootLiftFraction);
            count += Clamp(ref value.SwingPeak, 0.26f, 0.8f, defaults.SwingPeak);
            count += Clamp(ref value.LiftSpeedBase, 0f, 1f, defaults.LiftSpeedBase);
            count += Clamp(ref value.LiftFroude, 0.01f, 3f, defaults.LiftFroude);
            count += Clamp(ref value.RunLiftFactor, 1f, 3f, defaults.RunLiftFactor);
            count += Clamp(ref value.WalkHeelDegrees, 0f, 45f, defaults.WalkHeelDegrees);
            count += Clamp(ref value.WalkToeDegrees, 0f, 60f, defaults.WalkToeDegrees);
            count += Clamp(ref value.RunHeelDegrees, 0f, 45f, defaults.RunHeelDegrees);
            count += Clamp(ref value.RunToeDegrees, 0f, 60f, defaults.RunToeDegrees);
            count += Clamp(ref value.HeelRollEnd, 0.01f, 0.4f, defaults.HeelRollEnd);
            count += Clamp(ref value.ToeRollStart, 0.5f, 0.99f, defaults.ToeRollStart);
            count += Clamp(ref value.FootLengthHeightFraction, 0.05f, 0.3f, defaults.FootLengthHeightFraction);
            count += Clamp(ref value.RollRateDegrees, 1f, 240f, defaults.RollRateDegrees);
            count += Clamp(ref value.AnkleDorsiflexionDegrees, 10f, 60f, defaults.AnkleDorsiflexionDegrees);
            count += Clamp(ref value.AnkleInversionDegrees, 0f, 60f, defaults.AnkleInversionDegrees);
            count += Clamp(ref value.AnkleEversionDegrees, 0f, 45f, defaults.AnkleEversionDegrees);
            count += Clamp(ref value.PelvisSmoothingHalfLife, 0f, 0.3f, defaults.PelvisSmoothingHalfLife);
            count += Clamp(ref value.TerrainLeanFraction, 0f, 1f, defaults.TerrainLeanFraction);
            count += Clamp(ref value.DownhillLeanMaxDegrees, 0f, 20f, defaults.DownhillLeanMaxDegrees);
            count += Clamp(ref value.StairGazeTreads, 0f, 8f, defaults.StairGazeTreads);
            count += Clamp(ref value.StepOverFraction, 0.1f, 1f, defaults.StepOverFraction);
            count += Clamp(ref value.JumpTakeoffSeconds, 0f, 1f, defaults.JumpTakeoffSeconds);
            count += Clamp(ref value.JumpCrouchFraction, 0f, 0.5f, defaults.JumpCrouchFraction);
            count += Clamp(ref value.JumpTuckFraction, 0f, 0.4f, defaults.JumpTuckFraction);
            count += Clamp(ref value.JumpPreExtendSeconds, 0f, 0.5f, defaults.JumpPreExtendSeconds);
            count += Clamp(ref value.JumpAbsorbMinFraction, 0f, 0.3f, defaults.JumpAbsorbMinFraction);
            count += Clamp(ref value.JumpAbsorbMaxFraction, 0.05f, 0.5f, defaults.JumpAbsorbMaxFraction);
            count += Clamp(ref value.JumpArmBackDegrees, 0f, 90f, defaults.JumpArmBackDegrees);
            count += Clamp(ref value.JumpArmForwardDegrees, 0f, 170f, defaults.JumpArmForwardDegrees);
            count += Clamp(ref value.JumpCrouchLeanDegrees, 0f, 60f, defaults.JumpCrouchLeanDegrees);
            count += Clamp(ref value.JumpCompressionFraction, .05f, .95f, defaults.JumpCompressionFraction);
            count += Clamp(ref value.JumpRunningCompressionFraction, .05f, .95f, defaults.JumpRunningCompressionFraction);
            count += Clamp(ref value.JumpSplitFraction, 0f, .5f, defaults.JumpSplitFraction);
            count += Clamp(ref value.JumpLandingToeDegrees, 0f, 40f, defaults.JumpLandingToeDegrees);
            count += Clamp(ref value.VaultMaximumHeightFraction, 0.3f, 1f, defaults.VaultMaximumHeightFraction);
            count += Clamp(ref value.VaultMaximumDepthFraction, 0.05f, 0.5f, defaults.VaultMaximumDepthFraction);
            count += Clamp(ref value.VaultLandingProbeFraction, 0.1f, 2f, defaults.VaultLandingProbeFraction);
            count += Clamp(ref value.VaultLandingStepFraction, 0f, 0.5f, defaults.VaultLandingStepFraction);
            count += Clamp(ref value.VaultLookaheadHeightFraction, 0.1f, 2f, defaults.VaultLookaheadHeightFraction);
            count += Clamp(ref value.VaultLookaheadSeconds, 0.05f, 2f, defaults.VaultLookaheadSeconds);
            count += Clamp(ref value.VaultClearanceFraction, 0f, 0.3f, defaults.VaultClearanceFraction);
            count += Clamp(ref value.VaultJumpFraction, 0.05f, 2f, defaults.VaultJumpFraction);
            count += Clamp(ref value.VaultPelvisYawDegrees, 0f, 80f, defaults.VaultPelvisYawDegrees);
            count += Clamp(ref value.VaultPelvisRollDegrees, 0f, 80f, defaults.VaultPelvisRollDegrees);
            count += Clamp(ref value.VaultLeanBackDegrees, 0f, 40f, defaults.VaultLeanBackDegrees);
            count += Clamp(ref value.VaultMinimumRiseHeightFraction, 0f, .5f, defaults.VaultMinimumRiseHeightFraction);
            count += Clamp(ref value.VaultThighRadiusFraction, .001f, .2f, defaults.VaultThighRadiusFraction);
            count += Clamp(ref value.VaultShinRadiusFraction, .001f, .2f, defaults.VaultShinRadiusFraction);
            count += Clamp(ref value.VaultPelvisRadiusFraction, .001f, .3f, defaults.VaultPelvisRadiusFraction);
            count += Clamp(ref value.VaultExtraRollDegrees, 0f, 90f, defaults.VaultExtraRollDegrees);
            count += Clamp(ref value.VaultStanceMinimumFactor, .05f, 1f, defaults.VaultStanceMinimumFactor);
            count += Clamp(ref value.VaultStanceMaximumFactor, .05f, 1.5f, defaults.VaultStanceMaximumFactor);
            count += Clamp(ref value.VaultFoldTimeFactor, .2f, 1.5f, defaults.VaultFoldTimeFactor);
            count += Clamp(ref value.VaultPlantarflexionDegrees, 0f, 70f, defaults.VaultPlantarflexionDegrees);
            count += Clamp(ref value.VaultHandReleaseSeconds, .01f, .5f, defaults.VaultHandReleaseSeconds);
            count += Clamp(ref value.VaultArmReachFraction, .5f, .999f, defaults.VaultArmReachFraction);
            count += Clamp(ref value.VaultLandingReachFraction, 0f, .5f, defaults.VaultLandingReachFraction);
            count += Clamp(ref value.VaultInertiaHalfLife, .01f, .5f, defaults.VaultInertiaHalfLife);
            count += Clamp(ref value.VaultBlendOutSeconds, .05f, 2f, defaults.VaultBlendOutSeconds);
            count += Clamp(ref value.VaultToeOffDegrees, 0f, 60f, defaults.VaultToeOffDegrees);
            count += Clamp(ref value.VaultToeOffSeconds, .01f, .5f, defaults.VaultToeOffSeconds);
            count += Clamp(ref value.VaultStartHalfLife, .01f, .5f, defaults.VaultStartHalfLife);
            count += Clamp(ref value.VaultTuckSideFraction, 0f, .5f, defaults.VaultTuckSideFraction);
            count += Clamp(ref value.VaultTuckDownFraction, 0f, 1f, defaults.VaultTuckDownFraction);
            count += Clamp(ref value.VaultTuckForwardFraction, 0f, 1f, defaults.VaultTuckForwardFraction);
            count += Clamp(ref value.VaultHipClearanceExtraFraction, 0f, .5f, defaults.VaultHipClearanceExtraFraction);
            count += Clamp(ref value.VaultFoldFrontFraction, 0f, 1.5f, defaults.VaultFoldFrontFraction);
            count += Clamp(ref value.VaultBallisticPaddingFraction, 0f, 1f, defaults.VaultBallisticPaddingFraction);
            count += Clamp(ref value.VaultRotationBlendSeconds, .01f, 1f, defaults.VaultRotationBlendSeconds);
            count += Clamp(ref value.VaultFlightFootDegrees, 0f, 70f, defaults.VaultFlightFootDegrees);
            count += Clamp(ref value.VaultReachArmDegrees, 0f, 170f, defaults.VaultReachArmDegrees);
            count += Clamp(ref value.VaultFreeElbowRadians, 0f, math.PI, defaults.VaultFreeElbowRadians);
            count += Clamp(ref value.VaultLoadAccelerationG, 1f, 100f, defaults.VaultLoadAccelerationG);
            count += Clamp(ref value.JumpStandingPreparationSeconds, .01f, 2f, defaults.JumpStandingPreparationSeconds);
            count += Clamp(ref value.JumpRunningPreparationSeconds, .01f, 1f, defaults.JumpRunningPreparationSeconds);
            count += Clamp(ref value.JumpLeadHipDegrees, 0f, 100f, defaults.JumpLeadHipDegrees);
            count += Clamp(ref value.JumpTrailHipDegrees, -45f, 0f, defaults.JumpTrailHipDegrees);
            count += Clamp(ref value.JumpFlightKneeDegrees, 0f, 120f, defaults.JumpFlightKneeDegrees);
            count += Clamp(ref value.JumpRunPoseAscentFraction, .1f, 1f, defaults.JumpRunPoseAscentFraction);
            count += Clamp(ref value.JumpRunArmDegrees, 0f, 120f, defaults.JumpRunArmDegrees);
            count += Clamp(ref value.JumpRunForwardElbowDegrees, 0f, 120f, defaults.JumpRunForwardElbowDegrees);
            count += Clamp(ref value.JumpStrideLandingHeightFraction, 0f, 1f, defaults.JumpStrideLandingHeightFraction);
            count += Clamp(ref value.JumpDropMaxHeightFraction, 1f, 3f, defaults.JumpDropMaxHeightFraction);
            count += Clamp(ref value.PelvisRestLowerFraction, 0f, 0.4f, defaults.PelvisRestLowerFraction);
            count += Clamp(ref value.MaxPelvisDropFraction, 0f, 0.5f, defaults.MaxPelvisDropFraction);
            count += Clamp(ref value.LegExtensionLimit, 0.5f, 0.999f, defaults.LegExtensionLimit);
            count += Clamp(ref value.WalkBobFraction, 0f, 0.1f, defaults.WalkBobFraction);
            count += Clamp(ref value.WalkBobFroude, 0.01f, 2f, defaults.WalkBobFroude);
            count += Clamp(ref value.RunBobFraction, 0f, 0.15f, defaults.RunBobFraction);
            count += Clamp(ref value.LateralSwayWidthFraction, 0f, 0.5f, defaults.LateralSwayWidthFraction);
            count += Clamp(ref value.SwayFroude, 0.01f, 3f, defaults.SwayFroude);
            count += Clamp(ref value.PelvisYawDegrees, 0f, 15f, defaults.PelvisYawDegrees);
            count += Clamp(ref value.PelvisYawSpeedFraction, 0.01f, 2f, defaults.PelvisYawSpeedFraction);
            count += Clamp(ref value.PelvisListDegrees, 0f, 15f, defaults.PelvisListDegrees);
            count += Clamp(ref value.AccelerationLeanGain, 0f, 4f, defaults.AccelerationLeanGain);
            count += Clamp(ref value.LeanMinDegrees, -30f, 0f, defaults.LeanMinDegrees);
            count += Clamp(ref value.LeanMaxDegrees, 0f, 30f, defaults.LeanMaxDegrees);
            count += Clamp(ref value.WalkLeanDegrees, 0f, 15f, defaults.WalkLeanDegrees);
            count += Clamp(ref value.RunLeanMinDegrees, 0f, 20f, defaults.RunLeanMinDegrees);
            count += Clamp(ref value.RunLeanMaxDegrees, 0f, 25f, defaults.RunLeanMaxDegrees);
            count += Clamp(ref value.LeanResponseSeconds, 0.001f, 1f, defaults.LeanResponseSeconds);
            count += Clamp(ref value.TorsoCounterRotation, 0f, 1f, defaults.TorsoCounterRotation);
            count += Clamp(ref value.WalkArmDegrees, 0f, 60f, defaults.WalkArmDegrees);
            count += Clamp(ref value.ArmFroude, 0.01f, 2f, defaults.ArmFroude);
            count += Clamp(ref value.RunArmDegrees, 0f, 80f, defaults.RunArmDegrees);
            count += Clamp(ref value.WalkElbowDegrees, 0f, 120f, defaults.WalkElbowDegrees);
            count += Clamp(ref value.RunElbowDegrees, 0f, 150f, defaults.RunElbowDegrees);
            count += Clamp(ref value.SettleFraction, 0.001f, 0.1f, defaults.SettleFraction);
            count += Clamp(ref value.TwoSettleStepsFraction, 0.05f, 0.8f, defaults.TwoSettleStepsFraction);
            count += Clamp(ref value.RestReturnSeconds, 0.01f, 1f, defaults.RestReturnSeconds);
            count += Clamp(ref value.TurnStepDegrees, 1f, 90f, defaults.TurnStepDegrees);
            count += Clamp(ref value.RootJumpFraction, 0.1f, 1f, defaults.RootJumpFraction);
            count += Clamp(ref value.SoftResetSeconds, 0.01f, 1f, defaults.SoftResetSeconds);
            count += Clamp(ref value.MantleTimeK, 0.5f, 6f, defaults.MantleTimeK);
            count += Clamp(ref value.MantleTimeC, 0f, 2f, defaults.MantleTimeC);
            count += Clamp(ref value.MantleHipFlexionDegrees, 90f, 150f, defaults.MantleHipFlexionDegrees);
            count += Clamp(ref value.MantleKneeClearanceFraction, 0f, 1f, defaults.MantleKneeClearanceFraction);
            count += Order(ref value.RunExitFroude, value.RunEnterFroude);
            count += Order(ref value.VaultStanceMinimumFactor, value.VaultStanceMaximumFactor);
            count += Order(ref value.WalkStrideMinFraction, value.WalkStrideMaxFraction);
            count += Order(ref value.RunStrideMinFraction, value.RunStrideMaxFraction);
            count += Order(ref value.WalkFrequencyMin, value.WalkFrequencyMax);
            count += Order(ref value.RunFrequencyMin, value.RunFrequencyMax);
            count += Order(ref value.PelvisRestLowerFraction, value.MaxPelvisDropFraction);
            count += Order(ref value.RunLeanMinDegrees, value.RunLeanMaxDegrees);
            return count;
        }

        private static int Clamp(ref float value, float min, float max, float fallback)
        {
            float next = math.isfinite(value) ? math.clamp(value, min, max) : fallback;
            if (value == next) return 0;
            value = next;
            return 1;
        }

        private static int Order(ref float lower, float upper)
        {
            if (lower <= upper) return 0;
            lower = upper;
            return 1;
        }
    }
}
