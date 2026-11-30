using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.UI
{
    internal enum UiCue { Select, Confirm, Open, Close, Back, Denied, Equip, Purchase, Ping, RevealSector, Tick, TickAlternate, Result, Adjust, Advance, Connected }

    /// <summary>Player-local UI feedback, using the master volume and a single shared source for one-shots.</summary>
    internal static class UiAudio
    {
        private const string Root = "Audio/KenneyInterface/";
        private static readonly Dictionary<UiCue, AudioClip> clips = new Dictionary<UiCue, AudioClip>();
        private static AudioSource player;
        private static int frame = -1;
        private static int playedThisFrame;

        internal static AudioClip Clip(UiCue cue)
        {
            if (clips.TryGetValue(cue, out var clip) && clip != null) return clip;
            string name = cue switch
            {
                UiCue.Select => "select_008",
                UiCue.Confirm => "switch_006",
                UiCue.Open => "open_001",
                UiCue.Close => "close_001",
                UiCue.Back => "back_003",
                UiCue.Denied => "error_004",
                UiCue.Equip => "drop_003",
                UiCue.Purchase => "glass_003",
                UiCue.Ping => "glass_005",
                UiCue.RevealSector => "drop_002",
                UiCue.Tick => "tick_002",
                UiCue.TickAlternate => "tick_004",
                UiCue.Result => "pluck_002",
                UiCue.Adjust => "switch_002",
                UiCue.Advance => "click_004",
                UiCue.Connected => "confirmation_002",
                _ => throw new ArgumentOutOfRangeException(nameof(cue))
            };
            clips[cue] = clip = Resources.Load<AudioClip>(Root + name);
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip;
        }

        internal static void Play(UiCue cue, float volume = .3f)
        {
            if (!Application.isPlaying || AudioListener.volume <= 0f) return;
            if (frame != Time.frameCount) { frame = Time.frameCount; playedThisFrame = 0; }
            int mask = 1 << (int)cue;
            if ((playedThisFrame & mask) != 0) return;
            var clip = Clip(cue);
            if (clip == null) return;
            if (player == null)
            {
                var root = new GameObject("UI Audio");
                UnityEngine.Object.DontDestroyOnLoad(root);
                player = AddSource(root, 1f);
            }
            playedThisFrame |= mask;
            player.PlayOneShot(clip, volume);
        }

        internal static AudioSource AddSource(GameObject owner, float volume)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            DarkFantasy.Audio.GameAudioSettings.RouteSfx(source);
            return source;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            clips.Clear();
            player = null;
            frame = -1;
            playedThisFrame = 0;
        }
    }
}
