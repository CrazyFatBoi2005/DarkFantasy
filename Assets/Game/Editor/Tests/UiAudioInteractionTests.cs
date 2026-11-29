using System;
using System.Collections;
using System.Reflection;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class UiAudioInteractionTests
    {
        private static readonly Assembly RuntimeAssembly = typeof(UiSoundSlider).Assembly;
        private static readonly Type Audio = RuntimeAssembly.GetType("DarkFantasy.UI.UiAudio");
        private static readonly Type Cue = RuntimeAssembly.GetType("DarkFantasy.UI.UiCue");
        private const BindingFlags StaticInternal = BindingFlags.Static | BindingFlags.NonPublic;

        [Test]
        public void EachUiCueLoadsAnImportedClip()
        {
            var load = Audio.GetMethod("Clip", StaticInternal);
            foreach (var cue in Enum.GetValues(Cue))
                Assert.That(load.Invoke(null, new[] { cue }), Is.InstanceOf<AudioClip>(), cue.ToString());
        }

        [UnityTest]
        public IEnumerator SharedSliderSoundsOnChangedReleaseAndKeyboardStep()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();

            float previousVolume = AudioListener.volume;
            AudioListener.volume = 1f;
            MenuUi.EnsureEventSystem();
            var canvas = MenuUi.Canvas("Slider audio test", null, 100);
            try
            {
                var slider = UiLayout.At<UiSoundSlider>("Slider", canvas.transform, "Volume",
                    new Vector2(220, 40), new Vector2(40, -40));
                slider.SetValueWithoutNotify(0f);
                Canvas.ForceUpdateCanvases();
                Assert.That(Played("Adjust"), Is.False, "Setting a saved value is silent.");

                var track = (RectTransform)slider.transform;
                var x = track.rect.xMax - 12f;
                var screen = RectTransformUtility.WorldToScreenPoint(null, track.TransformPoint(new Vector3(x, track.rect.center.y)));
                var pointer = new PointerEventData(EventSystem.current) { position = screen, button = PointerEventData.InputButton.Left };
                ExecuteEvents.Execute<IPointerDownHandler>(slider.gameObject, pointer, ExecuteEvents.pointerDownHandler);
                Assert.That(slider.value, Is.GreaterThan(0f));
                Assert.That(Played("Adjust"), Is.False, "Pointer-down can change the value before release.");
                ExecuteEvents.Execute<IPointerUpHandler>(slider.gameObject, pointer, ExecuteEvents.pointerUpHandler);
                Assert.That(Played("Adjust"), Is.True);

                yield return null;
                slider.SetValueWithoutNotify(0f);
                var axis = new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Right };
                ExecuteEvents.Execute<IMoveHandler>(slider.gameObject, axis, ExecuteEvents.moveHandler);
                Assert.That(slider.value, Is.GreaterThan(0f));
                Assert.That(Played("Adjust"), Is.True);

                yield return null;
                slider.SetValueWithoutNotify(slider.maxValue);
                ExecuteEvents.Execute<IMoveHandler>(slider.gameObject, axis, ExecuteEvents.moveHandler);
                Assert.That(Played("Adjust"), Is.False, "A step past the limit does not play.");
            }
            finally
            {
                AudioListener.volume = previousVolume;
                Object.DestroyImmediate(canvas.gameObject);
            }
            yield return new ExitPlayMode();
        }

        private static bool Played(string name)
        {
            int cueBit = 1 << Convert.ToInt32(Enum.Parse(Cue, name));
            return (int)Audio.GetField("frame", StaticInternal).GetValue(null) == Time.frameCount
                && ((int)Audio.GetField("playedThisFrame", StaticInternal).GetValue(null) & cueBit) != 0;
        }
    }
}
