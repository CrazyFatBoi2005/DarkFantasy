using DarkFantasy.UI;
using System.Collections;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DarkFantasy.EditorTests
{
    public class ResponsiveMenuTests
    {
        [UnityTearDown] public IEnumerator ExitPlayAfterFailure()
        {if(Application.isPlaying)yield return new ExitPlayMode();}

        [UnityTest]
        public IEnumerator SharedButtonLabelsRemainInsideResizedMenuButtons()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            yield return new EnterPlayMode();
            var root=new GameObject("Menu label bounds test");
            var previous=EventSystem.current;
            try
            {
                var menu=root.AddComponent<AdaptiveMainMenu>();menu.Build(true);
                foreach(var page in new[]{AdaptiveMainMenu.Page.Main,AdaptiveMainMenu.Page.Play,AdaptiveMainMenu.Page.Room,AdaptiveMainMenu.Page.EntryClass})
                {
                    menu.Show(page);yield return null;Canvas.ForceUpdateCanvases();
                    foreach(var input in root.GetComponentsInChildren<InputField>())
                    {
                        var inputRect=input.GetComponent<RectTransform>();
                        var labelBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(inputRect,input.textComponent.rectTransform);
                        Assert.That(labelBounds.min.x,Is.GreaterThanOrEqualTo(inputRect.rect.xMin-.1f),input.name);
                        Assert.That(labelBounds.max.x,Is.LessThanOrEqualTo(inputRect.rect.xMax+.1f),input.name);
                    }
                    foreach(var button in root.GetComponentsInChildren<Button>())
                    {
                        var text=button.GetComponentInChildren<Text>();if(text==null)continue;
                        var rect=button.GetComponent<RectTransform>();
                        var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(rect,text.rectTransform);
                        string context=page+"/"+button.name+" button="+rect.rect+" label="+text.rectTransform.rect+" anchors="+text.rectTransform.anchorMin+".."+text.rectTransform.anchorMax;
                        Assert.That(bounds.min.x,Is.GreaterThanOrEqualTo(rect.rect.xMin-.1f),context);
                        Assert.That(bounds.max.x,Is.LessThanOrEqualTo(rect.rect.xMax+.1f),context);
                        Assert.That(bounds.min.y,Is.GreaterThanOrEqualTo(rect.rect.yMin-.1f),context);
                        Assert.That(bounds.max.y,Is.LessThanOrEqualTo(rect.rect.yMax+.1f),context);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                if(previous==null&&EventSystem.current!=null)Object.DestroyImmediate(EventSystem.current.gameObject);
            }
            yield return new ExitPlayMode();
        }

        [TestCase(1600f, 900f)]
        [TestCase(1100f, 900f)]
        [TestCase(900f, 1600f)]
        [TestCase(3440f, 1440f)]
        public void CompositionStaysInsideSafeAreaWithUniformScale(float width, float height)
        {
            var available = new Vector2(width, height);
            float scale = ResponsiveMenuLayout.FitScale(available);
            Assert.That(scale, Is.InRange(0f, 1f));
            Assert.That(ResponsiveMenuLayout.DesignSize.x * scale, Is.LessThanOrEqualTo(width - 40f + 0.01f));
            Assert.That(ResponsiveMenuLayout.DesignSize.y * scale, Is.LessThanOrEqualTo(height - 40f + 0.01f));
        }

        [Test]
        public void NotchAndSystemInsetsBecomeCorrectAnchors()
        {
            var result = ResponsiveMenuLayout.NormalizedSafeArea(new Rect(100, 50, 1800, 900), new Vector2(2000, 1000));
            Assert.That(result.xMin, Is.EqualTo(0.05f).Within(0.0001f));
            Assert.That(result.yMin, Is.EqualTo(0.05f).Within(0.0001f));
            Assert.That(result.xMax, Is.EqualTo(0.95f).Within(0.0001f));
            Assert.That(result.yMax, Is.EqualTo(0.95f).Within(0.0001f));
        }

        [Test]
        public void InvalidScreenDoesNotProduceInfiniteAnchors()
        {
            Assert.That(ResponsiveMenuLayout.NormalizedSafeArea(new Rect(), Vector2.zero), Is.EqualTo(new Rect(0, 0, 1, 1)));
            Assert.That(ResponsiveMenuLayout.FitScale(Vector2.zero), Is.Zero);
        }
    }
}
