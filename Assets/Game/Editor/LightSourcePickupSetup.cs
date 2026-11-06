using DarkFantasy.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class LightSourcePickupSetup
    {
        [MenuItem("Dark Fantasy/Items/Configure Light Source Fitting")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop play before configuring light sources."); return; }
            var root = GameObject.Find("LightSource_Fitting");
            if (root == null) { Debug.LogError("Open DarkFantasy_Test with LightSource_Fitting first."); return; }
            string[] ids = { "Candle", "RingLantern", "Torch" };
            string[] labels = { "Свеча", "Фонарь с кольцом", "Факел" };
            Vector3[] grips = { new Vector3(-.09f, .055f, 0f), new Vector3(0f, .345f, 0f), new Vector3(0f, .12f, 0f) };
            int count = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                Transform prop = root.transform.Find(ids[i] + "_Fitting");
                if (prop == null) continue;
                var grip = prop.Find("Grip");
                if (grip == null) { grip = new GameObject("Grip").transform; grip.SetParent(prop, false); }
                grip.localPosition = grips[i];
                // Actual hand basis: palm down on the carry ring, palm inward on upright handles.
                grip.localRotation = i == 1
                    ? Quaternion.Euler(273.89f, 240.48f, 297.31f)
                    : Quaternion.Euler(356.61f, 91.92f, 87.73f);
                var item = prop.GetComponent<HeldItem>();
                if (item == null) item = prop.gameObject.AddComponent<HeldItem>();
                var so = new SerializedObject(item);
                so.FindProperty("grip").objectReferenceValue = grip;
                so.FindProperty("displayName").stringValue = labels[i];
                so.FindProperty("itemCategory").intValue = (int)ItemCategory.LightSource;
                so.FindProperty("handCount").intValue = 1;
                so.FindProperty("gripContactRadius").floatValue = i == 1 ? .008f : (i == 0 ? .012f : .022f);
                so.FindProperty("usePalmContact").boolValue = i == 1;
                so.ApplyModifiedPropertiesWithoutUndo();
                var collider = prop.GetComponent<BoxCollider>();
                if (collider == null)
                {
                    collider = prop.gameObject.AddComponent<BoxCollider>();
                    Bounds bounds = new Bounds(Vector3.zero, Vector3.zero); bool first = true;
                    foreach (var mesh in prop.GetComponentsInChildren<MeshFilter>())
                    {
                        Bounds b = mesh.sharedMesh.bounds;
                        for (int c = 0; c < 8; c++)
                        {
                            Vector3 sign = new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1);
                            Vector3 point = prop.InverseTransformPoint(mesh.transform.TransformPoint(b.center + Vector3.Scale(b.extents, sign)));
                            if (first) { bounds = new Bounds(point, Vector3.zero); first = false; } else bounds.Encapsulate(point);
                        }
                    }
                    collider.center = bounds.center; collider.size = bounds.size + Vector3.one * .01f;
                }
                var body = prop.GetComponent<Rigidbody>();
                if (body == null) body = prop.gameObject.AddComponent<Rigidbody>();
                body.mass = i == 1 ? .65f : .3f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                if (i == 1)
                {
                    var visual = prop.Find("Visual");
                    var pivot = visual.Find("BodySuspension");
                    if (pivot == null)
                    {
                        pivot = new GameObject("BodySuspension").transform;
                        pivot.SetParent(visual, false); pivot.localPosition = new Vector3(0f, .09f, 0f);
                        var lamp = visual.Find("LampBody"); if (lamp != null) lamp.SetParent(pivot, true);
                        var light = prop.Find("Light_Preview"); if (light != null) light.SetParent(pivot, true);
                    }
                    var swing = prop.GetComponent<LanternBodySwing>();
                    if (swing == null) swing = prop.gameObject.AddComponent<LanternBodySwing>();
                    var swingSo = new SerializedObject(swing); swingSo.FindProperty("suspension").objectReferenceValue = pivot; swingSo.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(prop.gameObject, "Assets/Game/Art/LightSources/" + ids[i] + "/" + ids[i] + "_Fitting.prefab");
                count++;
            }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(root.scene); EditorSceneManager.SaveScene(root.scene);
            Debug.Log("[DarkFantasy] Configured " + count + " pickable light sources; lantern body suspension wired.");
        }
    }
}
