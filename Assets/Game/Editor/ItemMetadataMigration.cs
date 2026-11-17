using DarkFantasy.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class ItemMetadataMigration
    {
        [MenuItem("Dark Fantasy/Items/Fill Missing Item Metadata")]
        public static void RunMenu() => Debug.Log(Run());

        // Dirty scenes are deliberately skipped: saving metadata must not save another edit.
        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[DarkFantasy] Metadata migration skipped: exit Play mode first.";
            int visited = 0, changed = 0, skipped = 0;
            var active = SceneManager.GetActiveScene();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponentsInChildren<HeldItem>(true).Length == 0) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool dirty = false;
                    foreach (var item in root.GetComponentsInChildren<HeldItem>(true)) { visited++; if (Apply(item)) { changed++; dirty = true; } }
                    if (dirty) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Game" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var scene = SceneManager.GetSceneByPath(path);
                    bool wasLoaded = scene.IsValid() && scene.isLoaded;
                    if (wasLoaded && scene.isDirty) { skipped++; continue; }
                    if (!wasLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        bool dirty = false;
                        foreach (var root in scene.GetRootGameObjects())
                            foreach (var item in root.GetComponentsInChildren<HeldItem>(true)) { visited++; if (Apply(item)) { changed++; dirty = true; } }
                        if (dirty) EditorSceneManager.SaveScene(scene);
                    }
                    finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
                }
            }
            finally { if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active); }
            return $"[DarkFantasy] Metadata: inspected {visited} HeldItem instances; filled {changed}; skipped {skipped} dirty scenes. IDs and authored names/categories preserved.";
        }

        public static bool Apply(HeldItem item)
        {
            var so = new SerializedObject(item);
            var name = so.FindProperty("displayName"); var category = so.FindProperty("itemCategory");
            if (name == null || category == null) return false;
            Guess(item.name, out string label, out ItemCategory kind);
            var inspectable = item.GetComponent<DarkFantasy.Inspection.InspectableItem>();
            if (inspectable != null)
            {
                var legacy = new SerializedObject(inspectable).FindProperty("title");
                if (legacy != null && !string.IsNullOrWhiteSpace(legacy.stringValue) && legacy.stringValue != "Предмет" && legacy.stringValue != "Item") label = legacy.stringValue;
            }
            // Meshy teeth arrived during this migration. Upgrade only its exact generated fallback.
            bool generatedToothFallback = label == "Tooth" && (name.stringValue == "Item" || name.stringValue == "Предмет") && category.intValue == (int)ItemCategory.Miscellaneous;
            bool changed = false;
            if (string.IsNullOrWhiteSpace(name.stringValue) || generatedToothFallback) { name.stringValue = label; changed = true; }
            if (category.intValue == (int)ItemCategory.Unspecified || generatedToothFallback) { category.intValue = (int)kind; changed = true; }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        public static void Guess(string objectName, out string label, out ItemCategory category)
        {
            string name = (objectName ?? "").Replace("(Clone)", "").Trim();
            // These are existing authored object names, not quest IDs or gameplay matching rules.
            switch (name)
            {
                case "Item_Stone": case "Patrol_Held_Stone": label = "Stone"; category = ItemCategory.Material; return;
                case "Item_Bone": label = "Bone"; category = ItemCategory.Material; return;
                case "Tooth_01_Pickup": case "Tooth_02_Pickup": case "Tooth_03_Pickup": case "Tooth_04_Pickup": case "Tooth_05_Pickup":
                case "Item_Tooth": label = "Tooth"; category = ItemCategory.Material; return;
                case "Item_Torch": label = "Torch"; category = ItemCategory.LightSource; return;
                case "Item_Cup": label = "Cup"; category = ItemCategory.Container; return;
                case "Item_Crate": label = "Crate"; category = ItemCategory.Container; return;
                case "Quest Sheet — issued copy": label = "Necromancer's Sheet"; category = ItemCategory.Document; return;
                case "Necromancer seal — inspectable": label = "Iron Seal"; category = ItemCategory.QuestItem; return;
                case "Plain block — not inspectable": label = "Wooden Block"; category = ItemCategory.Material; return;
                default: label = "Item"; category = ItemCategory.Miscellaneous; return;
            }
        }
    }
}
