using DarkFantasy.Equipment;

namespace DarkFantasy.Net
{
    public static class EntryClassPayload
    {
        public static byte[] Encode(ushort classId)
        {
            if (classId == 0 || classId > 64) throw new System.ArgumentOutOfRangeException(nameof(classId));
            return new byte[] { 68, 70, 67, EquipmentRules.SnapshotVersion, (byte)classId, (byte)(classId >> 8) };
        }
        public static bool TryDecode(byte[] payload, out ushort classId)
        {
            classId = 0;
            if (payload == null || payload.Length != 6 || payload[0] != 68 || payload[1] != 70 ||
                payload[2] != 67 || payload[3] != EquipmentRules.SnapshotVersion) return false;
            ushort id = (ushort)(payload[4] | payload[5] << 8);
            if (id == 0 || id > 64) return false;
            classId = id;
            return true;
        }
    }
}
