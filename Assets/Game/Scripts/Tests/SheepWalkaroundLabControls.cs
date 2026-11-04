using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace DarkFantasy.Tests
{
    /// <summary>Local walking preview, not flock AI or a networked quest actor.</summary>
    public sealed class SheepWalkaroundLabControls : MonoBehaviour
    {
        [SerializeField] private Rigidbody sheepBody;
        [SerializeField] private Animator sheepAnimator;
        [SerializeField] private Renderer sheepRenderer;
        [SerializeField] private Material normalMaterial;
        [SerializeField] private Material humanEyesMaterial;
        [SerializeField] private RenderPipelineAsset reviewPipeline;
        [SerializeField, Min(.5f)] private float routeRadius = 1.5f;
        [Tooltip("v4: .105 stride × 1.017 display scale / (.65 contact × 1.25 second cycle). Tune against foot sliding.")]
        [SerializeField, Min(.05f)] private float walkingSpeed = .13145f;
        private RenderPipelineAsset previousPipeline;
        private bool ownsPipeline, paused, humanEyes;
        [SerializeField] private SheepWanderAgent[] flock = System.Array.Empty<SheepWanderAgent>();
        public SheepWanderAgent[] Flock => flock;
        public bool Paused => paused;
        public bool HumanEyes => humanEyes;
        private void OnEnable()
        {
            if (reviewPipeline == null) return;
            previousPipeline = QualitySettings.renderPipeline;
            QualitySettings.renderPipeline = reviewPipeline; ownsPipeline = true;
        }
        private void Start()
        {
            foreach (var agent in flock) if (agent != null) agent.SetCoordinator(this, walkingSpeed);
            SetPaused(false);
        }
        public void SetPaused(bool value) { paused = value; foreach (var agent in flock) if (agent != null) agent.RefreshAnimation(); }
        public void SetHumanEyes(bool value)
        {
            humanEyes = value;
            foreach (var agent in flock) if (agent != null) agent.SetEyes(value ? humanEyesMaterial : normalMaterial);
            if (sheepRenderer != null && normalMaterial != null && humanEyesMaterial != null)
                sheepRenderer.sharedMaterial = value ? humanEyesMaterial : normalMaterial;
        }
        private void Update()
        {
            var keyboard = Keyboard.current; if (keyboard == null) return;
            if (keyboard.pKey.wasPressedThisFrame) SetPaused(!paused);
            if (keyboard.hKey.wasPressedThisFrame) SetHumanEyes(!humanEyes);
        }
        private void OnDisable()
        {
            if (ownsPipeline && QualitySettings.renderPipeline == reviewPipeline) QualitySettings.renderPipeline = previousPipeline;
            ownsPipeline = false;
        }
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(18, 18, 460, 165), GUI.skin.box);
            GUILayout.Label("20 ОВЕЦ — ПРОГУЛКА");
            GUILayout.Label("WASD — идти • мышь — смотреть • Shift — быстрее");
            GUILayout.Label("P — остановить / продолжить всех • H — сменить глаза");
            GUILayout.Label("Esc — освободить / вернуть курсор");
            GUILayout.Label(paused ? "Все овцы на паузе — можно рассмотреть со всех сторон." : "Овцы выбирают разные направления и делают паузы.");
            GUILayout.Label(humanEyes ? "Человеческие глаза" : "Обычные глаза");
            GUILayout.EndArea();
        }
    }
}
