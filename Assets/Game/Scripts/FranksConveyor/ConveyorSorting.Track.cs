using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorSorting
    {
        [SerializeField] private Transform inspectionStop, incomingStart, exitTurn, emptyExit;
        [SerializeField] private Transform carriageBody;
        private Transform secondCarriage, secondDoor, secondInspection;
        private Vector3 bodyRest;
        private Quaternion trackRotation, bodyRotation;
        private const float TurnSeconds = .55f;

        private Transform ActiveInspectionShutter => carriageBody && (Index & 1) == 1 ? secondInspection : inspectionShutter;
        internal Transform FeedEntrance => incomingStart;
        internal Transform BackLineEntrance => emptyExit;
        private bool Turntable => inspectionStop && incomingStart && exitTurn && emptyExit;
        private float TravelSeconds(Vector3 a, Vector3 b) => Vector3.Distance(a, b) / Mathf.Max(.1f, speed);
        private float ExitSeconds(Vector3 from) => Turntable
            ? TravelSeconds(from, exitTurn.position) + TurnSeconds + TravelSeconds(exitTurn.position, emptyExit.position)
            : TravelSeconds(from, emptyExit.position);
        private float ReturnSeconds => TravelSeconds(emptyExit.position, incomingStart.position) + (Turntable ? 2 * TurnSeconds : 0);

        private Quaternion Heading(Vector3 direction)
        {
            float angle = Vector3.SignedAngle(exitTurn.position - inspectionStop.position, direction, Vector3.up);
            return Quaternion.AngleAxis(angle, Vector3.up) * trackRotation;
        }

        // Integrating a smooth velocity ramp gives translation and sound the same speed curve.
        // The middle of a long leg cruises; a short leg still has a clean start and a settled stop.
        private static float RampDistance(float u) => u * u * u * (1f - .5f * u);
        private static float RailDistance(float length, double age, float seconds, float entrySpeed, out float velocity)
        {
            velocity = 0;
            if (length < .0001f || seconds <= 0 || age >= seconds) return length;
            if (age < 0) return 0;
            float t = (float)age;
            float startRamp = Mathf.Min(entrySpeed < 0 ? .30f : .68f, seconds * .40f);
            float endRamp = Mathf.Min(.68f, seconds * .40f);
            float cruise = (length - .5f * startRamp * entrySpeed) / (seconds - .5f * (startRamp + endRamp));
            if (t < startRamp)
            {
                float u = t / startRamp;
                velocity = Mathf.Lerp(entrySpeed, cruise, Mathf.SmoothStep(0, 1, u));
                return entrySpeed * t + (cruise - entrySpeed) * startRamp * RampDistance(u);
            }
            if (seconds - t < endRamp)
            {
                float u = (seconds - t) / endRamp;
                velocity = cruise * Mathf.SmoothStep(0, 1, u);
                return length - cruise * endRamp * RampDistance(u);
            }
            velocity = cruise;
            return .5f * startRamp * (entrySpeed + cruise) + (t - startRamp) * cruise;
        }

        private static UnityEngine.Pose Line(Vector3 from, Vector3 to, Quaternion rotation, double age, float duration,
            float entrySpeed = 0f)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < .0001f) return new(to, rotation);
            return new(from + delta * (RailDistance(length, age, duration, entrySpeed, out _) / length), rotation);
        }

        private Vector3 CurrentRailVelocity(double now)
        {
            if (state.Motion != CargoMotion.Moving || !DockPoint) return Vector3.zero;
            Vector3 travel = DockPoint.position - state.From;
            RailDistance(travel.magnitude, now - state.Started, (float)(state.Ends - state.Started), state.EntryRailSpeed,
                out float velocity);
            return travel.normalized * velocity;
        }

        internal Transform FreightSoundAnchor(int parity) => carriageBody
            ? (parity == 0 ? carriageBody : secondCarriage) : parity == (Index & 1) ? platform : null;

        internal float WheelSpeed(int parity, double now)
        {
            // Sample the same server-clock trajectory as the visible shell. In particular the old
            // shell can be in the back tunnel while its successor is travelling in the opposite direction.
            const double step = .018;
            if (state.Motion != CargoMotion.Empty && parity == (Index & 1))
            {
                if (state.Motion is CargoMotion.Docked or CargoMotion.Unloading || !DockPoint) return 0;
                return Vector3.Distance(FreightPose(now).position, FreightPose(now - step).position) / (float)step;
            }
            if (!incomingStart || !emptyExit || state.ReturningDelivery <= 0 || parity != ((state.ReturningDelivery - 1) & 1))
                return 0;
            double age = now - state.ReturnStarted;
            if (age <= 0 || age >= ReturnSeconds) return 0;
            return Vector3.Distance(ReturnPose(age).position, ReturnPose(age - step).position) / (float)step;
        }

        internal float FreightNominalSpeed => Mathf.Max(.1f, speed);

        private static UnityEngine.Pose SwivelCarriage(Vector3 at, Quaternion from, Quaternion to, double age)
            => new(at, Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, Fraction(age, 0, TurnSeconds))));

        private UnityEngine.Pose FreightPose(double now)
        {
            double age = now - state.Started;
            if (state.Motion == CargoMotion.Empty && incomingStart) return new(incomingStart.position, trackRotation);
            if (state.Motion == CargoMotion.Carried && emptyExit && incomingStart && now >= state.Ends)
                return ReturnPose(now - state.Ends);
            if (state.Motion == CargoMotion.Departing || state.Motion == CargoMotion.Carried && emptyExit)
                return ExitPose(age);
            // Loaded wagons cross-transfer sideways. Align them while backstage so the
            // corners never sweep through the rigid inspection collar as they arrive.
            if (state.Motion is CargoMotion.Moving or CargoMotion.Feeding)
                return Line(state.From, DockPoint.position, trackRotation, age, (float)(state.Ends - state.Started),
                    state.EntryRailSpeed);
            return new(DockPoint.position, trackRotation);
        }

        private UnityEngine.Pose ExitPose(double age)
        {
            if (!Turntable)
                return Line(state.From, emptyExit.position, trackRotation, age, TravelSeconds(state.From, emptyExit.position));
            float toTurn = TravelSeconds(state.From, exitTurn.position);
            if (age < toTurn) return Line(state.From, exitTurn.position, trackRotation, age, toTurn);
            var towardsExit = Heading(emptyExit.position - exitTurn.position);
            age -= toTurn;
            if (age < TurnSeconds) return SwivelCarriage(exitTurn.position, trackRotation, towardsExit, age);
            return Line(exitTurn.position, emptyExit.position, towardsExit, age - TurnSeconds,
                TravelSeconds(exitTurn.position, emptyExit.position));
        }

        private UnityEngine.Pose ReturnPose(double age)
        {
            float travel = TravelSeconds(emptyExit.position, incomingStart.position);
            if (!Turntable) return Line(emptyExit.position, incomingStart.position, trackRotation, age, travel);
            var backwards = Heading(incomingStart.position - emptyExit.position);
            if (age < TurnSeconds) return SwivelCarriage(emptyExit.position, Heading(emptyExit.position - exitTurn.position), backwards, age);
            age -= TurnSeconds;
            if (age < travel) return Line(emptyExit.position, incomingStart.position, backwards, age, travel);
            return SwivelCarriage(incomingStart.position, backwards, trackRotation, age - travel);
        }

        private void SelectCarriageBody(double now)
        {
            if (!carriageBody) return;
            if (!secondCarriage)
            {
                secondCarriage = Instantiate(carriageBody, carriageBody.parent);
                secondCarriage.name = carriageBody.name + " B";
                if (cargoShutter) secondDoor = secondCarriage.GetChild(cargoShutter.GetSiblingIndex());
                if (inspectionShutter) secondInspection = secondCarriage.GetChild(inspectionShutter.GetSiblingIndex());
            }
            PlaceShell(carriageBody, 0, now);
            PlaceShell(secondCarriage, 1, now);
        }

        private void PlaceShell(Transform shell, int parity, double now)
        {
            // The working shell follows the seat. The previous one is already travelling
            // independently along the back line when the next loaded shell emerges.
            bool working = state.Motion != CargoMotion.Empty && (Index & 1) == parity;
            bool returning = state.ReturningDelivery > 0 && ((state.ReturningDelivery - 1) & 1) == parity;
            bool visible = false;
            if (working)
            {
                shell.SetLocalPositionAndRotation(bodyRest, bodyRotation);
                visible = state.Motion != CargoMotion.Carried || !emptyExit || !incomingStart || now < state.Ends + ReturnSeconds;
            }
            else if (returning && emptyExit && incomingStart)
            {
                double age = now - state.ReturnStarted;
                var pose = ReturnPose(age);
                shell.SetPositionAndRotation(pose.position + pose.rotation * bodyRest, pose.rotation * bodyRotation);
                visible = age < ReturnSeconds;
            }
            if (shell.gameObject.activeSelf != visible) shell.gameObject.SetActive(visible);
        }
    }
}
