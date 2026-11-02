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
        [SerializeField, Tooltip("Target time for the entire menu to finish revealing, independent of frame rate.")]
        private float revealDuration = 2.5f;
        [SerializeField, Tooltip("Show editable input immediately while the user is typing.")]
        private bool editableValue;
        float startedAt;
        int revealSteps;
        int currentStep;
#if UNITY_EDITOR
        public int ReviewStep { get; set; } = -1;
#endif
        bool revealing;
        public bool IsRevealing => revealing;
        public bool EditableValue { get => editableValue; set => editableValue = value; }

        public void Replay() => Replay(revealDuration, VisibleGlyphCount(m_Text));

        public void Replay(float duration, int menuGlyphCount)
        {
            revealDuration = Mathf.Max(0.01f, duration);
            revealSteps = CompletionStep(menuGlyphCount);
            startedAt = Time.unscaledTime;
            currentStep = 0;
            revealing = true;
            SetVerticesDirty();
        }

        public static int CompletionStep(int glyphCount) => Mathf.Max(0, glyphCount - 1 + WrongAttempts);

        public static int StepAtTime(float elapsed, float duration, int glyphCount)
        {
            return Mathf.FloorToInt(Mathf.Max(0f, elapsed) / Mathf.Max(0.01f, duration) * CompletionStep(glyphCount));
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
            float elapsed = Time.unscaledTime - startedAt;
            int step = Mathf.FloorToInt(Mathf.Max(0f, elapsed) / revealDuration * revealSteps);
            if (elapsed >= revealDuration) revealing = false;
            if (step == currentStep && revealing) return;
            currentStep = step;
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

            var result = new StringBuilder(source.Length);
            int index = 0;
            foreach (char target in source)
            {
                if (char.IsWhiteSpace(target)) { result.Append(target); continue; }
                int age = step - index;
                if (age >= WrongAttempts) result.Append(target);
                else if (age < 0) result.Append(' ');
                else result.Append(WrongGlyph(target, index, age, seed));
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
