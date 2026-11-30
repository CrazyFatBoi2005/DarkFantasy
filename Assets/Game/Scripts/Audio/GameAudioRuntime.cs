using UnityEngine;

namespace DarkFantasy.Audio
{
    [DefaultExecutionOrder(-9500), DisallowMultipleComponent]
    public sealed class GameAudioRuntime : MonoBehaviour
    {
        private static GameAudioRuntime instance;
        private AudioSource musicSource;
        private bool started;
        private float saveAt = float.PositiveInfinity;
        public AudioSource MusicSource => musicSource;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            // A persistent source keeps scene transitions from restarting or doubling the track.
            var existing = FindAnyObjectByType<GameAudioRuntime>();
            if (existing == null) new GameObject("Game Audio").AddComponent<GameAudioRuntime>();
            else existing.Initialize();
        }

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
            started = false;
            // All menu gains belong to the mixer; keep the legacy listener from attenuating twice.
            AudioListener.volume = 1f;
            if (musicSource != null) return;
            var config = GameAudioSettings.Config;
            if (config == null || config.Mixer == null || config.MusicGroup == null || config.SfxGroup == null)
            {
                Debug.LogError("[DarkFantasy] Audio configuration is missing. Run Dark Fantasy/Audio/Setup Music and SFX.");
                return;
            }
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.priority = 32;
            musicSource.outputAudioMixerGroup = config.MusicGroup;
            musicSource.volume = config.MusicGain;
            musicSource.clip = config.Music;
        }

        private void Start()
        {
            if (instance != this) return;
            // Unity initializes exposed mixer parameters after Awake/OnEnable.
            started = true;
            ApplyVolumes();
            if (musicSource != null && musicSource.clip != null) musicSource.Play();
        }

        public static void SettingsChanged()
        {
            if (instance == null) return;
            if (instance.started) instance.ApplyVolumes();
            instance.saveAt = Time.unscaledTime + .5f;
        }

        private void ApplyVolumes()
        {
            var config = GameAudioSettings.Config;
            if (config == null || config.Mixer == null) return;
            bool master = config.Mixer.SetFloat(GameAudioSettings.MasterParameter, GameAudioSettings.LinearToDecibels(GameAudioSettings.MasterVolume));
            bool music = config.Mixer.SetFloat(GameAudioSettings.MusicParameter, GameAudioSettings.LinearToDecibels(GameAudioSettings.MusicVolume));
            bool sfx = config.Mixer.SetFloat(GameAudioSettings.SfxParameter, GameAudioSettings.LinearToDecibels(GameAudioSettings.SfxVolume));
            if (!master || !music || !sfx) Debug.LogError("[DarkFantasy] MasterVolume, MusicVolume or SfxVolume is not exposed in the game AudioMixer.");
        }

        private void Update()
        {
            if (!started) Start();
            if (Time.unscaledTime < saveAt) return;
            GameAudioSettings.Save();
            saveAt = float.PositiveInfinity;
        }

        private void OnApplicationPause(bool paused) { if (paused) GameAudioSettings.Save(); }
        private void OnApplicationQuit() => GameAudioSettings.Save();
        private void OnDestroy() { if (instance == this) { GameAudioSettings.Save(); instance = null; } }
    }
}
