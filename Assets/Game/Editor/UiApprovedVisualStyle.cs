using System;
using System.Linq;
using DarkFantasy.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class UiApprovedVisualStyle
    {
        private const string Library = "Assets/Game/Resources/UI/Library/";
        private const string GlyphFont = "Assets/Game/Art/Fonts/Resources/Fonts/DialogueInter.ttf";

        [MenuItem("Dark Fantasy/UI/Apply Approved Visual Sources")]
        public static void Apply()
        {
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/UI/AshenEquipment/GameplayHud.prefab").GetComponent<GameplayHudView>();
            var source = new SerializedObject(hud);
            string fontPath = AssetDatabase.GetAssetPath(source.FindProperty("font").objectReferenceValue);
            var panel = (Sprite)source.FindProperty("panel").objectReferenceValue;
            ConfigureGlyphFallback(fontPath);
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            var glyphFont = AssetDatabase.LoadAssetAtPath<Font>(GlyphFont);
            var ink = UiPrefabLibrary.Source<Text>("Text/Hud").color;
            var muted = UiPrefabLibrary.Source<Text>("Text/HudMeta").color;

            foreach(string role in new[]{"Body","Meta","Heading","Dialogue","Answer","Speaker","Prompt"})
            {
                string path = Library + "Text/" + role + ".prefab";
                Edit(path, root =>
                {
                    var text = root.GetComponent<Text>();
                    text.font = font; text.color = role == "Meta" ? muted : ink;
                    ConfigureLabel(text, font, glyphFont);
                });
            }
            CreateWorldHeading(glyphFont, ink);

            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{Library.TrimEnd('/')}))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                // The accepted cloth theme owns its own typeface and material palette.
                if(path.Contains("Equipment")) continue;
                Edit(path, root =>
                {
                    foreach(var text in root.GetComponentsInChildren<Text>(true))
                        if(text.font == glyphFont) ConfigureLabel(text, font, glyphFont);
                    foreach(var image in root.GetComponentsInChildren<Image>(true))
                        if(image.sprite == panel && image.color.r < .2f && image.color.g < .2f && image.color.b < .2f)
                            image.color = Color.white;
                    foreach(var canvas in root.GetComponentsInChildren<Canvas>(true)) canvas.pixelPerfect = true;
                    foreach(var state in root.GetComponentsInChildren<UiWidgetStates>(true))
                        ConfigureState(state, ink, muted);
                    foreach(var wheel in root.GetComponentsInChildren<UiWheelStyle>(true))
                    {
                        var data=new SerializedObject(wheel);
                        var palette=new[]{MenuUi.Ivory,muted,MenuUi.Muted,AshenUi.Rule,AshenUi.Selection,MenuUi.Background};
                        var colors=data.FindProperty("colors");colors.arraySize=palette.Length;
                        for(int i=0;i<palette.Length;i++) colors.GetArrayElementAtIndex(i).colorValue=palette[i];
                        data.FindProperty("labelColor").colorValue=ink;data.FindProperty("winnerColor").colorValue=ink;
                        data.FindProperty("darkLabelColor").colorValue=MenuUi.Background;
                        data.ApplyModifiedPropertiesWithoutUndo();
                    }
                });
            }
            Edit(Library+"Shop/Window.prefab", root =>
            {
                var old = root.transform.Find("Title");
                if(old == null) throw new InvalidOperationException("Shop title binding missing");
                if(old.GetComponent<UiWorldHeading>() != null) return;
                var previous = (RectTransform)old;
                var title = UiPrefabLibrary.Instantiate("Text/WorldHeading",root.transform);
                title.name = "Title"; title.SetSiblingIndex(old.GetSiblingIndex());
                title.anchorMin=previous.anchorMin; title.anchorMax=previous.anchorMax; title.pivot=previous.pivot;
                title.sizeDelta=previous.sizeDelta; title.anchoredPosition=previous.anchoredPosition;
                title.GetComponent<Text>().fontSize=old.GetComponent<Text>().fontSize;
                Object.DestroyImmediate(old.gameObject);
            });
            CompactDialogueAuthoring.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Applied approved HUD font/ink, panel sprite, focus frames and world-hint shop heading to the shared UI sources.");
        }

        private static void ConfigureLabel(Text text, Font preferred, Font glyphFont)
        {
            text.font=preferred;
            var component=text.GetComponent<UiTextFallback>();
            if(component == null) component=text.gameObject.AddComponent<UiTextFallback>();
            var data=new SerializedObject(component);
            data.FindProperty("preferred").objectReferenceValue=preferred;
            data.FindProperty("fallback").objectReferenceValue=glyphFont;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureGlyphFallback(string fontPath)
        {
            var glyphImporter=(TrueTypeFontImporter)AssetImporter.GetAtPath(GlyphFont);
            if(glyphImporter.fontTextureCase != FontTextureCase.Dynamic || !glyphImporter.includeFontData)
            {
                glyphImporter.fontTextureCase=FontTextureCase.Dynamic;
                glyphImporter.includeFontData=true;
                EditorUtility.SetDirty(glyphImporter);
                AssetDatabase.WriteImportSettingsIfDirty(GlyphFont);
                glyphImporter.SaveAndReimport();
            }
            var importer=(TrueTypeFontImporter)AssetImporter.GetAtPath(fontPath);
            var fallback=AssetDatabase.LoadAssetAtPath<Font>(GlyphFont);
            const string name="Inter";
            if(importer.fontReferences.Contains(fallback) && importer.fontNames.Contains(name)) return;
            importer.fontReferences=importer.fontReferences.Concat(new[]{fallback}).Distinct().ToArray();
            importer.fontNames=importer.fontNames.Concat(new[]{name}).Distinct().ToArray();
            EditorUtility.SetDirty(importer);
            AssetDatabase.WriteImportSettingsIfDirty(fontPath);
            importer.SaveAndReimport();
        }

        private static void CreateWorldHeading(Font glyphFont, Color ink)
        {
            Font Face(string resource)
            {
                var source=Resources.Load<Font>(resource);
                if(source != null) return source;
                var asset=Resources.Load<TMP_FontAsset>(resource);
                if(asset == null) throw new InvalidOperationException("Missing approved world font "+resource);
                var font=asset.sourceFontFile;
                if(font == null) font=AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(asset.creationSettings.sourceFontFileGUID));
                if(font == null) throw new InvalidOperationException("World font source file missing "+resource);
                return font;
            }
            var latin=Face("Hints/GrenzeGotisch-SemiBold");
            var cyrillic=Face("Hints/BonaNovaSC-Bold");
            string path=Library+"Text/WorldHeading.prefab";
            bool contents=AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            GameObject root=!contents
                ? (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Library+"Text/Heading.prefab"))
                : PrefabUtility.LoadPrefabContents(path);
            try
            {
                root.name="World heading";
                root.GetComponent<Text>().color=ink;
                ConfigureLabel(root.GetComponent<Text>(),latin,glyphFont);
                var heading=root.GetComponent<UiWorldHeading>() ?? root.AddComponent<UiWorldHeading>();
                var data=new SerializedObject(heading);
                data.FindProperty("latin").objectReferenceValue=latin;
                data.FindProperty("cyrillic").objectReferenceValue=cyrillic;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { if(contents) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
        }

        private static void ConfigureState(UiWidgetStates state, Color ink, Color muted)
        {
            var data=new SerializedObject(state);
            var backing=data.FindProperty("backing").objectReferenceValue as Image;
            if(backing == null || backing.sprite == null) return;
            foreach(string field in new[]{"normalFill","focusedFill","selectedFill"}) data.FindProperty(field).colorValue=Color.white;
            data.FindProperty("primaryInk").colorValue=ink;
            data.FindProperty("secondaryInk").colorValue=muted;
            data.FindProperty("accentInk").colorValue=ink;
            var frame=state.transform.Find("Focus frame");
            if(frame == null)
            {
                frame=UiPrefabLibrary.Instantiate("EquipmentFrame",state.transform);
                frame.name="Focus frame";UiLayout.Stretch((RectTransform)frame);
                frame.GetComponent<EquipmentFrameGraphic>().Configure(ink,1,0,false);
                frame.GetComponent<Graphic>().raycastTarget=false;
            }
            data.FindProperty("focusFrame").objectReferenceValue=frame.GetComponent<Graphic>();
            data.ApplyModifiedPropertiesWithoutUndo();
            var layout=frame.GetComponent<LayoutElement>() ?? frame.gameObject.AddComponent<LayoutElement>();
            layout.ignoreLayout=true;
            frame.GetComponent<Graphic>().color=Color.clear;
        }

        private static void Edit(string path, Action<GameObject> change)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try { change(root); PrefabUtility.SaveAsPrefabAsset(root,path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
