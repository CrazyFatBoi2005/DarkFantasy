using System;
using Unity.Collections;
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

    public enum CargoMotion : byte { Empty, Docked, Moving, Unloading, Carried, Feeding, Departing }
    public enum ManifestResult : byte
    {
        Accepted, Inactive, Feeding, Moving, WrongSpecies, WrongPen, WrongDock, ServiceLatch, Busy, Stale,
        OutOfReach, CannotCarry, DockLimit, Departing, FieldsMissing, PaperOwned, PaperUnstamped, IntakeOnly
    }

    public enum PaperManifestStage : byte { Draft, Stamped, Accepted }

    [Flags]
    public enum PaperManifestFields : byte { None = 0, Species = 1, Pen = 2, Complete = Species | Pen }

    // All ongoing presentation can be reconstructed from this state and the farm server clock.
    public struct CargoSnapshot : INetworkSerializable, IEquatable<CargoSnapshot>
    {
        public int Generation, Index, End, Dock, Species, Pen, Released;
        public PaperManifestStage ManifestStage;
        public PaperManifestFields ManifestFields;
        public ulong ManifestHolder;
        public int ManifestOutcomeMask, ManifestPassMask, ManifestCreditedMask;
        // Dock plus one for each release, with zero reserved for legacy authored pen selection.
        private FixedList32Bytes<byte> releasedDocks;

        internal void SetReleasedDock(int delivery, int dock)
        {
            if (delivery < 0 || delivery >= releasedDocks.Capacity) return;
            while (releasedDocks.Length <= delivery) releasedDocks.Add(0);
            releasedDocks[delivery] = (byte)(dock + 1);
        }

        internal int ReleasedDock(int delivery) => delivery >= 0 && delivery < releasedDocks.Length ?
            releasedDocks[delivery] - 1 : -1;

        private bool SameReleasedDocks(CargoSnapshot other)
        {
            for (int i = 0; i < PenArrivals.Capacity; i++)
                if ((Released & (1 << i)) != 0 && ReleasedDock(i) != other.ReleasedDock(i)) return false;
            return true;
        }

        // One-based delivery identity. Zero means no previous shell on the hidden return line.
        public int ReturningDelivery;
        public double ReturnStarted;
        // At most seven normal deliveries. Only occupied slots need a timestamp on the wire.
        public FixedList64Bytes<double> PenArrivals;

        internal void SetPenArrival(int delivery, double arrival)
        {
            if ((uint)delivery >= PenArrivals.Capacity) return;
            while (PenArrivals.Length <= delivery) PenArrivals.Add(0);
            PenArrivals[delivery] = arrival;
        }

        private double PenArrival(int delivery) => delivery < PenArrivals.Length ? PenArrivals[delivery] : 0;
        internal double PenAge(int delivery, double now) => now - PenArrival(delivery);
        private bool SamePenArrivals(CargoSnapshot other)
        {
            for (int i = 0; i < PenArrivals.Capacity; i++)
                if ((Released & (1 << i)) != 0 && PenArrival(i) != other.PenArrival(i)) return false;
            return true;
        }

        public CargoMotion Motion;
        public bool DedicatedIntake;
        public bool AtInspection => Dock == (DedicatedIntake ? -1 : 0);
        public Vector3 From, InspectorPoint;
        public float EntryRailSpeed;
        public ulong InspectorId;
        public double Started, Ends, InspectedAt, BarChallengeAt;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Generation);
            s.SerializeValue(ref Index);
            s.SerializeValue(ref End);
            s.SerializeValue(ref Dock);
            s.SerializeValue(ref Species);
            s.SerializeValue(ref Pen);
            s.SerializeValue(ref Released);
            s.SerializeValue(ref ManifestStage);
            s.SerializeValue(ref ManifestFields);
            if (ManifestStage == PaperManifestStage.Draft)
            {
                if (s.IsReader) ManifestHolder = 0;
            }
            else s.SerializeValue(ref ManifestHolder);
            s.SerializeValue(ref ManifestOutcomeMask);
            s.SerializeValue(ref ManifestPassMask);
            s.SerializeValue(ref ManifestCreditedMask);
            if (s.IsReader)
            {
                PenArrivals.Clear();
                releasedDocks.Clear();
            }
            for (int i = 0; i < PenArrivals.Capacity; i++)
            {
                if ((Released & (1 << i)) == 0) continue;
                double arrival = PenArrival(i);
                s.SerializeValue(ref arrival);
                if (s.IsReader) SetPenArrival(i, arrival);
                byte dock = (byte)(ReleasedDock(i) + 1);
                s.SerializeValue(ref dock);
                if (s.IsReader && dock > 0) SetReleasedDock(i, dock - 1);
            }
            s.SerializeValue(ref ReturningDelivery);
            s.SerializeValue(ref ReturnStarted);
            s.SerializeValue(ref Motion);
            s.SerializeValue(ref DedicatedIntake);
            s.SerializeValue(ref From);
            s.SerializeValue(ref EntryRailSpeed);
            s.SerializeValue(ref InspectorPoint);
            s.SerializeValue(ref InspectorId);
            s.SerializeValue(ref Started);
            s.SerializeValue(ref Ends);
            s.SerializeValue(ref InspectedAt);
            s.SerializeValue(ref BarChallengeAt);
        }

        public bool Equals(CargoSnapshot o) => Generation == o.Generation && Index == o.Index && End == o.End &&
            Dock == o.Dock && Species == o.Species && Pen == o.Pen && Released == o.Released && SamePenArrivals(o) &&
            SameReleasedDocks(o) && ManifestFields == o.ManifestFields && ManifestStage == o.ManifestStage &&
            ManifestHolder == o.ManifestHolder &&
            ManifestOutcomeMask == o.ManifestOutcomeMask && ManifestPassMask == o.ManifestPassMask &&
            ManifestCreditedMask == o.ManifestCreditedMask &&
            ReturningDelivery == o.ReturningDelivery && ReturnStarted.Equals(o.ReturnStarted) &&
            Motion == o.Motion && DedicatedIntake == o.DedicatedIntake && From.Equals(o.From) && EntryRailSpeed.Equals(o.EntryRailSpeed) && InspectorPoint.Equals(o.InspectorPoint) && InspectorId == o.InspectorId && Started.Equals(o.Started) && Ends.Equals(o.Ends) && InspectedAt.Equals(o.InspectedAt) && BarChallengeAt.Equals(o.BarChallengeAt);
    }

    public sealed partial class ConveyorSorting : MonoBehaviour
    {
        [SerializeField] private ConveyorAnimal[] animals;
        [SerializeField] private Transform platform;
        [SerializeField] private Transform[] docks;
        [SerializeField] private Transform[] releasePoints;
        [SerializeField] private Transform[] gates;
        [SerializeField] private Transform cargoSeat;
        [SerializeField] private Transform cargoShutter;
        [SerializeField] private Transform inspectionShutter;
        [SerializeField] private Transform inspectionBars;
        private Vector3 shutterClosed, inspectionClosed, barsRest;
        private ConveyorCreaturePresentation[] creatures;
        private ConveyorPlayerInteraction inspector;
        [SerializeField] private LowerShiftEvents shiftEvents;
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
        internal event Action<int, bool> ManifestReleased;
        public CargoSnapshot Snapshot => state;
        public int Index => state.Index;
        public bool SplitStations => splitStations;
        public int Count => animals?.Length ?? 0;
        public bool Active => state.Motion is CargoMotion.Docked or CargoMotion.Moving or CargoMotion.Unloading or CargoMotion.Feeding;
        internal GameObject AnimalVisual(int slot) => slot >= 0 && slot < Count ? animals[slot].visual : null;
        internal Vector3 IntakePosition => inspectionStop ? inspectionStop.position :
            docks != null && docks.Length > 0 && docks[0] ? docks[0].position : transform.position;
        internal bool WithinIntakeCell(Vector3 world)
        {
            var rotation = inspectionStop ? inspectionStop.rotation : platform.rotation;
            var p = Quaternion.Inverse(rotation) * (world - IntakePosition);
            return p.x > -ConveyorCreaturePresentation.InspectionBarsDepth && p.x < ConveyorCreaturePresentation.BlindWallDepth &&
                Mathf.Abs(p.z) < 1.44f && p.y > .04f && p.y < 2.30f;
        }
        public int Dock => state.Dock;
        private int FirstStop => inspectionStop ? -1 : 0;
        public float StopFraction(float address) => Mathf.InverseLerp(FirstStop, (docks?.Length ?? 1) - 1, address);
        public bool Docked => state.Motion == CargoMotion.Docked && platform && DockPoint &&
            Vector3.Distance(platform.position, DockPoint.position) < .05f;
        public string Features => Active ? animals[Index].features : "No cargo";
        public string AnimalName => Active ? animals[Index].name : "No cargo";
        public int ExpectedPen => Active ? animals[Index].pen : -1;
        internal string ManifestSpeciesName
        {
            get
            {
                if (!Active) return string.Empty;
                string species = animals[state.Species].name;
                string russian = species switch
                {
                    "Owlbear" => "Совомедведь", "Cockatrice" => "Кокатрис", "Rust monster" => "Ржавник",
                    "Blink dog" => "Мерцающий пёс", "Basilisk" => "Василиск", "Sheep" => "Овца", _ => species,
                };
                return DarkFantasy.UI.UiLanguage.Text(russian, species);
            }
        }

        public string Manifest => Active
            ? DarkFantasy.UI.UiLanguage.Text($"Вид: {ManifestSpeciesName}\nЗагон: {state.Pen + 1}",
                $"Species: {ManifestSpeciesName}\nPen: {state.Pen + 1}")
            : DarkFantasy.UI.UiLanguage.Text("Нет груза", "No cargo");
        private Transform DockPoint => Dock == -1 ? inspectionStop : At(docks, Dock);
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

        private void Awake()
        {
            CacheGeometry();
            state.Dock = FirstStop;
            state.DedicatedIntake = inspectionStop;
        }
        private void CacheGeometry()
        {
            if (platform) trackRotation = platform.rotation;
            if (carriageBody)
            {
                bodyRest = carriageBody.localPosition;
                bodyRotation = carriageBody.localRotation;
            }
            if (cargoShutter) shutterClosed = cargoShutter.localPosition;
            if (inspectionShutter) inspectionClosed = inspectionShutter.localPosition;
            if (inspectionBars) barsRest = inspectionBars.localPosition;
            creatures = new ConveyorCreaturePresentation[Count];
            gateRest = new Quaternion[gates?.Length ?? 0];
            for (int i = 0; i < gateRest.Length; i++) if (gates[i]) gateRest[i] = gates[i].localRotation;
            animators = new Animator[Count];
            poses = new int[Count];
            var choices = new System.Collections.Generic.List<int>();
            for (int i = 0; i < Count; i++)
            {
                if (animals[i].visual)
                {
                    animators[i] = animals[i].visual.GetComponentInChildren<Animator>(true);
                    creatures[i] = animals[i].visual.GetComponent<ConveyorCreaturePresentation>();
                }
                int slot = i;
                if (!choices.Exists(other => animals[other].name == animals[slot].name)) choices.Add(i);
            }
            speciesChoices = choices.ToArray();
        }

        public void StartBatch(int start = 0, int exclusiveEnd = 5)
        {
            if (!Authority || Active || state.Motion == CargoMotion.Departing || start < 0 || start >= Count) return;
            state.End = Mathf.Min(exclusiveEnd, Count);
            state.Index = start - 1;
            Advance(Clock);
        }

        private void Advance(double now)
        {
            state.InspectedAt = 0;
            state.BarChallengeAt = 0;
            state.Index++;
            state.Generation++;
            state.Species = state.Pen = 0;
            state.ManifestStage = PaperManifestStage.Draft;
            state.ManifestFields = PaperManifestFields.None;
            state.ManifestHolder = 0;
            state.DedicatedIntake = inspectionStop;
            if (Index < state.End)
            {
                state.From = incomingStart ? incomingStart.position : platform.position;
                state.EntryRailSpeed = 0;
                state.Dock = FirstStop;
                state.Started = now;
                state.Ends = now + TravelSeconds(state.From, DockPoint.position);
                state.Motion = state.Ends > now + .01 ? CargoMotion.Feeding : CargoMotion.Docked;
            }
            else state.Motion = CargoMotion.Empty;
            if (!Active) Completed?.Invoke();
            ApplyPresentation(now);
        }

        internal bool HasDockInDirection(int direction) => docks != null && Dock + direction >= FirstStop && Dock + direction < docks.Length;

        private const double InspectionTravel = .32;
        private const double UnloadDoorTravel = .45;

        private double SealedForTravel(double now)
        {
            if (!state.DedicatedIntake) return now;
            if (state.Motion == CargoMotion.Moving) return Math.Max(now, state.Started);
            if (!state.AtInspection || state.InspectedAt <= 0) return now;
            float opened = Fraction(now, state.InspectedAt, state.InspectedAt + InspectionTravel);
            return now + opened * InspectionTravel;
        }

        public void MoveDock(int direction)
        {
            if (!Authority || state.Motion is not (CargoMotion.Moving or CargoMotion.Docked)) return;
            int next = Mathf.Clamp(Dock + direction, FirstStop, docks.Length - 1);
            if (next == Dock) return;
            double now = Clock;
            double sealedAt = SealedForTravel(now);
            Vector3 velocity = CurrentRailVelocity(now);
            state.From = PlatformAt(now);
            state.Dock = next;
            Vector3 toTarget = DockPoint.position - state.From;
            state.EntryRailSpeed = toTarget.sqrMagnitude < .0001f ? -velocity.magnitude :
                Vector3.Dot(velocity, toTarget.normalized);
            state.InspectedAt = 0;
            state.BarChallengeAt = 0;
            state.Started = sealedAt;
            state.Ends = sealedAt + TravelSeconds(state.From, DockPoint.position);
            state.Motion = state.Ends > now ? CargoMotion.Moving : CargoMotion.Docked;
            ApplyPresentation(now);
        }

        internal bool InspectionCreatureExposed =>
            state.DedicatedIntake && Docked && state.AtInspection && cargoSeat && Index >= 0 && Index < Count &&
            state.InspectedAt > 0 && Clock >= state.InspectedAt + InspectionTravel &&
            !(shiftEvents && shiftEvents.TryGetIncident(out var incident, out _) && incident == ShiftIncident.Dog);

        internal bool TryProvokeInspectionCreature(Vector3 hitPoint)
        {
            if (!Authority || !InspectionCreatureExposed) return false;
            double now = Clock;
            if (state.BarChallengeAt > 0 && now - state.BarChallengeAt < ConveyorCreaturePresentation.BarChallengeSeconds)
                return false;
            // The projectile has a physical contact. Also require it to have happened in the occupied
            // cage rather than at a presentation root just before a simultaneous station change.
            Vector3 local = cargoSeat.InverseTransformPoint(hitPoint);
            if (Mathf.Abs(local.x) > 1.49f || Mathf.Abs(local.z) > 1.49f || local.y < -.08f || local.y > 2.2f)
                return false;
            state.BarChallengeAt = Math.Max(.000001, now);
            return true;
        }

        public bool MarkInspected(ConveyorPlayerInteraction actor = null)
        {
            if (!Authority || !Docked || !state.AtInspection || state.InspectedAt > 0) return false;
            state.InspectedAt = Math.Max(.000001, Clock);
            inspector = actor;
            state.InspectorId = actor && actor.TryGetComponent<NetworkObject>(out var owner) && owner.IsSpawned
                ? owner.OwnerClientId : ulong.MaxValue;
            state.InspectorPoint = actor ? EyePosition(actor) : cargoSeat ? cargoSeat.position + cargoSeat.rotation * (CageWindowFacing() * Vector3.forward * 2f + Vector3.up) : transform.position;
            return true;
        }

        private static Vector3 EyePosition(ConveyorPlayerInteraction actor) =>
            actor.ViewCamera ? actor.ViewCamera.transform.position : actor.transform.position + Vector3.up * 1.5f;

        private Vector3 InspectorPosition()
        {
            if (state.InspectorId != ulong.MaxValue && NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                if (!inspector || !inspector.TryGetComponent<NetworkObject>(out var current) || !current.IsSpawned ||
                    current.OwnerClientId != state.InspectorId)
                {
                    inspector = null;
                    foreach (var peer in DarkFantasy.Net.NetPlayer.All)
                        if (peer && peer.IsSpawned && peer.OwnerClientId == state.InspectorId)
                        { inspector = peer.GetComponent<ConveyorPlayerInteraction>(); break; }
                }
            }
            return inspector ? EyePosition(inspector) : state.InspectorPoint;
        }

        public float CarriageAddress
        {
            get
            {
                if (!platform || docks == null || docks.Length < 2 || !docks[0] || !docks[^1]) return Dock;
                Vector3 first = inspectionStop ? inspectionStop.position : docks[0].position;
                Vector3 track = docks[^1].position - first;
                if (track.sqrMagnitude < .001f) return Dock;
                return Mathf.Lerp(FirstStop, docks.Length - 1, Vector3.Dot(platform.position - first, track) / track.sqrMagnitude);
            }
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
            var readiness = CheckUnload(generation, species, pen);
            if (readiness != ManifestResult.Accepted) return readiness;
            if (animals[Index].name != animals[species].name) return ManifestResult.WrongSpecies;
            if (ExpectedPen != pen) return ManifestResult.WrongPen;
            if (Dock != pen) return ManifestResult.WrongDock;
            BeginUnload();
            return ManifestResult.Accepted;
        }

        internal ManifestResult EditPaperManifest(PaperManifestFields field, int direction, int species, int pen, PaperManifestFields observedFields)
        {
            if (state.ManifestStage != PaperManifestStage.Draft) return ManifestResult.PaperOwned;
            if (direction is not (-1 or 1)) return ManifestResult.Stale;
            bool filled = (state.ManifestFields & field) != 0;
            if (filled != ((observedFields & field) != 0)) return ManifestResult.Stale;
            if (field == PaperManifestFields.Species && state.Species == species)
            {
                if (filled) Species(direction);
                else state.Species = direction > 0 ? speciesChoices[0] : speciesChoices[^1];
            }
            else if (field == PaperManifestFields.Pen && state.Pen == pen)
            {
                if (filled) Pen(direction);
                else state.Pen = direction > 0 ? 0 : docks.Length - 1;
            }
            else return ManifestResult.Stale;
            state.ManifestFields |= field;
            return ManifestResult.Accepted;
        }

        internal ManifestResult StampPaperManifest(ulong signer, int species, int pen, bool canReclaim)
        {
            if (state.ManifestStage == PaperManifestStage.Accepted) return ManifestResult.Busy;
            if (state.ManifestStage == PaperManifestStage.Stamped && !canReclaim) return ManifestResult.PaperOwned;
            if (state.ManifestFields != PaperManifestFields.Complete) return ManifestResult.FieldsMissing;
            if (state.Species != species || state.Pen != pen) return ManifestResult.Stale;
            state.ManifestHolder = signer;
            state.ManifestStage = PaperManifestStage.Stamped;
            return ManifestResult.Accepted;
        }

        internal ManifestResult HandOffPaperManifest(int generation, int species, int pen, int observedDock, ulong signer)
        {
            if (state.ManifestStage != PaperManifestStage.Stamped) return ManifestResult.PaperUnstamped;
            if (state.ManifestHolder != signer) return ManifestResult.PaperOwned;
            if (observedDock != Dock) return ManifestResult.Stale;
            var readiness = CheckUnload(generation, species, pen);
            if (readiness != ManifestResult.Accepted) return readiness;
            if (Dock < 0) return ManifestResult.IntakeOnly;
            state.ManifestStage = PaperManifestStage.Accepted;
            BeginUnload();
            return ManifestResult.Accepted;
        }

        private ManifestResult CheckUnload(int generation, int species, int pen)
        {
            if (!Authority || generation != state.Generation || species != state.Species || pen != state.Pen) return ManifestResult.Stale;
            if (state.Motion == CargoMotion.Departing) return ManifestResult.Departing;
            if (!Active) return ManifestResult.Inactive;
            if (state.Motion == CargoMotion.Feeding) return ManifestResult.Feeding;
            if (state.Motion == CargoMotion.Unloading) return ManifestResult.Busy;
            if (!Docked) return ManifestResult.Moving;
            return Index == 7 ? ManifestResult.ServiceLatch : ManifestResult.Accepted;
        }

        private void BeginUnload()
        {
            double now = Clock;
            state.Motion = CargoMotion.Unloading;
            state.Started = now;
            var seat = CagedDeparture(Index, now).position;
            var threshold = Threshold(Dock);
            var landing = PenSlot(Index, out var overflow);
            float path = Vector3.Distance(seat, threshold) + Vector3.Distance(threshold, landing.TransformPoint(overflow));
            // Legacy one-point fixtures have no corridor. Real docks hold the gate throughout the walk.
            float pace = creatures[Index] ? creatures[Index].PreferredWalkSpeed : animalWalkSpeed;
            state.Ends = now + (At(penThresholds, Dock) ? ConveyorCreaturePresentation.ReleaseReadySeconds +
                path / Mathf.Max(.1f, pace) : 0);
            Tick(now);
        }

        internal void MarkManifestCredited(int delivery) => state.ManifestCreditedMask |= 1 << delivery;

        private int PenFor(int delivery)
        {
            int historical = state.ReleasedDock(delivery);
            if (historical >= 0) return historical;
            if (delivery == Index && state.ManifestStage == PaperManifestStage.Accepted && state.Motion == CargoMotion.Unloading)
                return Dock;
            return animals[delivery].pen;
        }

        public bool Submit() => TrySubmit(state.Generation, state.Species, state.Pen) == ManifestResult.Accepted;

        public GameObject TakeCurrent()
        {
            if (!Authority || !Docked) return null;
            var visual = animals[Index].visual;
            if (!visual) return null;
            visual.transform.SetParent(null, true);
            state.Started = SealedForTravel(Clock);
            state.Motion = CargoMotion.Carried;
            state.From = platform.position;
            state.Ends = emptyExit ? state.Started + ExitSeconds(state.From) : state.Started;
            state.Generation++;
            return visual;
        }

        private Vector3 PlatformAt(double now) => FreightPose(now).position;
        private static float Fraction(double now, double start, double end) =>
            end <= start ? 1 : Mathf.Clamp01((float)((now - start) / (end - start)));
        private Vector3 SeatPosition() => cargoSeat ? cargoSeat.position : platform.TransformPoint(Vector3.up * .3f);
        private Vector3 Threshold(int pen) => At(penThresholds, pen) ? penThresholds[pen].position : releasePoints[pen].position;

        private Transform PenSlot(int delivery, out Vector3 overflow)
        {
            int pen = PenFor(delivery);
            int occupants = 0;
            for (int i = 0; i < delivery; i++)
                if ((state.Released & (1 << i)) != 0 && PenFor(i) == pen) occupants++;
            overflow = Vector3.zero;
            if (occupants == 1 && At(secondPenSlots, pen)) return secondPenSlots[pen];
            if (occupants >= 2 && state.DedicatedIntake)
            {
                // Several misrouted animals can occupy one pen. Stagger extra landings along both sides of the aisle.
                int bay = occupants - 2;
                overflow = new Vector3((bay % 3 - 1) * .86f, 0, bay < 3 ? 1.77f : -1.82f);
            }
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
                    state.SetPenArrival(Index, state.Ends);
                    if (state.ManifestStage == PaperManifestStage.Accepted)
                    {
                        state.SetReleasedDock(Index, Dock);
                        int delivery = 1 << Index;
                        bool passed = animals[Index].name == animals[state.Species].name &&
                            ExpectedPen == state.Pen && Dock == state.Pen;
                        state.ManifestOutcomeMask |= delivery;
                        if (passed) state.ManifestPassMask |= delivery;
                        ManifestReleased?.Invoke(Index, passed);
                    }
                    if (emptyExit)
                    {
                        state.Motion = CargoMotion.Departing;
                        state.From = DockPoint.position;
                        state.Started = state.Ends + UnloadDoorTravel;
                        state.Ends = state.Started + ExitSeconds(state.From);
                        state.InspectedAt = 0;
                        state.BarChallengeAt = 0;
                    }
                    else Advance(now);
                }
                else if (state.Motion == CargoMotion.Departing)
                {
                    state.ReturningDelivery = Index + 1;
                    state.ReturnStarted = state.Ends;
                    Advance(state.Ends);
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
            if (platform && DockPoint)
            {
                var pose = FreightPose(now);
                platform.SetPositionAndRotation(pose.position, pose.rotation);
            }
            SelectCarriageBody(now);
            float open = state.Motion switch
            {
                CargoMotion.Unloading => Fraction(now, state.Started, state.Started + UnloadDoorTravel),
                CargoMotion.Departing => Mathf.Clamp01((float)((state.Started - now) / UnloadDoorTravel)),
                _ => 0
            };
            bool second = carriageBody && (Index & 1) == 1;
            var inspection = ActiveInspectionShutter;
            var door = second ? secondDoor : cargoShutter;
            if (inspection)
            {
                float inspectOpen = state.Motion switch
                {
                    CargoMotion.Docked when state.AtInspection && state.InspectedAt > 0 =>
                        Fraction(now, state.InspectedAt, state.InspectedAt + InspectionTravel),
                    CargoMotion.Moving or CargoMotion.Carried when state.DedicatedIntake =>
                        Mathf.Clamp01((float)((state.Started - now) / InspectionTravel)),
                    _ => 0
                };
                inspection.localPosition = inspectionClosed + Vector3.up * (2.34f * inspectOpen);
                bool visible = inspectOpen < 1;
                if (inspection.gameObject.activeSelf != visible) inspection.gameObject.SetActive(visible);
            }
            if (door) door.localPosition = shutterClosed + Vector3.up * (2.18f * open);
            for (int i = 0; i < gateRest.Length; i++)
            {
                if (!gates[i]) continue;
                gates[i].localRotation = gateRest[i] * Quaternion.Euler(0, i == Dock ? 85 * open : 0, 0);
            }
            if (inspectionBars)
            {
                float age = state.BarChallengeAt > 0 ? (float)(now - state.BarChallengeAt) : -1f;
                float ring = BarVibration(age - ConveyorCreaturePresentation.FirstBarImpact);
                if (ConveyorCreaturePresentation.StrikesTwice(Index))
                    ring += BarVibration(age - ConveyorCreaturePresentation.SecondBarImpact);
                if (shiftEvents && shiftEvents.TryGetIncident(out var incident, out float incidentAge) && incident == ShiftIncident.Dog)
                    ring += 1.5f * BarVibration(incidentAge - shiftEvents.ApparitionAt - LowerShiftEvents.RevealImpact);
                inspectionBars.localPosition = barsRest + Vector3.right * ring;
            }
            for (int i = 0; i < Count; i++) PresentAnimal(i, now);
        }

        private static float BarVibration(float age)
        {
            if (age < 0 || age > .28f) return 0;
            return Mathf.Sin(age * 78f) * .012f * Mathf.Exp(-age * 16f);
        }

        private void PresentAnimal(int i, double now)
        {
            var go = animals[i].visual;
            if (!go) return;
            if (state.Motion == CargoMotion.Carried && i == Index)
            {
                Pose(i, CargoCreaturePose.Carried, now - state.Started);
                return;
            }
            bool inPen = (state.Released & (1 << i)) != 0;
            bool visible = inPen || (Active && i == Index && (state.DedicatedIntake || state.Motion != CargoMotion.Feeding));
            if (go.activeSelf != visible) go.SetActive(visible);
            if (!visible) return;
            var root = go.transform;
            if (!inPen && state.Motion != CargoMotion.Unloading)
            {
                var parent = cargoSeat ? cargoSeat : platform;
                if (root.parent != parent) root.SetParent(parent, true);
                CargoCreaturePose? cue = null;
                float cueAge = 0f;
                Vector3? inspectorEye = null;
                if (state.Motion == CargoMotion.Docked && state.AtInspection && state.InspectedAt > 0)
                {
                    cueAge = Mathf.Max(0f, (float)(now - state.InspectedAt));
                    cue = i == 2 ? CargoCreaturePose.InspectionReply : CargoCreaturePose.Inspect;
                    inspectorEye = InspectorPosition();
                    if (shiftEvents && shiftEvents.TryGetIncident(out var incident, out float age) &&
                        incident == ShiftIncident.Dog && age >= shiftEvents.ApparitionAt)
                    {
                        cue = CargoCreaturePose.NightReveal;
                        cueAge = age - shiftEvents.ApparitionAt;
                    }
                }
                if (cargoSeat && creatures[i])
                    creatures[i].PresentInCage(now, i, CageWindowFacing(), Vector3.zero,
                        cue, cueAge, inspectorEye, state.Generation,
                        state.BarChallengeAt > 0 ? (float)(now - state.BarChallengeAt) : float.PositiveInfinity);
                else
                {
                    // Legacy scenes have a platform but no authored cage volume.
                    root.SetLocalPositionAndRotation(cargoSeat ? Vector3.zero : Vector3.up * .3f,
                        cargoSeat ? CageWindowFacing() : Quaternion.identity);
                    double cycle = (now + i * 1.73) % 7;
                    if (cue.HasValue && (cueAge <= ConveyorCreaturePresentation.InspectionSeconds || i == 7))
                        Pose(i, cue.Value, cueAge, 0, inspectorEye);
                    else Pose(i, cycle < 1.6 ? CargoCreaturePose.CagedVariation : CargoCreaturePose.CagedIdle,
                        cycle < 1.6 ? cycle : cycle - 1.6);
                }
                return;
            }
            if (root.parent != transform) root.SetParent(transform, true);
            var slot = PenSlot(i, out var overflow);
            var landing = slot.TransformPoint(overflow);
            if (inPen)
            {
                int assignedPen = PenFor(i);
                if (creatures[i] && i < 7 && At(penThresholds, assignedPen))
                    creatures[i].PresentInPen(i, state.PenAge(i, now), slot, Threshold(assignedPen), overflow);
                else
                {
                    root.SetPositionAndRotation(landing, slot.rotation);
                    Pose(i, CargoCreaturePose.PenIdle, state.PenAge(i, now));
                }
                return;
            }
            var departure = CagedDeparture(i, state.Started);
            var from = departure.position;
            var middle = Threshold(Dock);
            float first = Vector3.Distance(from, middle);
            float second = Vector3.Distance(middle, landing);
            double walkStart = state.Started + ConveyorCreaturePresentation.ReleaseReadySeconds;
            float t = Fraction(now, walkStart, state.Ends);
            float distance = (first + second) * t;
            Vector3 a = distance < first ? from : middle;
            Vector3 b = distance < first ? middle : landing;
            root.position = Vector3.MoveTowards(a, b, distance < first ? distance : distance - first);
            Vector3 heading = Vector3.ProjectOnPlane(b - a, Vector3.up);
            if (heading.sqrMagnitude > .001f)
            {
                float turn = Mathf.SmoothStep(0, 1, Fraction(now, state.Started, walkStart));
                root.rotation = Quaternion.Slerp(departure.rotation, Quaternion.LookRotation(heading), turn);
            }
            if (now < walkStart) Pose(i, CargoCreaturePose.ReleaseReady, now - state.Started);
            else Pose(i, CargoCreaturePose.Walk, now - walkStart, (first + second) / Mathf.Max(.01f, (float)(state.Ends - walkStart)));
        }

        private Quaternion CageWindowFacing()
        {
            // The exit gate and the viewing grille occupy different sides of the carriage.
            var window = ActiveInspectionShutter;
            var direction = window ? cargoSeat.InverseTransformPoint(window.position) : Vector3.left;
            direction.y = 0;
            return Quaternion.LookRotation(direction.sqrMagnitude > .001f ? direction : Vector3.left);
        }

        private UnityEngine.Pose CagedDeparture(int index, double now)
        {
            if (!cargoSeat || !creatures[index]) return new UnityEngine.Pose(SeatPosition(), platform.rotation);
            var local = creatures[index].SampleCagePose(now, index, CageWindowFacing(), Vector3.zero);
            return new UnityEngine.Pose(cargoSeat.TransformPoint(local.position), cargoSeat.rotation * local.rotation);
        }

        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Variation = Animator.StringToHash("Base Layer.IdleVariation");
        private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
        private static readonly int Turn = Animator.StringToHash("Base Layer.Turn");
        private void Pose(int index, CargoCreaturePose pose, double age, float pace = 0, Vector3? look = null)
        {
            if (creatures[index])
            {
                creatures[index].Present(pose, Mathf.Max(0, (float)age), pace, look, state.Generation);
                return;
            }
            // Existing callers can still configure an unmodified legacy prefab.
            Animate(index, pose switch
            {
                CargoCreaturePose.Walk => Walk, CargoCreaturePose.Turn => Turn,
                CargoCreaturePose.CagedVariation or CargoCreaturePose.PenVariation => Variation, _ => Idle
            });
        }
        private void Animate(int i, int pose)
        {
            var animator = animators[i];
            if (!animator || !animator.runtimeAnimatorController || poses[i] == pose) return;
            poses[i] = pose;
            if (animator.HasState(0, pose)) animator.CrossFadeInFixedTime(pose, .12f, 0);
        }

        public sealed class Checkpoint { internal CargoSnapshot State; internal double CapturedAt; }
        public Checkpoint CaptureCheckpoint() => new() { State = state, CapturedAt = Clock };
        public void RestoreCheckpoint(Checkpoint checkpoint)
        {
            if (checkpoint == null) throw new ArgumentNullException(nameof(checkpoint));
            int generation = state.Generation + 1;
            state = checkpoint.State;
            state.Generation = generation;
            state.InspectedAt = 0;
            state.BarChallengeAt = 0;
            double paused = Clock - checkpoint.CapturedAt;
            if (state.ReturningDelivery > 0) state.ReturnStarted += paused;
            for (int i = 0; i < state.PenArrivals.Length; i++)
                if ((state.Released & (1 << i)) != 0) state.PenArrivals[i] += paused;
            if (state.DedicatedIntake || state.Motion is CargoMotion.Departing or CargoMotion.Carried)
            {
                state.Started += paused;
                state.Ends += paused;
            }
            else if (state.Motion is CargoMotion.Moving or CargoMotion.Unloading or CargoMotion.Feeding)
                state.Motion = CargoMotion.Docked;
            ApplyPresentation(Clock);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void PrepareTargetPreview()
        {
            bool dedicated = inspectionStop && incomingStart;
            if (!dedicated)
                state = new CargoSnapshot { Index = 7, End = 8, Dock = 1, Motion = CargoMotion.Docked,
                    Generation = state.Generation + 1 };
            state.Released = (1 << 7) - 1;
            double now = Clock;
            for (int i = 0; i < 7; i++) state.SetPenArrival(i, now - (7 - i) * 4.3);
            if (dedicated) StartBatch(7, 8);
            else ApplyPresentation(now);
        }
#endif
    }
}
