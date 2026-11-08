using UnityEngine;
namespace DarkFantasy.Noise
{
    public sealed class NoiseSourcesHud : MonoBehaviour
    {
        [SerializeField] NoiseEmitter[] sources;
        [SerializeField] NoiseListener[] listeners;
        public void Configure(NoiseEmitter[] emitters, NoiseListener[] observers) { sources = emitters; listeners = observers; }
        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(440, 300, 420, 400), GUI.skin.box);
            GUILayout.Label("World sources (offline or host)");
            if (sources != null) foreach (var source in sources)
                if (source != null && GUILayout.Button(source.name + " / " + source.Kind)) source.Emit();
            GUILayout.Label("Independent subscribers (confirmed events only)");
            if (listeners != null) foreach (var listener in listeners)
            {
                if (listener == null) continue;
                listener.enabled = GUILayout.Toggle(listener.enabled, listener.name);
                GUILayout.Label($"Count {listener.Count}, last {listener.Last.Kind} / {listener.Last.Source}");
            }
            GUILayout.EndArea();
        }
    }
}
