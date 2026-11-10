using System.Text;
using UnityEngine;
using UnityEngine.UI;
namespace DarkFantasy.Dialogue
{
    public sealed class WorkerDialogueView : MonoBehaviour
    {
        [SerializeField] private Text content;
        [SerializeField] private GameObject panel;
        private const int pageSize = 4;
        private Material presentationMaterial;
        private TextMesh hint;
        private bool hintWasActive;
        private DialogueNode shown;
        private int shownSelection = -1;
        public bool IsValid => isActiveAndEnabled && content != null && content.enabled && panel != null;
        public void Configure(Text label, GameObject surface) { content = label; panel = surface; Hide(); }
        public void Show(DialogueNode node, int selected = 0)
        {
            if (node == null) { Hide(); return; }
            if (shown == node && shownSelection == selected && panel.activeSelf) return;
            shown = node; shownSelection = selected;
            if (hint != null) hint.gameObject.SetActive(false);
            panel.SetActive(true);
            var text = new StringBuilder(node.Speaker).Append("\n\n").Append(node.Text).Append("\n\n");
            int start = selected / pageSize * pageSize;
            for (int i = start; i < Mathf.Min(start + pageSize, node.Choices.Count); i++)
                text.Append(i == selected ? "> " : "  ").Append(i - start + 1).Append(". ").Append(node.Choices[i].Text).Append('\n');
            text.Append("\n↑↓ — выбор · Enter — ответ · Esc — закончить");
            content.text = text.ToString();
        }
        public string Diagnostics => "viewValid=" + IsValid + " panelActive=" + (panel != null && panel.activeInHierarchy) + " panelPos=" + (panel != null ? panel.transform.position.ToString("F3") : "missing") + " dimensions=" + (panel != null ? panel.GetComponent<RectTransform>().rect.size.ToString() : "missing");
        public void Face(Camera camera)
        {
            if (panel == null || camera == null) return;
            if (presentationMaterial == null)
            {
                var shader = Shader.Find("DarkFantasy/Dialogue/PixelPanel");
                if (shader == null) throw new System.InvalidOperationException("Dialogue PixelPanel shader missing");
                presentationMaterial = new Material(shader) { name = "Dialogue local pixel presentation", hideFlags = HideFlags.HideAndDontSave };
                foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true)) graphic.material = presentationMaterial;
                var canvas = panel.GetComponent<Canvas>();
                if (canvas != null) { canvas.overrideSorting = true; canvas.sortingOrder = 100; }
            }
            const float distance = 1.1f;
            var rect = panel.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1000,700);
            float height = 2f * distance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) * .78f;
            float scale = Mathf.Min(height / 700f, height * camera.aspect / 1000f);
            panel.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * distance, camera.transform.rotation);
            panel.transform.localScale = Vector3.one * scale;
            content.fontSize = 30;
        }
        private void OnDestroy() { if (presentationMaterial != null) Destroy(presentationMaterial); }
        private void Awake() { hint = GetComponentInChildren<TextMesh>(true); hintWasActive = hint != null && hint.gameObject.activeSelf; Hide(); }
        public void Hide() { if (panel != null) panel.SetActive(false); if (hint != null) hint.gameObject.SetActive(hintWasActive); }
    }
}
