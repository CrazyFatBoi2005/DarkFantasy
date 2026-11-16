using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// A frozen copy of a body used for the pull-in effect. The real body (its transform, its procedural rig, its animator) is never
    /// touched except for turning its renderers off; this copy is a separate object that spirals into the orb and back. It is made
    /// of baked meshes of the body's renderers with their own materials, so it needs no rig and cannot fight one.
    /// </summary>
    public sealed class OrbBodyGhost
    {
        private readonly GameObject root;
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private int partCount;

        public Vector3 Origin { get; }
        public int PartCount => partCount;
        public bool Active { get => root != null && root.activeSelf; set { if (root != null && root.activeSelf != value) root.SetActive(value); } }

        public OrbBodyGhost(Transform body)
        {
            Origin = body.position;
            root = new GameObject("Orb body ghost");
            root.transform.SetPositionAndRotation(Origin, Quaternion.identity);
            foreach (var renderer in body.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Mesh mesh = null; bool owned = false;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    if (skin.sharedMesh == null) continue;
                    mesh = new Mesh(); owned = true;
                    skin.BakeMesh(mesh, false);
                }
                else if (renderer is MeshRenderer)
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    mesh = filter.sharedMesh;
                }
                else continue;
                if (owned) ownedMeshes.Add(mesh);
                var part = new GameObject("Ghost part");
                part.layer = renderer.gameObject.layer;
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var meshRenderer = part.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterials = renderer.sharedMaterials;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                part.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
                part.transform.localScale = renderer.transform.lossyScale;
                part.transform.SetParent(root.transform, true);
                partCount++;
            }
        }

        /// <summary>Progress 0 is the body where it stood, 1 is a point inside the orb.</summary>
        public void Pose(Vector3 orb, float progress, float shrinkTo, float spinDegrees)
        {
            if (root == null) return;
            float e = progress * progress * (3f - 2f * progress);
            Vector3 position = Vector3.Lerp(Origin, orb, e) + Vector3.up * (Mathf.Sin(e * Mathf.PI) * .5f);
            root.transform.SetPositionAndRotation(position, Quaternion.AngleAxis(e * spinDegrees, Vector3.up));
            root.transform.localScale = Vector3.one * Mathf.Lerp(1f, Mathf.Max(.01f, shrinkTo), e);
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
            for (int i = 0; i < ownedMeshes.Count; i++) if (ownedMeshes[i] != null) Object.Destroy(ownedMeshes[i]);
            ownedMeshes.Clear();
        }
    }
}
