using System;
using Unity.Netcode;

namespace DarkFantasy.Equipment
{
    [Serializable]
    public struct EquipmentSnapshot : INetworkSerializable, IEquatable<EquipmentSnapshot>
    {
        public const byte CurrentVersion = EquipmentRules.SnapshotVersion;
        public byte Version;
        public uint CatalogHash, Revision;
        public ushort ClassId, Head, Torso, LeftHand, RightHand, LeftFoot, RightFoot, Waist, Shoulders, Neck, LeftForearm, RightForearm;
        public ushort Bracers, Pants, Amulet;
        public ulong Owned;
        public bool Owns(ushort id) => id > 0 && id <= 64 && (Owned & (1UL << (id - 1))) != 0;
        public ushort Get(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Head: return Head; case EquipmentSlot.Torso: return Torso;
                case EquipmentSlot.LeftHand: return LeftHand; case EquipmentSlot.RightHand: return RightHand;
                case EquipmentSlot.LeftFoot: return LeftFoot; case EquipmentSlot.RightFoot: return RightFoot;
                case EquipmentSlot.Waist: return Waist;
                case EquipmentSlot.Shoulders: return Shoulders; case EquipmentSlot.Neck: return Neck;
                case EquipmentSlot.LeftForearm: return LeftForearm; case EquipmentSlot.RightForearm: return RightForearm;
                case EquipmentSlot.Bracers: return Bracers; case EquipmentSlot.Pants: return Pants; case EquipmentSlot.Amulet: return Amulet;
                default: throw new ArgumentOutOfRangeException(nameof(slot));
            }
        }
        public void Set(EquipmentSlot slot, ushort id)
        {
            switch (slot)
            {
                case EquipmentSlot.Head: Head = id; break; case EquipmentSlot.Torso: Torso = id; break;
                case EquipmentSlot.LeftHand: LeftHand = id; break; case EquipmentSlot.RightHand: RightHand = id; break;
                case EquipmentSlot.LeftFoot: LeftFoot = id; break; case EquipmentSlot.RightFoot: RightFoot = id; break;
                case EquipmentSlot.Waist: Waist = id; break;
                case EquipmentSlot.Shoulders: Shoulders = id; break; case EquipmentSlot.Neck: Neck = id; break;
                case EquipmentSlot.LeftForearm: LeftForearm = id; break; case EquipmentSlot.RightForearm: RightForearm = id; break;
                case EquipmentSlot.Bracers: Bracers = id; break; case EquipmentSlot.Pants: Pants = id; break; case EquipmentSlot.Amulet: Amulet = id; break;
                default: throw new ArgumentOutOfRangeException(nameof(slot));
            }
        }
        public bool Validate(EquipmentCatalog catalog)
        {
            if (catalog == null || !catalog.EnsureReady() || Version < 1 || Version > CurrentVersion || CatalogHash != catalog.Fingerprint ||
                (Owned & ~catalog.KnownMask) != 0 || (ClassId != 0 && catalog.Class(ClassId) == null)) return false;
            if (Version == 1 && (Shoulders != 0 || Neck != 0 || LeftForearm != 0 || RightForearm != 0)) return false;
            if (Version < 3 && (Bracers != 0 || Pants != 0 || Amulet != 0)) return false;
            for (int i = 0; i < EquipmentRules.SlotCount; i++)
            {
                ushort id = Get((EquipmentSlot)i);
                if (id == 0) continue;
                var item = catalog.Item(id);
                if (!Owns(id) || item == null || item.Slot != (EquipmentSlot)i) return false;
            }
            return true;
        }
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Version); serializer.SerializeValue(ref CatalogHash); serializer.SerializeValue(ref Revision);
            serializer.SerializeValue(ref ClassId); serializer.SerializeValue(ref Owned);
            serializer.SerializeValue(ref Head); serializer.SerializeValue(ref Torso);
            serializer.SerializeValue(ref LeftHand); serializer.SerializeValue(ref RightHand);
            serializer.SerializeValue(ref LeftFoot); serializer.SerializeValue(ref RightFoot); serializer.SerializeValue(ref Waist);
            if (Version >= 2)
            {
                serializer.SerializeValue(ref Shoulders); serializer.SerializeValue(ref Neck);
                serializer.SerializeValue(ref LeftForearm); serializer.SerializeValue(ref RightForearm);
            }
            else if (serializer.IsReader)
                Shoulders = Neck = LeftForearm = RightForearm = 0;
            if (Version >= 3)
            {
                serializer.SerializeValue(ref Bracers); serializer.SerializeValue(ref Pants); serializer.SerializeValue(ref Amulet);
            }
            else if (serializer.IsReader)
                Bracers = Pants = Amulet = 0;
        }
        public bool Equals(EquipmentSnapshot b) => Version == b.Version && CatalogHash == b.CatalogHash && Revision == b.Revision &&
            ClassId == b.ClassId && Owned == b.Owned && Head == b.Head && Torso == b.Torso && LeftHand == b.LeftHand &&
            RightHand == b.RightHand && LeftFoot == b.LeftFoot && RightFoot == b.RightFoot && Waist == b.Waist && Shoulders == b.Shoulders && Neck == b.Neck &&
            LeftForearm == b.LeftForearm && RightForearm == b.RightForearm && Bracers == b.Bracers && Pants == b.Pants && Amulet == b.Amulet;
        public override bool Equals(object obj) => obj is EquipmentSnapshot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(CatalogHash, Revision, ClassId, Owned);
    }
}
