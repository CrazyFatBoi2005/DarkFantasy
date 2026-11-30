using System;
using Unity.Netcode;

namespace DarkFantasy.FranksConveyor
{
    public enum LowerShiftCue : byte
    {
        Welcome, Inspect, Catalogue, Route, Stamp, Accepted, NightInspect, Rest, Latch,
        RustBrush, RustTap, Reflection, Apparition, Stop, Incoming, LastFreight, Handoff
    }

    [Flags] public enum ShiftIncident : byte { None = 0, Rust = 1, Dog = 2 }

    public struct LowerShiftStory : INetworkSerializable, IEquatable<LowerShiftStory>
    {
        public bool Inspected, ReadBook, Edited;
        public ShiftIncident Seen, Active;
        public int Generation, SpokenLines;
        public ulong Inspector;
        public double Started;
        // A zero spread denotes the closed cover. The previous spread and server time also describe the moving leaf to late peers.
        public byte GuideFrom, GuideSpread;
        public double GuideTurnAt;
        public const int GuideSpecies = 5;
        public const float GuideTurnSeconds = .52f;

        public bool CanTurnGuide(int direction, double now)
        {
            if (GuideFrom != GuideSpread && now < GuideTurnAt + GuideTurnSeconds) return false;
            return direction switch
            {
                0 => GuideSpread == 0,
                -1 => GuideSpread > 0,
                1 => GuideSpread > 0 && GuideSpread < GuideSpecies,
                _ => false
            };
        }

        public void TurnGuide(int direction, double now)
        {
            GuideFrom = GuideSpread;
            GuideSpread = (byte)(direction == 0 ? 1 : GuideSpread + direction);
            GuideTurnAt = now;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Inspected);
            s.SerializeValue(ref ReadBook);
            s.SerializeValue(ref Edited);
            s.SerializeValue(ref Seen);
            s.SerializeValue(ref Active);
            s.SerializeValue(ref Generation);
            s.SerializeValue(ref SpokenLines);
            s.SerializeValue(ref Inspector);
            s.SerializeValue(ref Started);
            s.SerializeValue(ref GuideFrom);
            s.SerializeValue(ref GuideSpread);
            s.SerializeValue(ref GuideTurnAt);
        }

        public bool Equals(LowerShiftStory s) => Inspected == s.Inspected && ReadBook == s.ReadBook &&
            Edited == s.Edited && Seen == s.Seen && Active == s.Active && Generation == s.Generation &&
            Inspector == s.Inspector && SpokenLines == s.SpokenLines && Started.Equals(s.Started) &&
            GuideFrom == s.GuideFrom && GuideSpread == s.GuideSpread && GuideTurnAt.Equals(s.GuideTurnAt);

        public bool Inspect(ConveyorPhase phase, CargoSnapshot cargo, ulong inspector, double now)
        {
            if (!cargo.AtInspection || cargo.Motion != CargoMotion.Docked || cargo.InspectedAt <= 0) return false;
            if (phase == ConveyorPhase.DayDelivery && cargo.Index == 0) Inspected = true;
            var incident = phase == ConveyorPhase.DayDelivery && cargo.Index == 2 && (cargo.Released & 1) != 0 ? ShiftIncident.Rust :
                phase == ConveyorPhase.NightDelivery && cargo.Index == 6 ? ShiftIncident.Dog : ShiftIncident.None;
            if (incident == ShiftIncident.None || (Seen & incident) != 0) return false;
            Seen |= incident;
            Active = incident;
            Generation = cargo.Generation;
            Inspector = inspector;
            Started = now;
            return true;
        }

        public LowerShiftCue Instruction(ConveyorPhase phase, CargoSnapshot cargo, int expectedPen, bool paperManifest = false)
        {
            if (phase == ConveyorPhase.Arrival) return LowerShiftCue.Welcome;
            if (phase == ConveyorPhase.Rest) return LowerShiftCue.Rest;
            if (cargo.Motion == CargoMotion.Feeding) return LowerShiftCue.Incoming;
            if (phase == ConveyorPhase.NightDelivery && cargo.Index == 7)
                return cargo.AtInspection && cargo.Motion == CargoMotion.Docked && cargo.InspectedAt > 0 ? LowerShiftCue.Latch : LowerShiftCue.NightInspect;
            if (cargo.Motion is CargoMotion.Unloading or CargoMotion.Departing)
                return cargo.End > 0 && cargo.Index + 1 == cargo.End ? LowerShiftCue.LastFreight : LowerShiftCue.Accepted;
            if (cargo.Index == 0)
            {
                if (!Inspected) return LowerShiftCue.Inspect;
                if (!ReadBook && !Edited) return LowerShiftCue.Catalogue;
            }
            if (paperManifest)
            {
                if (cargo.ManifestStage == PaperManifestStage.Draft) return LowerShiftCue.Stamp;
                return cargo.Dock != cargo.Pen || cargo.Motion == CargoMotion.Moving ? LowerShiftCue.Route : LowerShiftCue.Handoff;
            }
            if (cargo.Dock != expectedPen || cargo.Motion == CargoMotion.Moving) return LowerShiftCue.Route;
            return LowerShiftCue.Stamp;
        }

        public bool CanFocus(ulong localPeer, int observedGeneration, double now, float revealAt, float hold)
        {
            double age = now - Started;
            return Active == ShiftIncident.Dog && Generation == observedGeneration && Inspector == localPeer &&
                age >= revealAt && age < revealAt + hold;
        }

        public void Rewind(LowerShiftStory saved)
        {
            // A participant who has already experienced the scare should not be startled again on recovery.
            var watched = Seen;
            int spoken = SpokenLines;
            this = saved;
            GuideFrom = GuideSpread;
            Seen |= watched;
            SpokenLines |= spoken;
            Active = ShiftIncident.None;
        }
    }
}
