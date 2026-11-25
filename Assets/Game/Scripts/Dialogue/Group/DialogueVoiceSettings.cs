using System;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    [Serializable]
    public sealed class DialogueVoiceProfile
    {
        [SerializeField, Tooltip("Speaker names or identifiers that use this voice.")] private string[] speakers;
        [SerializeField, Range(40f, 650f)] private float pitchHz;
        [SerializeField, Range(4f, 40f)] private float lettersPerSecond;
        [SerializeField, Range(.02f, .18f)] private float pulseSeconds;
        [SerializeField, Range(0f, 1f), Tooltip("Strength of the brighter harmonics and rasp.")] private float grain;
        [SerializeField, Range(0f, 1f), Tooltip("Variation in spacing and pitch between letters.")] private float irregularity;

        public float PitchHz => pitchHz;
        public float LettersPerSecond => lettersPerSecond;
        public float PulseSeconds => pulseSeconds;
        public float Grain => grain;
        public float Irregularity => irregularity;

        internal DialogueVoiceProfile(float pitchHz, float lettersPerSecond, float pulseSeconds, float grain,
            float irregularity, params string[] speakers)
        {
            this.speakers = speakers;
            this.pitchHz = pitchHz;
            this.lettersPerSecond = lettersPerSecond;
            this.pulseSeconds = pulseSeconds;
            this.grain = grain;
            this.irregularity = irregularity;
        }

        internal bool Matches(string speaker)
        {
            if (speakers == null) return false;
            foreach (string alias in speakers)
                if (!string.IsNullOrWhiteSpace(alias) && string.Equals(alias, speaker, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }

    [CreateAssetMenu(menuName = "Dark Fantasy/Dialogue Voice Settings")]
    public sealed class DialogueVoiceSettings : ScriptableObject
    {
        [SerializeField, Range(0f, 1f)] private float volume = .6f;
        [SerializeField] private DialogueVoiceProfile defaultVoice = new DialogueVoiceProfile(166f, 19f, .055f, .24f, .14f);
        [SerializeField] private DialogueVoiceProfile[] voices =
        {
            new DialogueVoiceProfile(53f, 8f, .135f, .36f, .84f, "Frank", "Фрэнк"),
            new DialogueVoiceProfile(122f, 14f, .072f, .18f, .16f, "Necromancer", "Некромант"),
            new DialogueVoiceProfile(364f, 20f, .038f, .61f, .32f, "Raven", "Ворон"),
            new DialogueVoiceProfile(148f, 17f, .06f, .45f, .32f, "Old Worker", "Старый Рабочий"),
            new DialogueVoiceProfile(179f, 20f, .048f, .42f, .18f, "Страж ворот", "Страж"),
            new DialogueVoiceProfile(139f, 15f, .068f, .38f, .38f, "Старый привратник", "Привратник"),
            new DialogueVoiceProfile(224f, 19f, .05f, .38f, .20f, "Watcher")
        };

        private static DialogueVoiceSettings current;

        public float Volume => volume;

        internal static DialogueVoiceSettings Current
        {
            get
            {
                if (current == null)
                {
                    current = Resources.Load<DialogueVoiceSettings>("DialogueVoiceSettings");
                    if (current == null)
                    {
                        current = CreateInstance<DialogueVoiceSettings>();
                        current.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
                return current;
            }
        }

        public DialogueVoiceProfile Resolve(string speaker)
        {
            if (voices != null)
                foreach (var voice in voices)
                    if (voice != null && voice.Matches(speaker?.Trim()))
                        return voice;
            return defaultVoice;
        }
    }
}
