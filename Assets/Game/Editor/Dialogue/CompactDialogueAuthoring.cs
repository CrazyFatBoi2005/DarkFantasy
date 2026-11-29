using System;
using DarkFantasy.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    public static class CompactDialogueAuthoring
    {
        private const string Library = "Assets/Game/Resources/UI/Library/";

        [MenuItem("Dark Fantasy/UI/Apply Compact Dialogue Layout")]
        public static void Apply()
        {
            Edit("Text/Dialogue", root => MatchBodySize(root.GetComponent<Text>(), "Body28"));
            Edit("Text/Answer", root => MatchBodySize(root.GetComponent<Text>(), "Body24"));
            Edit("Text/Speaker", root =>
            {
                var label = root.GetComponent<Text>();
                MatchBodySize(label, "Body20");
                label.color = AshenUi.Speaker;
            });
            Edit("Dialogue/Subtitle", root =>
                UiPrefabLibrary.Require<Text>(root.transform, "Speaker").color = AshenUi.Speaker);
            Edit("Dialogue/Panel", root =>
            {
                var rect = root.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(1380f, rect.sizeDelta.y);
                var layout = root.GetComponent<VerticalLayoutGroup>();
                layout.spacing = 3;
                layout.padding = new RectOffset(20, 20, 10, 9);
                var source = UiPrefabLibrary.Source<Image>("Panel");
                var image = root.GetComponent<Image>() ?? root.AddComponent<Image>();
                image.sprite = source.sprite;
                image.type = source.type;
                image.color = source.color;
                image.raycastTarget = false;
            });
            Edit("Dialogue/ChoiceViewport", root =>
            {
                ClearViewport(root.GetComponent<ScrollRect>());
                var settings = new SerializedObject(root.GetComponent<UiChoiceViewport>());
                settings.FindProperty("maximumHeight").floatValue = 144f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            });
            Edit("Dialogue/ChoiceRow", root =>
            {
                var layout = root.GetComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(2, 2, 3, 3);
                layout.spacing = 9;
                UiPrefabLibrary.Require<LayoutElement>(root.transform, "Text").preferredWidth = 0f;
                var voters = UiPrefabLibrary.Require<LayoutElement>(root.transform, "Voters");
                voters.minWidth = voters.preferredWidth = 170f;
                var settings = new SerializedObject(root.GetComponent<UiWidgetStates>());
                settings.FindProperty("normalFill").colorValue = Color.clear;
                settings.FindProperty("focusedFill").colorValue = new Color(1, 1, 1, .07f);
                settings.FindProperty("selectedFill").colorValue = new Color(1, 1, 1, .12f);
                settings.FindProperty("primaryInk").colorValue = UiPrefabLibrary.Source<Text>("Text/HudMeta").color;
                settings.FindProperty("accentInk").colorValue = UiPrefabLibrary.Source<Text>("Text/Hud").color;
                // Choice numbers and selection marks remain readable without an individual row border.
                var frame = root.transform.Find("Focus frame");
                if (frame != null) frame.gameObject.SetActive(false);
                settings.ApplyModifiedPropertiesWithoutUndo();
                root.GetComponent<UiWidgetStates>().Apply(UiWidgetState.Normal);
            });
            Edit("Dialogue/Footer", root =>
            {
                var buttons = root.transform.Find("Buttons");
                var hint = (root.transform.Find("Hint") ?? buttons.Find("Hint")).GetComponent<Text>();
                hint.transform.SetParent(buttons, false);
                hint.alignment = TextAnchor.MiddleLeft;
                var element = hint.GetComponent<LayoutElement>() ?? hint.gameObject.AddComponent<LayoutElement>();
                element.minWidth = 0;
                element.flexibleWidth = 1;
            });
            Edit("Dialogue/WheelPanel", root =>
            {
                var rect = root.GetComponent<RectTransform>();
                UiLayout.Stretch(rect);
                var image = root.GetComponent<Image>();
                image.sprite = null;
                image.type = Image.Type.Simple;
                image.color = new Color32(12, 15, 22, 248);
                Place(root, "Title", 0, 333, 1120, 44, .5f);
                Place(root, "Wheel", -562, 245, 340, 340, 0f).localScale = Vector3.one * 1.4f;
                var legend = Place(root, "Legend", -20, 207, 672, 414, 0f);
                ClearViewport(legend.GetComponent<ScrollRect>());
                Place(root, "Sync", 0, -260, 1120, 24, .5f);
                Place(root, "Footer", 0, -300, 1210, 50, .5f);
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Updated the shared dialogue surface, inline responses and wheel layout.");
        }

        private static void MatchBodySize(Text label, string variant)
        {
            var body = UiPrefabLibrary.Source<Text>("Text/" + variant);
            label.font = body.font;
            label.fontSize = body.fontSize;
        }

        private static void ClearViewport(ScrollRect scroll)
        {
            scroll.viewport.GetComponent<Image>().color = Color.clear;
        }

        private static RectTransform Place(GameObject root, string name, float x, float y, float width, float height, float horizontalPivot)
        {
            var rect = UiPrefabLibrary.Require<RectTransform>(root.transform, name);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(horizontalPivot, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Edit(string resource, Action<GameObject> change)
        {
            string path = Library + resource + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                change(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
