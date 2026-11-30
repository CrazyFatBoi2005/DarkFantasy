using System.Collections;
using System.Linq;
using DarkFantasy.Audio;
using DarkFantasy.Items;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DarkFantasy.EditorTests
{
    public class GameAudioTests
    {
        private readonly string[] keys = { GameAudioSettings.MasterPreference, GameAudioSettings.MusicPreference, GameAudioSettings.SfxPreference };
        private float[] previous;
        private bool[] existed;
        private float listenerVolume;

        [SetUp]
        public void PreservePreferences()
        {
            previous = keys.Select(k => PlayerPrefs.GetFloat(k)).ToArray();
            existed = keys.Select(PlayerPrefs.HasKey).ToArray();
            listenerVolume = AudioListener.volume;
        }

        [TearDown]
        public void RestorePreferences()
        {
            for (int i = 0; i < keys.Length; i++)
                if (existed[i]) PlayerPrefs.SetFloat(keys[i], previous[i]); else PlayerPrefs.DeleteKey(keys[i]);
            AudioListener.volume = listenerVolume;
            GameAudioRuntime.SettingsChanged();
            GameAudioSettings.Save();
        }

        [TestCase(0f, -80f)]
        [TestCase(.000001f, -80f)]
        [TestCase(.1f, -20f)]
        [TestCase(.5f, -6.0206f)]
        [TestCase(1f, 0f)]
        [TestCase(-1f, -80f)]
        [TestCase(2f, 0f)]
        [TestCase(float.NaN, 0f)]
        [TestCase(float.PositiveInfinity, 0f)]
        public void LinearGainHasSafeDecibelRangeAndMute(float gain, float expected)
        {
            Assert.That(GameAudioSettings.LinearToDecibels(gain), Is.EqualTo(expected).Within(.0001f));
        }

        [Test]
        public void IndependentPreferencesKeepLegacyMasterAndSafeDefaults()
        {
            foreach (var key in keys) PlayerPrefs.DeleteKey(key);
            Assert.That(GameAudioSettings.MusicVolume, Is.EqualTo(1f));
            Assert.That(GameAudioSettings.SfxVolume, Is.EqualTo(1f));
            GameAudioSettings.SetMasterVolume(.37f);
            GameAudioSettings.SetMusicVolume(0f);
            GameAudioSettings.SetSfxVolume(.65f);
            GameAudioSettings.Save();
            Assert.That(PlayerPrefs.GetFloat(keys[0]), Is.EqualTo(.37f));
            Assert.That(GameAudioSettings.MusicVolume, Is.Zero);
            Assert.That(GameAudioSettings.SfxVolume, Is.EqualTo(.65f));
            Assert.That(AudioListener.volume, Is.EqualTo(listenerVolume), "Mixer settings must not add a second listener gain");
            PlayerPrefs.SetFloat(keys[1], float.NaN);
            PlayerPrefs.SetFloat(keys[2], -2f);
            Assert.That(GameAudioSettings.MusicVolume, Is.EqualTo(1f));
            Assert.That(GameAudioSettings.SfxVolume, Is.Zero);
        }

        [Test]
        public void MixerAssetAndStoneRouteUseDistinctBuses()
        {
            var config = GameAudioSettings.Config;
            Assert.That(config, Is.Not.Null);
            Assert.That(config.Mixer, Is.Not.Null);
            Assert.That(config.Music, Is.Not.Null);
            Assert.That(config.MusicGroup.name, Is.EqualTo("Music"));
            Assert.That(config.SfxGroup.name, Is.EqualTo("SFX"));
            Assert.That(config.MusicGroup, Is.Not.SameAs(config.SfxGroup));
            Assert.That(config.MusicGroup.audioMixer, Is.SameAs(config.Mixer));
            Assert.That(config.SfxGroup.audioMixer, Is.SameAs(config.Mixer));
            var master = config.Mixer.FindMatchingGroups("Master").Single(g => g.name == "Master");
            var children = new SerializedObject(master).FindProperty("m_Children");
            var childGroups = Enumerable.Range(0, children.arraySize)
                .Select(i => children.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            Assert.That(childGroups, Does.Contain(config.MusicGroup));
            Assert.That(childGroups, Does.Contain(config.SfxGroup));
            var stone = new GameObject("Mixer stone");
            try
            {
                stone.AddComponent<StoneImpactAudio>().ConfigureSource();
                Assert.That(stone.GetComponent<AudioSource>().outputAudioMixerGroup, Is.SameAs(config.SfxGroup));
                Assert.That(stone.GetComponent<AudioSource>().ignoreListenerVolume, Is.False);
            }
            finally { Object.DestroyImmediate(stone); }
        }

        [Test]
        public void SettingsSlidersApplyIndependentlyAndReopenWithSavedValues()
        {
            var host = new GameObject("Audio menu test");
            var menu = host.AddComponent<AdaptiveMainMenu>();
            try
            {
                menu.Build(true);
                menu.Show(AdaptiveMainMenu.Page.Settings);
                var sliders = menu.MenuCanvas.GetComponentsInChildren<Slider>();
                Assert.That(sliders.Length, Is.EqualTo(3));
                sliders.Single(s => s.name == "Master volume").value = .45f;
                sliders.Single(s => s.name == "Music volume").value = .23f;
                sliders.Single(s => s.name == "SFX volume").value = .76f;
                var masterSlider = sliders.Single(s => s.name == "Master volume");
                var musicSlider = sliders.Single(s => s.name == "Music volume");
                var sfxSlider = sliders.Single(s => s.name == "SFX volume");
                masterSlider.value = 0f;
                Assert.That(musicSlider.value, Is.EqualTo(.23f));
                Assert.That(sfxSlider.value, Is.EqualTo(.76f));
                masterSlider.value = .45f;
                musicSlider.value = .12f;
                Assert.That(masterSlider.value, Is.EqualTo(.45f));
                Assert.That(sfxSlider.value, Is.EqualTo(.76f));
                musicSlider.value = .23f;
                sfxSlider.value = .18f;
                Assert.That(masterSlider.value, Is.EqualTo(.45f));
                Assert.That(musicSlider.value, Is.EqualTo(.23f));
                sfxSlider.value = .76f;
                foreach (var slider in sliders)
                {
                    var corners = new Vector3[4];
                    var track = slider.GetComponent<RectTransform>();
                    var handle = slider.handleRect;
                    Assert.That(handle.IsChildOf(track), Is.True, $"{slider.name} must reference its own handle");
                    foreach (float endpoint in new[] { 0f, 1f })
                    {
                        slider.SetValueWithoutNotify(endpoint);
                        track.ForceUpdateRectTransforms();
                        // The shared screen-space Canvas stores zero scale until Unity supplies a display.
                        // Compose the real handle-to-track hierarchy without crossing that singular root in batch mode.
                        var toTrack = Matrix4x4.identity;
                        for (Transform part = handle; part != track; part = part.parent)
                            toTrack = Matrix4x4.TRS(part.localPosition, part.localRotation, part.localScale) * toTrack;
                        handle.GetLocalCorners(corners);
                        for (int i = 0; i < corners.Length; i++)
                        {
                            corners[i] = toTrack.MultiplyPoint3x4(corners[i]);
                            Assert.That(corners[i].x, Is.InRange(track.rect.xMin - .01f, track.rect.xMax + .01f), slider.name);
                            Assert.That(corners[i].y, Is.InRange(track.rect.yMin - .01f, track.rect.yMax + .01f), slider.name);
                        }
                        float edge = endpoint == 0f ? corners.Min(c => c.x) : corners.Max(c => c.x);
                        Assert.That(edge, Is.EqualTo(endpoint == 0f ? track.rect.xMin : track.rect.xMax).Within(.01f),
                            $"{slider.name} handle at {endpoint} must reach the edge of its own track");
                    }
                }
                Assert.That(GameAudioSettings.MasterVolume, Is.EqualTo(.45f));
                Assert.That(GameAudioSettings.MusicVolume, Is.EqualTo(.23f));
                Assert.That(GameAudioSettings.SfxVolume, Is.EqualTo(.76f));
                menu.HandleBack();
                menu.Show(AdaptiveMainMenu.Page.Settings);
                sliders = menu.MenuCanvas.GetComponentsInChildren<Slider>();
                Assert.That(sliders.Single(s => s.name == "Music volume").value, Is.EqualTo(.23f));
                Assert.That(sliders.Single(s => s.name == "SFX volume").value, Is.EqualTo(.76f));
                menu.SetLanguage("ru", false);
                Assert.That(menu.MenuCanvas.GetComponentsInChildren<Text>().Any(t => t.text == "МУЗЫКА"), Is.True);
                menu.SetLanguage("en", false);
                Assert.That(menu.MenuCanvas.GetComponentsInChildren<Text>().Any(t => t.text == "MUSIC"), Is.True);
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void SharedInterfaceSourceUsesTheEffectsBus()
        {
            var owner = new GameObject("UI bus routing");
            try
            {
                var type = typeof(AdaptiveMainMenu).Assembly.GetType("DarkFantasy.UI.UiAudio");
                var source = (AudioSource)type.GetMethod("AddSource", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                    .Invoke(null, new object[] { owner, .4f });
                Assert.That(source.outputAudioMixerGroup, Is.SameAs(GameAudioSettings.Config.SfxGroup));
                Assert.That(source.volume, Is.EqualTo(.4f));
                Assert.That(source.spatialBlend, Is.Zero);
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [UnityTest]
        public IEnumerator RoutedOneShotCleansUpWhileGameTimeIsStopped()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            float previousScale = Time.timeScale;
            var clip = AudioClip.Create("SFX cleanup probe", 2205, 1, 22050, false);
            AudioSource source = null;
            try
            {
                Time.timeScale = 0f;
                source = GameAudioSettings.PlaySfxAtPoint(clip, Vector3.one, .3f);
                Assert.That(source.outputAudioMixerGroup, Is.SameAs(GameAudioSettings.Config.SfxGroup));
                Assert.That(source.spatialBlend, Is.EqualTo(1f));
                Assert.That(source.volume, Is.EqualTo(.3f));
                yield return new WaitForSecondsRealtime(.4f);
                yield return null;
                Assert.That(source == null, Is.True, "Finished spatial sound must be reclaimed at timeScale zero");
            }
            finally
            {
                Time.timeScale = previousScale;
                if (source != null) Object.Destroy(source.gameObject);
                Object.Destroy(clip);
            }
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator RuntimeRestoresMixerBeforePlaybackAndSurvivesSceneChange()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameAudioSettings.SetMasterVolume(.81f);
            GameAudioSettings.SetMusicVolume(0f);
            GameAudioSettings.SetSfxVolume(.5f);
            GameAudioSettings.Save();
            yield return new EnterPlayMode();
            yield return null;
            var listener = new GameObject("Audio integration listener", typeof(AudioListener));
            Object.DontDestroyOnLoad(listener);
            var runtime = Object.FindAnyObjectByType<GameAudioRuntime>();
            Assert.That(runtime, Is.Not.Null);
            Assert.That(runtime.MusicSource.isPlaying, Is.True);
            Assert.That(runtime.MusicSource.loop, Is.True);
            Assert.That(runtime.MusicSource.ignoreListenerVolume, Is.False);
            Assert.That(runtime.MusicSource.outputAudioMixerGroup, Is.SameAs(GameAudioSettings.Config.MusicGroup));
            var mixer = GameAudioSettings.Config.Mixer;
            Assert.That(AudioListener.volume, Is.EqualTo(1f));
            Assert.That(mixer.GetFloat(GameAudioSettings.MasterParameter, out float master), Is.True);
            Assert.That(master, Is.EqualTo(GameAudioSettings.LinearToDecibels(.81f)).Within(.001f));
            Assert.That(mixer.GetFloat(GameAudioSettings.MusicParameter, out float music), Is.True);
            Assert.That(music, Is.EqualTo(-80f));
            Assert.That(mixer.GetFloat(GameAudioSettings.SfxParameter, out float sfx), Is.True);
            Assert.That(sfx, Is.EqualTo(-6.0206f).Within(.001f));
            GameAudioSettings.SetMusicVolume(.25f);
            GameAudioSettings.SetSfxVolume(0f);
            Assert.That(mixer.GetFloat(GameAudioSettings.MusicParameter, out music), Is.True);
            Assert.That(music, Is.EqualTo(-12.0412f).Within(.001f));
            Assert.That(mixer.GetFloat(GameAudioSettings.SfxParameter, out sfx), Is.True);
            Assert.That(sfx, Is.EqualTo(-80f));
            GameAudioSettings.SetMasterVolume(0f);
            Assert.That(AudioListener.volume, Is.EqualTo(1f));
            Assert.That(mixer.GetFloat(GameAudioSettings.MasterParameter, out master), Is.True);
            Assert.That(master, Is.EqualTo(-80f));
            Assert.That(mixer.GetFloat(GameAudioSettings.MusicParameter, out music), Is.True);
            Assert.That(music, Is.EqualTo(-12.0412f).Within(.001f));
            Assert.That(mixer.GetFloat(GameAudioSettings.SfxParameter, out sfx), Is.True);
            Assert.That(sfx, Is.EqualTo(-80f));
            GameAudioSettings.SetSfxVolume(.75f);
            Assert.That(GameAudioSettings.MusicVolume, Is.EqualTo(.25f));
            Assert.That(GameAudioSettings.MasterVolume, Is.Zero);
            Assert.That(mixer.GetFloat(GameAudioSettings.MasterParameter, out master), Is.True);
            Assert.That(master, Is.EqualTo(-80f), "The common master remains muted when a category changes");
            Assert.That(mixer.GetFloat(GameAudioSettings.SfxParameter, out sfx), Is.True);
            Assert.That(sfx, Is.EqualTo(GameAudioSettings.LinearToDecibels(.75f)).Within(.001f));
            GameAudioSettings.SetMasterVolume(.6f);
            Assert.That(GameAudioSettings.MusicVolume, Is.EqualTo(.25f));
            Assert.That(GameAudioSettings.SfxVolume, Is.EqualTo(.75f));
            Assert.That(mixer.GetFloat(GameAudioSettings.MasterParameter, out master), Is.True);
            Assert.That(master, Is.EqualTo(GameAudioSettings.LinearToDecibels(.6f)).Within(.001f));
            var previousScene = SceneManager.GetActiveScene();
            var nextScene = SceneManager.CreateScene("Audio transition test");
            SceneManager.SetActiveScene(nextScene);
            yield return SceneManager.UnloadSceneAsync(previousScene);
            Assert.That(Object.FindObjectsByType<GameAudioRuntime>().Length, Is.EqualTo(1));
            Assert.That(runtime.MusicSource.isPlaying, Is.True);
            Object.Destroy(listener);
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
