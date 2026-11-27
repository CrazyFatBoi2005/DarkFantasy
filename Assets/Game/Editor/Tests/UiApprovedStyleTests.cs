using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTests
{
    public sealed class UiApprovedStyleTests
    {
        [Test] public void WheelAssignsDistinctAnswerColorsAndKeepsTheHudInk()
        {
            var style=UiPrefabLibrary.Source<UiWheelStyle>("Dialogue/WheelDisc");
            var distinct = new HashSet<Color>();
            for (int i = 0; i < 6; i++)
            {
                Color color = style.ColorOf(i);
                Assert.That(distinct.Add(color), Is.True, $"Answer {i + 1} needs its own swatch.");
                Color.RGBToHSV(color, out _, out float saturation, out float value);
                Assert.That(saturation, Is.GreaterThan(.23f));
                Assert.That(value, Is.GreaterThan(.65f));
                Assert.That(color.a, Is.EqualTo(1f));
            }
            Assert.That(style.LabelColor,Is.EqualTo(UiPrefabLibrary.Source<Text>("Text/Hud").color));
            Assert.That(style.WinnerColor,Is.EqualTo(style.LabelColor));
            Assert.That(style.LabelColorFor(MenuUi.Ivory),Is.EqualTo(MenuUi.Background),"Light sectors need dark lettering.");
            Assert.That(style.LabelColorFor(MenuUi.Background),Is.EqualTo(style.LabelColor),"Dark sectors need the HUD ink.");
        }
        [Test]
        public void WheelPanelInheritsTheSharedRingArtAndCenterSeal()
        {
            var wheel = UiPrefabLibrary.Require<RectTransform>(UiPrefabLibrary.Source<Image>("Dialogue/WheelPanel").transform, "Wheel");
            var arc = UiPrefabLibrary.Require<Image>(wheel, "Disc/Sector 0");
            Assert.That(arc.sprite.name, Is.EqualTo("BoneWheelArc"));
            Assert.That(arc.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(arc.fillMethod, Is.EqualTo(Image.FillMethod.Radial360));
            Assert.That(arc.fillOrigin, Is.EqualTo((int)Image.Origin360.Top));
            var small = UiPrefabLibrary.Require<Image>(wheel, "Disc/Seal 0");
            var result = UiPrefabLibrary.Require<Image>(wheel, "Result seal");
            Assert.That(small.sprite, Is.SameAs(result.sprite));
            Assert.That(result.gameObject.activeSelf, Is.False, "The winner is private until the scheduled result.");
            var pointer = UiPrefabLibrary.Require<Image>(wheel, "Pointer");
            Assert.That(pointer.sprite.name, Is.EqualTo("BoneWheelSpark"));
            Assert.That(pointer.transform.parent, Is.SameAs(wheel), "The pointer must not inherit the disc rotation.");
            Assert.That(pointer.rectTransform.anchorMin.y, Is.GreaterThan(.9f));
        }

        [Test] public void GameTextRolesUseTheActualApprovedHudFontAndPalette()
        {
            var hud=AssetDatabase.LoadAssetAtPath<GameObject>(EditorTools.GameplayHudBuilder.PrefabPath).GetComponent<GameplayHudView>();
            var font=new SerializedObject(hud).FindProperty("font").objectReferenceValue;
            var ink=UiPrefabLibrary.Source<Text>("Text/Hud").color;
            var muted=UiPrefabLibrary.Source<Text>("Text/HudMeta").color;
            foreach(string role in new[]{"Body","Meta","Heading","Dialogue","Answer","Speaker","Prompt"})
            {
                var text=UiPrefabLibrary.Source<Text>("Text/"+role);
                Assert.That(text.font,Is.SameAs(font),role);
                Assert.That(text.color,Is.EqualTo(role=="Meta"?muted:ink),role);
            }
            Assert.That(UiPrefabLibrary.Source<Text>("Text/Equipment").font,Is.SameAs(Resources.Load<Font>("Fonts/PTSerif-Equipment")));
        }

        [Test] public void MissingSymbolsKeepTheRestOfTheLabelInItsAuthoredTypeface()
        {
            var text=UiPrefabLibrary.Instantiate("Text/Body",null).GetComponent<Text>();
            try
            {
                var preferred=text.font;var fallback=text.GetComponent<UiTextFallback>();
                text.text="Выбрано ✓ 12 — selected";fallback.UsePreferred(preferred);
                Assert.That(text.font,Is.SameAs(preferred));
                preferred.RequestCharactersInTexture(text.text,text.fontSize);
                Assert.That(preferred.GetCharacterInfo('✓',out var glyph,text.fontSize),Is.True);
                Assert.That(glyph.glyphWidth,Is.GreaterThan(0));
                var importer=(TrueTypeFontImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(preferred));
                Assert.That(importer.fontReferences,Does.Contain(Resources.Load<Font>("Fonts/DialogueInter")),"Glyph fallback must be bundled, not dependent on the OS.");
            }
            finally{Object.DestroyImmediate(text.gameObject);}
        }

        [Test] public void FocusAddsAFrameWithoutMultiplyingTheAlreadyPaintedPanel()
        {
            var root=UiPrefabLibrary.Instantiate("Dialogue/ChoiceRow",null);
            try
            {
                var state=root.GetComponent<UiWidgetStates>();var image=root.GetComponent<Image>();
                state.Apply(UiWidgetState.Normal);Assert.That(image.color,Is.EqualTo(Color.white));
                var frame=root.Find("Focus frame").GetComponent<Graphic>();Assert.That(frame.color.a,Is.Zero);
                state.Apply(UiWidgetState.Focused);Assert.That(image.color,Is.EqualTo(Color.white));
                Assert.That(frame.color,Is.EqualTo(UiPrefabLibrary.Source<Text>("Text/Hud").color));
                Assert.That(frame.raycastTarget,Is.False);
                Assert.That(frame.GetComponent<LayoutElement>().ignoreLayout,Is.True,"A decorative focus frame must not occupy a choice-list column.");
            }
            finally{Object.DestroyImmediate(root.gameObject);}
        }

        [TestCase("Gift from Necromancer","Hints/GrenzeGotisch-SemiBold")]
        [TestCase("Дар Некроманта","Hints/BonaNovaSC-Bold")]
        public void ShopTitleUsesTheApprovedWorldHintFaceForItsAlphabet(string value,string resource)
        {
            var root=UiPrefabLibrary.Instantiate("Text/WorldHeading",null);
            try
            {
                var text=root.GetComponent<Text>();text.text=value;
                typeof(UiWorldHeading).GetMethod("Refresh",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(root.GetComponent<UiWorldHeading>(),null);
                Assert.That(text.font,Is.SameAs(Resources.Load<Font>(resource)));
            }
            finally{Object.DestroyImmediate(root.gameObject);}
        }
    }
}
