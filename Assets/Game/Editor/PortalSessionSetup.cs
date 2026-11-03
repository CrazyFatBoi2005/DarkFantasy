using DarkFantasy.Net;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>Installs session gameplay into existing PortalFloor without rebuilding its geometry.</summary>
    public static class PortalSessionSetup
    {
        [MenuItem("Dark Fantasy/Install Portal Session", priority = 49)]
        public static void Install()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Game/PortalFloor.unity");
            var old = GameObject.Find("Portal Session");
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject("Portal Session");
            root.AddComponent<NetworkObject>();
            var portal = root.AddComponent<HubPortal>();
            var glow = GameObject.Find("Portal Glow");
            if (glow == null) throw new System.InvalidOperationException("PortalFloor has no Portal Glow.");
            foreach (var collider in glow.GetComponents<Collider>()) Object.DestroyImmediate(collider);
            var overview = GameObject.Find("Main Camera");
            if (overview != null) overview.SetActive(false);
            var markers = new Renderer[4];
            for (int i = 0; i < markers.Length; i++)
            {
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "Party light " + (i + 1);
                orb.transform.SetParent(root.transform);
                orb.transform.position = new Vector3(-24.7f, 3.6f, -1.15f + i * 0.77f);
                orb.transform.localScale = Vector3.one * 0.3f;
                Object.DestroyImmediate(orb.GetComponent<Collider>());
                markers[i] = orb.GetComponent<Renderer>();
                markers[i].sharedMaterial = glow.GetComponent<Renderer>().sharedMaterial;
            }
            for (int i = 0; i < 2; i++)
            {
                float height = i == 0 ? 0.14f : 0.27f;
                var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = "Portal approach step " + (i + 1);
                step.transform.SetParent(root.transform);
                step.transform.position = new Vector3(-23.3f - i * 0.6f, height * 0.5f, 0f);
                step.transform.localScale = new Vector3(0.8f, height, 3.8f);
                step.GetComponent<Renderer>().sharedMaterial = GameObject.Find("Portal Dais").GetComponent<Renderer>().sharedMaterial;
            }
            var so = new SerializedObject(portal);
            so.FindProperty("glow").objectReferenceValue = glow.GetComponent<Renderer>();
            so.FindProperty("portalLight").objectReferenceValue = GameObject.Find("Light Portal").GetComponent<Light>();
            var array = so.FindProperty("markers");
            array.arraySize = 4;
            for (int i = 0; i < 4; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = markers[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            MiniGameSetup.WriteBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[PortalSessionSetup] Installed PortalFloor session.");
        }
    }
}
