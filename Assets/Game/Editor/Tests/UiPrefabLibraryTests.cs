using System.Linq;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTests
{
    public sealed class UiPrefabLibraryTests
    {
        [Test] public void SharedSourcesHaveNoMissingScriptsOrUnassignedFonts()
        {
            var sources=Resources.LoadAll<GameObject>("UI/Library");Assert.That(sources.Length,Is.GreaterThan(32));
            foreach(var source in sources)
            {
                Assert.That(source.GetComponentsInChildren<Component>(true).All(c=>c!=null),Is.True,source.name);
                foreach(var text in source.GetComponentsInChildren<Text>(true))
                {Assert.That(text.font,Is.Not.Null,source.name);Assert.That(text.GetComponent<UiTextFallback>(),Is.Not.Null,source.name);}
            }
        }
        [Test] public void SizesAreVariantsAndDialogueContainsSharedInstances()
        {
            var body=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Resources/UI/Library/Text/Body18.prefab");
            Assert.That(PrefabUtility.GetPrefabAssetType(body),Is.EqualTo(PrefabAssetType.Variant));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(body).name,Is.EqualTo("Body"));
            var caption=UiPrefabLibrary.Instantiate("Dialogue/Caption",null);
            try
            {
                var text=UiPrefabLibrary.Require<Text>(caption,"Content/Text");
                Assert.That(PrefabUtility.IsPartOfPrefabInstance(text),Is.True);
                Assert.That(text.font,Is.EqualTo(UiPrefabLibrary.Source<Text>("Text/Dialogue").font));
            }
            finally{Object.DestroyImmediate(caption.gameObject);}
        }
        [Test] public void BundledFontsCoverBothAlphabetsAndFallbackCoversControlSymbols()
        {
            const string sample="АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ абвгдеёжзийклмнопрстуфхцчшщъыьэюя ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz 0123456789 × … —";
            foreach(string role in new[]{"Hud","Body","Equipment"})Assert.That(UiTextFallback.Covers(UiPrefabLibrary.Source<Text>("Text/"+role).font,sample),Is.True,role);
            Assert.That(UiTextFallback.Covers(UiPrefabLibrary.Source<Text>("Text/Body").font,"✓ ↑↓←→"),Is.True);
        }
        [Test] public void OverlayClipsTextureUvsKeepsDrawOrderAndHidesUnusedEntries()
        {
            var overlay=new UiOverlaySurface("Overlay clipping regression",100);
            try
            {
                overlay.Begin(1);
                overlay.Texture("Art",new Rect(-10,-20,100,80),Texture2D.whiteTexture,clip:new Rect(0,0,400,400));
                overlay.Label("Control",new Rect(0,0,90,26),"Close");overlay.End();
                var canvas=GameObject.Find("Overlay clipping regression");
                var image=canvas.GetComponentInChildren<RawImage>();
                Assert.That(image.rectTransform.rect.size,Is.EqualTo(new Vector2(90,60)));
                Assert.That(image.uvRect.x,Is.EqualTo(.1f).Within(.0001f));
                Assert.That(image.uvRect.y,Is.Zero.Within(.0001f));
                Assert.That(image.uvRect.width,Is.EqualTo(.9f).Within(.0001f));
                Assert.That(image.uvRect.height,Is.EqualTo(.75f).Within(.0001f));
                Assert.That(image.transform.GetSiblingIndex(),Is.LessThan(canvas.transform.Find("Safe area/Control").GetSiblingIndex()));
                overlay.Begin(1);overlay.End();Assert.That(canvas.activeSelf,Is.False);
            }
            finally{overlay.Dispose();}
        }
        [Test]
        public void OverlayRasterizesGlyphsAtDisplayScaleAndKeepsTheSafeOrigin()
        {
            using var overlay = new UiOverlaySurface("Native text scale regression", 120);
            overlay.Begin(.85f, new Vector2(17, 29));
            overlay.Label("Objective", new Rect(0, 0, 300, 44), "Follow the lower passage");
            overlay.End();

            var canvas = GameObject.Find("Native text scale regression").GetComponent<Canvas>();
            var safe = (RectTransform)canvas.transform.Find("Safe area");
            var label = safe.GetComponentInChildren<Text>();
            Assert.That(label.GetGenerationSettings(Vector2.zero).scaleFactor, Is.EqualTo(.85f));
            Assert.That(safe.localScale, Is.EqualTo(Vector3.one));
            Assert.That(Vector2.Distance(safe.anchoredPosition * canvas.scaleFactor, new Vector2(17, -29)),
                Is.LessThan(.001f));
        }

        [Test]
        public void AtlasKeyboardOrderSkipsDecorativeHintsAndFitsTheCurrentCloseLabel()
        {
            using var overlay = new UiOverlaySurface("Atlas controls regression", 110);
            const string key = "K";
            const string text = "Закрыть / RightBracket";
            overlay.Begin(1);
            overlay.Button("Farm", new Rect(10, 10, 100, 26), "Farm");
            overlay.Button("Intake", new Rect(110, 10, 100, 26), "Intake");
            overlay.Hint("Pan", new Rect(10, 40, 100, 26), "RMB", "Pan");
            overlay.Hint("Close", new Rect(110, 40, UiOverlaySurface.HintWidth(key, text), 26), key, text, keyboard: true);
            overlay.End();

            var root = GameObject.Find("Atlas controls regression").transform.Find("Safe area");
            var farm = root.Find("Farm").GetComponent<Button>();
            var intake = root.Find("Intake").GetComponent<Button>();
            var close = root.Find("Close").GetComponent<Button>();
            Assert.That(farm.navigation.selectOnDown, Is.SameAs(intake));
            Assert.That(intake.navigation.selectOnDown, Is.SameAs(close));
            Assert.That(close.navigation.selectOnUp, Is.SameAs(intake));
            Assert.That(root.Find("Pan").GetComponent<Button>().navigation.mode, Is.EqualTo(Navigation.Mode.None));
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)close.transform);
            var label = close.transform.Find("Label").GetComponent<Text>();
            var corners = new Vector3[4];
            label.rectTransform.GetWorldCorners(corners);
            float textRight = corners[2].x;
            Assert.That(label.rectTransform.rect.width, Is.GreaterThanOrEqualTo(label.preferredWidth - .01f));
            ((RectTransform)close.transform).GetWorldCorners(corners);
            Assert.That(textRight, Is.LessThanOrEqualTo(corners[2].x + .01f));
        }

        [Test]
        public void RestoredBackdropUsesPointFilteredOrbGlassBehindEveryShopState()
        {
            var backdrop = UiPrefabLibrary.Source<Image>("Shop/Backdrop");
            Assert.That(backdrop.sprite.name, Is.EqualTo("OrbGlass"));
            Assert.That(backdrop.sprite.texture.height, Is.EqualTo(224));
            Assert.That(backdrop.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(backdrop.color, Is.EqualTo(Color.white));
            Assert.That(backdrop.raycastTarget, Is.False);
            Assert.That(backdrop.GetComponent<AspectRatioFitter>().aspectMode, Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent));
        }

        [Test]
        public void DialoguePromptInheritsTheSamePanelUsedByHudAndAtlas()
        {
            var prompt = UiPrefabLibrary.Source<Image>("Dialogue/Prompt");
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(prompt), Is.SameAs(UiPrefabLibrary.Source<Image>("Panel")));
        }

        [Test] public void GeneratedExampleExists()
            => Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(DarkFantasy.EditorTools.UiPrefabGalleryBuilder.ScenePath),Is.Not.Null);
    }
}
