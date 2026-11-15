using UnityEngine;

namespace DarkFantasy.Skeleton
{
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class SkeletonRevivePreviewCamera : MonoBehaviour
    {
        public SkeletonBody Subject { get; set; }
        public Camera PreviewView => preview;
        private Camera preview, source;
        private bool sourceWasEnabled;

        private void OnEnable()
        {
            if (!source) return;
            sourceWasEnabled = source.enabled;
            source.enabled = false;
            if (preview) preview.enabled = true;
        }

        private void LateUpdate()
        {
            if (!Subject || !Subject.PlayerView) return;
            if (!preview)
            {
                source = Subject.PlayerView;
                sourceWasEnabled = source.enabled;
                var go = new GameObject("Revival preview camera") { hideFlags = HideFlags.DontSave };
                preview = go.AddComponent<Camera>();
                preview.CopyFrom(source);
                preview.cullingMask = ~0;
                source.enabled = false;
            }
            var root = Subject.transform;
            var focus = root.position + root.up * 1.08f;
            var position = focus + root.TransformDirection(new Vector3(2.35f, .24f, 1.55f));
            preview.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position, root.up));
        }

        private void OnDisable()
        {
            if (source) source.enabled = sourceWasEnabled;
            if (preview) preview.enabled = false;
        }

        private void OnDestroy()
        {
            if (preview) Destroy(preview.gameObject);
        }
    }
}
