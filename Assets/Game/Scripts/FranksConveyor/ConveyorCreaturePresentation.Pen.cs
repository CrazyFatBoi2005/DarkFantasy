using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorCreaturePresentation
    {
        private readonly struct PenStop
        {
            public readonly Vector3 Point;
            public readonly CargoCreaturePose Pose;
            public readonly float Dwell;
            public readonly bool LeaveAtTrot;

            public PenStop(float x, float z, CargoCreaturePose pose, float dwell, bool leaveAtTrot = false)
            {
                Point = new Vector3(x, 0, z);
                Pose = pose;
                Dwell = dwell;
                LeaveAtTrot = leaveAtTrot;
            }
        }

        private sealed class PenRoutine
        {
            internal readonly PenStop[] Stops;
            internal readonly float Speed, Pivot, Duration;
            internal readonly float[] WalkTimes;

            public PenRoutine(float speed, float pivot, params PenStop[] stops)
            {
                Speed = speed;
                Pivot = pivot;
                Stops = stops;
                WalkTimes = new float[stops.Length];
                for (int j = 0; j < stops.Length; j++)
                {
                    float pace = stops[j].LeaveAtTrot ? CanineTrotClipSpeed : speed;
                    WalkTimes[j] = Vector3.Distance(stops[j].Point, Next(j).Point) / pace;
                    Duration += stops[j].Dwell + pivot + WalkTimes[j];
                }
            }

            internal PenStop Next(int i) => Stops[(i + 1) % Stops.Length];
        }

        private const CargoCreaturePose Rest = CargoCreaturePose.PenIdle;
        private const CargoCreaturePose Signature = CargoCreaturePose.PenVariation;
        private const CargoCreaturePose Watch = CargoCreaturePose.Inspect;

        // Local to the occupant's own landing, +Z toward the pen back. The repeated animals occupy opposite
        // side aisles even when they turn broadside. Spots stay clear of the roost, kennel and slate hide.
        private static readonly PenRoutine[] Pens =
        {
            // Owlbear shuffles to the grille, looks up, then paws its bedding.
            new(.40f, 1.06f, new(0,0,Rest,1.05f), new(-.41f,-2.14f,Watch,1.7f), new(.62f,1.42f,Signature,2.75f)),
            // Day bird pecks by the front rail, then walks the length of its lane toward the roost.
            new(.55f,.77f, new(0,0,Rest,.80f), new(.27f,-2.32f,Signature,2.75f), new(.25f,1.42f,Watch,1.62f)),
            // Rust monster raises both antennae near the worn staple, then probes the gate.
            new(.39f,.97f, new(0,0,CargoCreaturePose.InspectionReply,1.75f), new(-.52f,1.42f,Signature,2.75f), new(-.17f,-2.04f,Watch,1.70f)),
            // Day dog watches the other animals at the grille and shakes off in the middle.
            new(.54f,.72f, new(0,0,Signature,2.75f), new(.26f,-2.24f,Watch,1.65f,true), new(.10f,1.40f,Rest,2.40f)),
            // Basilisk follows the cool edge with a low stalk and raises its eyelids at the front.
            new(.30f,1.31f, new(0,0,Rest,1.80f), new(.25f,1.38f,Signature,2.75f), new(.57f,-2.11f,Watch,1.75f)),
            // Broken-crested bird searches the back first, stepping to the bars from the other lane.
            new(.47f,.68f, new(0,0,CargoCreaturePose.CagedVariation,1.45f), new(-.09f,1.34f,Signature,2.75f), new(-.32f,-2.16f,Rest,1.45f)),
            // Scarred dog patrols the grille, dips its shoulder and thrusts its head forward, then shakes off by the shelter.
            new(.65f,.67f, new(0,0,Rest,.82f,true), new(-.32f,-2.19f,CargoCreaturePose.NightReveal,.875f), new(-.08f,1.30f,Signature,2.75f))
        };

        private readonly struct PenBeat
        {
            internal readonly Vector3 Point;
            internal readonly Quaternion Heading;
            internal readonly CargoCreaturePose Pose;
            internal readonly float Age;

            internal PenBeat(Vector3 point, Quaternion heading, CargoCreaturePose pose, float age)
            {
                Point = point;
                Heading = heading;
                Pose = pose;
                Age = age;
            }
        }

        private static PenBeat PenBeatAt(int delivery, double elapsed, Quaternion arrivalHeading)
        {
            var routine = Pens[delivery];
            float t = (float)(System.Math.Max(0, elapsed) % routine.Duration);
            var stops = routine.Stops;
            var prior = elapsed < routine.Duration ? arrivalHeading :
                Quaternion.LookRotation(stops[0].Point - stops[^1].Point);
            for (int j = 0; j < stops.Length; j++)
            {
                var stop = stops[j];
                if (t < stop.Dwell) return new PenBeat(stop.Point, prior, stop.Pose, t);
                t -= stop.Dwell;
                var next = routine.Next(j);
                var direction = Quaternion.LookRotation(next.Point - stop.Point);
                if (t < routine.Pivot)
                {
                    float blend = Mathf.SmoothStep(0, 1, t / routine.Pivot);
                    return new PenBeat(stop.Point, Quaternion.Slerp(prior, direction, blend), CargoCreaturePose.Turn, t);
                }
                t -= routine.Pivot;
                float walk = routine.WalkTimes[j];
                if (t <= walk || j == stops.Length - 1)
                    return new PenBeat(Vector3.Lerp(stop.Point, next.Point, t / walk), direction,
                        stop.LeaveAtTrot ? CargoCreaturePose.Trot : CargoCreaturePose.Walk, t);
                t -= walk;
                prior = direction;
            }
            return new PenBeat(stops[0].Point, arrivalHeading, Rest, 0);
        }

        internal void PresentInPen(int delivery, double age, Transform landing, Vector3 threshold, Vector3 overflow)
        {
            if ((uint)delivery >= Pens.Length) return;
            var inward = landing.InverseTransformDirection(landing.TransformPoint(overflow) - threshold);
            inward.y = 0;
            var arrival = inward.sqrMagnitude > .0001f ? Quaternion.LookRotation(inward) : Quaternion.identity;
            var beat = PenBeatAt(delivery, age, arrival);
            Vector3 fit = Vector3.one;
            if (strideScale > 1)
            {
                // Leave room for the long snout and tail while the animal pivots at either end of its beat.
                fit.z = .78f;
                if (delivery is 1 or 3 or 5 or 6) fit.x = .24f;
            }
            if (overflow != Vector3.zero) fit *= .34f;
            var position = landing.TransformPoint(overflow + Vector3.Scale(beat.Point, fit));
            var travel = landing.TransformVector(Vector3.Scale(beat.Heading * Vector3.forward, fit));
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(travel, landing.up));
            // The fitted route can be shorter along one aisle. Match feet to its actual world-space velocity.
            float speed = beat.Pose switch
            {
                CargoCreaturePose.Walk => Pens[delivery].Speed * travel.magnitude,
                CargoCreaturePose.Trot => CanineTrotClipSpeed * travel.magnitude,
                _ => 0
            };
            Present(beat.Pose, beat.Age, speed, revision: 100 + delivery);
        }

        internal static bool PenActionCrossed(int delivery, double age, double frameSeconds, float beatTime)
        {
            if ((uint)delivery >= Pens.Length || age < 0 || frameSeconds <= 0) return false;
            var beat = PenBeatAt(delivery, age, Quaternion.identity);
            return beat.Pose == Signature && beat.Age >= beatTime && beat.Age - frameSeconds < beatTime;
        }
    }
}
