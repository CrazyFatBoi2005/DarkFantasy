namespace DarkFantasy.Equipment
{
    /// <summary>Shared contract: the Charisma amulet doubles its wearer's group-dialogue vote weight.</summary>
    public static class CharismaRule
    {
        public const ushort ItemId = 7;
        public const int NormalWeight = 1;
        public const int CharismaWeight = 2;
        /// <summary>Only an equipped amulet counts; owned copies do not stack.</summary>
        public static int VoteWeight(EquipmentSnapshot snapshot) => snapshot.Neck == ItemId ? CharismaWeight : NormalWeight;
    }
}
