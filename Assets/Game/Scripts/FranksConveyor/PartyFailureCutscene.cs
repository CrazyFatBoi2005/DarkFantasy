using System;
using DarkFantasy.EventFocus;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    internal sealed class PartyFailureCutscene : MonoBehaviour
    {
        internal const float Blackout = .5f;
        private const float FadeToBlackSeconds = .36f;
        internal const float Return = 9f;
        internal const float Duration = 12f;

        private double start;
        private bool networked, playing;
        private IDisposable input, actions;
        private Material picture;
        private AudioSource impact;
        private bool impactStarted;
        private float volume;
        private float Elapsed => (float)(Clock(networked) - start);
        internal bool Playing => playing;

        internal static double Clock(bool networked) => networked && NetworkManager.Singleton
            ? NetworkManager.Singleton.ServerTime.Time : Time.unscaledTimeAsDouble;

        internal void Prepare()
        {
            var shader = Resources.Load<Shader>("PartyFailure/RedMoon");
            if (shader) picture = new Material(shader);
            impact = gameObject.AddComponent<AudioSource>();
            impact.playOnAwake = false;
            impact.ignoreListenerVolume = true;
            impact.clip = Resources.Load<AudioClip>("PartyFailure/FailureImpact");
        }

        internal void Play(double at, bool online, Transform player)
        {
            if (playing || Clock(online) - at >= Duration) return;
            start = at;
            networked = online;
            volume = AudioListener.volume;
            impactStarted = false;
            input = GameplayInputGate.Acquire();
            if (player)
            {
                var gate = player.GetComponent<PlayerActionLocks>() ?? player.gameObject.AddComponent<PlayerActionLocks>();
                actions = gate.Acquire();
            }
            playing = true;
        }

        private void Update()
        {
            if (!playing) return;
            if (networked && (!NetworkManager.Singleton || !NetworkManager.Singleton.IsConnectedClient) || Elapsed >= Duration)
            {
                Stop();
                return;
            }
            float t = Elapsed;
            if (!impactStarted && t >= 0 && impact && impact.clip && t < impact.clip.length)
            {
                impactStarted = true;
                impact.volume = volume;
                impact.time = t;
                impact.Play();
            }
            AudioListener.volume = volume * (t < Blackout ? 1f - BlackoutOpacity(t) :
                Mathf.SmoothStep(0f, 1f, (t - Return) / (Duration - Return)));
        }

        private static float BlackoutOpacity(float seconds)
            => 1f - Mathf.Pow(1f - Mathf.Clamp01(seconds / FadeToBlackSeconds), 2f);

        private void OnGUI()
        {
            float t = Elapsed;
            if (!playing || t < 0f || t >= Duration || Event.current.type != EventType.Repaint) return;
            var oldDepth = GUI.depth;
            var oldColor = GUI.color;
            try
            {
                GUI.depth = -10000;
                var rect = new Rect(0, 0, Screen.width, Screen.height);
                if (t >= Blackout && t < Return && picture)
                {
                    picture.SetFloat("_Elapsed", t);
                    picture.SetFloat("_Aspect", rect.width / Mathf.Max(1f, rect.height));
                    GUI.color = Color.white;
                    Graphics.DrawTexture(rect, Texture2D.whiteTexture, picture);
                    return;
                }
                float alpha = t < Blackout ? BlackoutOpacity(t)
                    : 1f - Mathf.SmoothStep(0f, 1f, (t - Return) / (Duration - Return));
                GUI.color = new Color(0f, 0f, 0f, alpha);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
            finally
            {
                GUI.color = oldColor;
                GUI.depth = oldDepth;
            }
        }

        internal void Stop()
        {
            if (!playing) return;
            playing = false;
            if (impact) impact.Stop();
            AudioListener.volume = volume;
            actions?.Dispose();
            actions = null;
            input?.Dispose();
            input = null;
            GameplayInputGate.SuppressCurrentFrame();
        }

        private void OnDisable() => Stop();
        private void OnDestroy() { if (picture) Destroy(picture); }
    }
}
