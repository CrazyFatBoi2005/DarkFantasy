using UnityEngine;
using UnityEngine.Audio;

namespace DarkFantasy.Audio
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Audio Configuration")]
    public sealed class GameAudioConfig : ScriptableObject
    {
        [Header("Mixer routing")]
        [SerializeField] private AudioMixer mixer;
        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup sfxGroup;
        [Header("Background music")]
        [SerializeField] private AudioClip music;
        [SerializeField, Range(0f, 1f), Tooltip("Track gain before the player's Music volume setting.")]
        private float musicGain = .2f;

        public AudioMixer Mixer => mixer;
        public AudioMixerGroup MusicGroup => musicGroup;
        public AudioMixerGroup SfxGroup => sfxGroup;
        public AudioClip Music => music;
        public float MusicGain => musicGain;
    }
}
