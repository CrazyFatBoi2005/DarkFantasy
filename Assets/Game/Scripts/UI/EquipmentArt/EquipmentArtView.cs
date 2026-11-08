using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Artwork preview only. Does not own inventory, input locks or a world camera.</summary>
    [DisallowMultipleComponent]
    public sealed class EquipmentArtView : MonoBehaviour
    {
        [Header("Artwork")]
        [SerializeField] private Font font;
        [SerializeField] private Sprite panel;
        [SerializeField] private Sprite slot;
        [SerializeField] private Sprite selectedSlot;
        [SerializeField] private Sprite lantern;
        [Header("Presentation")]
        [SerializeField, Tooltip("Independent UI pixel grid, before integer display scaling.")]
        private Vector2Int designSize = new Vector2Int(800, 448);
        [SerializeField, Tooltip("Use English text for layout review.")]
        private bool english;
        private Canvas canvas;
        private RectTransform frame;
        private bool built;
        private static readonly Color Bone = new Color32(241, 230, 204, 255);
        private static readonly Color Ash = new Color32(189, 186, 169, 255);

        private void OnEnable()
        {
            if (!built) Build();
            if (canvas != null) canvas.gameObject.SetActive(true);
            Font.textureRebuilt += OnFontRebuilt;
            OnFontRebuilt(font);
        }
        private void OnDisable()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            if (canvas != null) canvas.gameObject.SetActive(false);
        }
        private void OnDestroy()
        {
            if (canvas != null)
            {
                if (Application.isPlaying) Destroy(canvas.gameObject);
                else DestroyImmediate(canvas.gameObject);
            }
        }
        private void OnFontRebuilt(Font changed)
        {
            if (changed == font && font != null && font.material != null && font.material.mainTexture != null)
                font.material.mainTexture.filterMode = FilterMode.Point;
        }
        private void LateUpdate()
        {
            if (frame == null) return;
            // Whole-pixel scaling avoids smooth text and unequal source-pixel widths.
            float scale = Mathf.Max(1, Mathf.Floor(Mathf.Min(Screen.safeArea.width / designSize.x,
                Screen.safeArea.height / designSize.y)));
            frame.localScale = Vector3.one * scale;
            frame.position = new Vector3(Mathf.Round(Screen.safeArea.center.x), Mathf.Round(Screen.safeArea.center.y), 0);
        }
        private string T(string ru, string en) => english ? en : ru;
        private RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }
        private Image AddImage(string name, float x, float y, float w, float h, Sprite art)
        {
            var image = Rect(name, frame, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = art;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            return image;
        }
        private void Label(string value, float x, float y, float w, float h, int size, Color color)
        {
            var label = Rect(value, frame, x, y, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.supportRichText = false;
            label.text = value;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
        }
        private void Build()
        {
            if (font == null || panel == null || slot == null || selectedSlot == null || lantern == null)
            {
                Debug.LogError("[DarkFantasy] Equipment artwork references are missing; rebuild the art prefab.", this);
                return;
            }
            built = true;
            canvas = new GameObject("Equipment artwork", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            canvas.pixelPerfect = true;
            frame = Rect("Pixel grid", canvas.transform, 0, 0, designSize.x, designSize.y);
            frame.pivot = new Vector2(.5f, .5f);
            Label(T("ЭКИПИРОВКА", "EQUIPMENT"), 24, 20, 500, 32, 22, Bone);
            AddImage("Equipment panel", 24, 70, 238, 330, panel);
            AddImage("Details panel", 540, 70, 236, 330, panel);
            Label(T("СНАРЯЖЕНИЕ", "GEAR"), 40, 84, 200, 24, 16, Ash);
            // Eleven visual cells, deliberately not bound to live equipment until its current slot contract is integrated.
            for (int i = 0; i < 11; i++)
            {
                int x = 40 + i % 3 * 70, y = 118 + i / 3 * 62;
                AddImage("Slot " + i, x, y, 62, 54, i == 4 ? selectedSlot : slot);
                if (i == 4)
                {
                    var icon = AddImage("Lantern preview", x + 15, y + 8, 32, 32, lantern);
                    icon.type = Image.Type.Simple;
                    icon.preserveAspect = true;
                }
            }
            Label(T("ФОНАРЬ", "LANTERN"), 560, 88, 196, 28, 22, Bone);
            var detail = AddImage("Item illustration", 626, 130, 64, 64, lantern);
            detail.type = Image.Type.Simple;
            detail.preserveAspect = true;
            Label(T("Свет во тьме.", "Light in the dark."), 560, 210, 196, 38, 16, Ash);
            Label(T("ПРЕДПРОСМОТР", "ART PREVIEW"), 560, 272, 196, 22, 14, Ash);
            Label(T("Свойства появятся\nпосле подключения\nпредмета.", "Item properties\nwill appear after\ndata binding."), 560, 300, 196, 72, 16, Ash);
            Label(T("Оформление · вариант B", "Artwork · variant B"), 24, 418, 410, 22, 14, Ash);
            WrapPanel("Equipment panel", 24, 70, 238, 330);
            WrapPanel("Details panel", 540, 70, 236, 330);
            LateUpdate();
        }
        private void WrapPanel(string panelName, float x, float y, float width, float height)
        {
            var background = (RectTransform)frame.Find(panelName);
            var root = Rect(panelName + " reveal", frame, x, y, width, height);
            var body = Rect("Content", root, 0, 0, width, height);
            var group = body.gameObject.AddComponent<CanvasGroup>();
            for (int i = frame.childCount - 1; i >= 0; i--)
            {
                var child = frame.GetChild(i) as RectTransform;
                if (child == root || child == background) continue;
                Vector2 pos = child.anchoredPosition;
                if (pos.x < x || pos.x >= x + width || -pos.y < y || -pos.y >= y + height) continue;
                child.SetParent(body, false);
                child.anchoredPosition = pos - new Vector2(x, -y);
            }
            background.SetParent(root, false);
            background.SetAsFirstSibling();
            background.anchorMin = background.anchorMax = background.pivot = new Vector2(.5f, 1f);
            background.anchoredPosition = Vector2.zero;
            root.gameObject.AddComponent<PixelPanelReveal>().Configure(background, group);
        }
    }
}
