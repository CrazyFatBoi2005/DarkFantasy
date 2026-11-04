using UnityEngine;

namespace DarkFantasy.Tests
{
    /// <summary>Local animation review controls; this is not a networked sheep controller.</summary>
    public sealed class SheepAnimationLabControls : MonoBehaviour
    {
        [SerializeField] private Animator sheep;
        [SerializeField] private UnityEngine.Rendering.RenderPipelineAsset reviewPipeline;
        private UnityEngine.Rendering.RenderPipelineAsset previousPipeline;
        private bool ownsPipeline;
        [SerializeField] private Camera reviewCamera;
        [SerializeField] private Transform subject;
        [SerializeField] private Renderer sheepRenderer;
        [SerializeField] private Material normalMaterial;
        [SerializeField] private Material humanEyesMaterial;
        private bool humanEyes;
        [SerializeField, Range(.1f, 2f)] private float playbackSpeed = 1f;
        [SerializeField, Range(0f, 360f)] private float viewAngle = 45f;
        [SerializeField, Range(1f, 4f)] private float viewDistance = 2.4f;
        [SerializeField] private float focusHeight = .4f;
        private bool paused;
        private bool running;
        private GUIStyle title;

        public void SetHumanEyes(bool value)
        {
            humanEyes = value;
            if (sheepRenderer != null && normalMaterial != null && humanEyesMaterial != null)
                sheepRenderer.sharedMaterial = humanEyes ? humanEyesMaterial : normalMaterial;
        }
        public void SelectWalk() => Select(false);
        public void SelectRun() => Select(true);
        public void SetPaused(bool value) { paused = value; ApplySpeed(); }
        private void OnEnable()
        {
            if (reviewPipeline == null) return;
            previousPipeline = QualitySettings.renderPipeline;
            QualitySettings.renderPipeline = reviewPipeline; ownsPipeline = true;
        }
        private void Start() { SelectWalk(); UpdateCamera(); }
        private void OnDisable()
        {
            if (sheep != null) sheep.speed = 1;
            if (ownsPipeline && QualitySettings.renderPipeline == reviewPipeline) QualitySettings.renderPipeline = previousPipeline;
            ownsPipeline = false;
        }
        private void Select(bool run)
        {
            running = run;
            if (sheep == null) return;
            sheep.Play(run ? "Run" : "Walk", 0, 0);
            ApplySpeed();
        }
        private void ApplySpeed() { if (sheep != null) sheep.speed = paused ? 0 : playbackSpeed; }
        private void UpdateCamera()
        {
            if (reviewCamera == null || subject == null) return;
            var focus = subject.position + Vector3.up * focusHeight;
            float radians = viewAngle * Mathf.Deg2Rad;
            reviewCamera.transform.position = focus + new Vector3(Mathf.Sin(radians), .28f, Mathf.Cos(radians)) * viewDistance;
            reviewCamera.transform.LookAt(focus);
        }
        private void OnGUI()
        {
            if (title == null) title = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
            GUILayout.BeginArea(new Rect(18, 18, 330, 355), GUI.skin.box);
            GUILayout.Label("ОВЦА — ПРОВЕРКА АНИМАЦИЙ", title);
            GUILayout.Label("Версия v4 · локальная лаборатория");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Ходьба", GUILayout.Height(34))) SelectWalk();
            if (GUILayout.Button("Бег", GUILayout.Height(34))) SelectRun();
            GUILayout.EndHorizontal();
            if (GUILayout.Button(paused ? "Продолжить" : "Пауза", GUILayout.Height(30))) SetPaused(!paused);
            GUILayout.Label((running ? "Бег" : "Ходьба") + " · скорость " + playbackSpeed.ToString("0.00") + "×");
            float speed = GUILayout.HorizontalSlider(playbackSpeed, .1f, 2f);
            if (!Mathf.Approximately(speed, playbackSpeed)) { playbackSpeed = speed; ApplySpeed(); }
            GUILayout.Label("Повернуть камеру");
            float angle = GUILayout.HorizontalSlider(viewAngle, 0, 360);
            GUILayout.Label("Расстояние");
            float distance = GUILayout.HorizontalSlider(viewDistance, 1, 4);
            if (!Mathf.Approximately(angle, viewAngle) || !Mathf.Approximately(distance, viewDistance))
            { viewAngle = angle; viewDistance = distance; UpdateCamera(); }
            if (humanEyesMaterial != null && GUILayout.Button(humanEyes ? "Вернуть обычные глаза" : "Показать человеческие глаза", GUILayout.Height(30))) SetHumanEyes(!humanEyes);
            GUILayout.Label("Ноги и подъём корпуса проверяются на месте.\nЗдесь нет задания, переноски и сетевой овцы.");
            GUILayout.EndArea();
        }
    }
}
