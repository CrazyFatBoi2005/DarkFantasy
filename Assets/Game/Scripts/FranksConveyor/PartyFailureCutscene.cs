using System;
using DarkFantasy.Dialogue;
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
        private const float FirstLine = 1.15f, SecondLine = 3.75f, EndOfSpeech = 6.65f;
        private const string Snapped = "All threads have snapped.", Anchor = "Return to the last anchor.";
        internal const float Return = 7.3f;
        internal const float Duration = 8.6f;

        private double start;
        private bool networked, playing;
        private IDisposable input, actions;
        private Material picture;
        private AudioSource sequenceAudio;
        private bool sequenceStarted;
        private readonly DialogueVoicePlayer voice = new DialogueVoicePlayer();
        private string caption;
        private GUIStyle subtitle;
        private float volume;
        private float Elapsed => (float)(Clock(networked) - start);
        internal bool Playing => playing;

        internal static double Clock(bool networked) => networked && NetworkManager.Singleton
            ? NetworkManager.Singleton.ServerTime.Time : Time.unscaledTimeAsDouble;

        internal void Prepare()
        {
            var shader = Resources.Load<Shader>("PartyFailure/RedMoon");
            if (shader)
            {
                picture = new Material(shader);
                picture.SetTexture("_Iris", Resources.Load<Texture2D>("PartyFailure/MoonIris"));
                picture.SetTexture("_Sclera", Resources.Load<Texture2D>("PartyFailure/MoonSclera"));
                picture.SetTexture("_Lids", Resources.Load<Texture2D>("PartyFailure/MoonLids"));
            }
            sequenceAudio = gameObject.AddComponent<AudioSource>();
            sequenceAudio.playOnAwake = false;
            sequenceAudio.ignoreListenerVolume = true;
            sequenceAudio.clip = Resources.Load<AudioClip>("PartyFailure/MoonEyeSequence");
        }

        internal void Play(double at, bool online, Transform player)
        {
            if (playing || Clock(online) - at >= Duration) return;
            start = at;
            networked = online;
            volume = AudioListener.volume;
            sequenceStarted = false;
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
            if (!sequenceStarted && t >= 0 && sequenceAudio && sequenceAudio.clip && t < sequenceAudio.clip.length)
            {
                sequenceStarted = true;
                sequenceAudio.volume = volume;
                sequenceAudio.time = t;
                sequenceAudio.Play();
            }
            UpdateSpeech(t);
            AudioListener.volume = volume * (t < Blackout ? 1f - BlackoutOpacity(t) :
                Mathf.SmoothStep(0f, 1f, (t - Return) / (Duration - Return)));
        }

        private void UpdateSpeech(float t)
        {
            string next = t < FirstLine || t >= EndOfSpeech ? null : t < SecondLine ? Snapped : Anchor;
            if (next == caption) return;
            caption = next;
            if (caption == null) { voice.Stop(); return; }
            bool first = caption == Snapped;
            float cue = first ? FirstLine : SecondLine;
            voice.Play(gameObject, "Necromancer", caption, 1f, (first ? SecondLine : EndOfSpeech) - cue,
                elapsed: t - cue, unduckedVolume: volume);
        }

        private void DrawCaption(Rect screen)
        {
            if (caption == null) return;
            subtitle ??= new GUIStyle(GUI.skin.label) { font = MenuUi.Font, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(), clipping = TextClipping.Overflow };
            subtitle.fontSize = Mathf.Max(14, Mathf.RoundToInt(Mathf.Min(screen.height / 32f, screen.width / 21f)));
            subtitle.normal.textColor = AshenUi.Bone;
            var safe = Screen.safeArea;
            float width = subtitle.CalcSize(new GUIContent(caption)).x;
            var rect = new Rect(safe.center.x - width / 2f, screen.height - safe.yMax + safe.height * .79f,
                width + 2f, subtitle.fontSize * 1.8f);
            int length = Mathf.Min(caption.Length, voice.VisibleLength);
            GUI.Label(rect, length == caption.Length ? caption : caption.Substring(0, length), subtitle);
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
                    DrawCaption(rect);
                    return;
                }
                float alpha = t < Blackout ? BlackoutOpacity(t)
                    : 1f - Mathf.SmoothStep(0f, 1f, (t - Return) / (Duration - Return));
                GUI.color = new Color(0f, 0f, 0f, alpha);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = Color.white;
                DrawCaption(rect);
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
            voice.Stop();
            caption = null;
            if (sequenceAudio) sequenceAudio.Stop();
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
