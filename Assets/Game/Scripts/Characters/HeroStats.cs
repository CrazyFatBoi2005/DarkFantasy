using UnityEngine;

namespace DarkFantasy.Characters
{
    /// <summary>Per-hero strength input; progression and perks can update this multiplier.</summary>
    [DisallowMultipleComponent]
    public sealed class HeroStats : MonoBehaviour
    {
        [Tooltip("Throw power relative to an ordinary hero. 1 is normal; 2 doubles launch speed.")]
        [Min(0f)] [SerializeField] private float strengthMultiplier = 1f;

        public float StrengthMultiplier
        {
            get => float.IsNaN(strengthMultiplier) || float.IsInfinity(strengthMultiplier)
                ? 1f : Mathf.Max(0f, strengthMultiplier);
            set => strengthMultiplier = float.IsNaN(value) || float.IsInfinity(value)
                ? 1f : Mathf.Max(0f, value);
        }

        private void OnValidate() => StrengthMultiplier = strengthMultiplier;
    }
}
