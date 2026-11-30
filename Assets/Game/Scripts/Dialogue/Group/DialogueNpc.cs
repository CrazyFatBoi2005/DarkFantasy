using System;
using UnityEngine;

namespace DarkFantasy.Dialogue
{
    [DisallowMultipleComponent]
    public sealed class DialogueNpc : MonoBehaviour
    {
        [Serializable]
        private struct Conversation
        {
            public string id;
            public TextAsset text;
        }

        [SerializeField] private string speakerName;
        [SerializeField] private DialogueVoiceProfile voice;
        [SerializeField] private Conversation[] conversations = Array.Empty<Conversation>();

        public string SpeakerName => speakerName;
        public DialogueVoiceProfile Voice => voice?.PitchHz > 0f ? voice : null;

        public DialogueVoiceProfile VoiceFor(string speaker)
            => Voice != null && (string.Equals(speaker, speakerName, StringComparison.OrdinalIgnoreCase) ||
                Voice.Matches(speaker)) ? Voice : null;

        public TextAsset Dialogue(string id)
        {
            foreach (var entry in conversations)
                if (string.Equals(entry.id, id, StringComparison.Ordinal)) return entry.text;
            return null;
        }
    }
}
