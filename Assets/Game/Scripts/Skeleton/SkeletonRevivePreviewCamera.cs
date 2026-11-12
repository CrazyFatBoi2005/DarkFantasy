using UnityEngine;

namespace DarkFantasy.Skeleton
{
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class SkeletonRevivePreviewCamera : MonoBehaviour
    {
        public SkeletonBody Subject { get; set; }

        private void LateUpdate()
        {
            if (!Subject || !Subject.PlayerView) return;
            var camera = Subject.PlayerView;
            var root = Subject.transform;
            var focus = root.position + root.up * 1.08f;
            var position = focus + root.TransformDirection(new Vector3(2.35f, .24f, 1.55f));
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position, root.up));
            camera.cullingMask = ~0;
        }
    }
}
