using UnityEngine;

namespace DarkFantasy.Audio
{
    [DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
    public sealed class SfxOneShot : MonoBehaviour
    {
        private AudioSource source;
        private void Awake() => source = GetComponent<AudioSource>();

        private void Update()
        {
            // Scaled Destroy delays leak paused-game sounds; listener pause must still preserve the clip.
            if (!AudioListener.pause && !source.isPlaying) Destroy(gameObject);
        }
    }
}
