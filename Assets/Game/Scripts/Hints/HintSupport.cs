using System;
using System.Collections.Generic;
using DarkFantasy.Dialogue;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// The ONLY place that talks to the dialogue system's speech facade. If the facade signature changes, fix this class only.
    /// Speech uses the same font and subtitle styling as dialogues; the hint system adds no text window of its own.
    /// </summary>
    public static class HintSpeechPresenter
    {
        /// <summary>The dialogue font. Used for the small skip indicator so it matches the subtitles.</summary>
        public static Font Font => DialogueSpeech.Font;

        /// <summary>Reading time of a text in seconds, from the dialogue system (2 to 14 s, 16 characters per second).</summary>
        public static float ReadingSeconds(string text) => DialogueSpeech.ReadingSeconds(text ?? string.Empty);

        /// <summary>
        /// Shows one subtitle in the dialogue look. The facade queues subtitles first in, first out and starts the visible time when a
        /// subtitle becomes visible. Disposing the handle hides it early. A duration of zero or less would mean reading time; hints always pass an explicit one.
        /// </summary>
        public static IDisposable ShowSubtitle(string speaker, string text, float seconds, bool synthesize = false,
            float voiceTempo = 0f, DialogueVoiceProfile profile = null)
            => synthesize ? DialogueSpeech.ShowVoicedSubtitle(speaker, text, seconds, voiceTempo, profile: profile)
                : DialogueSpeech.ShowSubtitle(speaker, text, seconds);
    }

    /// <summary>
    /// Optional voice audio. A line has an AudioKey; the project (or the dialogue audio system) plugs a resolver in.
    /// Clips assigned in an Inspector are registered under generated keys. Missing audio is the normal case: reading time is used.
    /// </summary>
    public static class HintAudio
    {
        private static readonly Dictionary<string, AudioClip> registered = new Dictionary<string, AudioClip>();
        /// <summary>Plug point for the future voice system: key to clip, or null.</summary>
        public static Func<string, AudioClip> Resolver;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { registered.Clear(); Resolver = null; }

        public static void Register(string key, AudioClip clip)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (clip == null) registered.Remove(key); else registered[key] = clip;
        }

        public static AudioClip Resolve(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (registered.TryGetValue(key, out var clip) && clip != null) return clip;
            return Resolver?.Invoke(key);
        }

        /// <summary>Duration of one line in seconds: explicit value, else the clip length, else reading time.</summary>
        public static float LineSeconds(HintLineDef line, string speaker = null)
        {
            if (line.Seconds > 0.01f && !float.IsNaN(line.Seconds) && !float.IsInfinity(line.Seconds)) return line.Seconds;
            var clip = Resolve(line.AudioKey);
            if (clip != null && clip.length > .05f) return clip.length;
            float reading = HintSpeechPresenter.ReadingSeconds(line.Text);
            return DialogueVoiceTimeline.ReadingSeconds(line.Text, speaker, line.VoiceTempo, reading, DialogueSpeech.MaxReadingSeconds);
        }
    }

    /// <summary>Creates the flat placeholder materials. Art replaces them through the prefab and material slots.</summary>
    public static class HintMaterials
    {
        private static readonly string[] LitShaders = { "Universal Render Pipeline/Lit", "Standard", "Sprites/Default" };
        private static readonly string[] UnlitShaders = { "Universal Render Pipeline/Unlit", "Unlit/Color", "Sprites/Default" };

        public static Material Opaque(Color color, float smoothness = .25f)
        {
            var m = new Material(Find(LitShaders)) { name = "Hint placeholder (opaque)", color = color };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            return m;
        }

        /// <summary>Opaque, unlit, flat colour. Used for thin edge lights that must never blend into a bright background.</summary>
        public static Material Unlit(Color color)
        {
            var m = new Material(Find(UnlitShaders)) { name = "Hint placeholder (unlit)" };
            SetColor(m, color);
            return m;
        }

        /// <summary>Alpha-blended, unlit, depth-tested (so geometry hides it), double sided.</summary>
        public static Material Translucent(Color color)
        {
            var shader = Find(UnlitShaders);
            var m = new Material(shader) { name = "Hint placeholder (translucent)" };
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            SetColor(m, color);
            return m;
        }

        public static void SetColor(Material m, Color color)
        {
            if (m == null) return;
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        }

        private static Shader Find(string[] names)
        {
            foreach (var n in names) { var s = Shader.Find(n); if (s != null) return s; }
            return Shader.Find("Hidden/InternalErrorShader");
        }

        /// <summary>Removes the collider of a primitive so placeholders never block anything.</summary>
        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (collider != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(collider); else UnityEngine.Object.DestroyImmediate(collider); }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition; go.transform.localScale = localScale;
            var r = go.GetComponent<Renderer>();
            if (r != null) { r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            return go;
        }
    }
}
