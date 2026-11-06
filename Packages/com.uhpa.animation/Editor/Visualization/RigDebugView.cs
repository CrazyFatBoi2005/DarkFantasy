using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Editor.Visualization
{
    public sealed class RigDebugView : MonoBehaviour
    {
        [SerializeField] private RigDefinition profile;
        [SerializeField, Tooltip("Axis length as fraction of measured body height.")] private float axisFraction = .08f;
        public void Configure(RigDefinition definition) => profile = definition;
        private void OnDrawGizmosSelected()
        {
            if (profile == null || !RigBinder.TryBind(transform, profile, out var binding, out _))
                return;
            foreach (var bone in profile.Bones)
            {
                var t = binding[bone.Role];
                if (t == null)
                    continue;
                float size = binding.Height * axisFraction;
                Gizmos.color = Color.cyan;
                Gizmos.DrawSphere(t.position, size * .1f);
                Gizmos.color = Color.green;
                Gizmos.DrawLine(t.position, t.position + t.TransformDirection(bone.PrimaryAxis) * size);
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(t.position, t.position + t.TransformDirection(bone.BendAxis) * size);
                UnityEditor.Handles.Label(t.position, bone.Role.ToString());
            }
        }
    }
}
