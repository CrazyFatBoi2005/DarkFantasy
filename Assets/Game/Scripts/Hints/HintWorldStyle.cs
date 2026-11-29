using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>The shared presentation settings for world lettering and objective drawings.</summary>
    public sealed class HintWorldStyle : ScriptableObject
    {
        internal const float DefaultLetteringSize = 1.38f;
        internal const float DefaultSpacing = .8f;
        internal const float DefaultGlyphDrift = .0048f;
        internal const float DefaultThreadWidth = .22f;

        [SerializeField, Min(.1f)] private float letteringSize = DefaultLetteringSize;
        [SerializeField] private float characterSpacing = DefaultSpacing;
        [SerializeField, Min(0f)] private float glyphDriftPerPoint = DefaultGlyphDrift;
        [SerializeField, Min(.01f)] private float signalThreadWidth = DefaultThreadWidth;

        public static HintWorldStyle Shared => Resources.Load<HintWorldStyle>("Hints/WorldHintStyle");

        public float LetteringSize => letteringSize;
        public float CharacterSpacing => characterSpacing;
        public float GlyphDriftPerPoint => glyphDriftPerPoint;
        public float SignalThreadWidth => signalThreadWidth;
    }
}
