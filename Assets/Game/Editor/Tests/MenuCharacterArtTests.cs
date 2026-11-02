using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.EditorTests
{
    public class MenuCharacterArtTests
    {
        GameObject root;
        [SetUp]
        public void SetUp() => root = new GameObject("Art test", typeof(RectTransform));
        [TearDown] public void TearDown() => Object.DestroyImmediate(root);
        (MenuCharacterArt motion, RawImage image, Button button) Choice(string name)
        {
            var owner = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(MenuCharacterArt));
            owner.transform.SetParent(root.transform, false);
            var child = new GameObject("Art", typeof(RectTransform), typeof(RawImage));
            child.transform.SetParent(owner.transform, false);
            var image = child.GetComponent<RawImage>();
            var motion = owner.GetComponent<MenuCharacterArt>();
            motion.Bind(image);
            return (motion, image, owner.GetComponent<Button>());
        }
        [Test]
        public void SelectingAnotherChoiceMakesPreviousSmallAndGray()
        {
            var first = Choice("Host"); var second = Choice("Join");
            first.motion.OnSelect(null);
            second.motion.OnSelect(null);
            Assert.That(first.image.material.GetFloat("_Saturation"), Is.Zero);
            Assert.That(first.image.rectTransform.localScale.x, Is.EqualTo(0.55f).Within(0.001f));
            Assert.That(second.image.material.GetFloat("_Saturation"), Is.EqualTo(1f));
            Assert.That(second.image.rectTransform.localScale.x, Is.GreaterThan(1f));
        }
        [Test]
        public void PointerHoverUsesTheSameExclusiveSelectionAsKeyboard()
        {
            var first = Choice("Host"); var second = Choice("Join");
            first.motion.OnSelect(null);
            second.motion.OnPointerEnter(new PointerEventData(null));
            Assert.That(first.image.material.GetFloat("_Saturation"), Is.Zero);
            Assert.That(second.image.material.GetFloat("_Saturation"), Is.EqualTo(1f));
        }
        [Test]
        public void EditingAFieldKeepsLastChosenCardEmphasized()
        {
            var first = Choice("Host");
            first.motion.OnSelect(null); first.motion.OnDeselect(null);
            Assert.That(first.image.material.GetFloat("_Saturation"), Is.EqualTo(1f));
        }
        [Test]
        public void DisabledChoiceCannotStealFocus()
        {
            var first = Choice("Host"); var second = Choice("Join");
            first.motion.OnSelect(null);
            second.button.interactable = false;
            second.motion.OnPointerEnter(new PointerEventData(null));
            Assert.That(first.image.material.GetFloat("_Saturation"), Is.EqualTo(1f));
            Assert.That(second.image.material.GetFloat("_Saturation"), Is.Zero);
        }
    }
}
