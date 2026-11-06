using System;
using System.IO;
using System.Linq;
using DarkFantasy.Characters;
using DarkFantasy.Equipment;
using DarkFantasy.Wardrobe;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class NetworkEquipmentSetup
    {
        public const string Folder = "Assets/Game/Data/Equipment";
        public const string CatalogPath = Folder + "/EquipmentCatalog.asset";
        public const string PlayerPath = "Assets/Game/Prefabs/NetPlayer.prefab";
        public const string TestPlayerPath = Folder + "/NetworkTestPlayer.prefab";
        public const string TargetPath = Folder + "/ReadingTarget.prefab";
        public const string PickupPath = Folder + "/HatPickup.prefab";
        public const string NetworkScenePath = "Assets/Game/Scenes/Tests/NetworkEquipmentLab.unity";
        private static readonly string[] ItemIds = { "ScholarHat", "FoolsHat", "HeavyBoot", "QuietBoot", "CursedBelt", "ScribeBelt" };
        private static readonly string[] ClassIds = { "Strongman", "Mage", "Rogue", "Kostoprav" };

        [MenuItem("Dark Fantasy/Equipment/Install Network Equipment")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installation.");
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var classes = new ClassDefinition[ClassIds.Length];
            for (int i = 0; i < classes.Length; i++)
            {
                classes[i] = AssetDatabase.LoadAssetAtPath<ClassDefinition>(ItemMechanicsLabSetup.Folder + "/" + ClassIds[i] + ".asset");
                if (classes[i] == null) throw new InvalidOperationException("Missing class " + ClassIds[i]);
                var so = new SerializedObject(classes[i]); so.FindProperty("id").intValue = i + 1; so.ApplyModifiedPropertiesWithoutUndo();
            }
            var visuals = new WardrobeItem[ItemIds.Length]; var definitions = new EquipmentDefinition[ItemIds.Length];
            for (int i = 0; i < ItemIds.Length; i++)
            {
                visuals[i] = AssetDatabase.LoadAssetAtPath<WardrobeItem>(ItemMechanicsLabSetup.Folder + "/" + ItemIds[i] + ".asset");
                if (visuals[i] == null) throw new InvalidOperationException("Missing item " + ItemIds[i]);
                definitions[i] = Migrate(visuals[i], (ushort)(i + 1));
            }
            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>(CatalogPath);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<EquipmentCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
            var cs = new SerializedObject(catalog); References(cs.FindProperty("classes"), classes); References(cs.FindProperty("items"), definitions); cs.ApplyModifiedPropertiesWithoutUndo();
            // Refresh the lookup after SerializedObject edits.
            EditorUtility.SetDirty(catalog);
            if (!catalog.EnsureReady()) throw new InvalidOperationException(catalog.Error);
            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                ConfigurePlayer(player, catalog, visuals, true);
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            MakeTestPrefab(catalog);
            BuildInteractables(definitions[0], visuals[0]);
            MigrateLab(classes, visuals);
            BuildNetworkLab(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Network equipment installed: 4 classes, 6 definitions, real player, visual adapter, headless test prefab and network lab.");
        }

        private static EquipmentDefinition Migrate(WardrobeItem visual, ushort id)
        {
            string path = Folder + "/" + ItemIds[id-1] + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<EquipmentDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<EquipmentDefinition>();
                var so = new SerializedObject(definition); so.FindProperty("id").intValue = id;
                so.FindProperty("displayName").stringValue = visual.DisplayName;
                if (!EquipmentRules.TrySlot(visual.SlotId, out var slot)) throw new InvalidOperationException("Invalid slot.");
                so.FindProperty("slot").enumValueIndex = (int)slot; so.FindProperty("itemType").enumValueIndex = (int)visual.ItemType;
                string[] fields = { "strength", "dexterity", "constitution", "intelligence", "wisdom", "charisma" };
                for (int s = 0; s < 6; s++) so.FindProperty("modifiers").FindPropertyRelative(fields[s]).intValue = visual.Modifiers.Get((Characteristic)s);
                var effects = so.FindProperty("effects"); effects.arraySize = visual.Effects.Count;
                for (int e = 0; e < effects.arraySize; e++) effects.GetArrayElementAtIndex(e).objectReferenceValue = visual.Effects[e];
                so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.CreateAsset(definition, path);
            }
            var vs = new SerializedObject(visual); vs.FindProperty("definition").objectReferenceValue = definition; vs.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }
        public static void ConfigurePlayer(GameObject player, EquipmentCatalog catalog, WardrobeItem[] visuals, bool networked)
        {
            var equipment = Ensure<PlayerEquipment>(player); var stats = Ensure<PlayerCharacteristics>(player);
            var view = Ensure<EquipmentVisuals>(player);
            var so = new SerializedObject(view); so.FindProperty("wardrobe").objectReferenceValue = player.GetComponent<CharacterWardrobe>();
            References(so.FindProperty("appearances"), visuals); so.ApplyModifiedPropertiesWithoutUndo();
            var hero = Ensure<HeroStats>(player); so = new SerializedObject(hero);
            so.FindProperty("characteristics").objectReferenceValue = stats; so.ApplyModifiedPropertiesWithoutUndo();
            if (networked)
            {
                var net = Ensure<NetworkEquipment>(player); so = new SerializedObject(net);
                so.FindProperty("catalog").objectReferenceValue = catalog; so.ApplyModifiedPropertiesWithoutUndo();
                Ensure<PlayerEquipmentPanel>(player);
            }
        }
        private static void MakeTestPrefab(EquipmentCatalog catalog)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            var go = new GameObject("NetworkEquipmentTestPlayer"); SceneManager.MoveGameObjectToScene(go, preview);
            try
            {
                go.AddComponent<NetworkObject>(); go.AddComponent<PlayerEquipment>(); go.AddComponent<PlayerCharacteristics>();
                var net = go.AddComponent<NetworkEquipment>(); var so = new SerializedObject(net); so.FindProperty("catalog").objectReferenceValue = catalog; so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(go, TestPlayerPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        private static void BuildInteractables(EquipmentDefinition item, WardrobeItem visual)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath) == null)
                {
                    var root = new GameObject("HatPickup"); SceneManager.MoveGameObjectToScene(root, preview);
                    root.AddComponent<NetworkObject>(); var pickup = root.AddComponent<EquipmentPickup>();
                    var so = new SerializedObject(pickup); so.FindProperty("item").objectReferenceValue = item; so.ApplyModifiedPropertiesWithoutUndo();
                    var art = (GameObject)PrefabUtility.InstantiatePrefab(visual.Prefab, root.transform);
                    art.transform.localScale = visual.LocalScale;
                    var collider = root.AddComponent<SphereCollider>(); collider.radius = .4f;
                    PrefabUtility.SaveAsPrefabAsset(root, PickupPath);
                }
                if (AssetDatabase.LoadAssetAtPath<GameObject>(TargetPath) == null)
                {
                    var root = new GameObject("ReadingTarget"); SceneManager.MoveGameObjectToScene(root, preview);
                    root.AddComponent<NetworkObject>(); root.AddComponent<NetworkCheckTarget>();
                    root.AddComponent<BoxCollider>().size = new Vector3(1,1,.1f);
                    var text = root.AddComponent<TextMesh>(); text.text = "?\nF — изучить"; text.characterSize = .12f; text.fontSize = 48;
                    text.anchor = TextAnchor.MiddleCenter;
                    PrefabUtility.SaveAsPrefabAsset(root, TargetPath);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        private static void MigrateLab(ClassDefinition[] classes, WardrobeItem[] visuals)
        {
            Scene previous = SceneManager.GetActiveScene(), lab = SceneManager.GetSceneByPath(ItemMechanicsLabSetup.ScenePath);
            bool opened = !lab.IsValid() || !lab.isLoaded;
            if (opened) lab = EditorSceneManager.OpenScene(ItemMechanicsLabSetup.ScenePath, OpenSceneMode.Additive);
            if (lab.isDirty) throw new InvalidOperationException("Save the lab before migration.");
            try
            {
                var players = lab.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerCharacteristics>(true)).OrderBy(p => p.name).ToArray();
                for (int i = 0; i < players.Length; i++)
                {
                    ConfigurePlayer(players[i].gameObject, null, visuals, false);
                    var equipment = players[i].Equipment; var so = new SerializedObject(equipment);
                    if (so.FindProperty("initialClass").objectReferenceValue == null) so.FindProperty("initialClass").objectReferenceValue = classes[i % classes.Length];
                    so.ApplyModifiedPropertiesWithoutUndo(); equipment.SetClass(classes[i % classes.Length]);
                    players[i].GetComponent<EquipmentVisuals>().Refresh();
                }
                EditorSceneManager.MarkSceneDirty(lab); EditorSceneManager.SaveScene(lab);
            }
            finally { if (opened) EditorSceneManager.CloseScene(lab, true); if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous); }
        }
        private static void BuildNetworkLab(EquipmentCatalog catalog)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(NetworkScenePath) != null) return;
            Scene previous = SceneManager.GetActiveScene();
            var lab = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(lab);
                var go = new GameObject("NetworkManager"); var manager = go.AddComponent<NetworkManager>();
                var transport = go.AddComponent<UnityTransport>(); manager.NetworkConfig.NetworkTransport = transport;
                manager.NetworkConfig.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
                manager.NetworkConfig.EnableSceneManagement = true;
                foreach (string path in new[] { PlayerPath, PickupPath, TargetPath }) manager.AddNetworkPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                var controls = new GameObject("Network Lab Controls").AddComponent<NetworkEquipmentLab>();
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.name = "Floor"; floor.transform.localScale = Vector3.one * 3;
                var light = new GameObject("Light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.2f; light.transform.rotation = Quaternion.Euler(40,155,0);
                var camera = new GameObject("Offline Preview").AddComponent<Camera>(); camera.transform.position = new Vector3(0,2,-5); camera.transform.LookAt(Vector3.up);
                var so = new SerializedObject(controls); so.FindProperty("previewCamera").objectReferenceValue = camera; so.ApplyModifiedPropertiesWithoutUndo();
                var pickup = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath)); pickup.transform.position = new Vector3(0,1,1.5f);
                var target = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TargetPath)); target.transform.position = new Vector3(1.5f,1,1.5f); target.transform.rotation = Quaternion.Euler(0,180,0);
                EditorSceneManager.SaveScene(lab, NetworkScenePath);
                var scenes = EditorBuildSettings.scenes.ToList();
                if (!scenes.Any(s => s.path == NetworkScenePath)) { scenes.Add(new EditorBuildSettingsScene(NetworkScenePath, true)); EditorBuildSettings.scenes = scenes.ToArray(); }
            }
            finally { EditorSceneManager.CloseScene(lab, true); if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous); }
        }
        private static T Ensure<T>(GameObject go) where T : Component => go.GetComponent<T>() ?? go.AddComponent<T>();
        private static void References<T>(SerializedProperty property, T[] values) where T : Object
        { property.arraySize = values.Length; for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i]; }
    }
}
