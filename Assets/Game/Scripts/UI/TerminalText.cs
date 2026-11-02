using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Scrambles rendered glyphs without modifying the logical label or input value.</summary>
    public sealed class TerminalText : Text
    {
        public const int WrongAttempts = 5;
        const string Candidates = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789@#$%&?ЖЯФЦШ";
        [Header("Typing")]
        [SerializeField, Tooltip("Seconds each wrong/correct glyph remains visible; five wrong glyphs precede the correct one.")]
        private float glyphInterval = 0.012f;
        [SerializeField, Tooltip("Show editable input immediately while the user is typing.")]
        private bool editableValue;
        float nextStepAt;
        int currentStep;
#if UNITY_EDITOR
        public int ReviewStep { get; set; } = -1;
#endif
        bool revealing;
        public bool IsRevealing => revealing;
        public bool EditableValue { get => editableValue; set => editableValue = value; }

        public void Replay()
        {
            currentStep = 0;
            nextStepAt = Time.unscaledTime + Mathf.Max(0.001f, glyphInterval);
            revealing = true;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Replay();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || !revealing) return;
            var input = editableValue ? GetComponentInParent<InputField>() : null;
            if (input != null && input.isFocused)
            {
                revealing = false;
                SetVerticesDirty();
                return;
            }
            if (Time.unscaledTime < nextStepAt) return;
            // At most one attempt per frame: a hitch must not skip the five visible wrong glyphs.
            nextStepAt = Time.unscaledTime + Mathf.Max(0.001f, glyphInterval);
            currentStep++;
            if (currentStep >= VisibleGlyphCount(m_Text) * (WrongAttempts + 1)) revealing = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            var input = editableValue ? GetComponentInParent<InputField>() : null;
            int step = currentStep;
            bool active = Application.isPlaying && revealing;
#if UNITY_EDITOR
            if (ReviewStep >= 0) { step = ReviewStep; active = true; }
#endif
            if (!active || (input != null && input.isFocused))
            {
                base.OnPopulateMesh(vertices);
                return;
            }
            string source = m_Text;
            try
            {
                // Layout, localization, networking and InputField continue to read the real source.
                m_Text = Frame(source, step, GetHashCode());
                base.OnPopulateMesh(vertices);
            }
            finally { m_Text = source; }
        }

        public static int VisibleGlyphCount(string source)
        {
            int count = 0;
            if (source != null)
                foreach (char value in source) if (!char.IsWhiteSpace(value)) count++;
            return count;
        }

        public static string Frame(string source, int step, int seed)
        {
            if (string.IsNullOrEmpty(source)) return source ?? "";
            step = Mathf.Max(0, step);
            int resolved = step / (WrongAttempts + 1);
            int attempt = step % (WrongAttempts + 1);
            var result = new StringBuilder(source.Length);
            int index = 0;
            foreach (char target in source)
            {
                if (char.IsWhiteSpace(target)) { result.Append(target); continue; }
                if (index < resolved || (index == resolved && attempt == WrongAttempts)) result.Append(target);
                else if (index > resolved) result.Append(' ');
                else result.Append(WrongGlyph(target, index, attempt, seed));
                index++;
            }
            return result.ToString();
        }

        static char WrongGlyph(char target, int index, int attempt, int seed)
        {
            // A private deterministic sequence avoids changing the game's random-number stream.
            uint hash = unchecked((uint)seed * 747796405u + (uint)index * 2891336453u);
            int start = (int)(hash % (uint)Candidates.Length);
            // The 47-character alphabet is prime-sized: every non-zero stride is a permutation.
            int stride = 1 + (int)((hash >> 8) % (uint)(Candidates.Length - 1));
            int offset = 0;
            int seen = 0;
            while (true)
            {
                char candidate = Candidates[(start + offset++ * stride) % Candidates.Length];
                if (candidate == target) continue;
                if (seen++ == attempt) return candidate;
            }
        }
    }
}
