using TMPro;
using UnityEngine;

namespace DarkFantasy
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MagicalWayfindingSign : MonoBehaviour
    {
        [Header("Destination")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 targetPosition = Vector3.right * 10;
        [SerializeField] private bool useWorldPosition = true;
        [Header("Appearance")]
        [SerializeField] private string label = "Frank's Farm";
        [SerializeField, Min(0)] private float turnSpeed = 100;
        [SerializeField] private Transform heading;
        [SerializeField] private TMP_Text[] labels;

        public Transform Target { get => target; set => target = value; }
        public string Label { get => label; set { label = value; ApplyLabel(); } }
        public void SetWorldDestination(Vector3 position) { target = null; targetPosition = position; useWorldPosition = true; }
        public void Configure(Transform pivot, TMP_Text[] text) { heading = pivot; labels = text; ApplyLabel(); }
        public static bool TryResolveHeading(Vector3 origin, Vector3 destination, out Quaternion rotation)
        {
            var direction = destination - origin;
            direction.y = 0;
            rotation = Quaternion.identity;
            if (direction.sqrMagnitude < .0001f) return false;
            // The arrow mesh points along local +X, not Unity's forward axis.
            rotation = Quaternion.LookRotation(Vector3.Cross(direction.normalized, Vector3.up), Vector3.up);
            return true;
        }
        private void OnEnable() { ApplyLabel(); Tick(0, true); }
        private bool labelRefreshPending;
        private void OnValidate() { turnSpeed = Mathf.Max(0, turnSpeed); labelRefreshPending = true; }
        private void ApplyLabel()
        {
            if (labels != null) foreach (var text in labels) if (text != null && text.text != label) text.text = label;
            foreach (var glyphs in GetComponentsInChildren<MagicalGlyphLabel>(true)) glyphs.SetText(label);
        }
        private void Update() { if (labelRefreshPending) { labelRefreshPending = false; ApplyLabel(); } Tick(Time.deltaTime, !Application.isPlaying); }
        public void Tick(float deltaTime, bool snap = false)
        {
            if (heading == null || (target == null && !useWorldPosition)) return;
            if (!TryResolveHeading(heading.position, target != null ? target.position : targetPosition, out var rotation)) return;
            heading.rotation = snap ? rotation : Quaternion.RotateTowards(heading.rotation, rotation, turnSpeed * Mathf.Max(0, deltaTime));
        }
    }
}
