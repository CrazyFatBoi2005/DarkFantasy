using UnityEngine;

namespace DarkFantasy.Audio
{
    public static class GameAudioSettings
    {
        internal const float FootstepGain = .25f;
        public const string MasterPreference = "DarkFantasy.MasterVolume";
        public const string MusicPreference = "DarkFantasy.MusicVolume";
        public const string SfxPreference = "DarkFantasy.SfxVolume";
        public const string MasterParameter = "MasterVolume";
        public const string MusicParameter = "MusicVolume";
        public const string SfxParameter = "SfxVolume";
        public const string ConfigResource = "Audio/GameAudioConfig";
        public const float MinimumDecibels = -80f;
        private static GameAudioConfig config;

        public static GameAudioConfig Config => config != null ? config : config = Resources.Load<GameAudioConfig>(ConfigResource);
        public static float MasterVolume => SanitizeVolume(PlayerPrefs.GetFloat(MasterPreference, 1f));
        public static float MusicVolume => SanitizeVolume(PlayerPrefs.GetFloat(MusicPreference, 1f));
        public static float SfxVolume => SanitizeVolume(PlayerPrefs.GetFloat(SfxPreference, 1f));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => config = null;

        public static float SanitizeVolume(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp01(value);

        public static float LinearToDecibels(float value)
        {
            value = SanitizeVolume(value);
            return value <= 0f ? MinimumDecibels : Mathf.Max(MinimumDecibels, 20f * Mathf.Log10(value));
        }

        public static void SetMasterVolume(float value)
        {
            PlayerPrefs.SetFloat(MasterPreference, SanitizeVolume(value));
            GameAudioRuntime.SettingsChanged();
        }

        public static void SetMusicVolume(float value)
        {
            PlayerPrefs.SetFloat(MusicPreference, SanitizeVolume(value));
            GameAudioRuntime.SettingsChanged();
        }

        public static void SetSfxVolume(float value)
        {
            PlayerPrefs.SetFloat(SfxPreference, SanitizeVolume(value));
            GameAudioRuntime.SettingsChanged();
        }

        public static void RouteSfx(AudioSource source)
        {
            if (source != null && Config != null) source.outputAudioMixerGroup = Config.SfxGroup;
        }

        public static AudioSource PlaySfxAtPoint(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip == null) return null;
            var owner = new GameObject("SFX one shot");
            owner.transform.position = position;
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.volume = volume;
            source.clip = clip;
            RouteSfx(source);
            source.Play();
            owner.AddComponent<SfxOneShot>();
            return source;
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
