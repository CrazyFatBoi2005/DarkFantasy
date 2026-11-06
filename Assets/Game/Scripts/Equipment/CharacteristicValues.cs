using System;
using UnityEngine;

namespace DarkFantasy.Equipment
{
    public enum Characteristic { Strength, Dexterity, Constitution, Intelligence, Wisdom, Charisma }

    [Serializable]
    public struct CharacteristicValues
    {
        [SerializeField] private int strength;
        [SerializeField] private int dexterity;
        [SerializeField] private int constitution;
        [SerializeField] private int intelligence;
        [SerializeField] private int wisdom;
        [SerializeField] private int charisma;

        public CharacteristicValues(int str, int dex, int con, int intel, int wis, int cha)
        { strength = str; dexterity = dex; constitution = con; intelligence = intel; wisdom = wis; charisma = cha; }

        public int Get(Characteristic stat)
        {
            switch (stat)
            {
                case Characteristic.Strength: return strength;
                case Characteristic.Dexterity: return dexterity;
                case Characteristic.Constitution: return constitution;
                case Characteristic.Intelligence: return intelligence;
                case Characteristic.Wisdom: return wisdom;
                case Characteristic.Charisma: return charisma;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }
    }
}
