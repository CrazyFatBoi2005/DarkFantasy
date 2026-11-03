using UnityEngine;

namespace DarkFantasy.Equipment
{
    public enum CheckContext { General, Reading, Identification, Observation, Social }
    public enum CheckEffectKind { Bonus, Advantage, Disadvantage }

    [CreateAssetMenu(menuName = "Dark Fantasy/Equipment/Check Effect", fileName = "CheckEffect")]
    public sealed class EquipmentEffect : ScriptableObject
    {
        [SerializeField] private string description;
        [SerializeField] private CheckEffectKind kind;
        [SerializeField] private Characteristic characteristic = Characteristic.Intelligence;
        [SerializeField] private CheckContext context = CheckContext.Reading;
        [Tooltip("When enabled, the effect applies in every context, still only to its characteristic.")]
        [SerializeField] private bool anyContext;
        [SerializeField] private int amount;

        public string Description => string.IsNullOrEmpty(description) ? name : description;
        public CheckEffectKind Kind => kind;
        public int Amount => amount;
        public bool Applies(Characteristic stat, CheckContext checkContext) =>
            stat == characteristic && (anyContext || context == checkContext);
    }
}
