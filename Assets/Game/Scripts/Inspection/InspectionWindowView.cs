using DarkFantasy.Dialogue;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Inspection
{
    internal sealed class InspectionWindowView
    {
        private static readonly Color Impression = new Color32(196, 178, 222, 255);
        private readonly Canvas canvas;
        private readonly RawImage backdrop, item;
        private readonly ScrollRect reading;
        private readonly Text title, note, impression;

        internal InspectionWindowView(Transform parent)
        {
            MenuUi.EnsureEventSystem();
            canvas = MenuUi.Canvas("Inspection window", parent, 70);
            canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            backdrop = Image("Camera still");
            MenuUi.Stretch(backdrop.rectTransform);
            item = Image("Item preview");
            var heading = AshenUi.FramedPanel(canvas.transform, "Item title", Vector2.zero, new Vector2(16, -10), ornament: 4);
            title = DialogueUi.Label(MenuUi.Rect("Title", heading.transform, Vector2.zero, Vector2.zero), 22, AshenUi.Bone, TextAnchor.MiddleLeft);
            MenuUi.Stretch(title.rectTransform);
            title.rectTransform.offsetMin = new Vector2(14, 0);
            title.rectTransform.offsetMax = new Vector2(-14, 0);

            var bounds = MenuUi.Rect("Reading", canvas.transform, Vector2.zero, Vector2.zero);
            var viewport = MenuUi.Panel(bounds, "Reading viewport", Vector2.zero, Vector2.zero, Color.clear);
            viewport.raycastTarget = true;
            MenuUi.Stretch(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = MenuUi.Rect("Sections", viewport.transform, Vector2.zero, Vector2.zero);
            content.anchorMax = Vector2.one;
            DialogueUi.VerticalLayout(content, new RectOffset(0, 0, 0, 0), 12, true);
            note = Section(content, "Note", AshenUi.Bone);
            impression = Section(content, "My impression", Impression);
            reading = bounds.gameObject.AddComponent<ScrollRect>();
            reading.viewport = viewport.rectTransform;
            reading.content = content;
            reading.horizontal = false;
            reading.movementType = ScrollRect.MovementType.Clamped;
            reading.scrollSensitivity = 25;
            Show(false);
        }

        internal void SetReading(string itemName, string document, string thoughts)
        {
            title.text = itemName;
            title.font = QuestSheetViewer.ReadableFont(itemName);
            SetText(note, document);
            SetText(impression, thoughts);
        }

        internal void ResetScroll()
        {
            reading.StopMovement();
            reading.content.anchoredPosition = Vector2.zero;
        }

        internal void Show(bool visible) => canvas.gameObject.SetActive(visible);
        internal GameObject Root => canvas.gameObject;

        internal void Present(Texture world, Texture model, Rect preview, float readingWidth, bool showDetails)
        {
            backdrop.texture = world ? world : Texture2D.whiteTexture;
            backdrop.color = world ? Color.white : new Color32(10, 11, 15, 255);
            backdrop.uvRect = world ? Crop(world, Screen.width / Mathf.Max(1f, Screen.height)) : new Rect(0, 0, 1, 1);
            item.texture = model;
            item.enabled = model;
            var heading = (RectTransform)title.transform.parent;
            heading.sizeDelta = new Vector2(Mathf.Min(Mathf.Max(1, Screen.width - 32), title.preferredWidth + 28), 40);
            if (model)
            {
                float scale = Mathf.Min(preview.width / model.width, preview.height / model.height);
                var size = new Vector2(model.width, model.height) * scale;
                item.rectTransform.sizeDelta = size;
                var position = preview.center - size * .5f;
                item.rectTransform.anchoredPosition = new Vector2(position.x, -position.y);
            }
            reading.gameObject.SetActive(showDetails);
            var bounds = (RectTransform)reading.transform;
            bounds.anchoredPosition = new Vector2(Screen.width - readingWidth + 10, -61);
            bounds.sizeDelta = new Vector2(Mathf.Max(1f, readingWidth - 26), Mathf.Max(1f, Screen.height - 117));
        }

        private RawImage Image(string name)
        {
            var image = MenuUi.Rect(name, canvas.transform, Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        private static Text Section(RectTransform parent, string heading, Color ink)
        {
            var panel = AshenUi.FramedPanel(parent, heading, Vector2.zero, Vector2.zero, ornament: 4);
            var frame = panel.GetComponentInChildren<EquipmentFrameGraphic>();
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            DialogueUi.VerticalLayout(panel.rectTransform, new RectOffset(14, 14, 12, 13), 5, false);
            var label = DialogueUi.Label(MenuUi.Rect("Heading", panel.transform, Vector2.zero, Vector2.zero), 15, ink);
            label.font = MenuUi.Font;
            label.text = heading;
            var text = DialogueUi.Label(MenuUi.Rect("Text", panel.transform, Vector2.zero, Vector2.zero), 18, ink);
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void SetText(Text label, string value)
        {
            label.text = value;
            label.font = QuestSheetViewer.ReadableFont(value);
            label.transform.parent.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
        }

        internal static Rect Crop(Texture texture, float screenAspect)
        {
            float textureAspect = (float)texture.width / texture.height;
            float width = Mathf.Min(1, screenAspect / textureAspect);
            float height = Mathf.Min(1, textureAspect / screenAspect);
            return new Rect((1 - width) * .5f, (1 - height) * .5f, width, height);
        }
    }
}
