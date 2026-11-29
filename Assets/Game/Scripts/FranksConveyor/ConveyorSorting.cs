using System;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [Serializable]
    public struct ConveyorAnimal
    {
        public string name;
        public string features;
        public int pen;
        public GameObject visual;
    }

    public enum CargoMotion : byte { Empty, Docked, Moving, Unloading, Carried, Feeding }
    public enum ManifestResult : byte { Accepted, Inactive, Feeding, Moving, WrongSpecies, WrongPen, WrongDock, ServiceLatch, Busy, Stale, OutOfReach, CannotCarry }

    // All ongoing presentation can be reconstructed from this state and the farm server clock.
    public struct CargoSnapshot : INetworkSerializable, IEquatable<CargoSnapshot>
    {
        public int Generation, Index, End, Dock, Species, Pen, Released;
        public CargoMotion Motion;
        public Vector3 From;
        public double Started, Ends;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Generation);
            s.SerializeValue(ref Index);
            s.SerializeValue(ref End);
            s.SerializeValue(ref Dock);
            s.SerializeValue(ref Species);
            s.SerializeValue(ref Pen);
            s.SerializeValue(ref Released);
            s.SerializeValue(ref Motion);
            s.SerializeValue(ref From);
            s.SerializeValue(ref Started);
            s.SerializeValue(ref Ends);
        }

        public bool Equals(CargoSnapshot o) => Generation == o.Generation && Index == o.Index && End == o.End &&
            Dock == o.Dock && Species == o.Species && Pen == o.Pen && Released == o.Released &&
            Motion == o.Motion && From.Equals(o.From) && Started.Equals(o.Started) && Ends.Equals(o.Ends);
    }

    public sealed class ConveyorSorting : MonoBehaviour
    {
        [SerializeField] private ConveyorAnimal[] animals;
        [SerializeField] private Transform platform;
        [SerializeField] private Transform[] docks;
        [SerializeField] private Transform[] releasePoints;
        [SerializeField] private Transform[] gates;
        [SerializeField] private Transform cargoSeat;
        [SerializeField] private Transform cargoShutter;
        [SerializeField] private Transform inspectionShutter;
        private Vector3 shutterClosed;
        [SerializeField] private Transform[] penThresholds;
        [SerializeField] private Transform[] secondPenSlots;
        [SerializeField, Min(.1f)] private float speed = 5f;
        [SerializeField, Min(.1f)] private float animalWalkSpeed = 1.35f;
        [SerializeField] private bool splitStations;
        private CargoSnapshot state = new() { Index = -1 };
        private Quaternion[] gateRest;
        private Animator[] animators;
        private int[] poses;
        private int[] speciesChoices;
        private int rejectedGeneration = -1;
        private float rejectionUntil;
        internal bool ShowRejected => rejectedGeneration == state.Generation && Time.unscaledTime < rejectionUntil;
        internal void ShowManifestRejection()
        {
            rejectedGeneration = state.Generation;
            rejectionUntil = Time.unscaledTime + 2f;
        }

        public event Action Completed;
        public CargoSnapshot Snapshot => state;
        public int Index => state.Index;
        public bool SplitStations => splitStations;
        public int Count => animals?.Length ?? 0;
        public bool Active => state.Motion is CargoMotion.Docked or CargoMotion.Moving or CargoMotion.Unloading or CargoMotion.Feeding;
        internal GameObject AnimalVisual(int slot) => slot >= 0 && slot < Count ? animals[slot].visual : null;
        public int Dock => state.Dock;
        public bool Docked => state.Motion == CargoMotion.Docked && platform && DockPoint &&
            Vector3.Distance(platform.position, DockPoint.position) < .05f;
        public string Features => Active ? animals[Index].features : "No cargo";
        public string AnimalName => Active ? animals[Index].name : "No cargo";
        public int ExpectedPen => Active ? animals[Index].pen : -1;
        public string Manifest => Active ? $"Species: {animals[state.Species].name}\nPen: {state.Pen + 1}" : "No cargo";
        private Transform DockPoint => At(docks, Dock);
        private static Transform At(Transform[] points, int i) =>
            points != null && i >= 0 && i < points.Length ? points[i] : null;

        internal static double Clock => NetworkManager.Singleton && NetworkManager.Singleton.IsListening
            ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;
        internal static bool Authority => !NetworkManager.Singleton || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsServer;

        public void Configure(ConveyorAnimal[] entries, Transform carriage, Transform[] positions, Transform[] pens, Transform[] doors)
        {
            animals = entries;
            platform = carriage;
            docks = positions;
            releasePoints = pens;
            gates = doors;
            animators = null;
            CacheGeometry();
            foreach (var animal in animals) if (animal.visual) animal.visual.SetActive(false);
        }

        private void Awake() => CacheGeometry();
        private void CacheGeometry()
        {
            if (cargoShutter) shutterClosed = cargoShutter.localPosition;
            gateRest = new Quaternion[gates?.Length ?? 0];
            for (int i = 0; i < gateRest.Length; i++) if (gates[i]) gateRest[i] = gates[i].localRotation;
            animators = new Animator[Count];
            poses = new int[Count];
            var choices = new System.Collections.Generic.List<int>();
            for (int i = 0; i < Count; i++)
            {
                if (animals[i].visual) animators[i] = animals[i].visual.GetComponentInChildren<Animator>(true);
                int slot = i;
                if (!choices.Exists(other => animals[other].name == animals[slot].name)) choices.Add(i);
            }
            speciesChoices = choices.ToArray();
        }

        public void StartBatch(int start = 0, int exclusiveEnd = 5)
        {
            if (!Authority || Active || start < 0 || start >= Count) return;
            state.End = Mathf.Min(exclusiveEnd, Count);
            state.Index = start - 1;
            Advance();
        }

        private void Advance()
        {
            state.Index++;
            state.Generation++;
            state.Species = state.Pen = 0;
            double now = Clock;
            if (Index < state.End)
            {
                state.From = platform.position;
                state.Dock = 0;
                state.Started = now;
                state.Ends = now + Vector3.Distance(state.From, DockPoint.position) / Mathf.Max(.1f, speed);
                state.Motion = state.Ends > now + .01 ? CargoMotion.Feeding : CargoMotion.Docked;
            }
            else state.Motion = CargoMotion.Empty;
            ApplyPresentation(now);
            if (!Active) Completed?.Invoke();
        }

        public void MoveDock(int direction)
        {
            if (!Authority || state.Motion is not (CargoMotion.Moving or CargoMotion.Docked)) return;
            int next = Mathf.Clamp(Dock + direction, 0, docks.Length - 1);
            if (next == Dock) return;
            double now = Clock;
            state.From = PlatformAt(now);
            state.Dock = next;
            state.Started = now;
            state.Ends = now + Vector3.Distance(state.From, DockPoint.position) / Mathf.Max(.1f, speed);
            state.Motion = state.Ends > now ? CargoMotion.Moving : CargoMotion.Docked;
            ApplyPresentation(now);
        }

        public void Species(int delta)
        {
            if (!Authority || !Active || state.Motion is CargoMotion.Feeding or CargoMotion.Unloading) return;
            int i = Array.IndexOf(speciesChoices, state.Species);
            state.Species = speciesChoices[Wrap(i + delta, speciesChoices.Length)];
        }

        public void Pen(int delta)
        {
            if (Authority && Active && state.Motion is not (CargoMotion.Unloading or CargoMotion.Feeding))
                state.Pen = Wrap(state.Pen + delta, docks.Length);
        }

        private static int Wrap(int index, int length) => (index % length + length) % length;

        public static bool ValidManifest(int expectedSpecies, int expectedPen, int species, int pen, int actualDock, bool docked)
            => docked && expectedSpecies == species && expectedPen == pen && pen == actualDock;

        public ManifestResult TrySubmit(int generation, int species, int pen)
        {
            if (!Authority || generation != state.Generation || species != state.Species || pen != state.Pen) return ManifestResult.Stale;
            if (!Active) return ManifestResult.Inactive;
            if (state.Motion == CargoMotion.Feeding) return ManifestResult.Feeding;
            if (state.Motion == CargoMotion.Unloading) return ManifestResult.Busy;
            if (!Docked) return ManifestResult.Moving;
            if (Index == 7) return ManifestResult.ServiceLatch;
            if (animals[Index].name != animals[species].name) return ManifestResult.WrongSpecies;
            if (ExpectedPen != pen) return ManifestResult.WrongPen;
            if (Dock != pen) return ManifestResult.WrongDock;

            double now = Clock;
            state.Motion = CargoMotion.Unloading;
            state.Started = now;
            var seat = SeatPosition();
            var threshold = Threshold(Dock);
            var slot = PenSlot(Index);
            float path = Vector3.Distance(seat, threshold) + Vector3.Distance(threshold, slot.position);
            // Legacy one-point fixtures have no corridor. Real docks hold the gate throughout the walk.
            state.Ends = now + (At(penThresholds, Dock) ? .55 + Mathf.Min(12, path / Mathf.Max(.1f, animalWalkSpeed)) : 0);
            Tick(now);
            return ManifestResult.Accepted;
        }

        public bool Submit() => TrySubmit(state.Generation, state.Species, state.Pen) == ManifestResult.Accepted;

        public GameObject TakeCurrent()
        {
            if (!Authority || !Active || state.Motion is CargoMotion.Unloading or CargoMotion.Feeding) return null;
            var visual = animals[Index].visual;
            if (!visual) return null;
            visual.transform.SetParent(null, true);
            state.Motion = CargoMotion.Carried;
            state.Generation++;
            return visual;
        }

        private Vector3 PlatformAt(double now) => state.Motion is CargoMotion.Moving or CargoMotion.Feeding
            ? Vector3.Lerp(state.From, DockPoint.position, Fraction(now, state.Started, state.Ends)) : DockPoint.position;
        private static float Fraction(double now, double start, double end) =>
            end <= start ? 1 : Mathf.Clamp01((float)((now - start) / (end - start)));
        private Vector3 SeatPosition() => cargoSeat ? cargoSeat.position : platform.TransformPoint(Vector3.up * .3f);
        private Vector3 Threshold(int pen) => At(penThresholds, pen) ? penThresholds[pen].position : releasePoints[pen].position;

        private Transform PenSlot(int i)
        {
            int pen = animals[i].pen;
            for (int j = 0; j < i; j++)
                if ((state.Released & (1 << j)) != 0 && animals[j].pen == pen && At(secondPenSlots, pen)) return secondPenSlots[pen];
            return releasePoints[pen];
        }

        public void Tick(double now)
        {
            if (Authority && now >= state.Ends)
            {
                if (state.Motion is CargoMotion.Moving or CargoMotion.Feeding) state.Motion = CargoMotion.Docked;
                else if (state.Motion == CargoMotion.Unloading)
                {
                    state.Released |= 1 << Index;
                    Advance();
                }
            }
            ApplyPresentation(now);
        }

        private void Update() => Tick(Clock);

        internal void Receive(CargoSnapshot snapshot)
        {
            state = snapshot;
            ApplyPresentation(Clock);
        }

        private void ApplyPresentation(double now)
        {
            if (animators == null || animators.Length != Count) CacheGeometry();
            if (platform && DockPoint) platform.position = PlatformAt(now);
            float open = state.Motion == CargoMotion.Unloading ? Fraction(now, state.Started, state.Started + .45) : 0;
            bool conceal = Dock != 0 || state.Motion is not (CargoMotion.Docked or CargoMotion.Carried);
            if (inspectionShutter && inspectionShutter.gameObject.activeSelf != conceal)
                inspectionShutter.gameObject.SetActive(conceal);
            if (cargoShutter) cargoShutter.localPosition = shutterClosed + Vector3.up * (2.18f * open);
            for (int i = 0; i < gateRest.Length; i++)
            {
                if (!gates[i]) continue;
                gates[i].localRotation = gateRest[i] * Quaternion.Euler(0, i == Dock ? 85 * open : 0, 0);
            }
            for (int i = 0; i < Count; i++) PresentAnimal(i, now);
        }

        private void PresentAnimal(int i, double now)
        {
            var go = animals[i].visual;
            if (!go || (state.Motion == CargoMotion.Carried && i == Index)) return;
            bool inPen = (state.Released & (1 << i)) != 0;
            bool visible = inPen || (Active && state.Motion != CargoMotion.Feeding && i == Index);
            if (go.activeSelf != visible) go.SetActive(visible);
            if (!visible) return;
            var root = go.transform;
            if (!inPen && state.Motion != CargoMotion.Unloading)
            {
                var parent = cargoSeat ? cargoSeat : platform;
                if (root.parent != parent) root.SetParent(parent, true);
                root.SetLocalPositionAndRotation(cargoSeat ? Vector3.zero : Vector3.up * .3f, Quaternion.identity);
                Animate(i, IdlePose(now, i));
                return;
            }
            if (root.parent != transform) root.SetParent(transform, true);
            var slot = PenSlot(i);
            if (inPen)
            {
                // Each occupant has its own authored clear slot. A short out-and-back stays inside it.
                float cycle = Mathf.Repeat((float)(now % 24) + i * 3.17f, 12);
                float step = cycle < 8 ? 0 : cycle < 9 ? cycle - 8 : cycle < 10 ? 1 : cycle < 11 ? 11 - cycle : 0;
                float yaw = cycle < 9 ? 0 : cycle < 10 ? (cycle - 9) * 180 : cycle < 11 ? 180 : (12 - cycle) * 180;
                root.SetPositionAndRotation(slot.position + slot.forward * (.3f * step), slot.rotation * Quaternion.Euler(0, yaw, 0));
                Animate(i, cycle < 8 ? IdlePose(now, i) : cycle is < 9 or >= 10 and < 11 ? Walk : Turn);
                return;
            }
            var from = SeatPosition();
            var middle = Threshold(Dock);
            float first = Vector3.Distance(from, middle);
            float second = Vector3.Distance(middle, slot.position);
            float t = Fraction(now, state.Started + .55, state.Ends);
            float distance = (first + second) * t;
            Vector3 a = distance < first ? from : middle;
            Vector3 b = distance < first ? middle : slot.position;
            root.position = Vector3.MoveTowards(a, b, distance < first ? distance : distance - first);
            Vector3 heading = Vector3.ProjectOnPlane(b - a, Vector3.up);
            if (heading.sqrMagnitude > .001f) root.rotation = Quaternion.LookRotation(heading);
            Animate(i, t > 0 && t < 1 ? Walk : Idle);
        }

        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Variation = Animator.StringToHash("Base Layer.IdleVariation");
        private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
        private static readonly int Turn = Animator.StringToHash("Base Layer.Turn");
        private static int IdlePose(double now, int i) => (now + i * 1.73) % 7 < 1.6 ? Variation : Idle;
        private void Animate(int i, int pose)
        {
            var animator = animators[i];
            if (!animator || !animator.runtimeAnimatorController || poses[i] == pose) return;
            poses[i] = pose;
            if (animator.HasState(0, pose)) animator.CrossFadeInFixedTime(pose, .12f, 0);
        }

        public sealed class Checkpoint { internal CargoSnapshot State; }
        public Checkpoint CaptureCheckpoint() => new() { State = state };
        public void RestoreCheckpoint(Checkpoint checkpoint)
        {
            if (checkpoint == null) throw new ArgumentNullException(nameof(checkpoint));
            int generation = state.Generation + 1;
            state = checkpoint.State;
            state.Generation = generation;
            // Checkpoints represent stable gameplay. If a tool captures mid-action, resume at its dock before acceptance.
            if (state.Motion is CargoMotion.Moving or CargoMotion.Unloading or CargoMotion.Feeding) state.Motion = CargoMotion.Docked;
            ApplyPresentation(Clock);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void PrepareTargetPreview()
        {
            state = new CargoSnapshot { Index = 7, End = 8, Dock = 1, Motion = CargoMotion.Docked,
                Released = (1 << 7) - 1, Generation = state.Generation + 1 };
            ApplyPresentation(Clock);
        }
#endif
    }
}
