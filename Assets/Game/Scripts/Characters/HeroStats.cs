using UnityEngine;
using DarkFantasy.Equipment;

namespace DarkFantasy.Characters
{
    /// <summary>Per-hero strength input; progression and perks can update this multiplier.</summary>
    [DisallowMultipleComponent]
    public sealed class HeroStats : MonoBehaviour
    {
        [Tooltip("Throw power relative to an ordinary hero. 1 is normal; 2 doubles launch speed.")]
        [Min(0f)] [SerializeField] private float strengthMultiplier = 1f;

        [Header("Temporary carry permission")]
        [Tooltip("Allows two-hand heavy pickup. Class selection will supply this permission later.")]
        [SerializeField] private bool canLiftHeavyObjects;
        public bool CanLiftHeavyObjects { get => canLiftHeavyObjects; set => canLiftHeavyObjects = value; }

        [Header("Confirmed character strength")]
        [SerializeField] private PlayerCharacteristics characteristics;
        [Tooltip("Additional throw multiplier per Strength modifier. Provisional playtest tuning.")]
        [SerializeField, Min(0f)] private float strengthStep = .1f;
        [SerializeField, Min(0f)] private float minimumMultiplier = .1f;
        [SerializeField, Min(0f)] private float maximumMultiplier = 3f;

        public static float ResolveStrength(float baseline, int strength, float step, float minimum, float maximum)
        {
            if (float.IsNaN(baseline) || float.IsInfinity(baseline)) baseline = 1f;
            if (float.IsNaN(step) || float.IsInfinity(step)) step = .1f;
            if (float.IsNaN(minimum) || float.IsInfinity(minimum)) minimum = .1f;
            if (float.IsNaN(maximum) || float.IsInfinity(maximum)) maximum = 3f;
            return Mathf.Clamp(Mathf.Max(0, baseline) * (1 + strength * Mathf.Max(0, step)), Mathf.Max(0, minimum), Mathf.Max(minimum, maximum));
        }

        public float StrengthMultiplier
        {
            get => characteristics != null
                ? ResolveStrength(strengthMultiplier, characteristics.Get(Characteristic.Strength), strengthStep, minimumMultiplier, maximumMultiplier)
                : float.IsNaN(strengthMultiplier) || float.IsInfinity(strengthMultiplier) ? 1f : Mathf.Max(0f, strengthMultiplier);
            set => strengthMultiplier = float.IsNaN(value) || float.IsInfinity(value)
                ? 1f : Mathf.Max(0f, value);
        }

        private void OnValidate() { if (float.IsNaN(strengthMultiplier) || float.IsInfinity(strengthMultiplier)) strengthMultiplier = 1f; strengthMultiplier = Mathf.Max(0f, strengthMultiplier); }
    }
}
