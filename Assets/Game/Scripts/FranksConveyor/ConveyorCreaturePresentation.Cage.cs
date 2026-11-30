using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    // Serialized on the source prefabs. The two repeated deliveries share their species' anatomy.
    public enum CargoCreatureSpecies { Owlbear, Cockatrice, RustMonster, BlinkDog, Basilisk, HumanEyedSheep }

    public sealed partial class ConveyorCreaturePresentation
    {
        // Distances are metres along a short, slightly oblique line facing the inspection window.
        // The same distance drives the Walk clip, including when the animal backs away.
        private readonly struct CageRoutine
        {
            public readonly float Start, End, Yaw, OutSeconds, WatchSeconds, BackSeconds, RestSeconds;
            public readonly CargoCreaturePose WatchPose;
            public CageRoutine(float start, float end, float yaw, float outward, float watch, float back,
                float rest, CargoCreaturePose watchPose)
            {
                Start = start; End = end; Yaw = yaw; OutSeconds = outward; WatchSeconds = watch;
                BackSeconds = back; RestSeconds = rest; WatchPose = watchPose;
            }

            public float Duration => OutSeconds + WatchSeconds + BackSeconds + RestSeconds;
        }

        private static readonly CageRoutine[] CageRoutines =
        {
            // A heavy deliberate approach, a raised beak, then a much slower retreat.
            new(-.23f, .24f, 12f, 1.30f, 1.75f, 2.35f, 2.40f, CargoCreaturePose.Inspect),
            // A territorial bird rushes up, pecks twice, and quickly hops back onto guard.
            new(-.25f, .23f, -15f, .77f, 2.60f, .95f, 1.35f, CargoCreaturePose.PenVariation),
            // The long feelers need clearance at the glass. It stays close and probes the iron.
            new(-.12f, .13f, 7f, 1.46f, 2.20f, 1.78f, 1.75f, CargoCreaturePose.CagedVariation),
            // A jumpy dog backs off first, listens with pricked ears, then cautiously comes forward.
            new(.18f, -.30f, -10f, .70f, 1.60f, 1.85f, 1.05f, CargoCreaturePose.Inspect),
            // A low, slow stalk followed by a long, deliberate stare with raised eyelids.
            new(-.22f, .20f, 6f, 2.80f, 1.75f, 2.35f, 3.25f, CargoCreaturePose.Inspect),
            // A small backstep and a wary look. The eye reveal belongs to the inspection interaction.
            new(.09f, -.23f, -12f, 1.20f, 1.60f, 2.10f, 3.15f, CargoCreaturePose.CagedVariation)
        };

        public const float FirstBarImpact = .56f;
        public const float SecondBarImpact = 1.19f;
        public const float BarChallengeSeconds = 1.90f;

        // The beak, head and jaw have different reach on each rig. Keep the root inside the
        // shell and let the impact pose close the last centimetres.
        private static readonly float[] ChallengeReach = { .68f, .60f, .24f, .71f, .58f, .61f };

        internal static bool StrikesTwice(int delivery) => delivery is 0 or 1 or 4 or 5 or 6;

        // The damaged bird keeps its distance. The scarred night dog advances and holds the glass.
        private static readonly CageRoutine BrokenCrestRoutine =
            new(.14f, -.25f, 13f, 1.07f, 2.00f, 1.45f, 1.68f, CargoCreaturePose.CagedVariation);
        private static readonly CageRoutine ScarredDogRoutine =
            new(-.26f, .23f, 7f, .73f, 1.65f, 1.82f, 1.03f, CargoCreaturePose.Inspect);

        private CageRoutine RoutineFor(int slot) => (species, slot) switch
        {
            (CargoCreatureSpecies.Cockatrice, 5) => BrokenCrestRoutine,
            (CargoCreatureSpecies.BlinkDog, 6) => ScarredDogRoutine,
            _ => CageRoutines[(int)species]
        };

        // Metres from the foot pivot to the inner faces of the enlarged freight cell. The viewing face stays fixed.
        public const float InspectionBarsDepth = 1.42f;
        public const float BlindWallDepth = 2.36f;
        [SerializeField] private Vector2 cageTravel;
        [SerializeField] private float strideScale = 1f;

        private float CageSeatOffset(int slot)
        {
            var routine = RoutineFor(slot);
            float from = Mathf.Min(routine.Start, routine.End);
            float to = Mathf.Max(routine.Start, routine.End);
            float reserve = Mathf.Clamp(cageTravel.y - cageTravel.x - (to - from), 0, .19f);
            float offset = Mathf.Min(0, cageTravel.y - reserve - to);
            return Mathf.Max(cageTravel.x - from, offset);
        }

        private float FitCageDistance(int slot, float distance) =>
            cageTravel.x < cageTravel.y ? Mathf.Clamp(distance + CageSeatOffset(slot), cageTravel.x, cageTravel.y) : distance;

        private bool samplingCageStride;

        private readonly struct CageBeat
        {
            public readonly float Distance, Age;
            public readonly CargoCreaturePose Pose;
            public CageBeat(float distance, CargoCreaturePose pose, float age)
            {
                Distance = distance; Pose = pose; Age = age;
            }
        }

        private static CageBeat CageBeatAt(in CageRoutine routine, double clock, int slot)
        {
            // Reduce the double before converting: long-running sessions and late joins keep the same stride.
            double phase = (clock + slot * 1.73) % routine.Duration;
            float t = (float)(phase < 0 ? phase + routine.Duration : phase);
            if (t < routine.OutSeconds)
                return new CageBeat(Mathf.SmoothStep(routine.Start, routine.End, t / routine.OutSeconds),
                    CargoCreaturePose.Walk, t);
            t -= routine.OutSeconds;
            if (t < routine.WatchSeconds) return new CageBeat(routine.End, routine.WatchPose, t);
            t -= routine.WatchSeconds;
            if (t < routine.BackSeconds)
                return new CageBeat(Mathf.SmoothStep(routine.End, routine.Start, t / routine.BackSeconds),
                    CargoCreaturePose.Walk, t);
            return new CageBeat(routine.Start, CargoCreaturePose.CagedIdle, t - routine.BackSeconds);
        }

        private static CageBeat StepBetween(float start, float end, float age, float duration)
        {
            if (Mathf.Abs(start - end) < .003f) return new CageBeat(end, CargoCreaturePose.CagedIdle, age);
            return new CageBeat(Mathf.SmoothStep(start, end, age / duration), CargoCreaturePose.Walk, age);
        }

        private static Quaternion CageHeading(in CageRoutine routine, Quaternion windowFacing)
            => windowFacing * Quaternion.Euler(0, routine.Yaw, 0);

        private CageBeat ChallengeBeat(float age, int delivery, float start, float resume)
        {
            float recoil = Mathf.Min(start - .17f, -.18f);
            float reach = cageTravel.x < cageTravel.y
                ? cageTravel.y - CageSeatOffset(delivery)
                : ChallengeReach[(int)species];
            if (age < .22f)
                return StepBetween(start, recoil, age, .22f);
            if (age < FirstBarImpact)
                return StepBetween(recoil, reach, age - .22f, FirstBarImpact - .22f);
            if (age < .72f)
                return ImpactPose(reach, age - FirstBarImpact);
            if (!StrikesTwice(delivery))
                return StepBetween(reach, resume, age - .72f, BarChallengeSeconds - .72f);
            if (age < .98f)
                return StepBetween(reach, .22f, age - .72f, .26f);
            if (age < SecondBarImpact)
                return StepBetween(.22f, reach, age - .98f, SecondBarImpact - .98f);
            if (age < 1.35f)
                return ImpactPose(reach, age - SecondBarImpact);
            return StepBetween(reach, resume, age - 1.35f, BarChallengeSeconds - 1.35f);
        }

        private CageBeat ImpactPose(float reach, float age)
        {
            var pose = species switch
            {
                CargoCreatureSpecies.BlinkDog => CargoCreaturePose.NightReveal,
                CargoCreatureSpecies.RustMonster => CargoCreaturePose.InspectionReply,
                _ => CargoCreaturePose.Inspect
            };
            return new CageBeat(reach, pose, age + (pose == CargoCreaturePose.NightReveal ? .27f : .38f));
        }

        public Pose SampleCagePose(double clock, int slot, Quaternion windowFacing, Vector3 seatOffset)
        {
            var routine = RoutineFor(slot);
            var heading = CageHeading(routine, windowFacing);
            var beat = CageBeatAt(routine, clock, slot);
            return new Pose(seatOffset + heading * (Vector3.forward * FitCageDistance(slot, beat.Distance)), heading);
        }

        public void PresentInCage(double clock, int slot, Quaternion windowFacing, Vector3 seatOffset,
            CargoCreaturePose? cue, float cueAge, Vector3? inspectorPosition, int revision,
            float challengeAge = float.PositiveInfinity)
        {
            var routine = RoutineFor(slot);
            var beat = CageBeatAt(routine, clock, slot);
            var heading = CageHeading(routine, windowFacing);
            float age = Mathf.Max(0, cueAge);

            if (cue.HasValue)
            {
                // Let the inspection's authored beak, antenna or eyelid keys answer the
                // hatch first. Then a territorial animal closes in, a timid one recoils.
                float duration = cue == CargoCreaturePose.NightReveal ? NightRevealSeconds : InspectionSeconds;
                float stepEnd = duration + routine.OutSeconds;
                const float rejoinSeconds = 1f;
                if (age < stepEnd + rejoinSeconds)
                {
                    float stoppedAt = CageBeatAt(routine, clock - age, slot).Distance;
                    if (age < duration)
                        beat = new CageBeat(stoppedAt, cue.Value, age);
                    else if (age < stepEnd)
                        beat = StepBetween(stoppedAt, routine.End, age - duration, routine.OutSeconds);
                    else
                        beat = StepBetween(routine.End, beat.Distance, age - stepEnd, rejoinSeconds);
                }
            }

            if (cue == CargoCreaturePose.NightReveal && age < NightRevealSeconds)
            {
                // The same dog rushes ahead from the shadow behind the seat. Stop at the bar
                // plane using the same measured clearance as every ordinary inspection pose.
                float rush = Mathf.SmoothStep(0, 1, age / LowerShiftEvents.RevealImpact);
                float recoil = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.31f, NightRevealSeconds, age));
                float depth = Mathf.Lerp(-.38f, .76f, rush);
                beat = new CageBeat(Mathf.Lerp(depth, beat.Distance, recoil), CargoCreaturePose.NightReveal, age);
                heading = windowFacing;
            }

            if (challengeAge >= 0 && challengeAge < BarChallengeSeconds)
            {
                double challengeStart = clock - challengeAge;
                float initialDistance = CageBeatAt(routine, challengeStart, slot).Distance;
                if (cue.HasValue && age - challengeAge < InspectionSeconds + routine.OutSeconds)
                    initialDistance = Mathf.Lerp(initialDistance, beat.Distance, .65f);
                var challenge = ChallengeBeat(challengeAge, slot, initialDistance, beat.Distance);
                beat = challenge;
                float aim = Mathf.Sin(Mathf.PI * Mathf.Clamp01(challengeAge / BarChallengeSeconds));
                heading = Quaternion.Slerp(heading, windowFacing, aim);
            }

            transform.SetLocalPositionAndRotation(seatOffset + heading * (Vector3.forward * FitCageDistance(slot, beat.Distance)), heading);
            // The sheep can walk and blink while its eyes continue following the inspector.
            if (sheepEyes)
                sheepEyes.Present(cue == CargoCreaturePose.Inspect ? CargoCreaturePose.Inspect : CargoCreaturePose.CagedIdle,
                    age, inspectorPosition, revision);

            if (beat.Pose != CargoCreaturePose.Walk)
            {
                PresentAnimation(beat.Pose, beat.Age, 0, revision);
                return;
            }
            if (!animator || !animator.runtimeAnimatorController || !isActiveAndEnabled) return;
            int walk = StateHashes[(int)CargoCreaturePose.Walk];
            if (!animator.HasState(0, walk)) { PresentAnimation(CargoCreaturePose.CagedIdle, beat.Age, 0, revision); return; }
            float travelled = FitCageDistance(slot, beat.Distance) - FitCageDistance(slot, Mathf.Min(routine.Start, routine.End));
            // Sampling by metres makes both the forward and the reverse footfalls match the
            // physical travel, irrespective of frame rate, route easing or the observer's join time.
            // PlayInFixedTime converts seconds with the state speed multiplier. A stopped
            // WalkRate collapses every requested stride onto its first frame.
            if (adjustableWalk) animator.SetFloat(WalkRate, 1f);
            animator.PlayInFixedTime(walk, 0, travelled / Mathf.Max(.05f, walkClipSpeed * strideScale));
            presenting = true;
            current = CargoCreaturePose.Walk;
            previousAge = beat.Age;
            currentRevision = revision;
            samplingCageStride = true;
        }
    }
}
