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

        private static UnityEngine.Pose Line(Vector3 from, Vector3 to, Quaternion rotation, double age, float duration)
            => new(Vector3.Lerp(from, to, Fraction(age, 0, duration)), rotation);

        private static UnityEngine.Pose Turn(Vector3 at, Quaternion from, Quaternion to, double age)
            => new(at, Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, Fraction(age, 0, TurnSeconds))));

        private UnityEngine.Pose FreightPose(double now)
        {
            double age = now - state.Started;
            if (state.Motion == CargoMotion.Empty && incomingStart) return new(incomingStart.position, trackRotation);
            if (state.Motion == CargoMotion.Carried && emptyExit && incomingStart && now >= state.Ends)
                return ReturnPose(now - state.Ends);
            if (state.Motion == CargoMotion.Departing || state.Motion == CargoMotion.Carried && emptyExit)
                return ExitPose(age);
            if (state.Motion == CargoMotion.Feeding && Turntable)
            {
                float travel = TravelSeconds(state.From, DockPoint.position);
                var heading = Heading(inspectionStop.position - incomingStart.position);
                return age < travel ? Line(state.From, DockPoint.position, heading, age, travel)
                    : Turn(DockPoint.position, heading, trackRotation, age - travel);
            }
            return new(state.Motion is CargoMotion.Moving or CargoMotion.Feeding
                ? Vector3.Lerp(state.From, DockPoint.position, Fraction(now, state.Started, state.Ends)) : DockPoint.position, trackRotation);
        }

        private UnityEngine.Pose ExitPose(double age)
        {
            if (!Turntable)
                return Line(state.From, emptyExit.position, trackRotation, age, TravelSeconds(state.From, emptyExit.position));
            float toTurn = TravelSeconds(state.From, exitTurn.position);
            if (age < toTurn) return Line(state.From, exitTurn.position, trackRotation, age, toTurn);
            var towardsExit = Heading(emptyExit.position - exitTurn.position);
            age -= toTurn;
            if (age < TurnSeconds) return Turn(exitTurn.position, trackRotation, towardsExit, age);
            return Line(exitTurn.position, emptyExit.position, towardsExit, age - TurnSeconds,
                TravelSeconds(exitTurn.position, emptyExit.position));
        }

        private UnityEngine.Pose ReturnPose(double age)
        {
            float travel = TravelSeconds(emptyExit.position, incomingStart.position);
            if (!Turntable) return Line(emptyExit.position, incomingStart.position, trackRotation, age, travel);
            var backwards = Heading(incomingStart.position - emptyExit.position);
            if (age < TurnSeconds) return Turn(emptyExit.position, Heading(emptyExit.position - exitTurn.position), backwards, age);
            age -= TurnSeconds;
            if (age < travel) return Line(emptyExit.position, incomingStart.position, backwards, age, travel);
            return Turn(incomingStart.position, backwards, Heading(inspectionStop.position - incomingStart.position), age - travel);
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
