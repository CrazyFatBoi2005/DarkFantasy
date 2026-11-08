using UnityEngine;
namespace DarkFantasy
{
    public sealed class MagicalGlyphMotion : MonoBehaviour
    {
        [SerializeField] private Transform[] letters = new Transform[0];
        [SerializeField] private Vector3[] rest = new Vector3[0];
        [SerializeField] private Quaternion[] rotations = new Quaternion[0];
        [Header("Readable letter drift")]
        [SerializeField, Tooltip("Maximum local displacement in metres.")] private float amplitude = .006f;
        [SerializeField, Tooltip("Small independent rotation in degrees.")] private float angle = .65f;
        public void Configure(Transform[] glyphs)
        {
            letters = glyphs; rest = new Vector3[letters.Length]; rotations = new Quaternion[letters.Length];
            for (int i = 0; i < letters.Length; i++) { rest[i] = letters[i].localPosition; rotations[i] = letters[i].localRotation; }
        }
        void Update() => ApplyAtTime(Time.time);
        public void ApplyAtTime(float t)
        {
            for (int i = 0; i < letters.Length; i++) if (letters[i] != null && i < rest.Length)
            {
                float phase = i * 1.618f;
                letters[i].localPosition = rest[i] + new Vector3(Mathf.Sin(t * .43f + phase) * amplitude * .25f, Mathf.Sin(t * .72f + phase) * amplitude, Mathf.Sin(t * .51f + phase) * amplitude);
                letters[i].localRotation = rotations[i] * Quaternion.Euler(Mathf.Sin(t * .38f + phase) * angle, Mathf.Sin(t * .47f + phase) * angle, Mathf.Sin(t * .61f + phase) * angle * .5f);
            }
        }
        void OnDisable()
        { for (int i = 0; i < letters.Length; i++) if (letters[i] != null && i < rest.Length) { letters[i].localPosition = rest[i]; letters[i].localRotation = rotations[i]; } }
    }
}
