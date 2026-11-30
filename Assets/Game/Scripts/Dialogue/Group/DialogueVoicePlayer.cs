using System;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    internal sealed class DialogueVoicePlayer
    {
        private const int SampleRate = 22050;
        private const float MinPulseGap = .025f;

        private DialogueVoiceTimeline timeline;
        private AudioSource source;
        private AudioClip clip;
        private double startAt;
        private bool revealed, useAudioClock;

        public bool IsRevealing => timeline != null && VisibleLength < timeline.Text.Length;
        public bool IsPresenting => IsRevealing || !revealed && clip && source && source.isPlaying;
        public bool RevealedByInput { get; private set; }
        public int VisibleLength => timeline == null ? int.MaxValue
            : revealed ? timeline.Text.Length : timeline.VisibleLength((useAudioClock ? AudioSettings.dspTime : Time.unscaledTimeAsDouble) - startAt);

        public void Play(GameObject host, string speaker, string text, float tempo, float available = float.PositiveInfinity,
            float elapsed = 0f, float? unduckedVolume = null, DialogueVoiceProfile profile = null)
        {
            Stop();
            if (string.IsNullOrWhiteSpace(text)) return;
            var settings = DialogueVoiceSettings.Current;
            var voice = profile ?? settings.Resolve(speaker);
            timeline = new DialogueVoiceTimeline(text, voice, tempo, available - DialogueVoiceTimeline.LeadIn);
            double delay = DialogueVoiceTimeline.LeadIn - elapsed;
            startAt = Time.unscaledTimeAsDouble + delay;
            if (timeline.Duration <= 0f && timeline.Count > 1)
            {
                revealed = true;
                return;
            }

            if (settings.Volume <= 0f) return;
            clip = Synthesize(timeline, voice);
            if (clip == null) return;
            if (-delay >= clip.length) return;
            if (source == null)
            {
                source = host.AddComponent<AudioSource>();
                DarkFantasy.Audio.GameAudioSettings.RouteSfx(source);
                source.playOnAwake = false;
                source.spatialBlend = 0f;
            }
            source.ignoreListenerVolume = unduckedVolume.HasValue;
            source.volume = settings.Volume * (unduckedVolume ?? 1f);
            source.clip = clip;
            useAudioClock = true;
            startAt = AudioSettings.dspTime + delay;
            if (delay >= 0d) source.PlayScheduled(startAt);
            else
            {
                source.timeSamples = Mathf.Min(clip.samples - 1, Mathf.RoundToInt((float)-delay * clip.frequency));
                source.Play();
            }
        }

        public bool Reveal()
        {
            if (!IsPresenting) return false;
            RevealedByInput = true;
            revealed = true;
            StopAudio();
            return true;
        }

        public void Stop()
        {
            timeline = null;
            RevealedByInput = false;
            revealed = false;
            useAudioClock = false;
            StopAudio();
        }

        private void StopAudio()
        {
            if (source != null && source.clip == clip)
            {
                source.Stop();
                source.clip = null;
            }
            if (clip != null) UnityEngine.Object.Destroy(clip);
            clip = null;
        }

        private static AudioClip Synthesize(DialogueVoiceTimeline line, DialogueVoiceProfile voice)
        {
            float pulse = Mathf.Clamp(voice.PulseSeconds, .02f, .18f);
            var samples = new float[Mathf.CeilToInt((line.Duration + pulse) * SampleRate)];
            float lastPulse = -1f;
            for (int i = 0; i < line.Count; i++)
            {
                float time = line.TimeOf(i);
                if (!line.IsVoiced(i) || time - lastPulse < MinPulseGap) continue;
                float pitch = voice.PitchHz * Mathf.Pow(2f, (line.PitchVariation(i) - .5f) * (.21f + .72f * voice.Irregularity));
                float duration = i + 1 < line.Count ? Mathf.Min(pulse, Mathf.Max(.027f, line.TimeOf(i + 1) - time)) : pulse;
                WritePulse(samples, Mathf.RoundToInt(time * SampleRate), pitch, duration, voice.Grain);
                lastPulse = time;
            }
            if (lastPulse < 0f) return null;
            var result = AudioClip.Create("Dialogue voice", samples.Length, 1, SampleRate, false);
            result.SetData(samples, 0);
            return result;
        }

        private static void WritePulse(float[] samples, int start, float hz, float duration, float grain)
        {
            int length = Mathf.Min(Mathf.RoundToInt(duration * SampleRate), samples.Length - start);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)SampleRate;
                float phase = 2f * Mathf.PI * hz * t;
                float attack = Mathf.Min(1f, t / .006f);
                float decay = 1f - i / (float)length;
                float wave = .74f * Mathf.Sin(phase + grain * Mathf.Sin(45f * t))
                    + .23f * Mathf.Sin(phase * 2f) + grain * .23f * Mathf.Sin(phase * 3.02f)
                    + grain * .12f * Mathf.Sin(phase * 5.12f);
                samples[start + i] += .52f * wave * attack * decay * decay;
            }
        }

        // Transparent glyphs keep the full line's wrapping and panel height while it is being revealed.
        internal static void SetVisibleText(Text label, string text, int visibleLength)
        {
            text = text ?? "";
            bool partial = visibleLength < text.Length;
            bool useRichText = partial && text.IndexOf('<') < 0;
            label.supportRichText = useRichText;
            if (!partial) label.text = text;
            else if (!useRichText) label.text = text.Substring(0, visibleLength);
            else label.text = text.Insert(visibleLength, "<color=#00000000>") + "</color>";
        }
    }
}
