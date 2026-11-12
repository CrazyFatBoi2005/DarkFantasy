using System;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class PresentationControlVisualPass
    {
        const string KeyAsset = "Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/Key_Gold.fbx";
        const string KeyVisual = "Presentation | pickup key";
        const string LeverVisual = "Presentation | iron lift handle";
        const string SupportName = "Presentation | stationary key stand";
        const string Label = "Preview key and freight control visuals";

        [MenuItem("Dark Fantasy/Franks Conveyor/Preview Key And Lift Controls")]
        public static void Preview()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Saved clean idle FranksConveyor required.");
            Transform Root(string name) => scene.GetRootGameObjects().Single(g => g.name == name).transform;
            var rooms = Root("03 | Rooms and story props"); var house = Root("02 | Compact house shell");
            var cabin = Root("07 | Rune freight room").Find("Moving room");
            var key = rooms.Find("Visible bedroom key"); var lever = cabin ? cabin.Find("Room rune lever") : null;
            void Check(Transform t, FarmAction action)
            {
                if (!t || !t.gameObject.activeInHierarchy || !t.TryGetComponent<ConveyorInteraction>(out var interaction) || interaction.Action != action ||
                    !t.TryGetComponent<BoxCollider>(out var box) || !box.enabled || !t.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.sharedMaterial)
                    throw new InvalidOperationException("Exact named active action, BoxCollider and MeshRenderer preflight failed: " + action);
            }
            Check(key, FarmAction.Key); Check(lever, FarmAction.LiftToggle);
            if (key.Find(KeyVisual) && lever.Find(LeverVisual) && rooms.Find(SupportName)) return;
            if (key.Find(KeyVisual) || lever.Find(LeverVisual) || rooms.Find(SupportName)) throw new InvalidOperationException("Partial preview exists; Undo first.");
            if (!key.GetComponent<MeshRenderer>().enabled || !lever.GetComponent<MeshRenderer>().enabled) throw new InvalidOperationException("Prototype renderers already disabled.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KeyAsset);
            if (!prefab || prefab.GetComponentsInChildren<MeshRenderer>(true).Length == 0 || prefab.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("Expected existing key model without colliders.");
            // A sibling is eligible only by exact name, parent and prefab source, never by a broad name/position filter.
            var oldKeys = rooms.Cast<Transform>().Where(t => t.name == "Key_Gold" && t.gameObject.activeInHierarchy &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == KeyAsset).ToArray();
            if (oldKeys.Length > 1 || oldKeys.Any(t => t.GetComponentsInChildren<Collider>(true).Length != 0 || t.GetComponentsInChildren<ConveyorInteraction>(true).Length != 0))
                throw new InvalidOperationException("Ambiguous or interactive old decorative key; manual owner check required.");
            var foundation = house.Find("Raised foundation");
            var floor = foundation ? foundation.GetComponent<BoxCollider>() : null;
            if (!floor || !floor.enabled || !floor.Raycast(new Ray(key.position + Vector3.up * 2, Vector3.down), out var floorHit, 10))
                throw new InvalidOperationException("Exact current house foundation cannot support key stand.");
            float standHeight = key.position.y - .32f - floorHit.point.y;
            if (standHeight < .3f || standHeight > 2.2f) throw new InvalidOperationException("Unexpected key-to-floor height.");
            var oak = Material("Old_oak"); var iron = Material("Black_iron"); var stone = Material("Weathered_limestone");
            var actors = new[] { key, lever };
            var matrices = actors.Select(t => t.localToWorldMatrix).ToArray();
            var actions = actors.Select(t => EditorJsonUtility.ToJson(t.GetComponent<ConveyorInteraction>())).ToArray();
            var boxes = actors.Select(t => EditorJsonUtility.ToJson(t.GetComponent<BoxCollider>())).ToArray();
            var parents = actors.Select(t => t.parent).ToArray();
            Directory.CreateDirectory("output/control-visuals");
            File.Copy(scene.path, "output/control-visuals/Before_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".unity", false);
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName(Label);
            try
            {
                var cube = Cube();
                var stand = Child(rooms, SupportName); stand.position = new Vector3(key.position.x, floorHit.point.y, key.position.z);
                Part(stand, cube, oak, "Foot", new Vector3(0,.05f,0), new Vector3(.48f,.10f,.38f));
                Part(stand, cube, oak, "Post", new Vector3(0,standHeight*.5f,0), new Vector3(.16f,standHeight,.16f));
                Part(stand, cube, oak, "Key shelf", new Vector3(0,standHeight,0), new Vector3(.60f,.08f,.40f));
                var keyGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, key); keyGo.name = KeyVisual;
                Undo.RegisterCreatedObjectUndo(keyGo, Label);
                var keyRenderers = keyGo.GetComponentsInChildren<MeshRenderer>(true);
                Bounds Bounds() { var b = keyRenderers[0].bounds; foreach (var r in keyRenderers.Skip(1)) b.Encapsulate(r.bounds); return b; }
                var bounds = Bounds(); float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                if (longest < .001f) throw new InvalidOperationException("Empty key model.");
                keyGo.transform.localScale *= .43f / longest;
                // Existing converted sibling material avoids introducing an unrelated imported shader/palette.
                var oldRenderer = oldKeys.SelectMany(t => t.GetComponentsInChildren<MeshRenderer>()).FirstOrDefault();
                var keyMaterial = oldRenderer && oldRenderer.sharedMaterial ? oldRenderer.sharedMaterial : key.GetComponent<MeshRenderer>().sharedMaterial;
                foreach (var r in keyRenderers) r.sharedMaterials = Enumerable.Repeat(keyMaterial, r.sharedMaterials.Length).ToArray();
                bounds = Bounds(); keyGo.transform.position += new Vector3(key.position.x - bounds.center.x,
                    floorHit.point.y + standHeight + .05f - bounds.min.y, key.position.z - bounds.center.z);
                foreach (var t in oldKeys) foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { Undo.RecordObject(r, Label); r.enabled = false; }
                var visual = Child(lever, LeverVisual);
                float bottom = lever.InverseTransformPoint(cabin.TransformPoint(new Vector3(lever.localPosition.x, 0, lever.localPosition.z))).y;
                if (bottom > -.3f || bottom < -2.2f) throw new InvalidOperationException("Unexpected moving handle-to-floor height.");
                Part(visual, cube, stone, "Stone foot", new Vector3(0,bottom+.08f,0), new Vector3(.47f,.16f,.40f));
                Part(visual, cube, stone, "Stone spindle", new Vector3(0,bottom*.5f,0), new Vector3(.24f,-bottom,.24f));
                Part(visual, cube, iron, "Pivot plate", new Vector3(0,-.04f,0), new Vector3(.42f,.13f,.32f));
                var handle = Part(visual, cube, iron, "Iron handle", new Vector3(0,.12f,0), new Vector3(.07f,.36f,.07f));
                handle.localRotation = Quaternion.Euler(0,0,-22);
                Part(visual, cube, oak, "Worn grip", new Vector3(.07f,.29f,0), new Vector3(.26f,.075f,.09f));
                for (int i = 0; i < actors.Length; i++)
                {
                    var r = actors[i].GetComponent<MeshRenderer>(); Undo.RecordObject(r, Label); r.enabled = false;
                    if (actors[i].parent != parents[i] || !actors[i].localToWorldMatrix.Equals(matrices[i]) ||
                        EditorJsonUtility.ToJson(actors[i].GetComponent<ConveyorInteraction>()) != actions[i] ||
                        EditorJsonUtility.ToJson(actors[i].GetComponent<BoxCollider>()) != boxes[i]) throw new InvalidOperationException("Protected control contract changed.");
                }
                EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(group);
                string report = DateTime.UtcNow.ToString("O") + " Preview, NOT saved. Exact key and cabin LiftToggle preflight passed. Original actions/serialized refs/colliders/parents/world matrices unchanged.\nVerified decorative key siblings hidden=" + oldKeys.Length + ". Static key stand remains after pickup; moving handle stays under original Cabin action. Native key pickup/ride/visual checks pending.";
                File.WriteAllText("output/control-visuals/report.txt", report); Debug.Log("[DarkFantasy] " + report);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
        static Material Material(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/" + name + ".mat") ?? throw new InvalidOperationException("Missing material " + name);
        static Transform Child(Transform parent, string name)
        { var go = new GameObject(name) { layer = parent.gameObject.layer }; Undo.RegisterCreatedObjectUndo(go, Label); go.transform.SetParent(parent, false); return go.transform; }
        static Transform Part(Transform parent, Mesh mesh, Material material, string name, Vector3 p, Vector3 size)
        { var t = Child(parent, name); t.localPosition = p; t.localScale = size; t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material; return t; }
        static Mesh Cube()
        { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); try { return go.GetComponent<MeshFilter>().sharedMesh; } finally { Object.DestroyImmediate(go); } }
    }
}
