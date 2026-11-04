using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Repeating observer fixture. Reuses one real stone instead of spawning projectiles.</summary>
    [DefaultExecutionOrder(170)]
    [DisallowMultipleComponent]
    public sealed class MannequinThrowDemo : MonoBehaviour
    {
        [SerializeField] private HeldItem stone;
        [SerializeField, Min(.1f)] private float pauseSeconds = 1.2f;
        [SerializeField, Min(.3f)] private float aimSeconds = 1.5f;
        [SerializeField, Min(1f)] private float recallSeconds = 3f;
        [SerializeField, Range(.3f, 1f)] private float throwPower = .75f;
        private ItemHands hands;
        private ItemThrowMotion motion;
        private float elapsed;
        private int phase;

        private void Start()
        {
            hands = GetComponent<ItemHands>();
            motion = GetComponent<ItemThrowMotion>();
            if (hands == null || motion == null || stone == null) enabled = false;
        }

        private void Update() { Tick(Time.deltaTime); }

        public void Tick(float deltaTime)
        {
            if (hands == null || motion == null || stone == null || !hands.isActiveAndEnabled) return;
            elapsed += Mathf.Max(0f, deltaTime);
            if (phase == 0)
            {
                if (hands.Held == null && !hands.EquipForPreview(stone)) return;
                if (hands.Held != stone || elapsed < pauseSeconds) return;
                motion.SetPreviewAim(true);
                phase = 1; elapsed = 0f;
            }
            else if (phase == 1 && elapsed >= aimSeconds)
            {
                motion.SetPreviewAim(false);
                if (motion.BeginThrow(throwPower)) { phase = 2; elapsed = 0f; }
            }
            else if (phase == 2 && elapsed >= recallSeconds && !motion.IsThrowing)
            {
                phase = 0; elapsed = 0f;
            }
        }

        private void OnDisable()
        {
            if (motion != null) { motion.SetPreviewAim(false); motion.Cancel(); }
            elapsed = 0f; phase = 0;
        }
    }
}