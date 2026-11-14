using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    // Apply after the normal skeleton and first-person camera pose.
    [DefaultExecutionOrder(500)]
    public sealed class FarmSheepInspectionPose : MonoBehaviour
    {
        private Camera view;
        private Transform upper, lower, hand, chest;
        public FarmSheepActor Sheep { get; set; }
        public bool Local { get; set; }

        private void Awake()
        {
            view = GetComponentInChildren<Camera>(true);
            foreach (var rig in GetComponentsInChildren<Animator>(true))
            {
                if (!rig.isHuman) continue;
                chest = rig.GetBoneTransform(HumanBodyBones.Chest) ?? rig.GetBoneTransform(HumanBodyBones.Spine);
                upper = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
                lower = rig.GetBoneTransform(HumanBodyBones.RightLowerArm);
                hand = rig.GetBoneTransform(HumanBodyBones.RightHand);
                if (upper && lower && hand) break;
            }
        }

        private void LateUpdate()
        {
            if (!Sheep) return;
            var pivot = Sheep.HeadPosition;
            var grip = pivot - Sheep.transform.forward * .08f + Sheep.transform.right * .12f + Vector3.up * .07f;
            if (chest)
            {
                var horizontal = pivot - transform.position; horizontal.y = 0f;
                if (horizontal.sqrMagnitude > .04f)
                    chest.rotation = Quaternion.AngleAxis(26f, Vector3.Cross(Vector3.up,horizontal.normalized)) * chest.rotation;
            }
            if (upper && lower && hand && (grip - upper.position).sqrMagnitude < 1.2f)
                ItemCarryPose.SolveArm(upper, lower, hand, grip, transform.right + Vector3.down * .55f);
            if (!Local || !view) return;
            var t = view.transform;
            var gaze = pivot - transform.position; gaze.y = 0;
            var eye = transform.position + Vector3.up * 1.12f + gaze.normalized * .26f;
            if ((pivot - eye).sqrMagnitude > .02f) t.SetPositionAndRotation(eye, Quaternion.LookRotation(pivot - eye));
        }
    }
}
