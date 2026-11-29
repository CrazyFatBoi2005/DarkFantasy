using DarkFantasy.Dialogue;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DarkFantasy.Inspection
{
    internal sealed class InspectionWindowView
    {
        private static readonly Color Impression = new Color32(196, 178, 222, 255);
        private static readonly Color Ink = new Color32(218, 219, 222, 255);
        private static readonly Color Surface = new Color32(18, 21, 29, 224);
        private static readonly Color Rule = new Color32(127, 131, 141, 190);
        private readonly Canvas canvas;
        private readonly RawImage backdrop, item;
        private readonly ScrollRect reading;
        private readonly Text title, note, impression, readLabel;
        private readonly RectTransform viewControls, windowControls;
        private readonly UiKeycap rotateKey, readKey, closeKey;
        internal float ExtraFooterSpace { get; private set; }

        internal InspectionWindowView(Transform parent, UnityAction reset, UnityAction toggleDetails, UnityAction close)
        {
            MenuUi.EnsureEventSystem();
            canvas = MenuUi.Canvas("Inspection window", parent, 70);
            canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            backdrop = PreviewImage("Camera still");
            MenuUi.Stretch(backdrop.rectTransform);
            item = PreviewImage("Item preview");
            var heading = SectionPanel(canvas.transform, "Item title", new Vector2(16, -10));
            title = DialogueUi.Label(MenuUi.Rect("Title", heading.transform, Vector2.zero, Vector2.zero), 22, Ink, TextAnchor.MiddleLeft);
            MenuUi.Stretch((RectTransform)title.transform.parent);
            MenuUi.Stretch(title.rectTransform);
            title.rectTransform.offsetMin = new Vector2(14, 0);
            title.rectTransform.offsetMax = new Vector2(-14, 0);

            var bounds = UiPrefabLibrary.Instantiate("ScrollRegion",canvas.transform);
            bounds.anchorMin=bounds.anchorMax=bounds.pivot=new Vector2(0,1);
            reading=bounds.GetComponent<ScrollRect>();
            var content=UiPrefabLibrary.Instantiate("ScrollContent",reading.viewport);reading.content=content;
            content.GetComponent<VerticalLayoutGroup>().spacing=12;
            note=Section(content,"Note",Ink);impression=Section(content,"My impression",Impression);

            var keycap = Resources.Load<Sprite>("UI/HudKeycap");
            viewControls = FooterGroup("Model controls", false);
            windowControls = FooterGroup("Inspection controls", true);
            string rotate = ControlBindings.MouseName(ControlBindings.MouseFor(ControlBindings.Action.InspectRotate, 0));
            FooterHint(viewControls, keycap, rotate, "Drag to rotate");
            FooterHint(viewControls, keycap, "Wheel", "Zoom");
            FooterHint(viewControls, keycap, null, "Reset view", reset);
            readLabel = FooterHint(windowControls, keycap, ControlBindings.Name(ControlBindings.MenuConfirm), "Read", toggleDetails);
            FooterHint(windowControls, keycap, ControlBindings.Name(ControlBindings.Back), "Close", close);
            rotateKey=viewControls.GetChild(0).Find("Key").GetComponent<UiKeycap>();
            readKey=windowControls.GetChild(0).Find("Key").GetComponent<UiKeycap>();
            closeKey=windowControls.GetChild(1).Find("Key").GetComponent<UiKeycap>();
            Show(false);
        }

        internal void SetReading(string itemName, string document, string thoughts)
        {
            title.text = itemName;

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
            UpdateKey(rotateKey,ControlBindings.MouseName(ControlBindings.MouseFor(ControlBindings.Action.InspectRotate,0)));
            UpdateKey(readKey,ControlBindings.Name(ControlBindings.MenuConfirm));
            UpdateKey(closeKey,ControlBindings.Name(ControlBindings.Back));
            backdrop.texture = world ? world : Texture2D.whiteTexture;
            backdrop.color = world ? Color.white : new Color32(10, 11, 15, 255);
            backdrop.uvRect = world ? Crop(world, Screen.width / Mathf.Max(1f, Screen.height)) : new Rect(0, 0, 1, 1);
            item.texture = model;
            item.enabled = model;
            var heading = (RectTransform)title.transform.parent.parent;
            heading.sizeDelta = new Vector2(Mathf.Min(Mathf.Max(1, Screen.width - 32), title.preferredWidth + 28), 40);
            if (model)
            {
                float scale = Mathf.Min(preview.width / model.width, preview.height / model.height);
                var size = new Vector2(model.width, model.height) * scale;
                item.rectTransform.sizeDelta = size;
                var position = preview.center - size * .5f;
                item.rectTransform.anchoredPosition = new Vector2(position.x, -position.y);
            }
            string readAction = showDetails ? "Hide text" : "Read";
            if (readLabel.text != readAction) readLabel.text = readAction;
            var safe = Screen.safeArea;
            float leftInset = safe.xMin + 16f;
            float rightInset = Screen.width - safe.xMax + 16f;
            ExtraFooterSpace = viewControls.rect.width + windowControls.rect.width + 48f > safe.width ? 32f : 0f;
            viewControls.anchoredPosition = new Vector2(leftInset, safe.yMin + 14f + ExtraFooterSpace);
            windowControls.anchoredPosition = new Vector2(-rightInset, safe.yMin + 14f);
            reading.gameObject.SetActive(showDetails);
            var bounds = (RectTransform)reading.transform;
            bounds.anchoredPosition = new Vector2(Screen.width - readingWidth + 10, -61);
            bounds.sizeDelta = new Vector2(Mathf.Max(1f, readingWidth - 26), Mathf.Max(1f, Screen.height - 117 - ExtraFooterSpace));
        }

        private static void UpdateKey(UiKeycap key,string value)
        {
            key.SetResolvedLabel(value);
            key.GetComponent<LayoutElement>().preferredWidth=Mathf.Max(28,key.GetComponentInChildren<Text>().preferredWidth+12);
        }

        private static Image SectionPanel(Transform parent, string name, Vector2 position)
            => AshenUi.FramedPanel(parent, name, Vector2.zero, position, Surface, ornament: 0f, rule: Rule, innerRule: false);

        private RectTransform FooterGroup(string name, bool right)
        {
            var group = MenuUi.Rect(name, canvas.transform, new Vector2(0, 26), Vector2.zero);
            var anchor = new Vector2(right ? 1f : 0f, 0f);
            group.anchorMin = group.anchorMax = group.pivot = anchor;
            var row = DialogueUi.HorizontalLayout(group, new RectOffset(), 12f);
            row.childForceExpandHeight = false;
            group.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            return group;
        }

        private static Text FooterHint(Transform parent, Sprite keycap, string key, string action, UnityAction onClick = null)
        {
            var surface=UiPrefabLibrary.Instantiate("Inspection/Hint",parent);
            var button=surface.GetComponent<Button>();button.navigation=new Navigation{mode=Navigation.Mode.None};
            if(onClick!=null)button.onClick.AddListener(onClick);
            else surface.GetComponent<Image>().raycastTarget=false;
            var cap=UiPrefabLibrary.Require<UiKeycap>(surface,"Key");
            cap.gameObject.SetActive(key!=null);cap.SetResolvedLabel(key);
            if(key!=null)cap.GetComponent<LayoutElement>().preferredWidth=Mathf.Max(28,cap.GetComponentInChildren<Text>().preferredWidth+12);
            var label=UiPrefabLibrary.Require<Text>(surface,"Label");label.text=action;return label;
        }

        private static Text FooterLabel(Transform parent, string name, string value, int size)
        {
            var text = DialogueUi.Label(MenuUi.Rect(name, parent, Vector2.zero, Vector2.zero), size, Ink,
                TextAnchor.MiddleLeft, wrap: false);

            text.text = value;
            return text;
        }

        private RawImage PreviewImage(string name)
        {
            var image = UiLayout.At<RawImage>("ModelViewport",canvas.transform,name,Vector2.zero,Vector2.zero);
            image.raycastTarget = false;
            return image;
        }

        private static Text Section(RectTransform parent, string heading, Color ink)
        {
            var panel = SectionPanel(parent, heading, Vector2.zero);
            var frame = panel.GetComponentInChildren<EquipmentFrameGraphic>();
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            DialogueUi.VerticalLayout(panel.rectTransform, new RectOffset(14, 14, 12, 13), 5, false);
            var label = DialogueUi.Label(MenuUi.Rect("Heading", panel.transform, Vector2.zero, Vector2.zero), 15, ink);

            label.text = heading;
            var text = DialogueUi.Label(MenuUi.Rect("Text", panel.transform, Vector2.zero, Vector2.zero), 18, ink);
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void SetText(Text label, string value)
        {
            label.text = value;

            label.transform.parent.parent.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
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
